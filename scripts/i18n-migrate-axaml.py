"""Ersetzt feste Oberflächentexte in AXAML auf Position durch Katalogschlüssel (ADR 0112).

Erkannt wird genau das, was die Sperre `FixedUiTextTests` zählt (`tests/AispaStudio.Desktop.Tests/ArchitectureScan.Texts.cs`).
Je Fundstelle entsteht ein eigener Schlüssel `bereich.maske.element.attribut`; gleicher Text wird nicht zusammengelegt.
Ohne `--apply` ist es ein Trockenlauf: Er prüft alles (auch Schlüsselkonflikte über `i18n-generate.py`) und schreibt nichts.
Aufruf aus dem Hauptordner:
    python -X utf8 scripts/i18n-migrate-axaml.py "Views/Stock*.axaml"            Trockenlauf
    python -X utf8 scripts/i18n-migrate-axaml.py "Views/Stock*.axaml" --apply    schreibt AXAML, Katalog und Tests
    python -X utf8 scripts/i18n-generate.py                                      danach immer
"""

from __future__ import annotations

import argparse
import collections
import html
import importlib.util
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
APP = ROOT / "src" / "AispaStudio.Desktop"
TESTS = ROOT / "tests" / "AispaStudio.Desktop.Tests"
CATALOG = ROOT / "i18n" / "de.json"
SCAN_SOURCE = TESTS / "ArchitectureScan.Texts.cs"
LOC_NAMESPACE = 'xmlns:loc="using:AispaStudio.Desktop.Localization"'

# Dieselben Muster wie in ArchitectureScan.Texts.cs; `[^\W\d_]` entspricht dort `\p{L}`.
VISIBLE_ATTRIBUTE = re.compile(
    r'(?<![\w.:])(?P<attr>Text|Content|Header|Title|PlaceholderText|Watermark|Label|Description|Message|Hint|Subtitle'
    r'|ActionText|Help|DeactivateText|DeleteText|CloseTip|AddText|ToolTip\.Tip|AutomationProperties\.(?:Name|HelpText)'
    r'|(?:\w+:)?DisabledHint\.Text|(?:\w+:)?OverflowStrip\.Header)\s*=\s*"(?P<text>[^"]*)"')
XML_COMMENT = re.compile(r"<!--.*?-->", re.DOTALL)
THREE_LETTERS = re.compile(r"[^\W\d_]{3}")
TAG = re.compile(r'<(?P<name>[\w:.]+)(?:[^<>"\']|"[^"]*"|\'[^\']*\')*>')
XNAME = re.compile(r'(?<![\w.:])(?:x:)?Name\s*=\s*"(?P<name>[^"{]+)"')

# Präfixe, hinter denen Steuerelemente stehen. Andere Elemente (Daten aus `vm:` …) haben keine bindbaren Eigenschaften.
CONTROL_PREFIXES = {"", "ui", "views"}
# Ziele ohne bindbare Eigenschaft: (Element, Attribut) → Grund. Eine `string`-Eigenschaft ohne AvaloniaProperty bricht den Bau
# (AVLN3000); eine `object`-Eigenschaft baut durch und zeigt zur Laufzeit den Typnamen der Bindung, sie gehört hierher.
UNBINDABLE: dict[tuple[str, str], str] = {}

# Pflichttexte (Kassa, Beleg, Steuer, Anamnese, Datenschutz, Einwilligung, KI-Hinweis): ganze Dateien nach Namen.
MANDATORY_FILE = re.compile(r"^(?:Pos|Register|Receipt|Accounting|Compliance|Intake|InvoiceRecipient|Ai(?:View|Footer|Pill))")
# Texte dieser Art in anderen Dateien kommen zur Durchsicht in den Bericht.
REVIEW_TEXT = re.compile(r"Datenschutz|Einwillig|\bKI\b|Steuer|\bBeleg|Anamnese|RKSV|\bTSE\b|DSGVO")


def intended_literals() -> set[str]:
    """Die bewussten Literale aus der Sperre, damit es nur eine Liste gibt."""
    block = re.search(r"IntendedLiterals = \[(.*?)\];", SCAN_SOURCE.read_text(encoding="utf-8"))
    return set(re.findall(r'"([^"]*)"', block.group(1)))


INTENDED = intended_literals()


def is_fixed(value: str) -> bool:
    return ((not value.startswith("{") or value.startswith("{}"))
            and THREE_LETTERS.search(value) is not None and value not in INTENDED)


def fixed_matches(xaml: str) -> list[re.Match[str]]:
    """Fundstellen mit Positionen im Original; Treffer in Kommentaren zählen nicht."""
    comments = [m.span() for m in XML_COMMENT.finditer(xaml)]
    return [m for m in VISIBLE_ATTRIBUTE.finditer(xaml)
            if not any(start <= m.start() < end for start, end in comments) and is_fixed(html.unescape(m["text"]))]


def shown_value(raw: str) -> str:
    """Der Wert, den die App zeigt: Attributnormalisierung von XML, Entities aufgelöst, ohne das Escape-Präfix `{}`."""
    return html.unescape(re.sub(r"\r\n|[\r\n\t]", " ", raw)).removeprefix("{}")


def enclosing_tag(xaml: str, position: int) -> tuple[str, str]:
    start = xaml.rfind("<", 0, position)
    tag = TAG.match(xaml, start)
    if tag is None or tag.end() < position:
        raise SystemExit(f"Kein Element um Position {position}: {xaml[start:position + 40]!r}")
    return tag["name"], tag.group(0)


def camel(name: str) -> str:
    parts = [p for p in re.split(r"[^A-Za-z0-9]+", name) if p]
    if not parts:
        return "item"
    if parts[0].isupper():
        parts[0] = parts[0].lower()
    joined = parts[0][0].lower() + parts[0][1:] + "".join(p[0].upper() + p[1:] for p in parts[1:])
    return joined if joined[0].isalpha() else "n" + joined


def mask_of(file: pathlib.Path) -> tuple[str, str]:
    """`StockCountSection` → (`stock`, `count`), `StockView` → (`stock`, `view`)."""
    words = re.findall(r"[A-Z]+(?![a-z])|[A-Z][a-z0-9]*", file.name.split(".")[0])
    area, rest = words[0], words[1:]
    if len(rest) > 1 and rest[-1] in ("View", "Section"):
        rest = rest[:-1]
    mask = camel("".join(rest) or "view")
    return camel(area), mask if mask.lower() != area.lower() else mask + "Page"


def attribute_segment(attribute: str) -> str:
    special = {"ToolTip.Tip": "toolTip", "AutomationProperties.Name": "automationName",
               "AutomationProperties.HelpText": "automationHelpText"}
    return special.get(attribute, camel(attribute))


def new_key(taken: set[str], area: str, mask: str, element: str, attribute: str) -> str:
    # Eine erzeugte Klasse darf nicht heißen wie ihr Inhalt oder ihre Umgebung (CS0542).
    if element.lower() in (attribute.lower(), mask.lower()):
        element += "Element"
    number = 1
    while True:
        key = f"{area}.{mask}.{element}{number if number > 1 else ''}.{attribute}"
        if key not in taken:
            taken.add(key)
            return key
        number += 1


def with_loc_namespace(xaml: str) -> str:
    if "xmlns:loc=" in xaml:
        if LOC_NAMESPACE not in xaml:
            raise SystemExit("Das Präfix loc ist anders belegt.")
        return xaml
    comments = [m.span() for m in XML_COMMENT.finditer(xaml)]
    root = next(m for m in TAG.finditer(xaml) if not any(s <= m.start() < e for s, e in comments))
    last = list(re.finditer(r'([ \t\r\n]+)xmlns(?::\w+)?="[^"]*"', root.group(0)))[-1]
    separator = last.group(1)
    if "\n" not in separator:
        first_break = re.search(r"\r?\n[ \t]*", root.group(0))
        separator = first_break.group(0) if first_break else " "
    at = root.start() + last.end()
    return xaml[:at] + separator + LOC_NAMESPACE + xaml[at:]


def migrate(file: pathlib.Path, taken: set[str]) -> dict[str, object]:
    """Plant die Umstellung einer Datei: neuer Inhalt, Katalogeinträge, übersprungene Fundstellen."""
    raw = file.read_bytes()
    xaml = raw.decode("utf-8")  # Ein BOM bleibt als Zeichen vorne stehen, Zeilenenden bleiben unverändert.
    relative = file.relative_to(APP).as_posix()
    area, mask = mask_of(file)
    entries: dict[str, dict[str, object]] = {}
    replacements: list[tuple[int, int, str, str]] = []
    skipped: list[tuple[str, str, str]] = []
    review: list[tuple[str, str]] = []
    matches = fixed_matches(xaml)
    for match in matches:
        element, tag = enclosing_tag(xaml, match.start())
        attribute, value = match["attr"], shown_value(match["text"])
        prefix, _, local = element.rpartition(":")
        reason = None
        if "{{" in value or "$t(" in value:
            reason = "enthält {{ oder $t("
        elif prefix not in CONTROL_PREFIXES:
            reason = f"{element} ist kein Steuerelement"
        elif (local, attribute) in UNBINDABLE:
            reason = UNBINDABLE[(local, attribute)]
        if reason:
            skipped.append((f"{relative}: {element} {attribute}", value, reason))
            continue
        named = XNAME.search(tag)
        key = new_key(taken, area, mask, camel(named["name"] if named else local.split(".")[-1]), attribute_segment(attribute))
        mandatory = MANDATORY_FILE.search(file.name) is not None
        where = f"{local} „{named['name']}“" if named else local
        entries[key] = {"text": value, "note": f"{relative}: {where}, Attribut {attribute}", "area": "app", "mandatory": mandatory}
        if not mandatory and REVIEW_TEXT.search(value):
            review.append((key, value))
        replacements.append((match.start("text"), match.end("text"), key, value))
    changed = xaml
    for start, end, key, _ in reversed(replacements):
        changed = changed[:start] + "{loc:T " + key + "}" + changed[end:]
    if replacements:
        changed = with_loc_namespace(changed)

    # Selbstprüfung: jeder alte Wert steht zeichengleich unter seinem Schlüssel, und alt = ersetzt + übersprungen.
    for start, end, key, value in replacements:
        assert entries[key]["text"] == shown_value(xaml[start:end]) == value, key
    assert len(fixed_matches(changed)) == len(skipped), f"{relative}: nach dem Lauf andere Zahl fester Texte"
    assert len(matches) == len(replacements) + len(skipped), relative
    return {"file": file, "relative": relative, "content": changed.encode("utf-8"), "entries": entries,
            "found": len(matches), "skipped": skipped, "review": review,
            "literal_breaks": [v for s, e, _, v in replacements if re.search(r"[\r\n\t]", xaml[s:e])]}


def catalog_text(entries: dict[str, dict[str, object]]) -> str:
    """Hängt die neuen Einträge im Stil des Katalogs an, ein Eintrag je Zeile."""
    old = CATALOG.read_text(encoding="utf-8").rstrip()
    assert old.endswith("}")
    lines = []
    for key, entry in entries.items():
        fields = ", ".join(f'"{name}": {json.dumps(entry[name], ensure_ascii=False)}' for name in ("text", "note", "area", "mandatory"))
        lines.append(f"  {json.dumps(key)}: {{ {fields} }}")
    return old[:-1].rstrip() + ",\n" + ",\n".join(lines) + "\n}\n"


def check_generator(catalog: dict[str, dict[str, object]]) -> None:
    """Lässt die Verschachtelung von i18n-generate.py im Speicher laufen: Ein Name ist Text oder Gruppe, nicht beides."""
    spec = importlib.util.spec_from_file_location("i18n_generate", ROOT / "scripts" / "i18n-generate.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    module.build_namespaces(catalog)


TEST_LITERAL = re.compile(r'(?<![$@"\\])"(?P<text>(?:[^"\\\n]|\\.)*)"(?!")')
# Kein Ersatz in Attributen, Konstanten, Mustern und Rohzeichenfolgen und nicht neben einem ViewModel-Member: Dort steht der Text im C#.
CONSTANT_ONLY = re.compile(r'^\s*\[|\bconst\b|\bcase\b|\bis\s+(?:not\s+)?"|\{\s*\w+\s*:\s*"|"""|ViewModel\.\w')


def test_worklist(entries: dict[str, dict[str, object]], apply: bool) -> tuple[list[str], int]:
    """
    Tests, die einen ersetzten Wortlaut enthalten. Ersetzt wird nur, was sicher ist: ein Text aus mindestens zwei Wörtern
    (einzelne Wörter sind oft Beispieldaten), genau ein neuer Schlüssel dafür, eine Testdatei mit dem Bereich des Schlüssels im Namen und eine Stelle,
    an der ein Aufruf erlaubt ist (kein Attribut, `const`, `case`).
    """
    keys_by_text: dict[str, list[str]] = collections.defaultdict(list)
    for key, entry in entries.items():
        keys_by_text[entry["text"]].append(key)
    report: list[str] = []
    replaced = 0
    for file in sorted(TESTS.glob("*.cs")):
        lines = file.read_bytes().decode("utf-8").split("\n")
        changed = False
        for number, line in enumerate(lines):
            if line.lstrip().startswith("//"):
                continue
            for match in reversed(list(TEST_LITERAL.finditer(line))):
                text = match["text"].replace('\\"', '"').replace("\\n", "\n")
                keys = keys_by_text.get(text)
                if not keys:
                    continue
                area = keys[0].split(".")[0].capitalize()
                own_area = "Tests" in file.name and re.search(area + "(?![a-z])", file.name) is not None
                sure = len(keys) == 1 and " " in text and own_area and not CONSTANT_ONLY.search(line)
                state = f"ersetzt durch {keys[0]}" if sure else f"offen, {len(keys)} Schlüssel"
                report.append(f"{file.name}:{number + 1}: „{text}“ ({state})")
                if sure:
                    line = line[:match.start()] + f'UiText.T("{keys[0]}")' + line[match.end():]
                    lines[number] = line
                    changed, replaced = True, replaced + 1
        if changed and apply:
            file.write_bytes("\n".join(lines).encode("utf-8"))
    return report, replaced


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("patterns", nargs="*", default=["**/*.axaml"], help="Muster ab src/AispaStudio.Desktop")
    parser.add_argument("--apply", action="store_true", help="schreiben; ohne diesen Schalter Trockenlauf")
    parser.add_argument("--report", type=pathlib.Path, help="Bericht in diese Datei statt auf die Konsole")
    options = parser.parse_args()

    files = sorted({f for pattern in options.patterns for f in APP.glob(pattern)
                    if f.suffix == ".axaml" and not {"bin", "obj"} & set(f.relative_to(APP).parts)})
    if not files:
        raise SystemExit("Keine Datei passt zu den Mustern.")
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    taken = set(catalog)
    plans = [p for p in (migrate(f, taken) for f in files) if p["found"]]
    entries = {k: v for p in plans for k, v in p["entries"].items()}
    skipped = [s for p in plans for s in p["skipped"]]
    review = [r for p in plans for r in p["review"]]
    check_generator(catalog | entries)
    new_catalog = catalog_text(entries) if entries else None
    if new_catalog:
        assert json.loads(new_catalog) == catalog | entries, "Der geschriebene Katalog weicht ab."
    worklist, replaced_in_tests = test_worklist(entries, options.apply)

    out = [f"{'Umgestellt' if options.apply else 'Trockenlauf'}: {len(plans)} Dateien mit festen Texten von {len(files)} geprüften",
           f"Fundstellen {sum(p['found'] for p in plans)} = ersetzt {len(entries)} + übersprungen {len(skipped)}",
           f"Pflichttexte nach Dateiliste: {sum(1 for e in entries.values() if e['mandatory'])}, zur Durchsicht: {len(review)}",
           f"Tests mit ersetztem Wortlaut: {len(worklist)} Stellen in {len({w.split(':')[0] for w in worklist})} Dateien,"
           f" sicher ersetzbar {replaced_in_tests}",
           "", "Je Datei (gefunden/ersetzt):"]
    out += [f"  {p['relative']}: {p['found']}/{len(p['entries'])}" for p in plans]
    out += ["", "Übersprungen:"] + [f"  {where}: „{value}“ ({reason})" for where, value, reason in skipped]
    out += ["", "Zeilenumbruch oder Tabulator wörtlich im Attribut (wird wie in XML zum Leerzeichen):"]
    out += [f"  „{v}“" for p in plans for v in p["literal_breaks"]]
    out += ["", "Pflichttext zur Durchsicht:"] + [f"  {key}: „{value}“" for key, value in review]
    out += ["", "Nacharbeitsliste der Tests:"] + [f"  {line}" for line in worklist]
    text = "\n".join(out) + "\n"
    if options.report:
        options.report.write_bytes(text.encode("utf-8"))
        print("\n".join(out[:4]))
    else:
        print(text)

    if options.apply and new_catalog:
        for plan in plans:
            if plan["entries"]:
                plan["file"].write_bytes(plan["content"])
        CATALOG.write_bytes(new_catalog.encode("utf-8"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
