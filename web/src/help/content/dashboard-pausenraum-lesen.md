---
art: ablauf
bereich: Geräte
oberflaeche: windows-app
rollen: leitung, inhaber, manager
seite: geraete
stichwoerter: Dashboard, Pausenraum, Tafel, Bildschirm, Fernseher, Tagesleiste, freie Räume, nächste Termine, Initialen, Vollbild, F11, breakroom, display board
betrieb: server
---
# Tafel im Pausenraum lesen

Die Tafel im Pausenraum zeigt dem Team den Tag auf einen Blick. Die Tafel zeigt nur an. An ihr kann niemand etwas eintragen oder ändern.

## Was die Tafel zeigt {#inhalt}

![Tafel mit Heute im Dienst, Räume und Nächste Termine](images/web/dashboard-board.png)

- **Heute im Dienst:** eine Leiste je Person mit Dienstzeit, Terminen und einer Linie für die aktuelle Uhrzeit. Daneben steht, ob die Person gerade in Behandlung, frei oder nicht im Dienst ist.
- **Räume:** jeder Raum mit „frei bis“ oder „belegt bis“. Ein gesperrter Raum gilt als belegt.
- **Nächste Termine:** die nächsten acht Termine. Jeder Termin zeigt Uhrzeit, die Initialen des Gastes (zum Beispiel „A. H.“), Person und Raum.

Namen von Gästen, Behandlungen, Preise, Notizen und Gesundheitsdaten zeigt die Tafel nie.

## Tafel einrichten {#einrichten}

1. Am Bildschirm im Pausenraum im Browser die Adresse des Spas mit `/dashboard/` öffnen.
2. Mit **F11** auf Vollbild schalten.
3. Den Code, den der Bildschirm zeigt, in der Windows-App koppeln. Mehr dazu steht unter [Anzeige im Pausenraum koppeln](hilfe:geraete-anzeige-koppeln).

Die Tafel ist gekoppelt, sobald sie den Tag zeigt. Die Tafel bleibt gekoppelt, auch nach einem Neustart des Bildschirms.

## Gut zu wissen {#hinweise}

- Ändert die Rezeption einen Termin, zeigt die Tafel die neue Zeit innerhalb weniger Sekunden. Die Tafel holt Dienstplan und Raumsperren spätestens nach 30 Sekunden nach.
- Bricht die Verbindung ab, bleibt der letzte Stand mit einem Hinweis stehen. Die Tafel verbindet sich von selbst wieder.
- Hell oder dunkel richtet sich nach der Einstellung des Bildschirms.
- Ist das Webmodul Dashboard ausgeschaltet, steht auf dem Bildschirm „Dashboard ausgeschaltet“. Dann zeigt die Seite Geräte den Abschnitt „Anzeigen im Pausenraum“ nicht.
