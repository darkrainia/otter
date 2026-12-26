# Otter Buddy

Ein kleiner Otter, der auf dem Windows-Bildschirm wohnt und an Dinge erinnert.

- **Linksklick:** dein Tag auf einen Blick
- **Rechtsklick:** Menü mit Kalender, Erinnerungen, Todos, Pomodoro, Statistik, Verlauf und Einstellungen
- **Ziehen:** verschiebt den Otter, die Position merkt er sich

## Installieren

`OtterBuddy-win-Setup.exe` aus dem neuesten [Release](https://github.com/darkrainia/otter/releases/latest) starten.
Der Installer ist nicht signiert, deshalb fragt Windows beim ersten Mal nach: „Weitere Informationen“, dann „Trotzdem ausführen“.

## Schnelleingabe

| Eingabe | wird zu |
|---|---|
| `Milch kaufen` | Todo |
| `in 20 min Tee` | Erinnerung in 20 Minuten |
| `morgen 9 Uhr Zahnarzt` | Erinnerung morgen, 09:00 |
| `am Montag Bericht` | Erinnerung Montag, 09:00 |
| `Termin: Freitag 15 Uhr Friseur` | Termin im Kalender |
| `werktags 7:30 Aufstehen` | Erinnerung Montag bis Freitag |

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
