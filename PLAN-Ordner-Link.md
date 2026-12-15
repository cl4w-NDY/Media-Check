# Plan: Ordner-Link im Treffer-Popup

Stand: 15.11.2026. Noch nichts gebaut.

## Ausgangslage (geprüft, nur lesend)

- tinyMM-Datenbank enthält den Ordner für jeden Eintrag:
  - Film: Ordner des Films, z. B. `\\192.168.2.250\movies-02\The Assassins (2012)`
  - Serie: Serienordner, z. B. `\\192.168.2.250\serien\The Morning Show (2019)`
  - Folge: Staffelordner, z. B. `\\192.168.2.250\serien\Berserk (1997)\Season 1`
- `TinyReader.java` liest diese Angabe bereits aus der JSON, exportiert sie aber nicht.
- Der Export hat heute 16 TSV-Felder; die Textfelder sind Base64-kodiert.

## Entscheidungen (von Cl4W)

- Verfügbarkeit wird **erst beim Klick** geprüft, nicht beim Anzeigen.
- Ist die Quelle erreichbar: Ordner öffnen.
- Ist sie nicht erreichbar: Fehlermeldung.

## Schritte

1. **Export erweitern** (`TinyReader.java`)
   - Ordnerpfad als 17. Feld anhängen, Base64-kodiert.
   - Quelle: `node.path("path")` für Film, Serie und Folge.
   - Java-Datei als UTF-8 ohne BOM speichern, mit dem JRE aus `TinyMediaManager5\jre` neu kompilieren.
   - Ältere Exporte ohne das Feld müssen weiter lesbar sein (Feld fehlt → leer).

2. **Einlesen und Modell** (`TinyCatalog.cs`, `MediaSearch.cs`)
   - `Movie` bekommt ein Feld `Folder`.
   - Fehlendes 17. Feld ergibt leeren Ordner, kein Absturz.

3. **Index** (`TinyCatalog.cs`)
   - Index-Datei um den Ordner ergänzen und die Index-Version anheben, damit alte Indizes neu gebaut werden.

4. **Einstellung**
   - Neuer Schalter `FolderLink` in `settings.ini`, Standard an.
   - Checkbox unter „Extras“ im Einstellungsfenster, Texte in `interface.ini` und `interface-en.ini`.

5. **Symbol im Popup** (`Notification.cs`)
   - Kleines gezeichnetes Ordner-Symbol nur bei Treffern mit Ordner und eingeschaltetem Schalter.
   - Keine Prüfung beim Anzeigen.

6. **Klick**
   - Prüfung in einer Hintergrundaufgabe mit kurzer Zeitgrenze (etwa 3 Sekunden), damit ein hängendes NAS das Popup nicht einfriert.
   - Erreichbar: Explorer öffnet den Ordner.
   - Nicht erreichbar oder Zeitgrenze überschritten: Fehlermeldung im Popup (neuer Text, DE und EN).

7. **Tests**
   - Export-Zeile enthält den Ordner, Base64 ist korrekt.
   - Alter Export ohne 17. Feld wird ohne Fehler gelesen.
   - Index-Hin- und Rückweg mit Ordner.
   - Schalter aus: kein Symbol.
   - Nicht erreichbarer Ordner: Fehlermeldung statt Öffnen.

8. **Prüfung und Paket**
   - Build, Selbsttests, Fotos des Symbols und der Fehlermeldung.
   - Changelog, ZIP, Startfertig-Ordner, Quellcode-Sicherung.

## Stand

- Umgesetzt in 1.0.14 (15.11.2026): Export, Index, Schalter, Symbol und Klick sind gebaut.
- Geprüft: Selbsttests, echter Export gegen die Datenbankkopie (42.145 Zeilen, je 17 Felder), Foto des Popups.
- Nicht automatisch geprüft: Öffnen des Explorers und die Meldung bei nicht erreichbarer Quelle. Das bitte einmal mit einem echten NAS und einem abgeschalteten Laufwerk ausprobieren.

## Entschieden

- Das Symbol steht am **Zeilenende** (Cl4W, 15.11.2026).
- Bei Serien nur an der **Serienüberschrift** (öffnet den Serienordner), nicht hinter jeder Folge (Cl4W, 15.11.2026).
- Filme bekommen das Symbol an ihrer Zeile (öffnet den Filmordner).

## Offene Fragen

- (erledigt: Position am Zeilenende)
- Soll das Symbol bei Serien-Zeilen auch erscheinen (Serienordner) oder nur bei Filmen und Folgen?
- Wortlaut der Fehlermeldung, z. B. „Die Quelle ist gerade nicht erreichbar.“

## Nicht Teil dieses Plans

- Spalten per Drag & Drop verschieben. Eigener Plan, sobald der Ordner-Link steht.
