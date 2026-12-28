"""Legt die Visual-C++-Laufzeit, die das mitgelieferte PostgreSQL braucht, neben dessen Programme (ADR 0104, Nachtrag).

Das Setup muss sie dadurch nicht installieren: Die gemeinsame Installation verlangt Administratorrechte. Welche DLLs
gebraucht werden, steht in den Importen der Programmdateien; kopiert wird die höchste Fassung aus Visual Studio.

Bricht ab, wenn eine gebrauchte DLL fehlt, älter ist als der Compiler ihrer Verwender oder von einer Datei außerhalb
von `postgres` gebraucht wird. Der Rechner, der das Paket baut, hat die Laufzeit selbst; dort fiele das nicht auf.

Aufruf (die CI tut das vor den Lizenzhinweisen):
    python scripts/vc-runtime.py --package publish/desktop --redist "<Visual Studio>/VC/Redist/MSVC"
"""

from __future__ import annotations

import argparse
import pathlib
import re
import shutil
import struct
import sys
from dataclasses import dataclass

# Laufzeitbibliotheken aus Visual Studio; `ucrtbase` und `api-ms-win-crt-*` gehören zu Windows.
RUNTIME_DLL = re.compile(r"^(vcruntime|msvcp|msvcr|concrt|vccorlib|vcomp|vcamp|mfc)\d+.*\.dll$")
PE32_PLUS = 0x20B
# Datenverzeichnis → (Größe eines Eintrags, Stelle der Namensadresse im Eintrag)
IMPORT_TABLES = {1: (20, 12), 13: (32, 4)}


@dataclass(frozen=True)
class Binary:
    """Eine Programmdatei mit der Fassung ihres Linkers und den gebrauchten Laufzeit-DLLs."""

    path: pathlib.Path
    linker: tuple[int, int]
    runtime_imports: frozenset[str]


class PackageError(Exception):
    """Das Paket würde auf einem PC ohne Visual-C++-Laufzeit nicht laufen."""


def read_binary(path: pathlib.Path) -> Binary | None:
    """Liest eine PE-Datei; None, wenn die Datei keine ist."""
    data = path.read_bytes()
    if data[:2] != b"MZ":
        return None
    header = struct.unpack_from("<I", data, 60)[0]
    if data[header:header + 4] != b"PE\0\0":
        return None
    section_count = struct.unpack_from("<H", data, header + 6)[0]
    optional = header + 24
    sections_at = optional + struct.unpack_from("<H", data, header + 20)[0]
    magic, major, minor = struct.unpack_from("<HBB", data, optional)
    directories = optional + (112 if magic == PE32_PLUS else 96)
    sections = [struct.unpack_from("<IIII", data, sections_at + 40 * index + 8) for index in range(section_count)]

    def offset(address: int) -> int:
        for virtual_size, virtual_address, raw_size, raw_offset in sections:
            if virtual_address <= address < virtual_address + max(virtual_size, raw_size):
                return address - virtual_address + raw_offset
        raise PackageError(f"{path}: Importtabelle nicht lesbar")

    names = set()
    for directory, (entry_size, name_at) in IMPORT_TABLES.items():
        table = struct.unpack_from("<I", data, directories + 8 * directory)[0]
        if not table:
            continue
        entry = offset(table)
        while name_address := struct.unpack_from("<I", data, entry + name_at)[0]:
            start = offset(name_address)
            names.add(data[start:data.index(b"\0", start)].decode("ascii").lower())
            entry += entry_size
    return Binary(path, (major, minor), frozenset(name for name in names if RUNTIME_DLL.match(name)))


def newest_runtime(redist: pathlib.Path) -> dict[str, Binary]:
    """Die Laufzeit-DLLs der höchsten Fassung, Schlüssel ist der Dateiname in Kleinbuchstaben."""
    folders = {
        tuple(int(part) for part in folder.parents[1].name.split(".")): folder
        for folder in redist.glob("*/x64/Microsoft.VC*.CRT")
        if re.fullmatch(r"\d+(\.\d+)+", folder.parents[1].name)
    }
    if not folders:
        raise PackageError(f"Keine Visual-C++-Laufzeit unter {redist}")
    return {path.name.lower(): read_binary(path) for path in folders[max(folders)].glob("*.dll")}


def required_runtime(package: pathlib.Path, runtime: dict[str, Binary]) -> list[Binary]:
    """Alle gebrauchten Laufzeit-DLLs samt denen, die sie selbst brauchen."""
    files = (path for path in package.rglob("*") if path.suffix.lower() in {".exe", ".dll"})
    users = [binary for path in files if (binary := read_binary(path)) and binary.runtime_imports]
    outside = [str(user.path) for user in users if not user.path.is_relative_to(package / "postgres")]
    if outside:
        raise PackageError("Außerhalb von postgres gebraucht, dort liegt die Laufzeit nicht: " + ", ".join(outside))

    required: dict[str, Binary] = {}
    while users:
        user = users.pop()
        for name in sorted(user.runtime_imports):
            if name not in runtime:
                raise PackageError(f"{user.path.name} braucht {name}, Visual Studio liefert die Datei nicht")
            source = runtime[name]
            if source.linker < user.linker:
                raise PackageError(
                    f"{user.path.name} ist mit {version(user)} gebaut, {name} hat nur {version(source)}")
            if name not in required:
                required[name] = source
                users.append(source)
    return [required[name] for name in sorted(required)]


def version(binary: Binary) -> str:
    return f"{binary.linker[0]}.{binary.linker[1]:02d}"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--package", type=pathlib.Path, required=True, help="Ordner der Windows-App mit postgres/bin")
    parser.add_argument("--redist", type=pathlib.Path, required=True, help="VC/Redist/MSVC aus Visual Studio")
    arguments = parser.parse_args()
    try:
        required = required_runtime(arguments.package, newest_runtime(arguments.redist))
    except PackageError as error:
        print(error, file=sys.stderr)
        return 1
    if not required:
        print("PostgreSQL braucht keine Visual-C++-Laufzeit; Skript und Lizenzhinweis prüfen", file=sys.stderr)
        return 1
    for source in required:
        shutil.copy2(source.path, arguments.package / "postgres" / "bin" / source.path.name)
        print(f"{source.path.name} {version(source)} aus {source.path.parent}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
