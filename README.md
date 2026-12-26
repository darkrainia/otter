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

## Neue Version veröffentlichen

`<Version>` in `src/OtterBuddy/OtterBuddy.csproj` erhöhen und auf `main` pushen. GitHub Actions testet, baut den
Installer und legt das Release an. Installierte Otter finden es beim Start oder spätestens nach sechs Stunden.
Dafür muss das Repo öffentlich sein.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `src/OtterBuddy.Core` | Logik ohne Oberfläche: Daten, Pomodoro, Schnelleingabe |
| `src/OtterBuddy` | Die Windows-App (WPF). Jede Menüseite ist eine Klasse in `Modules/` |
| `tests/OtterBuddy.Tests` | `dotnet run --project tests/OtterBuddy.Tests` |
| `tools` | Otter-Bild in Ebenen zerlegen, Installer-Test |

Die Daten liegen lokal in `%AppData%\OtterBuddy\daten.json`.
