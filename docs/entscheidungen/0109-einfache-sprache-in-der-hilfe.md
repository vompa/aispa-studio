# 0109. Einfache Sprache in der Hilfe

- **Status:** angenommen
- **Datum:** 30.11.2026
- **Entschieden von:** Auftraggeber (Einfache Sprache für die ganze Hilfe, Anrede unpersönlich, Bilder zuletzt); Grenzwerte und Einzelheiten Claude nach dem Urteil von fünf Reviewern, autonom nach ADR 0019

## Kontext

Die Hilfe der App hat 228 Themen mit rund 126.000 Wörtern. Sie ist fachlich genau, aber dicht geschrieben: 44 % der Sätze haben mehr als 12 Wörter, der längste hat 63. Die Textregel T4 erlaubt bis etwa 25 Wörter je Satz. Satzlänge, Passiv und Konjunktiv prüft kein Test.

Der Auftraggeber verlangt die Hilfe in Einfacher Sprache: kurze Sätze mit höchstens 10 bis 12 Wörtern, eine Aussage je Satz, Alltagswörter, Fachbegriffe sofort in Klammern erklärt, aktive Verben, kein Konjunktiv, keine Ironie und keine Metaphern, dazu Zwischenüberschriften und Listen. Die Reviewer beurteilen auch, ob der Text damit zu einfach wird oder Information verliert. Nach ihrem Urteil darf die Vorgabe angepasst werden.

## Optionen

| Option | Bewertung |
| --- | --- |
| Vorgabe wörtlich: jeder Satz höchstens 12 Wörter, jeder Fachbegriff mit Klammer | Verworfen nach dem Probelauf. Die Sätze zerfielen in Folgen von Zweiwortsätzen, Bedingung und Folge standen getrennt, Bezüge gingen verloren. Klammern hinter Berufswörtern wie „Beleg“ störten die Leser, die sie kennen. |
| Leichte Sprache nach DIN SPEC 33429 | Verworfen. Sie verlangt eine eigene Fassung mit Prüfgruppe und eignet sich nicht für eine Arbeitsanleitung mit Tasten, Fristen und Ausnahmen. |
| Hilfe unverändert, nur neue Themen einfach schreiben | Verworfen. Der Bestand bliebe schwer lesbar, und zwei Stile stünden nebeneinander. |
| Einfache Sprache mit Ziel 12 und harter Grenze 15 Wörtern, eigener Leitfaden, Test | Gewählt. |

## Entscheidung

**Geltung.** Alle Hilfethemen unter `web/src/help/content/` folgen [docs/gestaltung/einfache-sprache.md](../gestaltung/einfache-sprache.md). Der Leitfaden ergänzt [texte.md](../gestaltung/texte.md). Wo er strenger ist, gilt für Hilfetexte der Leitfaden. Für Oberfläche, Meldungen, ADRs und PR-Texte bleibt texte.md unverändert.

**Satzlänge.** Ziel sind höchstens 12 Wörter je Satz. Die harte Grenze liegt bei 15 Wörtern. 13 bis 15 Wörter sind erlaubt, wenn der Satz eine Aussage hat oder Bedingung und Folge verbindet. Das ersetzt für Hilfetexte die Grenze von etwa 25 Wörtern aus T4.

**Zählweise.** Ein Satz endet bei Punkt, Fragezeichen oder Doppelpunkt. Jeder Satz in einem Listenpunkt zählt einzeln. Als ein Wort zählen ein Zitat der App, eine fette Beschriftung, ein Verweis, ein Code-Stück, ein Menüpfad und eine Tastenfolge. Eine Worterklärung in Klammern zählt nicht mit.

**Fachbegriffe.** Erklärt wird nur, was Rezeption und Leitung nicht aus dem Beruf kennen: Vorschriften, Technik und eigene Begriffe der App. Bis sechs Wörter steht die Erklärung als Klammer, sonst als eigener Satz danach. Die festen Erklärungen stehen im Glossar des Leitfadens. Das ersetzt für Hilfetexte den Satz aus T13, bekannte Abkürzungen der Branche dürften ohne Erklärung stehen.

**Aktiv ohne erfundenen Handelnden.** Kein Passiv, kein „man“, kein „lässt sich“. Handelt das System, heißt es „AISPA Studio“, „die Kassa“ oder „der Kalender“. Handelt eine Person, steht der Schritt im Infinitiv oder die Rolle, die der alte Text nennt. Das engt T1 für Hilfetexte ein: „man“ entfällt. Die Anrede bleibt unpersönlich.

**Kein Konjunktiv, keine Bilder.** „könnte“, „würde“, „sollte“ und verwandte Formen stehen nicht in der Hilfe. Bildhafte Verben wie „rollt“, „zieht um“ oder „ragt in“ werden durch das wörtliche Verb ersetzt.

**Nichts weglassen, nichts erfinden.** Jede Zahl, Frist, Taste, Meldung, Ausnahme und jedes Recht des alten Textes steht im neuen. Unklare oder widersprüchliche Stellen des alten Textes werden nicht gedeutet, sondern gemeldet. Dateinamen, Kopfangaben, Titel, Anker, Verweise, Bildpfade und Beschriftungen der App bleiben.

**Prüfung.** `web/src/help/textRules.test.ts` prüft je Thema die harte Grenze von 15 Wörtern und den Konjunktiv, mit der Zählweise oben. Während der Umstellung führt der Test eine Liste der noch nicht umgestellten Themen. Die Liste schrumpft mit jedem Paket und entfällt am Ende.

**Abnahme.** Fünf Reviewer urteilen: ein Fachprüfer (alt gegen neu, am Code), ein Prüfer für Einfache Sprache, die Sicht der Rezeption und zwei kalte Reviewer, die weder Auftrag noch Schreibregeln kennen. Der Fachprüfer sieht jedes Thema, die anderen eine geschichtete Stichprobe.

## Begründung

Der Probelauf mit vier Themen (Ablauf, Einstellung, Seite, Thema mit vielen Fachbegriffen) lief über drei Runden mit allen fünf Reviewern. Die wörtliche Grenze von 12 Wörtern fiel in der ersten Runde durch: abgehackt, Bezüge verloren. Mit Ziel 12 und harter Grenze 15 stimmten die Reviewer zu, und der Fachprüfer fand keine verlorene Tatsache.

Messwerte der vier Themen, alt gegen neu:

| Wert | Alt | Neu |
| --- | --- | --- |
| Sätze | 226 | 392 |
| Sätze über 12 Wörter | 82 (36 %) | 53 (14 %) |
| Sätze über 15 Wörter | 55 | 0 |
| Passivformen | 12 | 0 |
| „man“, „lässt sich“, „bzw.“, Strichpunkt | 54 | 0 |
| Wörter | 2.491 | 3.109 |

Der Text wird rund ein Viertel länger, weil Erklärungen dazukommen und Schachtelsätze zu mehreren Sätzen werden.

## Folgen und Stand

- Die Hilfe wächst im Umfang. Die Suche und die KI-Hilfe arbeiten weiter über Titel, Stichwörter und den ersten Absatz. Diese bleiben erhalten.
- Neue und geänderte Hilfethemen folgen dem Leitfaden. Der Test hält die Satzlänge und den Konjunktiv fest. Passiv, „man“ und Bildwörter prüft der Mensch.
- Inhaltliche Mängel des alten Textes (Widersprüche, Lücken, uneinheitliche Rollennamen) behebt diese Umstellung nicht. Sie stehen als Liste im PR-Protokoll.
- Die Bilder folgen nach dem Text und nach Freigabe des Auftraggebers: jeder Ablauf und jede Seite bekommt mindestens ein Bild.
- Stand 30.11.2026: Leitfaden und vier Probethemen liegen vor, die übrigen Themen folgen in Paketen.

## Quellen

- [docs/gestaltung/einfache-sprache.md](../gestaltung/einfache-sprache.md)
- [docs/gestaltung/texte.md](../gestaltung/texte.md), T1, T4, T13
- [ADR 0077](0077-textregeln-nach-google-und-microsoft.md)
