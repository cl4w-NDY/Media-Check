<p align="center">
  <img src="assets/mediacheck-logo.png" alt="MediaCheck-Logo" width="80">
</p>

<h1 align="center">MediaCheck</h1>

<p align="center"><strong>Titel markieren. Sammlung prüfen.</strong></p>
<p align="center">Windows x64 · Firefox & Microsoft Edge · tinyMediaManager · Deutsch & English</p>
<p align="center"><a href="README.md">English</a> · <strong>Deutsch</strong></p>

MediaCheck gleicht im Browser markierte Film- und Serientitel mit deiner lokalen **tinyMediaManager-Sammlung** ab. Ein kompaktes Popup zeigt passende Titel, vorhandene Staffeln und Episoden sowie technische Angaben – ohne dass du zu deinem Medienmanager wechseln musst.

![Illustrative MediaCheck-Vorschau mit Demo-Bibliotheksdaten](assets/mediacheck-preview.png)

*Illustrative Vorschau mit Demo-Daten. Markierung, Bibliothekseinträge und Bestandszahlen sind Beispiele; die Darstellung hängt von deinen Einstellungen ab.*

## Funktionen

- **Markieren und suchen:** Wähle einen Titel in Firefox oder Microsoft Edge aus, um deine Sammlung zu prüfen.
- **Exakte und mögliche Treffer:** Ein grünes Häkchen kennzeichnet exakte Treffer, ein rotes Fragezeichen mögliche Treffer.
- **Filme und Serien:** Beide Suchkategorien lassen sich unabhängig schalten und separat sortieren.
- **Episodenbaum:** Bei exakten Serientreffern können die vorhandenen Folgen angezeigt werden. Teiltreffer im Serientitel bleiben kompakt.
- **Technische Angaben:** Optionale Spalten für Auflösung, Codec, Quelle, Dateigröße in GB und Laufzeit.
- **IMDb-Verknüpfungen:** Titel mit vorhandener IMDb-ID direkt öffnen.
- **Suchwort-Markierung:** Gesuchte Wörter in möglichen Treffern hervorheben; exakte Treffer bleiben unmarkiert.
- **Livevorschau:** Anzeigeoptionen am geöffneten Popup ausprobieren und Ergebnisse auf- oder zuklappen, während die Einstellungen geöffnet bleiben.
- **Anpassbare Popups:** Anzeigedauer, Transparenz, Überschriften, Klänge und mehr.
- **Portabel:** Kein MediaCheck-Installer und kein Hintergrunddienst. Deutsch und Englisch sind direkt eingebaut.

## So funktioniert es

1. Markiere einen Film- oder Serientitel in einem unterstützten Browser.
2. MediaCheck liest die Auswahl über Windows UI Automation.
3. Die Suche gleicht sie mit einer lokalen Kopie deiner tinyMediaManager-Bibliothek ab.
4. Das Popup zeigt passende Einträge und die verfügbaren technischen Angaben.

MediaCheck kopiert die Auswahl **nicht** in die Zwischenablage, verändert keine Mediendateien und schreibt nicht in die originalen tinyMediaManager-Datenbanken. Es liest lokale Datenbankkopien und legt einen Suchindex an.

Das Popup zeigt zunächst bis zu vier Ergebniszeilen. **Weitere Ergebnisse anzeigen** klappt die Liste auf, **Weniger Ergebnisse anzeigen** klappt sie zu. Die **drei Punkte neben ×** öffnen direkt die Einstellungen.

## Voraussetzungen

- **Windows x64**; entwickelt und am Desktop getestet unter Windows 11.
- **.NET Framework 4.8** einschließlich der Windows-Desktop-Komponenten.
- **Firefox oder Microsoft Edge** für die Erkennung der Browserauswahl.
- Eine lokale **tinyMediaManager**-Installation mit Bibliothek. Für die Entwicklung wurde **tinyMediaManager 5.3.4** verwendet.

MediaCheck v1.0 erwartet `tinyMediaManager.exe` sowie die Ordner `data`, `jre` und `lib` unter dem ausgewählten tinyMediaManager-Verzeichnis. Installationen mit abweichendem Datenordner benötigen gegebenenfalls zusätzliche Unterstützung. Die Kompatibilität mit jeder tinyMediaManager-Version und Installationsvariante ist nicht zugesichert.

## Schnellstart

1. Lade das portable MediaCheck-ZIP aus dem Bereich **Releases** dieses Repositorys herunter, sobald es dort bereitsteht, und entpacke es in einen beschreibbaren Ordner.
2. Beende tinyMediaManager vor der Ersteinrichtung oder einer Datenbankaktualisierung.
3. Starte `MediaCheck.exe`.
4. Wähle deine Sprache und über **…** die Datei `tinyMediaManager.exe` aus.
5. Speichere die Einstellungen. MediaCheck lädt die Bibliothek und läuft anschließend im Infobereich der Taskleiste weiter.
6. Markiere einen Titel in Firefox oder Edge.

Die handschriftlichen Hinweise führen durch Sprache, Verzeichnisauswahl und Speichern. Ein Abbruch der Ersteinrichtung beendet MediaCheck. Später erreichst du die Einstellungen über das Tray-Menü oder die drei Punkte im Popup.

## Einstellungen im Überblick

| Einstellung | Standard |
| --- | --- |
| Sprache | Englisch |
| Filme / Serien durchsuchen | Beides aktiviert |
| Filme / Serien sortieren | Titel A–Z |
| Popup-Anzeigedauer | 5 Sekunden; wählbar: 3, 5, 8 oder 10 |
| Popup-Deckkraft | 100 % |
| Codec, Auflösung und Quelle | Aktiviert |
| Laufzeit und Dateigröße | Deaktiviert |
| IMDb-Links, Überschriften, Staffeln & Episoden | Aktiviert |
| Suchwort-Hervorhebung und Popup-Klänge | Aktiviert |
| Datenbank aktualisieren | Beim Start; alternativ manuell |

**Jetzt aktualisieren** erneuert die lokale Bibliothekskopie. Bei der Livevorschau bleiben die Einstellungen vor dem Popup; dessen Anzeigedauer pausiert. Gespeicherte Änderungen bleiben danach sichtbar. Abbrechen stellt den zuletzt übernommenen Stand wieder her.

**Hinweis zur Bezeichnung:** Die Checkbox **Fade-In** steuert in v1.0 historisch das sanfte **Ausblenden** des Popups. Das Einstellungsfenster hat unabhängig davon ein festes Fade-in von 50 ms. Der Startsound ist unabhängig von der Einstellung für normale Popup-Klänge.

## Lokale Dateien und Datenschutz

MediaCheck erzeugt seine Laufzeitdateien neben der EXE:

```text
MediaCheck.exe
settings.ini           # Deine gespeicherten Einstellungen
data/                  # Lokale Bibliothekskopien, Index und Lesehelfer
last-selection.txt     # Versteckte Diagnose zur letzten erfolglosen Suche
```

Die Diagnose-Datei enthält den ausgewählten Text und seine für die Suche bereinigten Fassungen. Sie wird bei einer weiteren erfolglosen Suche überschrieben und kann gelöscht werden. Das Windows-Attribut „Versteckt“ dient der Übersicht, nicht der Verschlüsselung. **Laufzeitdateien und persönliche Bibliotheksdaten gehören nicht ins GitHub-Repository.**

Beide Sprachen sind in der EXE eingebettet. Eine externe `interface-DE.ini` wird nicht mehr benötigt oder eingelesen.

Kann die Datenbank nicht aktualisiert werden, lässt sich eine gültige vorhandene lokale Kopie verwenden. Fehlt eine nutzbare Kopie, erscheint die entsprechende Fehler- oder Sperrmeldung.

## Aus dem Quellcode bauen

Führe im Ordner mit `build.ps1` Folgendes aus:

```powershell
.\build.ps1
```

Das Skript erzeugt `MediaCheck.exe` mit dem C#-Compiler des Windows-.NET-Frameworks für **x64 / .NET Framework 4.8**. Ein modernes .NET-SDK-Projekt ist nicht erforderlich. Die mitgelieferten Sprachdateien, das Icon, Logo, die Audiodateien und `TinyReader.class` müssen beim Build neben den Quellen liegen; sie werden in die EXE eingebettet.

Wenn du `TinyReader.java` änderst, kompiliere die Datei **vor** dem C#-Build neu. Ersetze den Beispielpfad durch deine Installation:

```powershell
$tinyMM = 'C:\Pfad\Zu\tinyMediaManager'
& "$tinyMM\jre\bin\javac.exe" -cp "$tinyMM\lib\*" .\TinyReader.java
.\build.ps1
```

Dafür muss am angegebenen Pfad ein Java-Compiler vorhanden sein. `build.ps1` bettet die vorhandene Klassendatei ein und kompiliert Java nicht automatisch. Java-Quellen als UTF-8 ohne BOM speichern.

### Eingebaute Prüfungen

```powershell
$exe = Join-Path $PWD 'MediaCheck.exe'
$check = Start-Process -FilePath $exe -ArgumentList '--self-test' -Wait -PassThru
$check.ExitCode
```

Weitere nützliche Modi sind `--self-test-settings-ui` und `--self-test-locked-exit`. Einige Tests öffnen kurz Fenster. Datenabhängige Modi wie `--self-test-database` und `--self-test-search-speed` benötigen eine passende Installation und einen Snapshot. Ein erfolgreicher Build bestätigt nicht automatisch jeden Browser-, Audio- oder Mehrmonitor-Ablauf.

## Fehlerbehebung

- **Keine Treffer:** tinyMediaManager-Pfad prüfen, lokale Kopie aktualisieren und sicherstellen, dass die betreffende Suchkategorie sowie die automatische Prüfung aktiviert sind.
- **Datenbank gesperrt:** tinyMediaManager schließen und erneut versuchen. Eine gültige lokale Kopie kann weiterhin nutzbar sein.
- **Ein bestimmter Titel wird nicht gefunden:** Die versteckte `last-selection.txt` zeigt, welchen Text der Browser tatsächlich geliefert hat.
- **Unerwartetes Verhalten bei der Auswahl:** Firefox und Edge werden unterstützt; UI Automation und die Struktur der Browserseite können die Erkennung beeinflussen.

## Unterstützen

Wenn dir MediaCheck Zeit spart, kannst du mir ein Bier spendieren: [☕ Buy me a beer auf Ko-fi](https://ko-fi.com/cl4wndy)

## Lizenz

MediaCheck steht unter der [MIT-Lizenz](LICENSE).

## Mitwirkende

**Dennis D. (2026)**

Gemeinsam entwickelt durch iteratives Vibe Coding, Desktop-Tests und eine beachtliche Menge Pixel-Feinschliff. tinyMediaManager ist ein eigenständiges Projekt und bleibt die Quelle der Bibliotheksdaten.
