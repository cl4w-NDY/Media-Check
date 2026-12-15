using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace MediaCheck {
    // General self-test (--self-test). Moved out of MediaCheck.cs unchanged.
    internal static partial class Program {
        static int Tests(string expectedTitle) {
            try {
                Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception(name); };
                var rec = new Movie { Title = "[REC]", Year = "2007" };
                check(Catalog.Rank(" [rec] ", rec) == 3, "exact punctuation");
                check(Catalog.Rank("[REC]²", rec) == 0, "sequel isolation");
                var film = new Movie { Title = "10 Cloverfield Lane", Year = "2016" };
                check(Catalog.Rank("10   cloverfield lane", film) == 3, "whitespace");
                check(Catalog.Rank("10 Cloverfield Lane (2016)", film) == 3, "year");
                check(Catalog.Rank("10 Cloverfeld Lane", film) == 0, "typos are not corrected");
                check(Catalog.Rank("11 Cloverfield Lane", film) == 0, "different numbers");
                check(Catalog.Rank("Cloverfield", new Movie { Title = "Cloverfield Lane", Year = "" }) == 1, "partial word");
                check(Catalog.Rank("Lane", film) == 1, "short complete word");
                check(Catalog.Rank("Alien", film) == 0, "unrelated");
                var list = new List<Movie> { film, new Movie { Title = "00 Schneider - Jagd auf Nihil Baxter", Year = "1994" }, new Movie { Title = "Die Damaskus Verschwörung", Year = "2018" }, new Movie { Title = "Monolith - Die Alien-Verschwörung", Year = "2023" } };
                check(list.Count > 0 && list.All(m => !String.IsNullOrWhiteSpace(m.Title)), "XML import");
                var ini = Texts.Parse("; Kommentar\n[Popup]\nNotFoundTitle=Nicht da äöü\nNotFoundBody=Zeile 1\\nZeile 2\nEmpty=\ninvalid line\nEquals=a=b\nPath=C:\\Movies\n[Menu]\nExit=Ende\nExit=Schließen\n");
                check(ini["Popup.NotFoundTitle"] == "Nicht da äöü", "INI Unicode");
                check(ini["Popup.NotFoundBody"] == "Zeile 1\nZeile 2", "INI newline");
                check(!ini.ContainsKey("Popup.Empty"), "INI empty fallback");
                check(ini["Popup.Equals"] == "a=b", "INI equals inside value");
                check(ini["Popup.Path"] == @"C:\Movies", "INI path preservation");
                check(ini["menu.exit"] == "Schließen", "INI sections case and duplicate");
                check(Texts.Expand("{title}: {count}", "title", "Film {count}", "count", "2") == "Film {count}: 2", "single-pass placeholders");
                check(Texts.Expand("{unknown}", "count", "2") == "{unknown}", "unknown placeholder");
                check(Texts.Get("Status.Hits", "count", "3").Contains("3"), "embedded text lookup");
                check(Catalog.Rank("Clover", film) == 1, "prefix with omitted title number");
                check(Catalog.Rank("Clover", new Movie { Title = "10 Cloverfeld Lane", Year = "2016" }) == 1, "prefix in alternate spelling");
                check(Catalog.Rank("clover", film) == 1, "case insensitive prefix");
                check(Catalog.Rank("lover", film) == 0, "reject inside-word fragment");
                check(Catalog.Rank("Clov", film) == 0, "reject short prefix");
                check(Catalog.Rank("11 Clover", film) == 0, "reject conflicting prefix number");
                check(list.Any(m => Catalog.Rank("Clover", m) == 1), "prefix in provided XML catalog");
                var baxter = new Movie { Title = "00 Schneider - Jagd auf Nihil Baxter", Year = "1994" };
                check(Catalog.Rank("Nihil Baxter", baxter) == 1, "trailing phrase with omitted title number");
                check(Catalog.Rank("Baxter Nihil", baxter) == 0, "reversed words excluded");
                check(Catalog.Rank("Schneider Baxter", baxter) == 0, "omitted middle words excluded");
                check(Catalog.Rank("Schneidr Baxter", baxter) == 0, "typo must not bypass consecutive words");
                check(Catalog.Rank("Schneider Alien", baxter) == 0, "all words must match");
                check(Catalog.Rank("01 Schneider Baxter", baxter) == 0, "conflicting title number");
                check(list.Any(m => Catalog.Rank("Nihil Baxter", m) == 1), "Nihil Baxter in provided XML");
                check(Catalog.Rank("Match", new Movie { Title = "Catch Me If You Can", Year = "2002" }) == 0, "Match must not match Catch");
                check(Catalog.Rank("Match Point", new Movie { Title = "Catch Point", Year = "" }) == 0, "full phrase must not bypass short-word protection");
                check(Catalog.Rank("Match", new Movie { Title = "Match Point", Year = "2005" }) == 1, "Match finds Match Point");
                check(Catalog.Rank("Match", new Movie { Title = "Bad Match", Year = "2017" }) == 1, "Match finds Bad Match");
                check(Catalog.Rank("Night", new Movie { Title = "Light", Year = "" }) == 0, "short words require literal match");
                check(list.Where(m => Catalog.Rank("Match", m) > 0).All(m => Regex.IsMatch(Catalog.Normalize(m.Title), @"(?:^|[^\p{L}\p{N}])MATCH")), "Match catalog results contain literal prefix");
                check(Catalog.Rank("lane", film) == 1, "short complete word ignores case");
                check(Catalog.Rank("Lan", film) == 0, "short prefix stays excluded");
                check(Catalog.Rank("ane", film) == 0, "short inner fragment stays excluded");
                check(Catalog.Rank("Jagd", baxter) == 1, "short complete word in numbered title");
                check(list.Any(m => Catalog.Rank("Lane", m) > 0 && Catalog.Normalize(m.Title) == "10 CLOVERFIELD LANE"), "Lane in provided XML catalog");
                check(Tray.ListDate(new DateTime(2026, 10, 17, 12, 0, 0, DateTimeKind.Utc)) == "17.10.2026", "XML modification date format");
                check(Tray.ListDate(DateTime.MinValue) == "—", "unknown XML date");
                check(Texts.Expand("{count} Filme geladen. Stand: {date}", "count", "19", "date", "17.10.2026") == "19 Filme geladen. Stand: 17.10.2026", "ready date placeholder");
                check(Native.BrowserName("firefox"), "Firefox allowed");
                check(Native.BrowserName("msedge"), "Edge allowed");
                check(Native.BrowserName("MSEdge"), "browser names ignore case");
                check(!Native.BrowserName("msedgewebview2"), "WebView excluded");
                check(!Native.BrowserName("notepad"), "other applications excluded");
                check(!Native.BrowserName(null), "missing process excluded");
                check(Notification.HighlightWord("Verschwörung", "Verschwörung"), "highlight exact word");
                check(Notification.HighlightWord("clover", "Cloverfield"), "highlight prefix");
                check(!Notification.HighlightWord("Schneidr Baxter", "Schneider"), "typos are not highlighted");
                check(!Notification.HighlightWord("Match", "Catch"), "do not highlight unrelated word");
                check(!Notification.HighlightWord("Lane", "Plane"), "do not highlight inside word");
                string[] popupRows = Enumerable.Range(1, 80).Select(i => "≈ Die Verschwörung " + i + " (2026)").ToArray();
                using (var testPopup = new Notification("Mögliche Treffer ...", popupRows, "Verschwörung")) {
                    var resultBox = testPopup.Controls.OfType<RichTextBox>().Single();
                    check(resultBox.Text.Split('\n').Length == 80, "popup lists every row");
                    check(!testPopup.Controls.OfType<LinkLabel>().Any(), "no more or fewer link");
                    int highlightAt = resultBox.Text.IndexOf("Verschwörung", StringComparison.Ordinal);
                    resultBox.Select(highlightAt, "Verschwörung".Length);
                    check(resultBox.SelectionFont.Bold && resultBox.SelectionBackColor != Color.White, "visible search emphasis");
                    int yearAt = resultBox.Text.IndexOf("(2026)", StringComparison.Ordinal);
                    resultBox.Select(yearAt, 6);
                    check(resultBox.SelectionColor == Color.FromArgb(185, 85, 15), "year dark orange");
                    check(resultBox.ScrollBars == RichTextBoxScrollBars.Vertical && testPopup.Height <= Screen.FromPoint(Cursor.Position).WorkingArea.Height - 16, "long result list scrolls within screen");
                    check(resultBox.Height == resultBox.GetPositionFromCharIndex(resultBox.GetFirstCharIndexFromLine(Notification.MaxVisibleRows)).Y + 1, "long result list is cut exactly at the row limit");
                    int firstLine = Native.SendMessage(resultBox.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
                    Native.SendMessage(resultBox.Handle, 0x804D, new IntPtr(-120), IntPtr.Zero);
                    int afterWheel = Native.SendMessage(resultBox.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
                    check(afterWheel > firstLine, "routed wheel scrolls unfocused result list down");
                    Native.SendMessage(resultBox.Handle, 0x804D, new IntPtr(120), IntPtr.Zero);
                    check(Native.SendMessage(resultBox.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32() < afterWheel, "routed wheel scrolls result list up");
                }
                using (var shortPopup = new Notification("Mögliche Treffer ...", popupRows.Take(Notification.MaxVisibleRows).ToArray(), "Verschwörung"))
                    check(shortPopup.Controls.OfType<RichTextBox>().Single().ScrollBars == RichTextBoxScrollBars.None, "list at the row limit needs no scrolling");
                check(Catalog.YearKey("2026") > Catalog.YearKey("1994"), "newest years first");
                check(Catalog.YearKey("") < Catalog.YearKey("1900"), "missing years last");
                check(Catalog.YearKey("unknown") == -1, "invalid years last");
                check(Catalog.Rank("Schneidr Jagd auf Nihil Baxter", baxter) == 0, "typos in phrases are not corrected");
                check(Catalog.Rank("Die Verschwörung", new Movie { Title = "XIII - Die Verschwörung", Year = "2008" }) == 1, "consecutive phrase inside title");
                check(Catalog.Rank("Die Verschwörung", new Movie { Title = "Die Damaskus Verschwörung", Year = "2018" }) == 0, "reject intervening word");
                check(Catalog.Rank("Die Verschwörung", new Movie { Title = "Monolith - Die Alien-Verschwörung", Year = "2023" }) == 0, "reject intervening hyphenated word");
                check(Catalog.Rank("Verschwörung Die", new Movie { Title = "Die Verschwörung", Year = "2008" }) == 0, "phrase order matters");
                check(Catalog.Rank("Die Die Verschwörung", new Movie { Title = "Die Verschwörung", Year = "2008" }) == 0, "repeated query words preserved");
                check(Catalog.Rank("Die Verschwörung", new Movie { Title = "Die-Verschwörung", Year = "2008" }) == 3, "punctuation differences count as exact match");
                check(list.Where(m => m.Title.Contains("Die Damaskus Verschwörung") || m.Title.Contains("Die Alien-Verschwörung")).All(m => Catalog.Rank("Die Verschwörung", m) == 0), "provided catalog excludes screenshot false positives");
                using (var exactPopup = new Notification("Film bereits vorhanden", new[] { "✓ Scary Movie 6  (2026)" }, "")) {
                    var exactBox = exactPopup.Controls.OfType<RichTextBox>().Single();
                    exactBox.Select(2, "Scary Movie 6".Length);
                    check(!exactBox.SelectionFont.Bold && exactBox.SelectionBackColor == Color.White, "exact result has no search emphasis");
                    exactBox.Select(exactBox.Text.IndexOf("(2026)", StringComparison.Ordinal), 6);
                    check(exactBox.SelectionFont.Bold && exactBox.SelectionBackColor == Color.White && exactBox.SelectionColor == Color.FromArgb(185, 85, 15), "exact year is bold with color without highlight");
                }
                var demo = new List<Movie> {
                    new Movie { Kind = "S", Id = "show", Title = "Test Serie", Year = "2020" },
                    new Movie { Kind = "E", Id = "e1", Parent = "show", SeriesTitle = "Test Serie", Title = "Der Anfang", Season = 1, Episode = 3, Year = "2020" },
                    new Movie { Kind = "E", Id = "e2", Parent = "show", SeriesTitle = "Test Serie", Title = "Das Ende", Season = 2, Episode = 1, Year = "2021" },
                    new Movie { Title = "Test Serie", Year = "2010" }
                };
                check(MediaSearch.Find(demo, "Test Serie S01E03").Count == 2, "specific episode plus series header");
                check(MediaSearch.Find(demo, "Test Serie 1x03").Count == 2, "alternate episode notation");
                check(MediaSearch.Find(demo, "Test Serie S01 [E03] GERMAN DL 1080P WEB H264-WAYNE").Count == 2, "bracketed episode in release name");
                check(MediaSearch.Find(demo, "Test.Serie.S01E03.German.1080p.WEB.x265-GROUP").Count == 2, "dotted episode release name");
                check(MediaSearch.Find(demo, "Test Serie S01 [E04] GERMAN DL 1080P WEB H264-WAYNE").Count == 0, "unavailable release episode not falsely marked present");
                check(MediaSearch.Find(demo, "Test Serie S01E04").Count == 0, "missing episode excluded");
                check(MediaSearch.Find(demo, "Test Serie S02").Any(h => h.Display.Contains("S02E01")), "season filter");
                check(!MediaSearch.Find(demo, "Test Serie S02").Any(h => h.Display.Contains("S01E03")), "other season excluded");
                check(MediaSearch.Find(demo, "Test Serie").Count == 4, "movie series and episodes found");
                var treeEpisodes = MediaSearch.Find(demo, "Test Serie").Where(h => h.Media.Kind == "E").ToArray();
                check(treeEpisodes[0].Display.StartsWith("  ├─ "), "continuing episode branch");
                check(treeEpisodes[1].Display.StartsWith("  └─ "), "final episode branch");
                check(treeEpisodes.All(h => !h.Display.Contains("[Episode]")), "redundant episode label removed");
                check(MediaSearch.Find(demo, "Der Anfang").Any(h => h.Display.Contains("Test Serie") && h.Display.Contains("S01E03")), "episode title lookup");
                check(Notification.MoveColumn(new[] { 0, 1, 2, 3, 4 }, 0, 2).SequenceEqual(new[] { 1, 2, 0, 3, 4 }), "moving a column shifts the others");
                check(Notification.MoveColumn(new[] { 2, 0, 4 }, 2, 0).SequenceEqual(new[] { 4, 2, 0 }), "moving a column works on a partial set");
                check(Notification.MoveColumn(new[] { 0, 1 }, 1, 1).SequenceEqual(new[] { 0, 1 }), "dropping on the same column changes nothing");
                check(new AppSettings { ColumnOrder = "4,2,0" }.ColumnOrderIndices().SequenceEqual(new[] { 4, 2, 0, 1, 3 }), "column order keeps hidden columns after the stored ones");
                check(new AppSettings().ColumnOrderIndices().SequenceEqual(new[] { 0, 1, 2, 3, 4 }) && AppSettings.Parse("ColumnOrder=4,3,2,1,0").ColumnOrderIndices().SequenceEqual(new[] { 4, 3, 2, 1, 0 }) && AppSettings.Parse("ColumnOrder=9,x").ColumnOrderIndices().SequenceEqual(new[] { 0, 1, 2, 3, 4 }), "column order parses and falls back to the default");
                check(Catalog.Rank("Jason Bourne 2016 German DTSD DL 1080p UHD BluRay HDR x265 - toto", new Movie { Title = "Jason Bourne", Year = "2016" }) == 3, "release name with audio tag DTSD finds its title");
                check(Catalog.Rank("»Oppenheimer.2023.German.OPUS.DL.2160p.HDR.BluRay.x265.10bit-FuN«", new Movie { Title = "Oppenheimer", Year = "2023" }) == 3, "release name with audio tag OPUS finds its title");
                check(Catalog.Rank("Vaiana (2026) 1080p WEB-DL H.265", new Movie { Title = "Vaiana", Year = "2026" }) == 3, "dotted codec name ends the title");
                check(Catalog.Rank("Vaiana 2026 1080p WEB-DL H265", new Movie { Title = "Vaiana", Year = "2026" }) == 3, "codec without dot ends the title");
                var silentLibrary =new[] { new Movie { Kind = "M", Id = "v26", Title = "Vaiana", Year = "2026", Resolution = "1080p", Codec = "H.265", MediaSource = "WEB_DL" }, new Movie { Kind = "M", Id = "v16", Title = "Vaiana", Year = "2016", Resolution = "1080p", Codec = "H.264", MediaSource = "BLURAY" } };
                var silentHits = MediaSearch.Find(silentLibrary, "Vaiana (2026) 1080p WEB-DL H.265");
                check(silentHits.Any(h => h.Media.Year == "2026" && h.Verdict == ReleaseQuality.Equal) && silentHits.Any(h => h.Media.Year == "2016" && h.Rank != 3 && h.Verdict == ReleaseQuality.None), "the upgrade check stays silent for possible matches");
                check(Catalog.Rank("Vaiana (2026)", new Movie { Title = "Vaiana", Year = "2026" }) == 3, "title with matching year is an exact match");
                check(Catalog.Rank("Vaiana (2026)", new Movie { Title = "Vaiana", Year = "2016" }) == 1, "title with a different year is only a possible match");
                var parsedRelease = ReleaseQuality.Parse("Truly Naked 2026 German AC3 DL HDR 2160p UHD BluRay x265 - FuN");
                check(parsedRelease.Resolution == 2160 && parsedRelease.CodecText == "H.265" && parsedRelease.SourceKey == "UHD_BLURAY", "release name yields resolution codec and source");
                check(ReleaseQuality.Parse("Test Serie S01 [E03] GERMAN DL 1080P WEB H264-WAYNE").SourceKey == "WEB_DL", "bare WEB counts next to technical details");
                check(!ReleaseQuality.Parse("Masters of the Universe").Known && !ReleaseQuality.Parse("The Web of Lies on DVD").Known, "ordinary titles carry no technical details");
                var ownedBluRay = new Movie { Title = "Film", Year = "2020", Resolution = "1080p", Codec = "H.264", MediaSource = "BLURAY" };
                check(ReleaseQuality.Parse("Film 2020 2160p UHD BluRay x265").Compare(ownedBluRay) == ReleaseQuality.Better, "better source is worth it");
                check(ReleaseQuality.Parse("Film 2020 1080p BluRay x264").Compare(ownedBluRay) == ReleaseQuality.Equal, "same details are equal");
                check(ReleaseQuality.Parse("Film 2020 DVDRip XviD").Compare(ownedBluRay) == ReleaseQuality.Worse, "weaker source is worse");
                check(ReleaseQuality.Parse("Film 2020 2160p WEB-DL x265").Compare(ownedBluRay) == ReleaseQuality.Mixed, "weaker source with higher resolution is a trade-off");
                check(ReleaseQuality.Parse("Film 2020 1080p BluRay x265").Compare(ownedBluRay) == ReleaseQuality.Better && ReleaseQuality.Parse("Film 2020 1080p BluRay XviD").Compare(ownedBluRay) == ReleaseQuality.Worse, "codec only breaks a tie");
                check(ReleaseQuality.Parse("Film 2020 720p BluRay x265").Compare(ownedBluRay) == ReleaseQuality.Worse, "better codec does not rescue a lower resolution");
                check(ReleaseQuality.Parse("Film 2020 x265").Compare(new Movie { Title = "Film", Year = "2020" }) == ReleaseQuality.None, "nothing comparable gives no verdict");
                var verdictLibrary = new[] { ownedBluRay, new Movie { Title = "Film", Year = "2021", Resolution = "2160p", Codec = "H.265", MediaSource = "UHD_BLURAY" } };
                var verdictHits = MediaSearch.Find(verdictLibrary, "Film 2160p UHD BluRay x265");
                check(verdictHits.Count == 2 && verdictHits.All(h => h.Marked != null) && verdictHits.Single(h => h.Media.Year == "2020").Verdict == ReleaseQuality.Better && verdictHits.Single(h => h.Media.Year == "2021").Verdict == ReleaseQuality.Equal, "search attaches a verdict to every copy");
                using (var verdictPopup = new Notification("", verdictHits.Select(h => h.Display).ToArray(), "Film 2160p UHD BluRay x265", verdictHits.Select(h => h.Group).ToArray(), verdictHits.ToArray())) {
                    var verdictBox = verdictPopup.Controls.OfType<RichTextBox>().Single();
                    check(verdictPopup.MarkedRowVisible && verdictBox.Text.Contains(Texts.Get("Popup.Marked")), "popup shows what was read from the selection");
                    verdictBox.Select(0, 1); bool firstPlaceholderHidden = verdictBox.Text[0] == '‍' && verdictBox.SelectionColor == Color.White;
                    verdictBox.Select(2, 1);
                    check(firstPlaceholderHidden && verdictBox.Text[2] == '⁠' && verdictBox.SelectionColor == Color.White, "heading placeholder characters leave no visible dot");
                    check(new[] { verdictPopup.VerdictTextAt(0), verdictPopup.VerdictTextAt(1) }.OrderBy(text => text).SequenceEqual(new[] { "= " + Texts.Get("Popup.VerdictEqual"), "↑ " + Texts.Get("Popup.VerdictBetter") }.OrderBy(text => text)), "popup labels each copy with its verdict");
                }
                var plainHits = MediaSearch.Find(verdictLibrary, "Film");
                using (var plainPopup = new Notification("", plainHits.Select(h => h.Display).ToArray(), "Film", plainHits.Select(h => h.Group).ToArray(), plainHits.ToArray()))
                    check(plainHits.All(h => h.Marked == null && h.Verdict == 0) && !plainPopup.MarkedRowVisible && plainPopup.VerdictTextAt(0) == "", "plain title selection shows no upgrade check");
                check(new AppSettings().UpgradeCheck && !AppSettings.Parse("UpgradeCheck=false").UpgradeCheck && !AppSettings.Parse(new AppSettings { UpgradeCheck = false }.Serialize()).UpgradeCheck, "upgrade check is on by default and survives a roundtrip when switched off");
                var upgradeSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { UpgradeCheck = false };
                    using (var offPopup = new Notification("", verdictHits.Select(h => h.Display).ToArray(), "Film 2160p UHD BluRay x265", verdictHits.Select(h => h.Group).ToArray(), verdictHits.ToArray()))
                        check(!offPopup.MarkedRowVisible && offPopup.VerdictTextAt(0) == "" && offPopup.VerdictTextAt(1) == "", "upgrade check can be switched off");
                } finally { AppSettings.Current = upgradeSettings; }
                // Folder link: export with and without the folder field, index roundtrip, reachability, and the symbol placement.
                Func<string, string> b64 = text => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
                string line16 = String.Join("\t", "M", b64("id1"), b64("Film"), b64("2020"), b64(""), "-1", "-1", b64("1080p"), b64("1:40"), b64("H.264"), b64(""), "0", b64("BLURAY"), "-1", b64(""), b64(""));
                var legacy = TinyCatalog.ParseExport(line16 + "\n");
                check(legacy.Count == 1 && legacy[0].Folder == "" && legacy[0].Title == "Film", "export without folder field still reads");
                string line17 = line16 + "\t" + b64(@"\\192.168.2.250\movies\Film (2020)");
                var withFolder = TinyCatalog.ParseExport(line17 + "\n");
                check(withFolder.Count == 1 && withFolder[0].Folder == @"\\192.168.2.250\movies\Film (2020)", "export with folder field reads the folder");
                string indexFolder = Path.Combine(Path.GetTempPath(), "MediaCheck-indextest-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(indexFolder);
                try {
                    File.WriteAllText(Path.Combine(indexFolder, "movies.db"), "m"); File.WriteAllText(Path.Combine(indexFolder, "tvshows.db"), "t");
                    TinyCatalog.WriteIndex(indexFolder, new LibraryState { Items = withFolder, Updated = DateTime.UtcNow });
                    var reread = TinyCatalog.ReadIndex(indexFolder);
                    check(reread != null && reread.Items.Count == 1 && reread.Items[0].Folder == @"\\192.168.2.250\movies\Film (2020)", "index roundtrip keeps the folder");
                } finally { Directory.Delete(indexFolder, true); }
                check(!Notification.FolderReachable(@"Z:\MediaCheck-gibt-es-nicht-" + Guid.NewGuid().ToString("N"), 500), "missing source is reported as unreachable");
                check(Notification.FolderReachable(Environment.GetFolderPath(Environment.SpecialFolder.Windows), 3000), "existing folder is reachable");
                var folderSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { FolderLink = true };
                    var folderHits = new List<Movie> { new Movie { Kind = "M", Id = "fm", Title = "Folder Film", Year = "2020", Folder = @"\\nas\movies\Folder Film (2020)" }, new Movie { Kind = "S", Id = "fs", Title = "Folder Serie", Year = "2019", Folder = @"\\nas\serien\Folder Serie (2019)" }, new Movie { Kind = "E", Id = "fe", Parent = "fs", SeriesTitle = "Folder Serie", Title = "Auftakt", Season = 1, Episode = 1, Year = "2019", Folder = @"\\nas\serien\Folder Serie (2019)\Season 1" } };
                    var folderMatches = MediaSearch.Find(folderHits, "Folder");
                    using (var folderPopup = new Notification("", folderMatches.Select(h => h.Display).ToArray(), "Folder", folderMatches.Select(h => h.Group).ToArray(), folderMatches.ToArray())) {
                        check(folderPopup.FolderBoxCount == folderMatches.Count(h => h.Media.Kind != "E"), "folder symbol only on movie and series rows");
                        AppSettings.Current = new AppSettings { FolderLink = false };
                        using (var quietPopup = new Notification("", folderMatches.Select(h => h.Display).ToArray(), "Folder", folderMatches.Select(h => h.Group).ToArray(), folderMatches.ToArray()))
                            check(quietPopup.FolderBoxCount == 0, "folder symbol is hidden when the setting is off");
                    }
                } finally { AppSettings.Current = folderSettings; }
                var expandLibrary = new List<Movie> { new Movie { Kind = "S", Id = "motu", Title = "Masters of the Universe: Revelation", Year = "2021" } };
                for (int episode = 1; episode <= 6; episode++) expandLibrary.Add(new Movie { Kind = "E", Id = "motu" + episode, Parent = "motu", SeriesTitle = "Masters of the Universe: Revelation", Title = "Kapitel " + episode, Season = 1, Episode = episode, Year = "2021" });
                var expandHits = MediaSearch.Find(expandLibrary, "Masters of the Universe");
                check(expandHits.Count == 1 && expandHits[0].Rank != 3 && expandHits[0].Children != null && expandHits[0].Children.Count == 6, "possible series match carries hidden episodes");
                check(expandHits[0].Children[0].Display.StartsWith("  ├─ ") && expandHits[0].Children[5].Display.StartsWith("  └─ "), "hidden episodes use tree branches");
                using (var expandPopup = new Notification("", expandHits.Select(h => h.Display).ToArray(), "Masters of the Universe", expandHits.Select(h => h.Group).ToArray(), expandHits.ToArray())) {
                    var expandBox = expandPopup.Controls.OfType<RichTextBox>().Single();
                    check(expandPopup.SeriesToggleCount == 1 && expandBox.Text.Contains("⊞") && !expandBox.Text.Contains("S01E01"), "possible series row offers expansion");
                    check(expandPopup.ToggleSeries("motu") && expandBox.Text.Contains("S01E01") && expandBox.Text.Contains("S01E06") && expandBox.Text.Contains("⊟") && !expandBox.Text.Contains("⊞"), "expansion shows the complete episode tree beyond four rows");
                    check(expandPopup.SeriesToggleCount == 1 && expandPopup.ToggleSeries("motu") && !expandBox.Text.Contains("S01E01") && expandBox.Text.Contains("⊞"), "second click hides the episodes again");
                    check(!expandPopup.ToggleSeries("unknown"), "unknown series cannot be expanded");
                    check(expandPopup.ExpandBoxCount == 1, "series row carries one drawn expander box");
                }
                var twoShows = new List<Movie> { new Movie { Kind = "S", Id = "long", Title = "Lange Reihe", Year = "1966" }, new Movie { Kind = "S", Id = "later", Title = "Lange Reihe - Fortsetzung", Year = "1987" } };
                for (int episode = 1; episode <= 30; episode++) twoShows.Add(new Movie { Kind = "E", Id = "long" + episode, Parent = "long", SeriesTitle = "Lange Reihe", Title = "Teil " + episode, Season = 1, Episode = episode, Year = "1966" });
                twoShows.Add(new Movie { Kind = "E", Id = "later1", Parent = "later", SeriesTitle = "Lange Reihe - Fortsetzung", Title = "Auftakt", Season = 1, Episode = 1, Year = "1987" });
                var twoShowHits = MediaSearch.Find(twoShows, "Lange Reihe");
                using (var twoShowPopup = new Notification("", twoShowHits.Select(h => h.Display).ToArray(), "Lange Reihe", twoShowHits.Select(h => h.Group).ToArray(), twoShowHits.ToArray())) {
                    check(twoShowPopup.ExpandBoxCount == 2 && twoShowPopup.ExpandBoxesInPlace, "expander of a series below the visible rows stays out of the list before the popup is shown");
                    twoShowPopup.Show(); Application.DoEvents();
                    check(twoShowPopup.ExpandBoxesInPlace, "expander of a series below the visible rows stays out of the list once the popup is shown");
                    twoShowPopup.Close();
                }
                var exactShowHits = MediaSearch.Find(expandLibrary, "Masters of the Universe: Revelation");
                check(exactShowHits.Count == 7 && exactShowHits[0].Children == null, "exact series match lists its episodes as visible rows");
                using (var exactPopup = new Notification("", exactShowHits.Select(h => h.Display).ToArray(), "Masters of the Universe: Revelation", exactShowHits.Select(h => h.Group).ToArray(), exactShowHits.ToArray())) {
                    var exactTreeBox = exactPopup.Controls.OfType<RichTextBox>().Single();
                    check(exactPopup.SeriesToggleCount == 1 && exactTreeBox.Text.Contains("⊟") && exactTreeBox.Text.Contains("S01E01") && exactTreeBox.Text.Contains("S01E06"), "exact series match starts with its tree open");
                    check(exactPopup.ToggleSeries("motu") && exactTreeBox.Text.Contains("⊞") && !exactTreeBox.Text.Contains("S01E01"), "exact series tree can be collapsed");
                    check(exactPopup.ToggleSeries("motu") && exactTreeBox.Text.Contains("⊟") && exactTreeBox.Text.Contains("S01E06"), "collapsed exact series tree opens again");
                }
                check(MediaSearch.Find(demo, "Test Serie S03").Count == 0, "missing season excluded");
                var savedSettings = AppSettings.Current;
                AppSettings.Current = new AppSettings { Language = "en" };
                check(Texts.Get("Menu.Settings") == "Settings", "English Settings menu");
                check(Texts.Get("Popup.NotFoundTitle") == "Nothing found", "English popup");
                AppSettings.Current = new AppSettings { Language = "de" };
                var roundtrip = AppSettings.Parse(new AppSettings { Language = "en", TinyDirectory = @"C:\Test=A\tinyMM" }.Serialize());
                check(roundtrip.Language == "en" && roundtrip.TinyDirectory == @"C:\Test=A\tinyMM", "settings roundtrip with equals in path");
                check(AppSettings.Parse("Language=invalid").Language == "en", "invalid language defaults to English");
                check(!AppSettings.ValidDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))), "missing executable rejected");
                check(AppSettings.DefaultDirectory == "" && new AppSettings().TinyDirectory == "" && !AppSettings.ValidDirectory(""), "first run requires explicit tinyMM directory");
                string setupFixture = Path.Combine(Path.GetTempPath(), "MediaCheck-setup-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(setupFixture);
                try {
                    File.WriteAllText(Path.Combine(setupFixture, "tinyMediaManager.exe"), "fixture");
                    check(AppSettings.ValidDirectory(setupFixture), "explicit tinyMM executable directory accepted");
                } finally { File.Delete(Path.Combine(setupFixture, "tinyMediaManager.exe")); Directory.Delete(setupFixture); }
                AppSettings.Current = savedSettings;
                string metadataA = Path.GetTempFileName(), metadataB = Path.GetTempFileName();
                try {
                    File.WriteAllText(metadataA, "one"); File.WriteAllText(metadataB, "one");
                    File.SetLastWriteTimeUtc(metadataB, File.GetLastWriteTimeUtc(metadataA));
                    check(TinyCatalog.SameFileMetadata(metadataA, metadataB), "same metadata reuses snapshot");
                    File.WriteAllText(metadataB, "longer");
                    check(!TinyCatalog.SameFileMetadata(metadataA, metadataB), "changed file length refreshes snapshot");
                    File.WriteAllText(metadataB, "one"); File.SetLastWriteTimeUtc(metadataB, File.GetLastWriteTimeUtc(metadataA).AddSeconds(-5));
                    check(!TinyCatalog.SameFileMetadata(metadataA, metadataB), "changed timestamp refreshes snapshot");
                    check(!TinyCatalog.SameFileMetadata(metadataA, metadataB + ".missing"), "missing snapshot triggers copy");
                } finally { File.Delete(metadataA); File.Delete(metadataB); }
                check(AppSettings.Parse("FadePopups=false").FadePopups == false, "fade can be disabled");
                check(AppSettings.Parse("FadePopups=true").FadePopups, "fade can be enabled");
                check(AppSettings.Parse("FadePopups=invalid").FadePopups, "invalid fade uses default");
                check(AppSettings.Parse("").PopupSeconds == 5, "existing settings retain five seconds by default");
                check(new[] { 5, 8, 10 }.All(seconds => AppSettings.Parse("PopupSeconds=" + seconds).PopupSeconds == seconds), "supported popup durations");
                check(new[] { "0", "-1", "6", "999999999999", "invalid" }.All(value => AppSettings.Parse("PopupSeconds=" + value).PopupSeconds == 5), "invalid popup durations use default");
                check(AppSettings.Parse(new AppSettings { PopupSeconds = 10 }.Serialize()).PopupSeconds == 10, "popup duration persists");
                check(!AppSettings.Parse(new AppSettings { FadePopups = false }.Serialize()).FadePopups, "fade setting roundtrip");
                check(TinyCatalog.IsSharingViolation(new IOException("sharing", unchecked((int)0x80070020))), "sharing violation detected");
                check(TinyCatalog.IsSharingViolation(new IOException("lock", unchecked((int)0x80070021))), "byte lock detected");
                check(!TinyCatalog.IsSharingViolation(new FileNotFoundException()), "missing file is not a lock");
                check(Texts.Get("TinyError.LockedBody").Contains("\n") && !Texts.Get("TinyError.LockedBody").Contains("\n\n"), "single line break within each language");
                var priorLanguage = AppSettings.Current;
                AppSettings.Current = new AppSettings { Language = "de" };
                check(Texts.LockedMessage(true).Contains("Datenbank Zugriff") && !Texts.LockedMessage(true).Contains("database access"), "configured German only");
                check(!Texts.LockedMessage(false).Contains("Datenbank Zugriff") && Texts.LockedMessage(false).Contains("database access"), "missing settings English only");
                AppSettings.Current = new AppSettings { Language = "en" };
                check(!Texts.LockedMessage(true).Contains("Datenbank Zugriff") && Texts.LockedMessage(true).Contains("database access"), "configured English only");
                check(Texts.LockedMessage(false) == Texts.Get("TinyError.LockedBody"), "first run uses English message");
                AppSettings.Current = priorLanguage;
                var anthologyLibrary = new[] {
                    new Movie { Kind = "S", Id = "ahs", Title = "American Horror Story", Year = "2011" },
                    new Movie { Kind = "E", Id = "ahs4", Parent = "ahs", SeriesTitle = "American Horror Story", Title = "Monsters Among Us", Season = 4, Episode = 1 },
                    new Movie { Kind = "E", Id = "ahs3", Parent = "ahs", SeriesTitle = "American Horror Story", Title = "Bitchcraft", Season = 3, Episode = 1 }
                };
                var anthologyHits = MediaSearch.Find(anthologyLibrary, "American Horror Story - Staffel 4 (Freak Show) - Untouched | 3 x BD50");
                check(anthologyHits.Count == 2 && anthologyHits.Any(h => h.Media.Id == "ahs4") && anthologyHits.All(h => h.Media.Id != "ahs3"), "named season with anthology subtitle and disc metadata");
                check(MediaSearch.Find(anthologyLibrary, "American Horror Story - Staffel 5 (Hotel) - Untouched | 3 x BD50").Count == 0, "unavailable named season is not reported as available");
                check(MediaSearch.Find(anthologyLibrary, "American Horror Story Season 4 (Freak Show)").Count == 2, "English named season");
                var episodeGroups = new[] {
                    new Movie { Kind = "S", Id = "old", Title = "Older Series", Year = "1990" },
                    new Movie { Kind = "S", Id = "new", Title = "Newer Series", Year = "2010" },
                    new Movie { Kind = "E", Id = "old1", Parent = "old", SeriesTitle = "Older Series", Title = "Battle", Year = "2025", Season = 1, Episode = 1 },
                    new Movie { Kind = "E", Id = "new2", Parent = "new", SeriesTitle = "Newer Series", Title = "The Battle", Year = "2020", Season = 2, Episode = 1 },
                    new Movie { Kind = "E", Id = "new1", Parent = "new", SeriesTitle = "Newer Series", Title = "Battle", Year = "2011", Season = 1, Episode = 1 }
                };
                var groupedEpisodes = MediaSearch.Find(episodeGroups, "Battle");
                check(String.Join(",", groupedEpisodes.Select(h => h.Media.Id)) == "new1,new2,old1", "episode groups follow series year and season order despite differing match ranks");
                check(groupedEpisodes.All(h => h.Display.StartsWith("\t")), "episode search matches remain plain without tree");
                using (var episodePopup = new Notification("", groupedEpisodes.Select(h => h.Display).ToArray(), "Battle", null, groupedEpisodes.ToArray())) {
                    var episodeBox = episodePopup.Controls.OfType<RichTextBox>().Single();
                    episodeBox.Select(episodeBox.Text.IndexOf("S01E01", StringComparison.Ordinal), 6);
                    check(episodeBox.SelectionColor == Color.FromArgb(34, 83, 180), "episode number is blue");
                    check(Regex.Matches(episodeBox.Text, "\n\n").Count == 1, "different series have one blank separator while episodes within a series stay compact");
                }
                var savedSortSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { MovieSort = "title", SeriesSort = "year" };
                    var sortRoundtrip = AppSettings.Parse(AppSettings.Current.Serialize());
                    check(sortRoundtrip.MovieSort == "title" && sortRoundtrip.SeriesSort == "year", "independent sorting preferences persist");
                    var sortFilms = new[] { new Movie { Kind = "M", Title = "Z Film", Year = "2025" }, new Movie { Kind = "M", Title = "A Film", Year = "2000" } };
                    check(MediaSearch.Find(sortFilms, "Film").First().Media.Title == "A Film", "film title sorting");
                    AppSettings.Current.MovieSort = "year";
                    check(MediaSearch.Find(sortFilms, "Film").First().Media.Title == "Z Film", "film year sorting");
                    episodeGroups[0].Year = "2030";
                    check(MediaSearch.Find(episodeGroups, "Battle").First().Media.Parent == "old", "series year sorting uses series year");
                    AppSettings.Current.SeriesSort = "title";
                    episodeGroups[3].Year = "2005";
                    check(String.Join(",", MediaSearch.Find(episodeGroups, "Battle").Select(h => h.Media.Id)) == "new2,new1,old1", "series alphabetical grouping with episodes ordered by year");
                } finally { AppSettings.Current = savedSortSettings; }
                var reverseSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { MovieSort = "yearAsc", SeriesSort = "titleDesc", ExtendedSeriesInfo = false };
                    var reverseRoundtrip = AppSettings.Parse(AppSettings.Current.Serialize());
                    check(reverseRoundtrip.MovieSort == "yearAsc" && reverseRoundtrip.SeriesSort == "titleDesc" && !reverseRoundtrip.ExtendedSeriesInfo, "reverse sort and extended series preference persist");
                    var films = new[] { new Movie { Kind = "M", Title = "Z Film", Year = "2025" }, new Movie { Kind = "M", Title = "A Film", Year = "2000" } };
                    check(MediaSearch.Find(films, "Film").First().Media.Title == "A Film", "oldest film first");
                    AppSettings.Current.MovieSort = "titleDesc";
                    check(MediaSearch.Find(films, "Film").First().Media.Title == "Z Film", "reverse film alphabet");
                    check(MediaSearch.Find(episodeGroups, "Battle").First().Media.Parent == "old", "reverse series alphabet preserves groups");
                    var showHit = MediaSearch.Find(episodeGroups, "Newer Series").First(h => h.Media.Kind == "S");
                    check(!showHit.Display.Contains("\n"), "extended series info can be hidden");
                    AppSettings.Current.ExtendedSeriesInfo = true;
                    showHit = MediaSearch.Find(episodeGroups, "Newer Series").First(h => h.Media.Kind == "S");
                    check(showHit.Display.Contains("\t") && !showHit.Display.Contains("\n"), "series stock info shares title line without parentheses");
                } finally { AppSettings.Current = reverseSettings; }
                check(new AppSettings().MovieSort == "title" && new AppSettings().SeriesSort == "title" && new AppSettings().DatabaseUpdate == "startup", "alphabetic defaults and startup database update");
                check(AppSettings.Parse(new AppSettings { DatabaseUpdate = "manual" }.Serialize()).DatabaseUpdate == "manual", "manual database update persists");
                check(AppSettings.Parse(new AppSettings { DatabaseUpdate = "never" }.Serialize()).DatabaseUpdate == "manual", "legacy never database update migrates to manual");
                check(Catalog.Rank("Frankenstein 2025 German Dubbed DL 1080p US UHD BluRay Hybrid EAC3 DV HDR10 x265 - RocketHD", new Movie { Title = "Frankenstein", Year = "2025" }) == 3, "US country tag removed from Frankenstein release");
                check(Catalog.ReleaseTitle("This Is Us") == "This Is Us" && Catalog.ReleaseTitle("Us") == "Us", "US title words preserved without release year");
                check(Catalog.ReleaseTitle("Colors 1988 UNRATED German EAC3 DL 1080p BluRay x265 REPACK - VECTOR") == Catalog.Normalize("Colors 1988"), "UNRATED cut-version tag removed from Colors release");
                check(Catalog.Rank("Allen 2026 German EAC3 1080p WEB HEVC - Cancer58", new Movie { Title = "America Has Fallen", Year = "2016" }) == 0, "word ending must not match mid-title (America Has Fallen)");
                check(Catalog.Rank("Allen 2026 German EAC3 1080p WEB HEVC - Cancer58", new Movie { Title = "Die unsichtbaren Krallen des Dr. Mabuse", Year = "1962" }) == 0, "word ending must not match mid-title (Krallen)");
                check(Catalog.Rank("Allen 2026 German EAC3 1080p WEB HEVC - Cancer58", new Movie { Title = "Fallen Angels", Year = "1995" }) == 1, "word ending may match at title start (Fallen Angels)");
                check(Catalog.ReleaseTitle("Blade Runner 1982 EXTENDED 1080p BluRay") == Catalog.Normalize("Blade Runner 1982"), "EXTENDED cut-version tag removed");
                var endedShow = new Movie { Kind = "S", Id = "ended", Title = "Game of Thrones", Year = "2011", EndYear = "2019" };
                check(endedShow.DisplayYear == "2011–2019", "ended series year range");
                check(new Movie { Kind = "S", Year = "2005" }.DisplayYear == "2005", "no end year preserves start year");
                var endedHits = MediaSearch.Find(new[] { endedShow }, "Game of Thrones");
                using (var endedPopup = new Notification("", endedHits.Select(h => h.Display).ToArray(), "", null, endedHits.ToArray())) {
                    var box = endedPopup.Controls.OfType<RichTextBox>().Single();
                    check(box.Text.Contains("(2011–2019)") && box.Controls.Count > 0, "range keeps stock info in separate control");
                    box.Select(box.Text.IndexOf("(2011–2019)", StringComparison.Ordinal), 11);
                    check(box.SelectionColor == Color.FromArgb(185, 85, 15), "year range retains orange styling");
                }
                var overlappingTitles = new[] { endedShow, new Movie { Kind = "M", Title = "Game of Thrones: Conquest & Rebellion", Year = "2017", Codec = "H.265", Resolution = "1080p" } };
                var overlapHits = MediaSearch.Find(overlappingTitles, "Game of Thrones");
                using (var overlapPopup = new Notification("", overlapHits.Select(h => h.Display).ToArray(), "", overlapHits.Select(h => h.Group).ToArray(), overlapHits.ToArray())) {
                    var box = overlapPopup.Controls.OfType<RichTextBox>().Single();
                    check(overlapPopup.MetadataValuePosition("H.265").X >= 0, "film metadata has its own table column");
                    check(overlapPopup.MetadataHeaderCount == 1, "mixed movie and series results show column headings once");
                }
                var tableSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { ShowRuntime = true, ShowFileSize = true };
                    var tableMovies = new[] {
                        new Movie { Kind = "M", Title = "Table One", Year = "2020", Resolution = "1080p", Codec = "H.265", MediaSource = "BLURAY", FileSize = 1230000000, Runtime = "0:44" },
                        new Movie { Kind = "M", Title = "Table Two", Year = "2021", Resolution = "720p", Codec = "AV1", FileSize = 850000000, Runtime = "1:03" }
                    };
                    var tableHits = MediaSearch.Find(tableMovies, "Table");
                    using (var tablePopup = new Notification("", tableHits.Select(h => h.Display).ToArray(), "", null, tableHits.ToArray())) {
                        check(tablePopup.MetadataValuePosition("1080p").X == tablePopup.MetadataValuePosition("720p").X, "resolution table column aligned");
                        check(tablePopup.MetadataValuePosition("H.265").X == tablePopup.MetadataValuePosition("AV1").X, "codec table column aligned");
                        check(tablePopup.MetadataValuePosition("1.23 GB").X == tablePopup.MetadataValuePosition("0.85 GB").X, "size column remains aligned with missing source");
                        check(tablePopup.MetadataHeaderCount == 1, "column headings enabled with headings option");
                    }
                    AppSettings.Current.ShowCategoryHeadings = false;
                    using (var tablePopup = new Notification("", tableHits.Select(h => h.Display).ToArray(), "", null, tableHits.ToArray()))
                        check(tablePopup.MetadataHeaderCount == 0, "column headings hidden with headings option");
                } finally { AppSettings.Current = tableSettings; }
                var scrollLibrary = Enumerable.Range(0, 120).Select(i => new Movie { Kind = "M", Id = "scroll" + i, Title = "Scroll test " + i.ToString("D3"), Year = "2020", Codec = "C" + i, Resolution = "1080p" }).ToArray();
                var scrollHits = MediaSearch.Find(scrollLibrary, "Scroll test");
                using (var scrollPopup = new Notification("", scrollHits.Select(h => h.Display).ToArray(), "", null, scrollHits.ToArray())) {
                    var formHandle = scrollPopup.Handle;
                    var box = scrollPopup.Controls.OfType<RichTextBox>().Single();
                    Native.SendMessage(box.Handle, 0x804D, new IntPtr(-120), IntPtr.Zero);
                    Application.DoEvents();
                    int row = box.Text.IndexOf("Scroll test 008", StringComparison.Ordinal);
                    check(scrollPopup.MetadataValuePosition("C8").Y == box.GetPositionFromCharIndex(row).Y, "cached metadata coordinates track scroll offset");
                    Native.SendMessage(box.Handle, 0x804D, new IntPtr(120), IntPtr.Zero);
                    Application.DoEvents();
                    check(scrollPopup.MetadataValuePosition("C8").Y == box.GetPositionFromCharIndex(row).Y, "cached metadata coordinates track upward scrolling");
                }
                var spacedHits = new[] {
                    new MediaHit { Group = "Movies", Rank = 3, Media = new Movie { Kind = "M", Title = "Exact" }, Display = "✓ Exact (2020)" },
                    new MediaHit { Group = "Movies", Rank = 1, Media = new Movie { Kind = "M", Title = "Possible" }, Display = "? Possible (2021)" },
                    new MediaHit { Group = "Series", Rank = 1, Media = new Movie { Kind = "S", Title = "Show" }, Display = "? Show (2022)" }
                };
                using (var spacedPopup = new Notification("", spacedHits.Select(h => h.Display).ToArray(), "", null, spacedHits)) {
                    string text = spacedPopup.Controls.OfType<RichTextBox>().Single().Text;
                    check(text.Contains("Exact (2020)\n\n?\tPossible"), "exact movies separated from possible movies");
                    check(text.Contains("Possible (2021)\n\n?\tShow"), "movies separated from series without category headings");
                }
                using (var livePopup = new Notification("", new[] { "Preview (2020)" }, "")) {
                    livePopup.BeginSettingsPreview(90);
                    check(livePopup.KeepOpen && !livePopup.TopMost && Math.Abs(livePopup.Opacity - 0.9) < 0.01, "settings preview pauses lifetime and stays behind at 90 percent");
                    livePopup.EndSettingsPreview();
                    check(!livePopup.KeepOpen && livePopup.TopMost && Math.Abs(livePopup.Opacity - AppSettings.Current.PopupOpacity / 100.0) < 0.01, "closing settings restores saved popup opacity and lifetime");
                }
                using (var liveDialog = new SettingsDialog()) {
                    AppSettings draft = null;
                    int opacityDraft = 0;
                    liveDialog.PreviewSettings = delegate(AppSettings settings) { draft = settings; };
                    liveDialog.PreviewOpacityChanged = delegate(int value) { opacityDraft = value; };
                    liveDialog.Show(); Application.DoEvents();
                    Func<Control, System.Collections.Generic.IEnumerable<Control>> descendants = null;
                    descendants = root => root.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(descendants(child)));
                    var controls = descendants(liveDialog).ToArray();
                    var sourceBox = controls.OfType<CheckBox>().Single(box => box.Text == Texts.Get("Settings.Source"));
                    sourceBox.Checked = !AppSettings.Current.ShowSource;
                    controls.OfType<NumericUpDown>().Single().Value = 75;
                    var previewWait = Stopwatch.StartNew();
                    while (previewWait.ElapsedMilliseconds < 150) { Application.DoEvents(); Thread.Sleep(5); }
                    check(draft != null && draft.ShowSource != AppSettings.Current.ShowSource && draft.PopupOpacity == 75 && opacityDraft == 75, "settings controls emit live draft without saving");
                    check(AppSettings.Current.PopupOpacity != 75, "preview leaves committed settings unchanged");
                    liveDialog.Close();
                }
                using (var stableOwner = new Control())
                using (var previewDialog = new SettingsDialog()) {
                    IntPtr ownerHandle = stableOwner.Handle;
                    Notification currentPreview = new Notification("", new[] { "Original (2020)" }, "");
                    int previewChanges = 0; bool dialogStayedOpen = false;
                    using (var finish = new System.Windows.Forms.Timer { Interval = 200 }) {
                        try {
                            currentPreview.Show(); currentPreview.BeginSettingsPreview(80);
                            previewDialog.TopMost = true;
                            previewDialog.PreviewSettings = delegate(AppSettings draft) {
                                var replacement = new Notification("", new[] { "Updated (2020)" }, "");
                                using (replacement) currentPreview.UpdatePreviewContent(replacement);
                                previewChanges++;
                            };
                            previewDialog.Shown += delegate {
                                currentPreview.EnableSettingsInteraction();
                                check(currentPreview.SettingsInteractionEnabled, "live popup remains interactive beside modal settings");
                                previewDialog.BeginInvoke((Action)delegate {
                                    Func<Control, System.Collections.Generic.IEnumerable<Control>> children = null;
                                    children = root => root.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(children(child)));
                                    var box = children(previewDialog).OfType<CheckBox>().First(); box.Checked = !box.Checked;
                                    finish.Start();
                                });
                            };
                            finish.Tick += delegate {
                                finish.Stop(); dialogStayedOpen = previewDialog.Visible && !previewDialog.IsDisposed;
                                previewDialog.Close();
                            };
                            previewDialog.ShowDialog(stableOwner);
                            check(previewChanges == 1 && dialogStayedOpen && !currentPreview.IsDisposed, "replacing live popup leaves modal settings and replacement open: changes=" + previewChanges + ", stayed=" + dialogStayedOpen + ", disposed=" + currentPreview.IsDisposed);
                            currentPreview.EndSettingsPreview();
                            check(Math.Abs(currentPreview.Opacity - AppSettings.Current.PopupOpacity / 100.0) < 0.01, "surviving live popup returns to saved opacity");
                        } finally { finish.Stop(); currentPreview.Dispose(); }
                    }
                }
                var previousSettingsAction = Notification.SettingsRequested;
                try {
                    int settingsClicks = 0;
                    Notification.SettingsRequested = delegate { settingsClicks++; };
                    using (var settingsIconPopup = new Notification("", new[] { "Example (2020)" }, "")) {
                        settingsIconPopup.Show(); Application.DoEvents();
                        var dots = settingsIconPopup.Controls.Cast<Control>().Single(c => c.GetType().Name == "SettingsDots");
                        check(!dots.IsDisposed && dots.Visible && dots.Right <= settingsIconPopup.ClientSize.Width && dots.Width <= 20, "settings dots survive logo replacement and remain visible beside close");
                        typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(dots, new object[] { EventArgs.Empty });
                        check(settingsClicks == 1, "settings dots invoke settings action once");
                        settingsIconPopup.Close();
                    }
                } finally { Notification.SettingsRequested = previousSettingsAction; }
                var savedPreviewSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { Language = "en", ShowCategoryHeadings = false };
                    var languageHits = Enumerable.Range(0, 6).Select(i => new MediaHit { Group = "Movies", Rank = 1, Media = new Movie { Kind = "M", Title = "Example " + i, Year = "2020", Codec = "H.265" }, Display = "? Example " + i + " (2020)" }).ToList();
                    var previewEpisode = new MediaHit { Rank = 1, Media = new Movie { Kind = "E", Id = "pe", Parent = "ps", SeriesTitle = "Example Show", Title = "Pilot", Season = 1, Episode = 1, Year = "2020", Codec = "H.265" }, Display = "  └─ S01E01 · Pilot · (2020)" };
                    languageHits.Add(new MediaHit { Rank = 1, Media = new Movie { Kind = "S", Id = "ps", Title = "Example Show", Year = "2020" }, Display = "? Example Show  (2020)", Children = new List<MediaHit> { previewEpisode } });
                    using (var languagePreview = new Notification("", languageHits.Select(h => h.Display).ToArray(), "", null, languageHits.ToArray())) {
                        var previewBox = languagePreview.Controls.OfType<RichTextBox>().Single();
                        languagePreview.BeginSettingsPreview(90);
                        AppSettings.Current = new AppSettings { Language = "de", ShowCategoryHeadings = true };
                        check(languagePreview.ToggleSeries("ps") && previewBox.Text.Contains("S01E01") && languagePreview.MetadataHeaderCount == 0, "expanding a series in the live preview retains unsaved hidden headings");
                        check(languagePreview.ToggleSeries("ps") && !previewBox.Text.Contains("S01E01") && languagePreview.MetadataHeaderCount == 0, "collapsing a series in the live preview retains unsaved hidden headings");
                        check(AppSettings.Current.Language == "de", "preview interaction leaves committed language unchanged");
                    }
                } finally { AppSettings.Current = savedPreviewSettings; }
                var savedSearchSettings = AppSettings.Current;
                try {
                    var filterLibrary = new[] { new Movie { Kind = "M", Id = "m", Title = "Shared Title", Year = "2020" }, new Movie { Kind = "S", Id = "s", Title = "Shared Title", Year = "2021" }, new Movie { Kind = "E", Id = "e", Parent = "s", SeriesTitle = "Shared Title", Title = "Shared Episode", Season = 1, Episode = 1, Year = "2021" } };
                    check(new AppSettings().SearchMovies && new AppSettings().SearchSeries, "both search categories enabled by default");
                    AppSettings.Current = new AppSettings { SearchMovies = false, SearchSeries = true };
                    var roundtripFilters = AppSettings.Parse(AppSettings.Current.Serialize());
                    check(!roundtripFilters.SearchMovies && roundtripFilters.SearchSeries, "search categories persist");
                    check(MediaSearch.Find(filterLibrary, "Shared").All(h => h.Media.Kind != "M"), "movies excluded when disabled");
                    AppSettings.Current.SearchMovies = true; AppSettings.Current.SearchSeries = false;
                    check(MediaSearch.Find(filterLibrary, "Shared").All(h => h.Media.Kind == "M"), "shows and episodes excluded when disabled");
                    AppSettings.Current.SearchMovies = false;
                    check(MediaSearch.Find(filterLibrary, "Shared").Count == 0, "both categories disabled returns no hits");
                } finally { AppSettings.Current = savedSearchSettings; }
                var savedHighlightSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { HighlightSearchWords = true };
                    var markHits = new[] {
                        new MediaHit { Group = "Movies", Rank = 3, Media = new Movie { Kind = "M", Title = "Labyrinth", Year = "1986" }, Display = "✓ Labyrinth (1986)" },
                        new MediaHit { Group = "Movies", Rank = 1, Media = new Movie { Kind = "M", Title = "The Labyrinth", Year = "2020" }, Display = "? The Labyrinth (2020)" }
                    };
                    using (var markPopup = new Notification("", markHits.Select(h => h.Display).ToArray(), "Labyrinth", null, markHits)) {
                        var box = markPopup.Controls.OfType<RichTextBox>().Single();
                        int exact = box.Text.IndexOf("Labyrinth", StringComparison.Ordinal), possible = box.Text.LastIndexOf("Labyrinth", StringComparison.Ordinal);
                        box.Select(exact, 9); check(box.SelectionBackColor == Color.White, "exact match stays unhighlighted");
                        box.Select(possible, 9); check(box.SelectionBackColor == Color.FromArgb(255, 238, 156), "possible match highlights search word");
                    }
                    AppSettings.Current.HighlightSearchWords = false;
                    check(!AppSettings.Parse(AppSettings.Current.Serialize()).HighlightSearchWords, "search highlight option persists");
                    using (var markPopup = new Notification("", markHits.Select(h => h.Display).ToArray(), "Labyrinth", null, markHits)) {
                        var box = markPopup.Controls.OfType<RichTextBox>().Single(); box.Select(box.Text.LastIndexOf("Labyrinth", StringComparison.Ordinal), 9);
                        check(box.SelectionBackColor == Color.White, "search highlight can be disabled");
                    }
                } finally { AppSettings.Current = savedHighlightSettings; }
                string hiddenDiagnostic = Path.Combine(Path.GetTempPath(), "MediaCheck-diagnostic-" + Guid.NewGuid().ToString("N") + ".txt");
                try {
                    Tray.WriteSelectionDiagnostic(hiddenDiagnostic, "First selection");
                    check((File.GetAttributes(hiddenDiagnostic) & FileAttributes.Hidden) != 0, "diagnostic file is hidden");
                    Tray.WriteSelectionDiagnostic(hiddenDiagnostic, "Next");
                    check((File.GetAttributes(hiddenDiagnostic) & FileAttributes.Hidden) != 0 && File.ReadAllText(hiddenDiagnostic).StartsWith("Selected: Next\r\n") && !File.ReadAllText(hiddenDiagnostic).Contains("First selection"), "hidden diagnostic remains writable and replaces previous selection");
                } finally { if (File.Exists(hiddenDiagnostic)) File.Delete(hiddenDiagnostic); }
                string probeLogPath = Path.Combine(Path.GetTempPath(), "MediaCheck-probelog-" + Guid.NewGuid().ToString("N") + ".txt");
                try {
                    for (int entry = 1; entry <= 103; entry++) Tray.AppendProbeLog(probeLogPath, "firefox", "attempt 0:\r\ncandidate 1: entry " + entry);
                    string probeText = File.ReadAllText(probeLogPath);
                    check((File.GetAttributes(probeLogPath) & FileAttributes.Hidden) != 0, "probe log is hidden");
                    check(Regex.Matches(probeText, @"(?m)^=== ").Count == 100, "probe log keeps exactly 100 entries");
                    check(!probeText.Contains("candidate 1: entry 3\r\n") && probeText.Contains("candidate 1: entry 4\r\n") && probeText.Contains("candidate 1: entry 103"), "probe log drops oldest entries first");
                } finally { if (File.Exists(probeLogPath)) File.Delete(probeLogPath); }
                check(Version == "1.0.23", "assembly version");
                var seriesPrefixHit = new MediaHit { Media = new Movie { Kind = "E", SeriesTitle = "The Office (US)", Title = "Das Boot" } };
                using (var seriesPrefixPopup = new Notification("Test", new[] { "  └─ The Office (US) · S09E06 · Das Boot · (2012)" }, "", null, new[] { seriesPrefixHit })) {
                    var prefixBox = seriesPrefixPopup.Controls.OfType<RichTextBox>().First();
                    prefixBox.Select(prefixBox.Text.IndexOf("The Office (US)", StringComparison.Ordinal), "The Office (US)".Length);
                    check(prefixBox.SelectionFont != null && prefixBox.SelectionFont.Bold, "standalone episode series prefix is bold");
                }
                using (var grouped = new Notification("Test", new[] { "Film (2020)", "Serie (2021)" }, "", new[] { "Movies", "Series" })) {
                    var body = grouped.Controls.OfType<RichTextBox>().Single();
                    check(body.Text == "Film (2020)\nSerie (2021)", "mixed categories have no headings or extra spacing");
                }
                // Independent of the language saved in a settings.ini next to the EXE.
                check(Texts.ForLanguage("Popup.NotFoundTitle", "en") == expectedTitle && Texts.ForLanguage("Popup.NotFoundTitle", "de") == "Nichts gefunden", "embedded default text");
                check(Texts.Get("Popup.NotFoundTitle") == Texts.ForLanguage("Popup.NotFoundTitle", AppSettings.Current.Language == "en" ? "en" : "de"), "active language text");
                using (var progressPopup = new Notification("Test", "Copying", false, true)) {
                    progressPopup.SetProgress(75, "Reading");
                    check(progressPopup.KeepOpen && progressPopup.Controls.Cast<Control>().Any(control => control.Text == "Reading"), "progress popup remains open with current phase");
                    progressPopup.SetProgress(100, "Ready");
                    check(progressPopup.Controls.Cast<Control>().Any(control => control.Text == "Ready"), "progress popup reaches completion phase");
                }
                string copySource = Path.GetTempFileName(), copyTarget = copySource + ".copy";
                try {
                    File.WriteAllBytes(copySource, new byte[2200000]);
                    long transferred = 0;
                    TinyCatalog.CopyStable(copySource, copyTarget, bytes => transferred += bytes);
                    check(transferred == 2200000 && new FileInfo(copyTarget).Length == transferred, "copy progress counts actual bytes");
                } finally { File.Delete(copySource); if (File.Exists(copyTarget)) File.Delete(copyTarget); }
                var specialLibrary = new[] {
                    new Movie { Kind = "S", Id = "s", Title = "Example Show", Year = "2020" },
                    new Movie { Kind = "E", Id = "special", Parent = "s", SeriesTitle = "Example Show", Title = "Special Feature", Year = "2020", Season = 0, Episode = 1 },
                    new Movie { Kind = "E", Id = "regular", Parent = "s", SeriesTitle = "Example Show", Title = "Regular Story", Year = "2020", Season = 1, Episode = 1 }
                };
                check(MediaSearch.Find(specialLibrary, "Special Feature").Count == 0, "special excluded from title search");
                check(MediaSearch.Find(specialLibrary, "Example Show S00E01").Any(hit => hit.Media.Id == "special"), "special available only through explicit episode search");
                check(MediaSearch.Find(specialLibrary, "Example Show").All(hit => hit.Media.Season != 0), "special excluded from series expansion");
                check(MediaSearch.Find(specialLibrary, "Example Show S01E01").Count == 2, "regular episode remains searchable");
                var defaultsCheck = new AppSettings();
                check(defaultsCheck.Language == "en" && defaultsCheck.PopupSeconds == 5 && defaultsCheck.FadePopups && defaultsCheck.PopupSounds && !defaultsCheck.ShowFileSize && defaultsCheck.ShowResolution && !defaultsCheck.ShowRuntime && defaultsCheck.ShowCodec && defaultsCheck.ShowSource && defaultsCheck.ImdbLinks, "requested factory defaults");
                using (var readOnlyPopup = new Notification("Test", new[] { "Example title (2020)" }, "")) {
                    var box = readOnlyPopup.Controls.OfType<RichTextBox>().Single(); int clicks = 0;
                    box.MouseClick += delegate { clicks++; };
                    var start = box.GetPositionFromCharIndex(1); start.Offset(1, 2);
                    var finish = box.GetPositionFromCharIndex(8); finish.Offset(1, 2);
                    IntPtr startParam = new IntPtr((start.Y << 16) | (start.X & 0xffff));
                    IntPtr finishParam = new IntPtr((finish.Y << 16) | (finish.X & 0xffff));
                    Native.SendMessage(box.Handle, 0x0201, new IntPtr(1), startParam);
                    Native.SendMessage(box.Handle, 0x0200, new IntPtr(1), finishParam);
                    Native.SendMessage(box.Handle, 0x0202, IntPtr.Zero, finishParam);
                    check(box.SelectionLength == 0, "dragging does not select result text");
                    check(clicks == 0, "drag does not activate title click");
                    Native.SendMessage(box.Handle, 0x0201, new IntPtr(1), startParam);
                    Native.SendMessage(box.Handle, 0x0202, IntPtr.Zero, startParam);
                    check(clicks == 1, "ordinary title clicks still delivered");
                }
                check(Catalog.Rank("Ge-\nsetz.der.Stras-\nse.Brooklyns.Finest.2009", new Movie { Title = "Gesetz der Strasse - Brooklyn's Finest", Year = "2009" }) == 3, "hyphenated multiline Brooklyn release title");
                check(Catalog.Rank("Ge-\r\nsetz.der.Stras-\r\nse.Brooklyns.Finest.2009.DUAL.COMPLETE.BLURAY.iNTERNAL-FiSSiON", new Movie { Title = "Gesetz der Strasse - Brooklyn's Finest", Year = "2009" }) == 3, "multiline full release with Windows newlines");
                check(Catalog.Rank("Truly\nNaked\n2026", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "normal newlines separate words");
                check(Catalog.Rank("Ge\u00ad\nsetz", new Movie { Title = "Gesetz", Year = "2009" }) == 3, "soft hyphen line wrap joined");
                var linkSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { ImdbLinks = false };
                    check(!AppSettings.Parse(AppSettings.Current.Serialize()).ImdbLinks, "IMDb link option persists");
                    var disabledHit = new MediaHit { Media = new Movie { Title = "Test IMDb", ImdbId = "tt0398913" } };
                    using (var disabledLinks = new Notification("Test", new[] { "Test IMDb (2022)" }, "", null, new[] { disabledHit })) {
                        var box = disabledLinks.Controls.OfType<RichTextBox>().Single();
                        box.Select(box.Text.IndexOf("Test IMDb", StringComparison.Ordinal), 9);
                        check(box.SelectionFont.Bold && !box.SelectionFont.Underline, "disabled IMDb links retain bold plain title");
                        var location = box.GetPositionFromCharIndex(0); location.Offset(1, 2);
                        check(disabledLinks.TitleUrlAt(location) == "", "disabled IMDb title is not clickable");
                    }
                } finally { AppSettings.Current = linkSettings; }
                check(Catalog.Rank("G O A T Bock auf grosse Spruenge 2026 German EAC3D DL 1080p Hybrid UHD BluRay DV HDR10P x265 - toto", new Movie { Title = "G.O.A.T.: Bock auf große Sprünge", Year = "2026" }) == 3, "GOAT hybrid release with EAC3D and HDR10P");
                check(Catalog.Rank("G O A T Bock auf grosse Spruenge 2026 German AC3 DL 1080p Web x265 - FuN", new Movie { Title = "G.O.A.T.: Bock auf große Sprünge", Year = "2026" }) == 3, "GOAT release with ss and umlaut spelling");
                check(Catalog.Rank("große Sprünge", new Movie { Title = "Grosse Spruenge", Year = "2026" }) == 3, "sharp s equivalence in both directions");
                check(Notification.HighlightWord("grosse", "große"), "sharp s equivalent highlighting");
                var sourceSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings();
                    check(MediaSearch.FormatSource("WEB_DL") == "Web-DL", "Web-DL source formatting");
                    check(MediaSearch.FormatSource("BLURAY") == "Blu-ray", "Blu-ray source formatting");
                    check(MediaSearch.FormatSource("VHS") == "VHS", "VHS source preserved");
                    var sourceMovie = new Movie { Codec = "H.265", MediaSource = "WEB_DL" };
                    check(MediaSearch.Details(sourceMovie) == " · H.265 · Web-DL", "source follows technical details");
                    AppSettings.Current.ShowSource = false;
                    check(MediaSearch.Details(sourceMovie) == " · H.265", "source can be hidden");
                    check(!AppSettings.Parse(AppSettings.Current.Serialize()).ShowSource, "source checkbox persists");
                    check(MediaSearch.FormatSource("UNKNOWN") == "", "unknown source omitted");
                } finally { AppSettings.Current = sourceSettings; }
                var sizeSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { Language = "de", ShowFileSize = true };
                    check(MediaSearch.FormatFileSize(4700000000L) == "4,7 GB", "German file size formatting");
                    check(MediaSearch.FormatFileSize(850000000L) == "0,85 GB", "sub gigabyte size remains GB in German");
                    AppSettings.Current.Language = "en";
                    check(MediaSearch.FormatFileSize(4700000000L) == "4.7 GB", "English file size formatting");
                    check(MediaSearch.FormatFileSize(850000000L) == "0.85 GB", "sub gigabyte size remains GB in English");
                    var sized = new Movie { Codec = "H.265", FileSize = 4700000000L };
                    check(MediaSearch.Details(sized) == " · H.265 · 4.7 GB", "file size follows codec");
                    AppSettings.Current.ShowFileSize = false;
                    check(MediaSearch.Details(sized) == " · H.265", "file size independently hidden");
                    check(!AppSettings.Parse(AppSettings.Current.Serialize()).ShowFileSize, "file size option persists");
                    check(MediaSearch.FormatFileSize(0) == "", "missing file size omitted");
                } finally { AppSettings.Current = sizeSettings; }
                using (var markers = new Notification("Test", new[] { "✓ Film (2020)", "? Film zwei (2021)" }, "")) {
                    var box = markers.Controls.OfType<RichTextBox>().Single();
                    box.Select(0, 1);
                    check(box.SelectionColor == Color.FromArgb(22, 166, 106), "exact row check is green");
                    box.Select(box.Text.IndexOf('?'), 1);
                    check(box.SelectionColor == Color.FromArgb(190, 45, 45), "possible row question mark is red");
                    check(box.GetPositionFromCharIndex(box.Text.IndexOf("Film (2020)", StringComparison.Ordinal)).X == box.GetPositionFromCharIndex(box.Text.IndexOf("Film zwei", StringComparison.Ordinal)).X, "exact and possible title edges align");
                }
                check(MediaSearch.Find(new[] { new Movie { Title = "Test Film", Year = "2020" } }, "Test Film").Single().Display.StartsWith("✓ "), "exact movie row has check prefix");
                check(MediaSearch.Find(new[] { new Movie { Title = "Test Film", Year = "2020" } }, "Film").Single().Display.StartsWith("? "), "possible movie row has question prefix");
                check(Catalog.Rank("Stichtag Schluss mit gemuetlich 2010 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Stichtag", Year = "2010" }) == 1, "release subtitle missing in database is possible match");
                check(Catalog.Rank("Resident Evil 2 2004 German 1080p x265 - Test", new Movie { Title = "Resident Evil", Year = "2002" }) == 0, "subtitle fallback cannot ignore sequel number");
                check(Catalog.Rank("The Long Story 2020 German 1080p x265 - Test", new Movie { Title = "The", Year = "2020" }) == 0, "short generic database title not used for subtitle fallback");
                check(Catalog.Rank("he Cage Die letzten Ueberlebenden 2017 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "The Cage - Die letzten Überlebenden", Year = "2017" }) == 1, "two-letter initial fragment with matching release year");
                check(Catalog.Rank("he Cage Die letzten Ueberlebenden 2016 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "The Cage - Die letzten Überlebenden", Year = "2017" }) == 1, "two-letter release fragment ignores year mismatch");
                check(Catalog.Rank("he", new Movie { Title = "The Cage", Year = "2017" }) == 0, "isolated two-letter fragments remain excluded");
                check(Catalog.Rank("illion 2025 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Pillion", Year = "2025" }) == 1, "single truncated release title with matching year");
                check(Catalog.Rank("illion 2024 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Pillion", Year = "2025" }) == 1, "truncated release title ignores year mismatch");
                check(Catalog.Rank("Blood Simple 1984 MULTI COMPLETE UHD BLURAY-FULLBRUTALiTY", new Movie { Title = "Blood Simple", Year = "1984" }) == 3, "complete disc release without codec");
                check(Catalog.Rank("Insomnia 1997 MULTI COMPLETE UHD BLURAY INTERNAL-SharpHD", new Movie { Title = "Insomnia", Year = "1997" }) == 3, "internal group after disc source");
                check(Catalog.Rank("Inside Llewyn Davis 2013 2160p GBR UHD Blu-ray DV HDR HEVC TrueHD 7 1 Atmos-BlocHEAD", new Movie { Title = "Inside Llewyn Davis", Year = "2013" }) == 3, "hyphenated Blu-ray with country and audio metadata");
                check(Catalog.Rank("Christiane F 1981 2160p USA UHD Blu-ray SDR HEVC DTS-HD MA 5 1-TMT", new Movie { Title = "Christiane F", Year = "1981" }) == 3, "USA disc release with split audio notation");
                check(Catalog.Rank("[Action] Red Heat 1988 REMASTERED German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Red Heat", Year = "1988" }) == 3, "genre and remastered release tags");
                check(Catalog.Rank("[Abenteuer] Die Bestien aus dem Weltenraum 1957 UNCUT COLOR German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Die Bestien aus dem Weltenraum", Year = "1957" }) == 3, "uncut color release tags");
                check(Catalog.Rank("Ghost Cat Anzu 2024 German DL ANiME EAC3 1080p WEB H265 - ViDEOTHEK", new Movie { Title = "Ghost Cat Anzu", Year = "2024" }) == 3, "anime and h265 release tags");
                check(Catalog.Rank("[Comedy] Der Pauker kanns nicht lassen 1963 German AC3D 1080p BluRay x265 - FuN", new Movie { Title = "Der Pauker kanns nicht lassen", Year = "1963" }) == 3, "AC3D audio release tag");
                check(Catalog.Rank("[REC] 2007 German 1080p x265 - Test", new Movie { Title = "[REC]", Year = "2007" }) == 3, "bracketed real title preserved in release");
                check(Catalog.Rank("[Komödie] Bitteres Fest 2026 German WEBRip 1080p x265 AAC - 2BA", new Movie { Title = "Bitteres Fest", Year = "2026" }) == 3, "German umlaut genre prefix");
                check(Catalog.Rank("Shadow 2018 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Shadow", Year = "2018" }) == 3, "release group after codec ignored");
                check(Catalog.Rank("Bitteres Fest 2026 German WEBRip 1080p x265 AAC - 2BA", new Movie { Title = "Bitteres Fest", Year = "2026" }) == 3, "audio tag and group after codec ignored");
                check(Catalog.Rank("Vaiana 2026 German DL 1080p UHD BluRay EAC3 DV HDR10Plus x265 - RocketHD", new Movie { Title = "Vaiana", Year = "2026" }) == 3, "UHD release metadata ignored");
                check(Catalog.Rank("Space Jam 2 2021 German AC3 DL 1080p WebHD x265 - FuN", new Movie { Title = "Space Jam 2", Year = "2021" }) == 3, "title sequel number retained with release group");
                check(Catalog.Rank("Truly.Naked.2026", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "trailing matching release year");
                check(Catalog.Rank("Truly.Naked.2026.", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "final dot after release year ignored");
                check(Catalog.Rank("Truly Naked 2026 German AC3 DL HDR 1080p BluRay x265", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "release metadata suffix ignored");
                check(Catalog.Rank("Truly.Naked.2026.German.AC3.DL.HDR.1080p.BluRay.x264.", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "dotted release metadata ignored");
                check(Catalog.Rank("2001 Maniacs 2005 DVD XviD", new Movie { Title = "2001 Maniacs", Year = "2005" }) == 3, "release cleanup preserves title number");
                check(Catalog.Rank("German", new Movie { Title = "German", Year = "2020" }) == 3, "standalone title is not stripped");
                check(Catalog.Rank("The German Doctor 2013 BluRay x265", new Movie { Title = "The German Doctor", Year = "2013" }) == 3, "release word inside title preserved");
                check(Catalog.Rank("Truly.Naked.2025", new Movie { Title = "Truly Naked", Year = "2026" }) == 3, "exact title ignores release year mismatch");
                check(Catalog.Rank("Happy Times Ein blutiges Fest 2019 German AC3 DL 1080p BluRay x265 - FuN", new Movie { Title = "Happy Times - Ein blutiges Fest", Year = "2021" }) == 3, "exact Happy Times title ignores release year mismatch");
                check(Catalog.Rank("2001: Odyssee im Weltraum", new Movie { Title = "2001: Odyssee im Weltraum", Year = "1968" }) == 3, "leading title number retained");
                check(Catalog.Rank("2001.Maniacs.2005", new Movie { Title = "2001 Maniacs", Year = "2005" }) == 3, "title number retained alongside release year");
                check(Catalog.Rank("1984", new Movie { Title = "1984", Year = "1984" }) == 3, "numeric-only title retained");
                check(Catalog.Rank("1984.1984", new Movie { Title = "1984", Year = "1984" }) == 3, "numeric title plus release year");
                check(Catalog.Rank("Blade.Runner.2049", new Movie { Title = "Blade Runner 2049", Year = "2017" }) == 3, "trailing title number retained");
                check(Catalog.Rank("Verschwoerung", new Movie { Title = "Verschwörung", Year = "2018" }) == 3, "oe equals umlaut o");
                check(Catalog.Rank("Verschwörung", new Movie { Title = "Verschwoerung", Year = "2018" }) == 3, "umlaut equivalence works in reverse");
                check(Catalog.Rank("Maedchen", new Movie { Title = "Mädchen", Year = "2018" }) == 3, "ae equals umlaut a");
                check(Catalog.Rank("UEBER", new Movie { Title = "Über", Year = "2018" }) == 3, "ue equals uppercase umlaut u");
                check(Catalog.Rank("Die Verschwoerung", new Movie { Title = "XIII - Die Verschwörung", Year = "2008" }) == 1, "umlauts in consecutive phrase");
                check(Notification.HighlightWord("Verschwoerung", "Verschwörung"), "highlight equivalent umlaut spelling");
                var imdbMovie = new Movie { Title = "Test IMDb", Year = "2022", ImdbId = "tt0398913" };
                var imdbHit = MediaSearch.Find(new[] { imdbMovie }, "Test IMDb").Single();
                check(imdbHit.ImdbUrl == "https://www.imdb.com/title/tt0398913/", "IMDb URL from stored ID");
                check(new MediaHit { Media = new Movie { ImdbId = "https://example.com" } }.ImdbUrl == "", "invalid IMDb ID cannot open arbitrary URL");
                check(new MediaHit { Media = new Movie() }.ImdbUrl == "", "missing IMDb ID remains plain text");
                bool savedImdbLinks = AppSettings.Current.ImdbLinks;
                AppSettings.Current.ImdbLinks = true;
                using (var linkedPopup = new Notification("Test", new[] { imdbHit.Display }, "", null, new[] { imdbHit })) {
                    var box = linkedPopup.Controls.OfType<RichTextBox>().Single();
                    int start = box.Text.IndexOf(imdbMovie.Title, StringComparison.Ordinal);
                    box.Select(start, imdbMovie.Title.Length);
                    check(box.SelectionFont != null && box.SelectionFont.Underline, "IMDb title is underlined");
                    Point titlePoint = box.GetPositionFromCharIndex(start); titlePoint.Offset(1, 2);
                    check(linkedPopup.TitleUrlAt(titlePoint) == imdbHit.ImdbUrl, "click on title resolves correct IMDb URL");
                    Point yearPoint = box.GetPositionFromCharIndex(box.Text.IndexOf("(2022)", StringComparison.Ordinal)); yearPoint.Offset(1, 2);
                    check(linkedPopup.TitleUrlAt(yearPoint) == "", "year is not part of clickable title");
                }
                check(Catalog.Rank("omb Raider", new Movie { Title = "Tomb Raider", Year = "2018" }) == 1, "truncated first word in phrase is a possible match");
                check(Catalog.Rank("omb Raider", new Movie { Title = "Lara Croft: Tomb Raider", Year = "2001" }) == 1, "truncated phrase inside longer title");
                check(Catalog.Rank("omb Something Raider", new Movie { Title = "Tomb Raider", Year = "2018" }) == 0, "truncated phrase still requires consecutive words");
                check(Catalog.Rank("Ausbruch Mond", new Movie { Title = "Aufbruch Mond", Year = "2018" }) == 0, "truncated matching does not replace letters");
                var detailSettings = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings();
                    AppSettings.Current.ShowRuntime = true;
                    var detailMovie = new Movie { Title = "Test", Year = "2022", Resolution = "1080p", Runtime = "1:40", Codec = "H.265" };
                    check(MediaSearch.Details(detailMovie) == " · 1080p · H.265 · 1h 40m", "technical details in requested order");
                    AppSettings.Current.ShowResolution = false;
                    check(MediaSearch.Details(detailMovie) == " · H.265 · 1h 40m", "resolution independently hidden");
                    AppSettings.Current.ShowRuntime = false;
                    check(MediaSearch.Details(detailMovie) == " · H.265", "runtime independently hidden");
                    AppSettings.Current.ShowCodec = false;
                    check(MediaSearch.Details(detailMovie) == "", "all details can be hidden without separators");
                    var restored = AppSettings.Parse(AppSettings.Current.Serialize());
                    check(!restored.ShowResolution && !restored.ShowRuntime && !restored.ShowCodec, "detail settings persist");
                    check(MediaSearch.Details(new Movie()) == "", "missing metadata omitted");
                    AppSettings.Current = new AppSettings();
                    check(MediaSearch.Find(new[] { detailMovie }, "Test").Single().Display.EndsWith("(2022) · 1080p · H.265"), "film row contains technical details");
                    using (var detailPopup = new Notification("Test", new[] { "Test (2022) · 1080p · 1:40 · H.265" }, "")) {
                        var box = detailPopup.Controls.OfType<RichTextBox>().Single();
                        box.Select(box.Text.IndexOf("(2022)"), 6);
                        check(box.SelectionFont.Bold && box.SelectionColor == Color.FromArgb(185, 85, 15), "year retains styling before metadata");
                        box.Select(box.Text.IndexOf("1080p", StringComparison.Ordinal), 5);
                        check(box.SelectionColor == Color.FromArgb(34, 83, 180), "resolution is blue");
                        box.Select(box.Text.IndexOf("1:40", StringComparison.Ordinal), 4);
                        check(box.SelectionColor == Color.FromArgb(34, 83, 180), "runtime is blue");
                        box.Select(box.Text.IndexOf("H.265", StringComparison.Ordinal), 5);
                        check(box.SelectionColor == Color.FromArgb(34, 83, 180), "codec is blue");
                        box.Select(box.Text.IndexOf('·'), 1);
                        check(box.SelectionColor == box.ForeColor, "metadata separator retains neutral color");
                    }
                } finally { AppSettings.Current = detailSettings; }
                check(Catalog.Rank("DOA Dead or Alive", new Movie { Title = "DOA: Dead or Alive", Year = "2006" }) == 3, "colon ignored for exact title");
                check(Catalog.Rank("DOA: Dead, or - Alive", new Movie { Title = "DOA Dead or Alive", Year = "2006" }) == 3, "punctuation ignored in selection");
                check(Catalog.Rank("Ausbruch", new Movie { Title = "Aufbruch", Year = "2018" }) == 0, "punctuation normalization does not correct spelling");
                check(Catalog.Rank("\u200eAlone in the Dark\u200f", new Movie { Title = "Alone in the Dark", Year = "2005" }) == 3, "invisible direction marks do not change exact match");
                check(Catalog.Rank("Alone in the Da\u200brk", new Movie { Title = "Alone in the Dark", Year = "2005" }) == 3, "invisible formatting does not split title words");
                using (var possible = new Notification("Possible matches", new[] { "The Fighter (2010)" }, "Fighter")) {
                    check(possible.Controls[0] is PictureBox && ((PictureBox)possible.Controls[0]).Image != null, "possible result popup uses app icon");
                }
                using (var exact = new Notification("Title already available", new[] { "Fighter (2010)" }, "")) {
                    check(exact.Controls[0] is PictureBox && ((PictureBox)exact.Controls[0]).Image != null, "exact result popup uses app icon");
                }
                var residentHits = MediaSearch.Find(new[] {
                    new Movie { Title = "Resident Evil: Death Island", Year = "2023" },
                    new Movie { Title = "Resident Evil", Year = "2002" },
                    new Movie { Title = "Resident Evil: Apocalypse", Year = "2004" }
                }, "Resident Evil");
                check(residentHits.Count == 3 && residentHits[0].Rank == 3 && residentHits[0].Display.Contains("2002"), "exact title precedes newer partial matches");
                check(residentHits[1].Display.Contains("2004") && residentHits[2].Display.Contains("2023"), "partial matches use default alphabetic ordering");
                using (var singleCategory = new Notification("Test", new[] { "Film (2020)", "Film zwei (2019)" }, "", new[] { "Movies", "Movies" })) {
                    check(singleCategory.Controls.OfType<RichTextBox>().Single().Text == "Film (2020)\nFilm zwei (2019)", "single category has no heading");
                }
                Console.WriteLine("PASS: Alle Prüfungen bestanden; MediaCheck " + Version); return 0;
            } catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); return 1; }
        }
    }
}
