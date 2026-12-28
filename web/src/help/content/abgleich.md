---
art: einstellung
bereich: Einzelplatz
oberflaeche: windows-app, verwaltung
rollen: inhaber, manager, leitung
seite: abgleich
---
# Abgleich

Der Abgleich hält die Daten mehrerer PCs gleich. Die Seite „Abgleich“ gibt es nur im Einzelplatz-Betrieb der Windows-App.

Das Einrichten macht die IT-Betreuung. Das Thema zeigt, was die Leitung sieht und tut.

Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) arbeitet dieser PC mit seiner eigenen Datenbank. Ist eine zentrale Datenbank (PostgreSQL) eingetragen, gleicht der PC sich mit ihr ab. Über sie gleicht er sich auch mit anderen Standorten oder PCs ab. Diese gleichen ebenfalls mit ihr ab.

Den Stand und abgelehnte Einträge sehen alle, die angemeldet sind. Als erledigt markieren darf, wer Termine buchen darf (Inhaber, Manager, Standortleitung, Rezeption). Nur wer den Standort verwalten darf, darf die zentrale Datenbank eintragen oder austragen. Das sind Inhaber, Manager und Standortleitung. Nur diese Personen dürfen den Schlüsselcode anzeigen.

## Was der Abgleich macht {#ablauf}

- Ist eine zentrale Datenbank eingetragen, gleicht AISPA Studio jede Minute in beide Richtungen ab: Änderungen dieses PCs gehen hinaus, Änderungen der anderen Stellen kommen herein.
- Beim ersten Mal überträgt AISPA Studio den ganzen Bestand. Das kann etwas dauern.
- Ohne Verbindung (zum Beispiel ohne Internet) arbeitet der PC normal weiter. Sobald die zentrale Datenbank wieder erreichbar ist, holt er den Abgleich nach. Auch die Kassa signiert in dieser Zeit lokal und überträgt die Belege danach.
- Ohne zentrale Datenbank liegen alle Daten nur auf diesem PC. Die tägliche Sicherung ist dann die einzige Kopie (siehe „Sicherung“).

## Stand {#stand}

Der Stand zeigt drei Angaben:

- welche zentrale Datenbank eingetragen ist (Server und Name der Datenbank, nie das Passwort),
- wann der letzte Abgleich war,
- wie viele Änderungen dieses PCs noch auf den nächsten Abgleich warten.

Sind alle Änderungen übertragen, steht dort „Alle Änderungen dieses PCs sind übertragen.“ Bei einer Änderung steht dort „1 Änderung wartet auf den nächsten Abgleich.“ Bei mehreren Änderungen steht dort zum Beispiel „3 Änderungen warten auf den nächsten Abgleich.“

Ist der letzte Abgleich fehlgeschlagen, steht der Grund in einer Warnung unter „Stand“. Gründe sind zum Beispiel keine Verbindung oder ein Schlüsselcode, der nicht passt. Der nächste Versuch folgt von selbst. „Neu laden“ holt den aktuellen Stand, ohne einen Abgleich auszulösen.

## Beim Abgleich abgelehnt {#abgelehnt}

Hier stehen Einträge, die eine Seite nicht übernehmen konnte. Jeder Eintrag zeigt Bereich, Zeitpunkt und Grund. Bereiche sind zum Beispiel Termine, Eintritte, Kunden, Dienstplan, Team und Kassa. Diese Gründe kommen vor:

- „Raum, Person oder Gerät ist zur selben Zeit schon gebucht.“: Zwei Stellen haben gleichzeitig dieselbe Zeit vergeben.
- „schon vorhanden“: Ein Eintrag, der eindeutig sein muss, existiert schon.
- „Diese Kassen-ID ist an zwei Stellen vergeben.“: Das betrifft vor allem ältere Kassen. Bei neuen Kassen ist es ein sehr seltener Zufall. Am PC mit „Zentral abgelehnt“ eine neue Kassa anlegen. Die Belege der bisherigen Kassa bleiben nur auf diesem PC.
- „Dieses Erlöskonto ist an zwei Stellen angelegt.“: Zwei PCs haben ohne Verbindung dieselbe Kontonummer vergeben. Am PC mit „Zentral abgelehnt“ ein Konto mit eigener Nummer anlegen. Behandlungen darauf umstellen. Artikel mit dem neuen Konto neu anlegen.
- „Ein Eintrag, zu dem die Zeile gehört, fehlt oder wurde abgelehnt.“: Zum Beispiel fehlt der Standort eines neuen Raums.
- „Wird noch verwendet und bleibt deshalb bestehen.“: Eine Stelle hat etwas gelöscht, das die andere noch braucht.
- „Mindestens ein aktiver Inhaber-Zugang muss bleiben.“: Die Änderung nimmt dem Spa den letzten Inhaber-Zugang. Es gilt der Stand der zentralen Datenbank.
- „Noch nicht übertragen“: Eine Zeile der Kassa fehlt noch auf der anderen Seite.

Die Hinweise:

- „Zentral abgelehnt“ heißt: Die zentrale Datenbank hat die Zeile dieses PCs nicht übernommen.
- „Hier abgelehnt“ heißt: Dieser PC hat eine Zeile von dort nicht übernommen.
- Bei der Ablehnung behält jede Seite ihre eigene Zeile.
- AISPA Studio versucht abgelehnte Zeilen bei jedem Abgleich erneut. Ausgenommen sind Belegungen zu Terminen, die drüben schon stehen. Kommt eine Zeile an, verschwindet ihr Hinweis. Bei vielen Hinweisen versucht jeder Abgleich einen Teil der Zeilen. Jede Zeile kommt an die Reihe.
- Hat die andere Seite die Zeile inzwischen geändert, überschreibt AISPA Studio diesen neueren Stand nicht.
- Fehlt der ganze Termin noch drüben, kommt er später samt Belegungen nach.
- Haben beide Seiten den Termin abgesagt, entfällt die Belegung samt Hinweis.
- Hat die zentrale Datenbank schon einen Dienst für Person und Tag, bleibt der Hinweis. Dieser PC zeigt weiter seinen eigenen Dienst. Wer den zentralen will, setzt den Tag an diesem PC zurück. Dann kommt der zentrale Dienst an, und der Hinweis verschwindet.

### Belegung zu einem Termin {#belegung}

Steht der Termin drüben schon, trägt AISPA Studio nichts nach. Den Termin klären und neu speichern:

1. Den Termin im Kalender öffnen.
2. **Mehr** und dann **Zeiten dieses Termins ändern …** wählen.
3. **Übernehmen** wählen, auch ohne Änderung. AISPA Studio legt die Belegungen neu an.
4. Den nächsten Abgleich abwarten.

- Bei „Zentral abgelehnt“ am PC mit dem Hinweis speichern.
- Bei „Hier abgelehnt“ dort speichern, wo der Termin gebucht wurde.
- Raum, Person und Gerät müssen auf der anderen Seite frei sein. Sonst den Termin verschieben.
- Erledigte oder nicht erschienene Termine lassen sich so nicht speichern. Dort bleibt nur „Erledigt“.

Bei einem kommenden Eintritt hilft Stornieren und neu Buchen. Das geht über das Menü **⋯** beim Eintritt.

Zum Erledigen:

- Klären, welche Zeile gilt. Die andere Zeile anpassen oder löschen, zum Beispiel den Termin verschieben. Der nächste Abgleich holt dann nach, was jetzt Platz hat. Für Belegungen zu bestehenden Terminen gilt das nicht.
- „Erledigt“ nur wählen, wenn AISPA Studio die Zeile nicht mehr nachholen soll. „Erledigt“ entfernt den Hinweis und ändert keine Daten.
- Zeilen der Kassa lassen sich nicht erledigen, solange sie auf der anderen Seite fehlen. Dasselbe gilt für ihre Kassa und ihr Erlöskonto.
- Manche Hinweise zur Kassa bleiben dauerhaft. Beispiel: Die andere Seite hat den Standort der Kassa gelöscht.
- Die Zahl neben „Abgleich“ in der Navigation zeigt, wie viele Hinweise offen sind.

## Zentrale Datenbank {#zentrale-datenbank}

Dieser Abschnitt ist nur für Inhaber, Manager und Standortleitung sichtbar.

### Verbindung {#verbindung}

Die Verbindungsangabe kommt von der IT-Betreuung. Die Verbindungsangabe der zentralen PostgreSQL-Datenbank sieht zum Beispiel so aus: `Host=db.meinspa.at;Database=aispadb;Username=gmunden;Password=…;SSL Mode=Require`. Die App zeigt die Eingabe verdeckt an. **Verbindung zeigen** macht sie zum Prüfen lesbar.

- Pflicht sind Server (`Host`), Datenbank (`Database`) und Konto (`Username`). Dazu kommt meist `Password`. Ohne Angabe gilt Port 5432.
- Empfohlen ist ein eigenes Datenbankkonto für jede Stelle. Empfohlen ist auch eine Verbindung mit TLS (Verschlüsselung der Verbindung): `SSL Mode=Require`.
- AISPA Studio lehnt die Datenbank dieses PCs selbst ab und meldet „Das ist die Datenbank dieses PCs.“
- Die App prüft beim Eintragen nur die Form. Ob der Server antwortet, zeigt der erste Abgleich unter „Stand“.
- Die Angabe liegt geschützt nur auf diesem PC. Die Angabe ist an das Windows-Konto gebunden. Nach dem Eintragen zeigt die App sie nicht mehr an.

### Schlüsselcode des Spas {#schluesselcode}

Der Schlüsselcode ist ein Code aus 24 Zeichen in sechs Vierergruppen. Ein Beispiel ist `K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A`. Mit ihm lesen alle Stellen die Gesundheitsdaten (Anamnesen) der anderen Stellen. In der zentralen Datenbank liegen die Schlüssel dafür nur mit diesem Code verschlüsselt. Der Code selbst liegt nie in einer Datenbank und nie neben einer Sicherung.

- **Erste Stelle**: Feld leer lassen. Die App erzeugt den Code und zeigt ihn einmal in der Warnung „Schlüsselcode notieren“. Den Code notieren und sicher aufbewahren, dann „Verstanden“ wählen.
- **Jede weitere Stelle**: den Code der ersten Stelle eintragen. Es ist gleich, ob der Code groß oder klein geschrieben ist und ob Bindestriche stehen.
- Ist auf diesem PC schon ein Code gespeichert, kann das Feld leer bleiben. Dann gilt der gespeicherte Code weiter. Ein eingetragener Code ersetzt den gespeicherten.
- Passt der Code nicht zum Code der anderen Stellen, bricht der Abgleich ab. Dabei überträgt AISPA Studio noch nichts. „Stand“ zeigt das.
- Einen Code für alle Stellen gleichzeitig wechseln geht noch nicht. Ist der Code an einer Stelle geändert, melden die anderen „Schlüsselcode passt nicht“. Das gilt, bis sie den neuen Code eintragen.

### Eintragen {#eintragen}

Das Eintragen geht, sobald eine Verbindung eingetragen ist. Das Eintragen speichert Verbindung und Schlüsselcode. AISPA Studio startet auf diesem PC kurz neu, damit der Abgleich gleich beginnt. Die Datenbank läuft dabei weiter. Danach erscheint „Gespeichert. Der Abgleich startet jetzt; beim ersten Mal wird der ganze Bestand übertragen.“ Auch eine schon eingetragene Verbindung ändert sich auf diesem Weg.

### Schlüsselcode anzeigen {#schluesselcode-anzeigen}

Der Knopf zeigt den auf diesem PC gespeicherten Schlüsselcode noch einmal an. Das hilft zum Beispiel, eine weitere Stelle oder einen neuen PC zu verbinden. Nur Inhaber, Manager und Standortleitung dürfen das. Der Knopf erscheint, sobald ein Code gespeichert ist.

### Abgleich ausschalten {#ausschalten}

Das Ausschalten trägt die zentrale Datenbank aus. AISPA Studio startet auf diesem PC kurz neu. Die Daten bleiben auf diesem PC. Die zentrale Datenbank behält ihren Stand. Der Schlüsselcode bleibt gespeichert. Später schaltet „Eintragen“ den Abgleich wieder ein.

## Was bei Widersprüchen gilt {#regeln}

- **Stammdaten, Kunden, Dienstplan**: Die zuletzt gespeicherte Änderung gilt. Stammdaten sind die festen Angaben des Betriebs.
- **Termine**: Über die Belegung entscheidet die zentrale Datenbank. Kollidiert ein hier gebuchter Termin, löscht AISPA Studio ihn nicht. AISPA Studio zeigt ihn unter „Beim Abgleich abgelehnt“.
- **Kassa**: Jede Kassa gehört genau einer Stelle. AISPA Studio überträgt Belege, Kassenjournal und Tagesabschlüsse nur. Es überschreibt sie nie und signiert sie nie an einer anderen Stelle nach.
- **Gesundheitsdaten** bleiben verschlüsselt. AISPA Studio überträgt nur den verschlüsselten Inhalt.
