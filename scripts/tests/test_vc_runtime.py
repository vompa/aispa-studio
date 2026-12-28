"""Tests für scripts/vc-runtime.py mit selbst gebauten PE-Dateien (ohne Visual Studio und ohne Paket)."""

import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parent.parent / "vc-runtime.py"
SECTION_ADDRESS = 0x1000
SECTION_OFFSET = 0x200


def pe_file(imports: list[str], linker: tuple[int, int], delayed: list[str] | None = None) -> bytes:
    """Kleinste PE32+-Datei mit Importtabelle; der einzige Abschnitt liegt bei 0x1000 (Datei: 0x200)."""
    delayed = delayed or []
    normal_size = (len(imports) + 1) * 20
    names_at = normal_size + (len(delayed) + 1) * 32
    names = b""
    addresses = []
    for name in imports + delayed:
        addresses.append(SECTION_ADDRESS + names_at + len(names))
        names += name.encode("ascii") + b"\0"
    table = b"".join(struct.pack("<IIIII", 0, 0, 0, a, 0) for a in addresses[: len(imports)]) + bytes(20)
    table += b"".join(struct.pack("<8I", 1, a, 0, 0, 0, 0, 0, 0) for a in addresses[len(imports):]) + bytes(32)
    section = table + names

    directories = bytearray(16 * 8)
    if imports:
        struct.pack_into("<II", directories, 1 * 8, SECTION_ADDRESS, normal_size)
    if delayed:
        struct.pack_into("<II", directories, 13 * 8, SECTION_ADDRESS + normal_size, 32)
    optional = struct.pack("<HBB", 0x20B, *linker) + bytes(108) + bytes(directories)
    header = b"MZ" + bytes(58) + struct.pack("<I", 64)
    header += b"PE\0\0" + struct.pack("<HHIIIHH", 0x8664, 1, 0, 0, 0, len(optional), 0) + optional
    header += b".rdata\0\0" + struct.pack("<IIII", len(section), SECTION_ADDRESS, len(section), SECTION_OFFSET) + bytes(16)
    return header.ljust(SECTION_OFFSET, b"\0") + section


class VcRuntimeTests(unittest.TestCase):
    def setUp(self) -> None:
        self._temp = tempfile.TemporaryDirectory()
        self.addCleanup(self._temp.cleanup)
        root = Path(self._temp.name)
        self.package = root / "package"
        self.bin = self.package / "postgres" / "bin"
        self.bin.mkdir(parents=True)
        self.redist = root / "MSVC"
        (self.redist / "v145").mkdir(parents=True)
        (self.package / "App.exe").write_bytes(pe_file(["kernel32.dll"], (14, 44)))

    def add_runtime(self, version: str, crt: str, linker: tuple[int, int]) -> Path:
        folder = self.redist / version / "x64" / f"Microsoft.{crt}.CRT"
        folder.mkdir(parents=True)
        (folder / "vcruntime140.dll").write_bytes(pe_file(["kernel32.dll"], linker))
        (folder / "vcruntime140_1.dll").write_bytes(pe_file(["VCRUNTIME140.dll"], linker))
        (folder / "msvcp140.dll").write_bytes(pe_file(["VCRUNTIME140_1.dll"], linker))
        (folder / "concrt140.dll").write_bytes(pe_file([], linker))
        return folder

    def run_script(self) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, "-X", "utf8", str(SCRIPT), "--package", str(self.package), "--redist", str(self.redist)],
            capture_output=True, text=True, encoding="utf-8", check=False)

    def copied(self) -> list[str]:
        return sorted(path.name for path in self.bin.glob("*140*.dll"))

    def test_kopiert_gebrauchte_und_mittelbar_gebrauchte_aus_der_hoechsten_fassung(self) -> None:
        self.add_runtime("14.9.1", "VC141", (14, 9))
        newest = self.add_runtime("14.52.37025", "VC145", (14, 52))
        (self.bin / "icuuc67.dll").write_bytes(pe_file(["MSVCP140.dll", "api-ms-win-crt-heap-l1-1-0.dll"], (14, 44)))

        result = self.run_script()

        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll"], self.copied())
        self.assertEqual((newest / "msvcp140.dll").read_bytes(), (self.bin / "msvcp140.dll").read_bytes())

    def test_bricht_ab_wenn_eine_gebrauchte_laufzeit_fehlt(self) -> None:
        self.add_runtime("14.44.35112", "VC143", (14, 44))
        (self.bin / "postgres.exe").write_bytes(pe_file(["VCRUNTIME140.dll"], (14, 44), delayed=["MSVCR120.dll"]))

        result = self.run_script()

        self.assertEqual(1, result.returncode)
        self.assertIn("msvcr120.dll", result.stderr)
        self.assertEqual([], self.copied())

    def test_bricht_ab_wenn_die_laufzeit_aelter_ist_als_der_compiler(self) -> None:
        self.add_runtime("14.44.35112", "VC143", (14, 44))
        (self.bin / "postgres.exe").write_bytes(pe_file(["VCRUNTIME140.dll"], (14, 50)))

        result = self.run_script()

        self.assertEqual(1, result.returncode)
        self.assertIn("14.50", result.stderr)
        self.assertEqual([], self.copied())

    def test_bricht_ab_wenn_eine_datei_ausserhalb_von_postgres_die_laufzeit_braucht(self) -> None:
        self.add_runtime("14.44.35112", "VC143", (14, 44))
        (self.bin / "postgres.exe").write_bytes(pe_file(["VCRUNTIME140.dll"], (14, 44)))
        (self.package / "native.dll").write_bytes(pe_file(["VCRUNTIME140.dll"], (14, 44)))

        result = self.run_script()

        self.assertEqual(1, result.returncode)
        self.assertIn("native.dll", result.stderr)

    def test_bricht_ab_wenn_keine_datei_die_laufzeit_braucht(self) -> None:
        self.add_runtime("14.44.35112", "VC143", (14, 44))
        (self.bin / "postgres.exe").write_bytes(pe_file(["kernel32.dll"], (14, 44)))

        self.assertEqual(1, self.run_script().returncode)


if __name__ == "__main__":
    unittest.main()
