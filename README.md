<p align="center">
  <img src="assets/mediacheck-logo.png" alt="MediaCheck logo" width="80">
</p>

<h1 align="center">MediaCheck</h1>

<p align="center"><strong>Select a title. Check your collection.</strong></p>
<p align="center">Windows x64 · Firefox & Microsoft Edge · tinyMediaManager · English & Deutsch</p>
<p align="center"><strong>English</strong> · <a href="README.de.md">Deutsch</a></p>

MediaCheck compares movie and TV show titles selected in your browser with your local **tinyMediaManager** library. A compact popup shows matching titles, available seasons and episodes, and technical details—without switching to your media manager.

![Illustrative MediaCheck preview with demo library data](assets/mediacheck-preview.png)

*Illustrative preview using demo data. The selection, library entries and counts are examples; the appearance depends on your settings.*

## Features

- **Select to search:** highlight a title in Firefox or Microsoft Edge to check your library.
- **Exact and possible matches:** a green check marks exact matches; a red question mark identifies possible matches.
- **Movies and TV shows:** enable either category independently and choose separate sorting options.
- **Episode trees:** exact TV show matches can display their available episodes. Partial show-title matches stay compact.
- **Technical details:** optional columns for resolution, codec, source, file size in GB, and runtime.
- **IMDb links:** open linked titles directly when an IMDb ID is available.
- **Search-word highlighting:** highlight matching words in possible results; exact matches remain unhighlighted.
- **Live preview:** change display options while viewing the current popup. Expand or collapse results without closing Settings.
- **Customizable popups:** duration, opacity, headings, sounds and more.
- **Portable:** no MediaCheck installer or background service. English and German are built into the application.

## How it works

1. Select a movie or TV show title in a supported browser.
2. MediaCheck reads the selection through Windows UI Automation.
3. It searches a local snapshot of your tinyMediaManager library.
4. A popup displays the matching entries and their available details.

MediaCheck does **not** copy your selection to the clipboard, modify your media files, or write to the original tinyMediaManager databases. It reads local database copies and caches a search index.

The popup initially displays up to four result rows. Use **more results** to expand the list and **Show fewer results** to collapse it. The **three dots beside ×** open Settings directly.

## Requirements

- **Windows x64**; development and desktop testing used Windows 11.
- **.NET Framework 4.8**, including the Windows desktop components.
- **Firefox or Microsoft Edge** for browser selection detection.
- A local **tinyMediaManager** installation and library. Development used **tinyMediaManager 5.3.4**.

MediaCheck v1.0 expects `tinyMediaManager.exe` and the `data`, `jre` and `lib` folders below the selected tinyMediaManager directory. A setup that stores its library elsewhere may need additional support. Compatibility with every tinyMediaManager release or installation layout is not guaranteed.

## Getting started

1. Download the portable MediaCheck ZIP from this repository's **Releases** section, when available, and extract it to a writable folder.
2. Close tinyMediaManager before initial setup or a database refresh.
3. Run `MediaCheck.exe`.
4. Choose your language and use **…** to select `tinyMediaManager.exe`.
5. Save your settings. MediaCheck loads your library and continues in the system tray.
6. Select a title in Firefox or Edge.

The first-run hints guide you through language, directory selection and saving. Canceling initial setup exits MediaCheck. On later launches, Settings are accessible from the tray or a popup's three-dot button.

## Settings at a glance

| Setting | Default |
| --- | --- |
| Language | English |
| Movie / TV show search | Both enabled |
| Movie / TV show sorting | Title A–Z |
| Popup duration | 5 seconds; selectable: 3, 5, 8 or 10 |
| Popup opacity | 100% |
| Codec, resolution and source | Enabled |
| Runtime and file size | Disabled |
| IMDb links, headings, seasons & episodes | Enabled |
| Search-word highlighting and popup sounds | Enabled |
| Database update | On start; manual mode is also available |

**Update now** refreshes the local library copy. During a live preview, Settings stays in front of the popup and its display timer pauses. Saved changes remain visible afterward; Cancel restores the last applied settings.

**Naming note:** the v1.0 checkbox labeled **Fade-In** controls the popup's gentle **fade-out**. The Settings window has a separate, fixed 50 ms fade-in. The startup sound is independent of the popup-sound setting.

## Local files and privacy

MediaCheck creates its runtime files beside the executable:

```text
MediaCheck.exe
settings.ini           # Your saved settings
data/                  # Local library snapshots, index and reader helper
last-selection.txt     # Hidden diagnostic file for the last unsuccessful search
```

The diagnostic file contains the selected text and its normalized search forms. It is overwritten after another unsuccessful search and can be deleted. Its hidden attribute is for tidiness, not encryption. **Do not commit these runtime files or your library data to GitHub.**

Both languages are embedded in the EXE. An external `interface-DE.ini` is no longer required or loaded.

If the databases cannot be refreshed, MediaCheck can use a valid existing local snapshot. Without a usable snapshot, it shows the appropriate error or lock notice.

## Building from source

Run the following in the directory containing `build.ps1`:

```powershell
.\build.ps1
```

The script produces `MediaCheck.exe` using the Windows .NET Framework C# compiler, targeting **x64 / .NET Framework 4.8**. A modern .NET SDK project is not required. Keep the included language files, icon, logo, sound files and `TinyReader.class` alongside the sources when building; they are embedded into the executable.

If you change `TinyReader.java`, recompile it **before** running the C# build. Replace this example path with your installation:

```powershell
$tinyMM = 'C:\Path\To\tinyMediaManager'
& "$tinyMM\jre\bin\javac.exe" -cp "$tinyMM\lib\*" .\TinyReader.java
.\build.ps1
```

This requires a Java compiler at the indicated path. `build.ps1` embeds the existing class file; it does not compile Java automatically. Save Java sources as UTF-8 without a BOM.

### Built-in checks

```powershell
$exe = Join-Path $PWD 'MediaCheck.exe'
$check = Start-Process -FilePath $exe -ArgumentList '--self-test' -Wait -PassThru
$check.ExitCode
```

Other useful modes are `--self-test-settings-ui` and `--self-test-locked-exit`. Some checks briefly open windows. Data-dependent modes, such as `--self-test-database` and `--self-test-search-speed`, require a suitable installation and snapshot. Do not treat a successful build as proof of every browser, audio or multi-monitor scenario.

## Troubleshooting

- **No results:** confirm the selected tinyMediaManager directory, refresh the local copy, and check that the relevant search category and automatic checking are enabled.
- **Database locked:** close tinyMediaManager and retry. A valid local snapshot may still be usable.
- **A specific title is missed:** inspect the hidden `last-selection.txt` to see which text the browser actually provided.
- **Unexpected selection behavior:** Firefox and Edge are supported; UI Automation availability and browser page structure can affect detection.

## Support

If MediaCheck saves you time, you can buy me a beer: [☕ Buy me a beer on Ko-fi](https://ko-fi.com/cl4wndy)

## License

MediaCheck is released under the [MIT License](LICENSE).

## Credits

**Dennis D. (2026)**

Built together through iterative Vibe Coding, desktop testing and a considerable amount of pixel-level fine-tuning. tinyMediaManager is a separate project and remains the source of the library data.
