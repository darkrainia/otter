# Otter Buddy

Ein kleiner Otter, der auf dem Windows-Bildschirm wohnt und an Dinge erinnert.

- **Linksklick:** dein Tag auf einen Blick
- **Rechtsklick:** Menü mit Kalender, Erinnerungen, Todos, Pomodoro, Statistik, Verlauf und Einstellungen
- **Linke Pfote:** lässt D4, D6, D8, D10, D12, D20 und D100 um den Otter schweben, ein Klick darauf würfelt; **rechte Pfote:** wirft eine Münze (links und rechts im Bild)
- **Ziehen:** verschiebt den Otter, die Position merkt er sich

## Installieren

`OtterBuddy-win-Setup.exe` aus dem neuesten [Release](https://github.com/darkrainia/otter/releases/latest) starten.
Der Installer ist nicht signiert, deshalb fragt Windows beim ersten Mal nach: „Weitere Informationen“, dann „Trotzdem ausführen“.

## Im Spiel

Ist ein Spiel im Vordergrund, das den ganzen Bildschirm füllt, bleibt der Otter sichtbar, lässt aber Maus und Klicks durch.
Zum Anklicken kurz mit Alt+Tab aus dem Spiel wechseln. Bei exklusivem Vollbild zeichnet Windows nichts über das Spiel,
dort hilft die Einstellung „Randloses Fenster“.

## Schnelleingabe

| Eingabe | wird zu |
|---|---|
| `Milch kaufen` | Todo |
| `in 20 min Tee`, `um 18:30 Müll` | Erinnerung |
| `werktags 7:30 Aufstehen` | Erinnerung Montag bis Freitag |
| `am 31.12. um 16 Uhr Essen bei Mama` | Termin im Kalender |
| `morgen von 16 bis 18 Uhr Kino` | Termin mit Ende |
| `nächsten Samstag Flohmarkt` | ganztägiger Termin |
| `jeden Montag 8 Uhr Meeting` | wöchentlicher Termin |

Mit `Erinnerung:` oder `Termin:` davor legst du es selbst fest.

## Handy

`OtterBuddy-Handy.apk` aus dem neuesten Release auf dem Android-Handy öffnen. Zum Abgleich am PC im Menü „Handy“ den Schritten folgen:
eigenes kostenloses Firebase-Projekt anlegen, Regeln einfügen, QR-Code scannen.

- Alle Einträge werden auf dem Gerät mit AES-256 verschlüsselt. Firebase sieht nur Datensalat.
- Der QR-Code enthält den Schlüssel. Wer ihn hat, kann alles lesen.
- Erinnerungen klingeln auf jedem Gerät, das gerade an ist. Bestätigt man sie auf einem, verschwinden sie auch auf dem anderen.
- Der Verlauf und die Einstellungen bleiben auf dem jeweiligen Gerät.

## Neue Version veröffentlichen

`<Version>` in `src/OtterBuddy/OtterBuddy.csproj` erhöhen und auf `main` pushen. GitHub Actions testet, baut den
Installer und legt das Release an. Installierte Otter finden es beim Start oder spätestens nach sechs Stunden.
Dafür muss das Repo öffentlich sein.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `src/OtterBuddy.Core` | Logik ohne Oberfläche: Daten, Pomodoro, Schnelleingabe |
| `src/OtterBuddy` | Die Windows-App (WPF). Jede Menüseite ist eine Klasse in `Modules/` |
| `src/OtterBuddy.Mobile` | Die Android-App: HTML-Oberfläche in `Assets/web`, Wecker und Benachrichtigungen in C# |
| `tests/OtterBuddy.Tests` | `dotnet run --project tests/OtterBuddy.Tests` |
| `tools` | Otter-Bild in Ebenen zerlegen, Installer-Test |

Für signierte Handy-Apps braucht das Repo das Secret `ANDROID_KEY_PASSWORD` (mindestens 20 Zeichen).
Geht es verloren, lassen sich installierte Apps nicht mehr aktualisieren.

Die Oberfläche der Handy-App im Browser ansehen: `dotnet run --project tests/OtterBuddy.Tests -- --serve 8080 src/OtterBuddy.Mobile/Assets/web`

Die Daten liegen lokal in `%AppData%\OtterBuddy\daten.json`.
