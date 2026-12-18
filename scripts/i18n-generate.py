"""Erzeugt aus dem Katalog i18n/de.json die i18next-Dateien i18n/de/{namensraum}.json (ADR 0112).

Der erste Teil des Schlüssels ist der Namensraum, der Rest wird verschachtelt: `login.setup.title` steht in
`i18n/de/login.json` unter `setup` → `title`. Die erzeugten Dateien werden committet; `I18nCatalogTests` prüft, dass sie
zum Katalog passen. Aufruf aus dem Hauptordner nach jeder Änderung am Katalog:
    python -X utf8 scripts/i18n-generate.py
"""

from __future__ import annotations

import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
CATALOG = ROOT / "i18n" / "de.json"
OUTPUT = ROOT / "i18n" / "de"
FIELDS = {"text", "note", "area", "mandatory"}


def build_namespaces(catalog: dict[str, dict[str, object]]) -> dict[str, dict[str, object]]:
    """Ordnet jeden Katalogschlüssel seinem Namensraum zu und verschachtelt den Rest am Punkt."""
    namespaces: dict[str, dict[str, object]] = {}
    for key, entry in catalog.items():
        if set(entry) != FIELDS:
            raise SystemExit(f"{key}: erwartet sind genau die Felder {sorted(FIELDS)}, gefunden {sorted(entry)}")
        namespace, _, path = key.partition(".")
        if not path:
            raise SystemExit(f"{key}: der Schlüssel braucht einen Namensraum und einen Namen, z. B. login.welcome")
        node = namespaces.setdefault(namespace, {})
        *parents, leaf = path.split(".")
        for part in parents:
            child = node.setdefault(part, {})
            if not isinstance(child, dict):
                raise SystemExit(f"{key}: {part} ist schon ein Text und kann keine weiteren Schlüssel enthalten")
            node = child
        if leaf in node:
            raise SystemExit(f"{key}: der Name ist schon vergeben oder enthält weitere Schlüssel")
        node[leaf] = entry["text"]
    return namespaces


def main() -> None:
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    namespaces = build_namespaces(catalog)
    OUTPUT.mkdir(exist_ok=True)
    for stale in OUTPUT.glob("*.json"):
        if stale.stem not in namespaces:
            stale.unlink()
    for namespace, tree in namespaces.items():
        text = json.dumps(tree, ensure_ascii=False, indent=2) + "\n"
        (OUTPUT / f"{namespace}.json").write_bytes(text.encode("utf-8"))
    print(f"{len(catalog)} Schlüssel in {len(namespaces)} Namensräumen nach {OUTPUT.relative_to(ROOT)}")


if __name__ == "__main__":
    sys.exit(main())
