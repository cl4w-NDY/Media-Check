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
    internal sealed class Movie {
        public string Title, Year;
        public string Resolution = "", Runtime = "", Codec = "";
        public string ImdbId = "";
        public long FileSize;
        public string MediaSource = "";
        public string Kind = "M", Id, Parent, SeriesTitle;
        public int Season = -1, Episode = -1;
        public int MissingEpisodeCount = -1;
        public string SeasonStats = "";
        public string EndYear = "";
        // Folder in tinyMM for this movie, series or season; empty when unknown. Only read when the folder link is used.
        public string Folder = "";
        public string DisplayYear { get { return Kind == "S" && Regex.IsMatch(EndYear ?? "", @"\A\d{4}\z") && String.CompareOrdinal(EndYear, Year) >= 0 && EndYear != Year ? Year + "–" + EndYear : Year; } }
        internal Catalog.SearchText SearchTitle;
    }
    internal static class Catalog {
        internal static int YearKey(string year) {
            int parsed;
            return year != null && year.Length == 4 && Int32.TryParse(year, out parsed) && parsed >= 1000 && parsed <= 9999 ? parsed : -1;
        }
        public static string Normalize(string value) {
            string text = Regex.Replace(UnwrapSelection(value).Normalize(NormalizationForm.FormKC), @"\p{Cf}", "");
            text = Regex.Replace(text, @"(?<=\p{L})['’‘ʼ](?=\p{L})", "");
            text = text.Replace("ß", "ss").Replace("ẞ", "SS").ToUpperInvariant().Replace("Ä", "AE").Replace("Ö", "OE").Replace("Ü", "UE");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }
        static string Words(string value) { return Regex.Replace(Normalize(value), @"[^\p{L}\p{N}]+", " ").Trim(); }
        internal static string UnwrapSelection(string value) {
            string text = Regex.Replace(value, @"(?<=\p{L})[-\u00AD][ \t]*(?:\r\n|\r|\n)[ \t]*(?=\p{L})", "");
            return Regex.Replace(text, @"[\r\n]+", " ");
        }
        static readonly HashSet<string> releaseTags = new HashSet<string>(new[] {
            "AC3", "AC3D", "EAC3", "EAC3D", "DDP", "DTS", "DTSD", "DTSHD", "TRUEHD", "ATMOS", "AAC", "FLAC", "MP3", "OPUS",
            "DL", "ML", "DUAL", "MULTI", "HDR", "HDR10", "HDR10PLUS", "HDR10P", "HYBRID", "SDR", "DV", "DOVI",
            "BLURAY", "BDRIP", "BRRIP", "BDREMUX", "REMUX", "DVD", "DVDRIP", "DVDR", "HDTV",
            "WEB", "WEBHD", "WEBDL", "WEBRIP", "UHD", "X265", "X264", "H265", "H264", "HEVC", "AVC", "AV1", "DIVX", "XVID",
            "GERMAN", "DEUTSCH", "ENGLISH", "ENG", "GER", "DUBBED", "SUBBED", "REPACK", "PROPER", "MKV", "MP4", "AVI",
            "UNCUT", "UNRATED", "EXTENDED", "DIRECTORS", "THEATRICAL", "IMAX", "RESTORED", "REMASTERED", "REMASTER", "COLOR", "ANIME", "RERIP", "COMPLETE", "INTERNAL", "USA", "GBR"
        }, StringComparer.Ordinal);
        internal static string ReleaseTitle(string value) {
            value = UnwrapSelection(value);
            value = Regex.Replace(value, @"\A\s*(?:\[(?:Action|Adventure|Abenteuer|Animation|Anime|Comedy|Komödie|Komoedie|Drama|Horror|Thriller|Krimi|Crime|Mystery|Fantasy|Sci-Fi|Science Fiction|Romance|Romanze|Dokumentation|Doku|Western)\]\s*)+", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            value = Regex.Replace(value, @"\bBlu[\s.-]+ray\b", "BluRay", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var source = Regex.Match(value, @"(?<![\p{L}\p{N}])(?:bluray|bdrip|brrip|bdremux|dvd|dvdrip)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (source.Success && Regex.IsMatch(value.Substring(0, source.Index), @"(?<!\d)(?:19|20)\d{2}(?!\d)"))
                value = value.Substring(0, source.Index + source.Length);
            // Codec names with or without a dot ("x265", "H.265") mark the start of the technical part.
            var codec = Regex.Match(value, @"(?<![\p{L}\p{N}])(?:[xh]\.?26[45]|hevc|avc|av1|divx|xvid)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (codec.Success) {
                string prefix = value.Substring(0, codec.Index);
                // Only treat a codec as a release marker when technical metadata or a release year precedes it.
                bool releaseContext = Regex.IsMatch(prefix, @"(?<!\d)(?:19|20)\d{2}(?!\d)") ||
                    Words(prefix).Split(' ').Any(word => releaseTags.Contains(word) || Regex.IsMatch(word, @"\A(?:480|576|720|1080|1440|2160|4320)[PI]\z"));
                // Everything from the codec on is technical detail and is cut away.
                if (releaseContext) value = value.Substring(0, codec.Index);
            }
            string[] words = Words(value).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int end = words.Length;
            while (end > 1 && (releaseTags.Contains(words[end - 1]) || (words[end - 1] == "US" && words.Take(end - 1).Any(word => Regex.IsMatch(word, @"\A(?:19|20)\d{2}\z"))) || Regex.IsMatch(words[end - 1], @"\A(?:480|576|720|1080|1440|2160|4320)[PI]\z") || words[end - 1] == "4K" || words[end - 1] == "8K")) end--;
            return end == words.Length ? value : String.Join(" ", words.Take(end));
        }
        internal sealed class SearchText {
            internal readonly string Raw, Normalized, Words;
            internal readonly string[] Terms, Numbers;
            internal SearchText(string text) {
                Raw = text; Normalized = Normalize(text);
                Words = Regex.Replace(Normalized, @"[^\p{L}\p{N}]+", " ").Trim();
                Terms = Words.Split(' ');
                Numbers = Regex.Matches(Words, @"\d+").Cast<Match>().Select(m => m.Value).ToArray();
            }
        }
        internal sealed class Query {
            internal readonly SearchText Text;
            internal readonly Query Cleaned, WithoutYear;
            internal readonly string Year;
            internal Query(string selected) {
                selected = UnwrapSelection(selected);
                Text = new SearchText(selected);
                string cleaned = ReleaseTitle(selected);
                if (cleaned != selected) { Cleaned = new Query(cleaned); return; }
                var release = Regex.Match(selected.Normalize(NormalizationForm.FormKC).Trim(), @"^(?<title>.+?)[\s\p{P}]+(?<year>(?:19|20)\d{2})[\s\p{P}]*$");
                if (release.Success) {
                    string withoutYear = release.Groups["title"].Value.Trim();
                    if (withoutYear.Length > 0) { Year = release.Groups["year"].Value; WithoutYear = new Query(withoutYear); }
                }
            }
        }
        internal static Query Prepare(string selected) { return new Query(selected); }
        internal static void PrepareTitle(Movie movie) {
            if (movie.SearchTitle == null || movie.SearchTitle.Raw != movie.Title) movie.SearchTitle = new SearchText(movie.Title);
        }
        public static int Rank(string selected, Movie movie) { return Rank(Prepare(selected), movie); }
        internal static int Rank(Query query, Movie movie, bool releaseFragment = false) {
            PrepareTitle(movie);
            var title = movie.SearchTitle;
            string a = query.Text.Normalized, b = title.Normalized;
            if (a == b || (movie.Year.Length == 4 && a == b + " (" + movie.Year + ")")) return 3;
            string x = query.Text.Words, y = title.Words;
            if (x.Length == 0 || y.Length == 0) return 0;
            if (x == y) return 3;
            if (query.Cleaned != null) return Rank(query.Cleaned, movie, releaseFragment);
            if (query.WithoutYear != null) {
                int titleMatch = Rank(query.WithoutYear, movie, true);
                // A year in the selection must roughly agree with the library entry: release and library years may differ by a few
                // years (known cases: 2019 release vs 2021 entry), further apart the title alone is only a possible match.
                const int ReleaseYearTolerance = 3;
                if (titleMatch > 0 && query.Year != null && YearKey(movie.Year) > 0 && Math.Abs(YearKey(movie.Year) - YearKey(query.Year)) > ReleaseYearTolerance) titleMatch = Math.Min(titleMatch, 1);
                if (titleMatch > 0) return titleMatch;
            }
            // Short titles and franchise numbers must not match loosely.
            // Text fragments may omit title numbers; explicit conflicting numbers are rejected.
            if (query.Text.Numbers.Length > 0 && !query.Text.Numbers.SequenceEqual(title.Numbers)) return 0;
            // Release names can append a subtitle that tinyMM does not store.
            if (releaseFragment && y.Length >= 6 && x.StartsWith(y + " ", StringComparison.Ordinal)) return 1;
            string[] terms = query.Text.Terms;
            string[] titleWords = title.Terms;
            // A query must occupy consecutive words, in the original order, without omissions.
            if (x.Length < 3) return 0;
            for (int start = 0; start <= titleWords.Length - terms.Length; start++) {
                bool matches = true;
                for (int index = 0; index < terms.Length; index++) {
                    string term = terms[index], word = titleWords[start + index];
                    bool prefix = index == terms.Length - 1 && term.Length >= 5 && word.StartsWith(term, StringComparison.Ordinal);
                    int minimumSuffix = releaseFragment && terms.Length > 1 ? 2 : 3;
                    // A single-word ending may only match at the start of the title ("Fallen Angel" for "Allen", not "America Has Fallen").
                    // Multi-word phrases keep matching a truncated first word anywhere ("omb Raider" in "Lara Croft: Tomb Raider").
                    bool suffix = (terms.Length > 1 || releaseFragment) && index == 0 && (terms.Length > 1 || start == 0) && term.Length >= minimumSuffix && word.EndsWith(term, StringComparison.Ordinal);
                    if (term != word && !prefix && !suffix) { matches = false; break; }
                }
                if (matches) return 1;
            }
            return 0;
        }
    }
    internal static class Native {
        internal delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
        internal delegate void EventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct MouseData { public Point Point; public uint Data, Flags, Time; public UIntPtr Extra; }
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] internal static extern IntPtr SetWindowsHookEx(int type, MouseProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("kernel32.dll", CharSet=CharSet.Auto)] internal static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, EventProc callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
        internal static bool BrowserName(string name) {
            return String.Equals(name, "firefox", StringComparison.OrdinalIgnoreCase) || String.Equals(name, "msedge", StringComparison.OrdinalIgnoreCase);
        }
        internal static string ProcessName(int pid) {
            try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; } catch { return ""; }
        }
        internal static bool SupportedBrowser(IntPtr hwnd) {
            uint pid; GetWindowThreadProcessId(hwnd, out pid); return BrowserName(ProcessName((int)pid));
        }
    }
    internal sealed class Tray : ApplicationContext {
        readonly NotifyIcon icon;
        readonly Icon appIcon;
        System.Media.SoundPlayer popupSound;
        System.Media.SoundPlayer startupSound;
        Notification notification;
        Func<Notification> popupPreviewFactory;
        bool settingsOpen;
        readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer { Interval = 180 };
        readonly System.Windows.Forms.Timer startup = new System.Windows.Forms.Timer { Interval = 150 };
        readonly Control dispatch = new Control();
        readonly MouseSelectionWatcher mouseWatcher;
        readonly InstanceControl instanceControl;
        readonly Native.EventProc eventCallback;
        IntPtr eventHook;
        bool busy, loading, closed, automatic = true;
        bool restarting;
        bool exitAfterNotice;
        string lastPopup = "";
        LibraryState library;
        int dataRevision;
        int selectionRevision;
        DateTime lastPopupTime, stamp;
        List<Movie> movies = new List<Movie>();
        internal bool DataReady { get { return library != null; } }
        public Tray() {
            using (var stream = typeof(Tray).Assembly.GetManifestResourceStream("MediaCheck.ico"))
            using (var embeddedIcon = new Icon(stream)) appIcon = (Icon)embeddedIcon.Clone();
            string tooltip = Texts.Get("Application.Tooltip", "version", Program.Version);
            icon = new NotifyIcon { Icon = appIcon, Text = tooltip.Substring(0, Math.Min(63, tooltip.Length)), Visible = true };
            var menu = new ContextMenuStrip();
            var auto = new ToolStripMenuItem(Texts.Get("Menu.Automatic")) { Checked = true, CheckOnClick = true };
            auto.CheckedChanged += delegate { automatic = auto.Checked; if (!automatic) debounce.Stop(); };
            menu.Items.Add(auto);

            menu.Items.Add(Texts.Get("Menu.Settings"), null, async delegate { await Settings(); });
            Notification.SettingsRequested = async delegate { await Settings(); };
            menu.Items.Add(Texts.Get("Menu.Exit"), null, delegate { ExitThread(); }); icon.ContextMenuStrip = menu;
            icon.DoubleClick += async delegate { await Settings(); };
            debounce.Tick += async delegate { debounce.Stop(); await Check(); };
            eventCallback = delegate(IntPtr h, uint e, IntPtr w, int o, int c, uint t, uint ms) { if (automatic && Native.SupportedBrowser(Native.GetForegroundWindow())) Schedule(); };
            var dispatchHandle = dispatch.Handle;
            instanceControl = new InstanceControl(dispatch, () => !closed && !exitAfterNotice && !loading && !startup.Enabled && !restarting, Restart);
            mouseWatcher = new MouseSelectionWatcher(dispatch, delegate { if (automatic) Schedule(); });
            eventHook = Native.SetWinEventHook(0x8014, 0x8014, IntPtr.Zero, eventCallback, 0, 0, 2);
            // Show exactly one startup notification after the application message loop starts.
            startup.Tick += async delegate {
                startup.Stop();
                if (!AppSettings.ValidDirectory(AppSettings.Current.TinyDirectory)) {
                    if (TinyCatalog.IsTinyManagerRunning()) { ShowLockedAndExit(); return; }
                    using (var setup = new SettingsDialog(true)) {
                        if (setup.ShowDialog() != DialogResult.OK || setup.Saved == null || !AppSettings.ValidDirectory(setup.Saved.TinyDirectory)) { ExitThread(); return; }
                        AppSettings.Current = setup.Saved;
                        UpdateInterfaceLanguage();
                    }
                }
                await RefreshData(true);
            };
            startup.Start();
        }
        internal static string ListDate(DateTime modifiedUtc) {
            return modifiedUtc == DateTime.MinValue ? "—" : modifiedUtc.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        }
        string status = Texts.Get("Status.Ready");
        void Popup(string title, string text, bool hit = false, bool error = false) {
            popupPreviewFactory = null;
            if (notification != null) notification.Dispose();
            notification = new Notification(title, text, hit);
            notification.IsError = error;
            notification.Show();
        }
        void SystemPopup(string title, string text, bool initial = false, bool error = false) {
            popupPreviewFactory = null;
            if (notification != null) notification.Dispose();
            notification = new Notification(title, text, false, true);
            notification.IsError = error;
            notification.ForceFade = initial;
            notification.Show();
        }
        internal void ShowLockedAndExit() {
            if (exitAfterNotice || closed) return;
            exitAfterNotice = true; automatic = false; debounce.Stop(); library = null;
            if (notification != null) notification.Dispose();
            notification = new Notification(Texts.Get("Application.Name"), Texts.LockedMessage(AppSettings.HasSettingsFile), false, true);
            notification.IsError = true;
            notification.ExtendDatabaseLockNotice();
            notification.ForceFade = true;
            notification.FormClosed += delegate {
                if (!closed && !dispatch.IsDisposed) dispatch.BeginInvoke((Action)delegate { if (!closed) ExitThread(); });
            };
            notification.Show();
        }
        void Restart() {
            if (closed || loading || restarting) return;
            restarting = true;
            try {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--wait-for-exit " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });
                ExitThread();
            } catch { restarting = false; SystemPopup(Texts.Get("Application.Name"), Texts.Get("Instance.Failed"), false, true); }
        }
        Task Settings() {
            if (exitAfterNotice || settingsOpen) return Task.FromResult(0);
            if (loading || startup.Enabled) { SystemPopup(Texts.Get("Menu.Settings"), Texts.Get("Settings.Busy")); return Task.FromResult(0); }
            bool live = notification != null && !notification.IsDisposed && notification.Visible;
            int previewOpacity = AppSettings.Current.PopupOpacity;
            settingsOpen = true;
            try {
                using (var dialog = new SettingsDialog()) {
                    Action<AppSettings> renderPreview = delegate(AppSettings draft) {
                        if (!live || notification == null || notification.IsDisposed) return;
                        var current = AppSettings.Current;
                        try {
                            AppSettings.Current = draft;
                            if (popupPreviewFactory != null) {
                                using (var template = popupPreviewFactory()) notification.UpdatePreviewContent(template);
                                notification.BeginSettingsPreview(previewOpacity);
                            } else notification.BeginSettingsPreview(previewOpacity);
                        } finally { AppSettings.Current = current; }
                    };
                    if (live) {
                        notification.BeginSettingsPreview(previewOpacity);
                        dialog.TopMost = true;
                        dialog.Shown += delegate {
                            if (notification != null && !notification.IsDisposed) notification.EnableSettingsInteraction();
                        };
                        dialog.PreviewSettings = renderPreview;
                        dialog.PreviewOpacityChanged = delegate(int value) { previewOpacity = value; };
                    }
                    dialog.ApplySettings = async delegate(AppSettings settings) {
                        await ApplySavedSettings(settings);
                        renderPreview(settings);
                    };
                    dialog.RefreshDatabase = async delegate { await RefreshData(false); };
                    try { dialog.ShowDialog(dispatch); }
                    finally {
                        if (live && notification != null && !notification.IsDisposed) {
                            renderPreview(AppSettings.Current);
                            notification.EndSettingsPreview();
                        }
                    }
                }
            } finally { settingsOpen = false; }
            return Task.FromResult(0);
        }
        async Task ApplySavedSettings(AppSettings settings) {
                bool changedSource = !String.Equals(AppSettings.Current.TinyDirectory, settings.TinyDirectory, StringComparison.OrdinalIgnoreCase);
                AppSettings.Current = settings;
                dataRevision++;
                UpdateInterfaceLanguage();
                lastPopup = "";
                if (changedSource) { library = null; movies = new List<Movie>(); await RefreshData(false); }
                else if (!settingsOpen || notification == null || notification.IsDisposed) SystemPopup("", Texts.Get("Settings.Applied"));
        }
        void UpdateInterfaceLanguage() {
                string[] keys = { "Menu.Automatic", "Menu.Settings", "Menu.Exit" };
                for (int index = 0; index < keys.Length; index++) icon.ContextMenuStrip.Items[index].Text = Texts.Get(keys[index]);
                string tooltip = Texts.Get("Application.Tooltip", "version", Program.Version);
                icon.Text = tooltip.Substring(0, Math.Min(63, tooltip.Length));
                status = Texts.Get("Status.Ready");
        }
        async Task RefreshData(bool initial) {
            if (loading || closed || exitAfterNotice) return;
            loading = true;
            if (!initial) SystemPopup(Texts.Get("Library.LoadingTitle"), Texts.Get("Library.LoadingBody"));
            Notification copyNotice = null;
            Action<int, string> reportProgress = delegate(int percent, string phase) {
                if (dispatch.IsDisposed) return;
                try { dispatch.BeginInvoke((Action)delegate {
                    if (!closed && copyNotice != null && !copyNotice.IsDisposed && notification == copyNotice)
                        copyNotice.SetProgress(percent, Texts.Get("Progress." + phase));
                }); } catch (InvalidOperationException) { }
            };
            try {
                var loaded = await Task.Run(() => {
                    var refreshed = initial && AppSettings.Current.DatabaseUpdate != "startup" ? TinyCatalog.LoadLocal() : TinyCatalog.Refresh(delegate {
                    if (dispatch.IsDisposed) return;
                    dispatch.Invoke((Action)delegate {
                        if (closed) return;
                        SystemPopup(Texts.Get("Library.CopyingTitle"), Texts.Get("Library.CopyingBody"));
                        copyNotice = notification;
                        notification.KeepOpen = true;
                        notification.UpdateLifetime();
                        notification.SetProgress(0, Texts.Get("Progress.Copying"));
                    });
                    }, reportProgress);
                    foreach (var item in refreshed.Items) Catalog.PrepareTitle(item);
                    return refreshed;
                });
                if (closed) return;
                if (!loaded.Cached && copyNotice != null && !copyNotice.IsDisposed && notification == copyNotice) {
                    copyNotice.SetProgress(100, Texts.Get("Progress.Complete"));
                    await Task.Delay(250);
                    if (closed) return;
                }
                library = loaded; movies = loaded.Items; stamp = loaded.Updated; MediaSearch.DatabaseDate = ListDate(stamp); lastPopup = ""; dataRevision++;
                SettingsDialog.LibraryInfo = loaded.Summary + " " + Texts.Get("Library.Stamp", "date", ListDate(stamp));
                string text = loaded.Summary + " " + Texts.Get("Library.Stamp", "date", ListDate(stamp));
                if (loaded.Cached) text = Texts.Get("Library.Fallback");
                else if (!initial) text = Texts.Get(loaded.Reused ? "Library.AlreadyCurrent" : "Library.RefreshSuccess") + "\n" + text;
                if (!mouseWatcher.Available || eventHook == IntPtr.Zero) text += "\n" + Texts.Get("Popup.LimitedBody");
                SystemPopup(Texts.Get(loaded.Cached ? "Library.CachedTitle" : initial ? "Application.Name" : "Library.RefreshSuccessTitle"), text, initial, !mouseWatcher.Available || eventHook == IntPtr.Zero);
                if (initial && loaded.Cached) {
                    var fallbackNotice = notification;
                    fallbackNotice.FormClosed += delegate {
                        if (closed || dispatch.IsDisposed || notification != fallbackNotice) return;
                        dispatch.BeginInvoke((Action)delegate {
                            if (closed || notification != fallbackNotice) return;
                            string readyText = loaded.Summary + " " + Texts.Get("Library.Stamp", "date", ListDate(stamp));
                            if (!mouseWatcher.Available || eventHook == IntPtr.Zero) readyText += "\n" + Texts.Get("Popup.LimitedBody");
                            SystemPopup(Texts.Get("Application.Name"), readyText, true, !mouseWatcher.Available || eventHook == IntPtr.Zero);
                            PlayStartupSound();
                        });
                    };
                } else if (initial) PlayStartupSound();
            } catch (TinyLockedException) {
                if (!closed) ShowLockedAndExit();
            } catch (Exception ex) {
                if (!closed) SystemPopup(Texts.Get("Library.ErrorTitle"), ex.Message, initial, true);
            } finally { loading = false; }
        }
        void PlayStartupSound() {
            if (!mouseWatcher.Available || eventHook == IntPtr.Zero) return;
            try {
                if (startupSound != null) startupSound.Dispose();
                startupSound = new System.Media.SoundPlayer(typeof(Tray).Assembly.GetManifestResourceStream("Startup.wav"));
                startupSound.Load(); startupSound.Play();
            } catch { }
        }
        void Schedule() { selectionRevision++; debounce.Stop(); debounce.Start(); }
        async Task Check() {
            if (!automatic || library == null) return;
            if (busy || (Native.GetAsyncKeyState(1) & 0x8000) != 0) { debounce.Stop(); debounce.Start(); return; }
            IntPtr window = Native.GetForegroundWindow();
            if (!Native.SupportedBrowser(window)) return;
            busy = true;
            int revision = selectionRevision;
            var probeLog = new StringBuilder();
            try {
                Native.Point point; Native.GetCursorPos(out point);
                string selected = await Task.Run(() => Probe(window, point, probeLog, 0));
                // A valid document selection is used immediately; retry only empty responses.
                // The browser builds its accessibility tree lazily: right after MediaCheck or the browser starts, or after
                // a page loads, the first answers can be empty for a moment. So the waits grow up to about 1.5 seconds in
                // total; a new selection gesture ends the retries at once.
                int[] retryWaits = { 100, 150, 250, 400, 600 };
                for (int attempt = 0; selected.Length == 0 && attempt < retryWaits.Length; attempt++) {
                    if (closed || !automatic || revision != selectionRevision || window != Native.GetForegroundWindow() || (Native.GetAsyncKeyState(1) & 0x8000) != 0) return;
                    await Task.Delay(retryWaits[attempt]);
                    if (closed || !automatic || revision != selectionRevision || window != Native.GetForegroundWindow() || (Native.GetAsyncKeyState(1) & 0x8000) != 0) return;
                    int retry = attempt + 1;
                    selected = await Task.Run(() => Probe(window, point, probeLog, retry));
                }
                if (closed || !automatic || revision != selectionRevision || window != Native.GetForegroundWindow() || (Native.GetAsyncKeyState(1) & 0x8000) != 0) return;
                if (selected.Length == 0) {
                    status = Texts.Get("Status.NoSelection");
                    AppendProbeLog(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "probe-log.txt"), Native.ProcessName(WindowProcessId(window)), probeLog.ToString());
                    return;
                }
                await ShowSelection(selected, window);
            } catch (Exception ex) {
                probeLog.AppendLine("Check: " + ex.GetType().Name + ": " + ex.Message);
                try { AppendProbeLog(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "probe-log.txt"), Native.ProcessName(WindowProcessId(window)), probeLog.ToString()); } catch { }
                status = Texts.Get("Status.QueryError", "error", Texts.Error(ex));
                if (!closed && !exitAfterNotice && automatic && revision == selectionRevision && window == Native.GetForegroundWindow() && (Native.GetAsyncKeyState(1) & 0x8000) == 0) Popup(Texts.Get("Popup.SelectionErrorTitle"), Texts.Error(ex), false, true);
            }
            finally { busy = false; }
        }
        internal async Task ShowSelection(string selected, IntPtr window) {
                if (settingsOpen) return;
                int revision = dataRevision;
                int selectedRevision = selectionRevision;
                var catalogSnapshot = movies.ToArray();
                var hits = await Task.Run(() => MediaSearch.Find(catalogSnapshot, selected));
                if (settingsOpen || closed || revision != dataRevision || selectedRevision != selectionRevision || !automatic || window != Native.GetForegroundWindow() || (Native.GetAsyncKeyState(1) & 0x8000) != 0) return;
                status = Texts.Get("Status.Hits", "count", hits.Count.ToString());
                if (hits.Count == 0) {
                    try {
                        string diagnosticPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-selection.txt");
                        WriteSelectionDiagnostic(diagnosticPath, selected);
                    } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    string key = "no-match:" + Catalog.Normalize(selected);
                    if (key == lastPopup && (DateTime.UtcNow - lastPopupTime).TotalSeconds < 8) return;
                    lastPopup = key; lastPopupTime = DateTime.UtcNow;
                    PlayQuerySound();
                    Popup("", Texts.Get("Popup.NotFoundBody"));
                    return;
                }
                string[] rows = hits.Select(hit => hit.Display).ToArray();
                string popupKey = Catalog.Normalize(selected) + "\n" + String.Join("\n", rows);
                if (popupKey == lastPopup && (DateTime.UtcNow - lastPopupTime).TotalSeconds < 8) return;
                if (notification != null && !notification.IsDisposed && notification.Visible && notification.PointerInside) return;
                lastPopup = popupKey; lastPopupTime = DateTime.UtcNow;
                if (notification != null) notification.Dispose();
                PlayQuerySound();
                notification = new Notification("", rows, selected, hits.Select(h => h.Group).ToArray(), hits.ToArray());
                popupPreviewFactory = delegate {
                    var previewHits = MediaSearch.Find(movies.ToArray(), selected);
                    if (previewHits.Count == 0) return new Notification("", Texts.Get("Popup.NotFoundBody"), false, true);
                    return new Notification("", previewHits.Select(h => h.Display).ToArray(), selected, previewHits.Select(h => h.Group).ToArray(), previewHits.ToArray());
                };
                notification.Show();
        }
        internal static void WriteSelectionDiagnostic(string path, string selected) {
            using (var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) {
                stream.SetLength(0);
                using (var writer = new StreamWriter(stream, Encoding.UTF8))
                    writer.Write("Selected: " + selected + "\r\nNormalized: " + Catalog.Normalize(selected) + "\r\nRelease title: " + Catalog.ReleaseTitle(selected));
            }
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
        }
        void PlayQuerySound() {
            if (!AppSettings.Current.PopupSounds) return;
            try {
                if (popupSound == null) {
                    popupSound = new System.Media.SoundPlayer(typeof(Tray).Assembly.GetManifestResourceStream("Pop.wav"));
                    popupSound.Load();
                }
                popupSound.Play();
            } catch { }
        }
        static int WindowProcessId(IntPtr window) { uint pid; Native.GetWindowThreadProcessId(window, out pid); return (int)pid; }
        // Diagnostic for reads that found no selection at all. Contains no selected text, only technical probe details.
        internal static void AppendProbeLog(string path, string browser, string trace) {
            const int maxEntries = 100;
            try {
                string marker = "=== ";
                var entries = new List<string>();
                if (File.Exists(path)) {
                    string existing;
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var reader = new StreamReader(stream, Encoding.UTF8)) existing = reader.ReadToEnd();
                    foreach (string part in Regex.Split(existing, @"(?m)^(?==== )")) if (part.StartsWith(marker, StringComparison.Ordinal)) entries.Add(part.TrimEnd('\r', '\n') + "\r\n");
                }
                string text = trace == null ? "" : trace.Replace("\r\n", "\n").Replace("\n", "\r\n").TrimEnd('\r', '\n');
                entries.Add(marker + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + (String.IsNullOrEmpty(browser) ? "?" : browser) + " | no selection read ===\r\n" + (text.Length == 0 ? "(no probe details)" : text) + "\r\n");
                while (entries.Count > maxEntries) entries.RemoveAt(0);
                using (var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) {
                    stream.SetLength(0);
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(String.Join("", entries));
                }
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
            } catch (Exception) { /* A diagnostic must never disturb the application. */ }
        }
        static string Probe(IntPtr window, Native.Point point, StringBuilder log, int attempt) {
            using (var process = new Process()) {
                process.StartInfo = new ProcessStartInfo(Application.ExecutablePath, "--probe " + window.ToInt64() + " " + point.X + " " + point.Y) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                process.Start();
                var output = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(2500)) { try { process.Kill(); } catch { } log.AppendLine("attempt " + attempt + ": probe process timed out after 2500 ms"); throw new TimeoutException(Texts.Get("Error.Timeout")); }
                string encoded = "";
                // Output: optional Base64 selection line; probe diagnostics (empty reads only) arrive as a "#"-prefixed Base64 line.
                foreach (string line in output.GetAwaiter().GetResult().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                    if (line[0] == '#') {
                        try { log.AppendLine("attempt " + attempt + ":"); log.AppendLine(Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(1)))); } catch (FormatException) { }
                    } else encoded = line.Trim();
                }
                return encoded.Length == 0 ? "" : Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            }
        }
        protected override void ExitThreadCore() {
            closed = true;
            if (popupSound != null) { popupSound.Stop(); popupSound.Dispose(); popupSound = null; }
            if (startupSound != null) { startupSound.Stop(); startupSound.Dispose(); startupSound = null; }
            instanceControl.Dispose();
            startup.Stop(); startup.Dispose();
            debounce.Stop(); debounce.Dispose();
            if (notification != null) notification.Dispose();
            Notification.SettingsRequested = null;
            mouseWatcher.Dispose(); dispatch.Dispose();
            if (eventHook != IntPtr.Zero) Native.UnhookWinEvent(eventHook);
            icon.Visible = false; icon.Dispose(); appIcon.Dispose(); base.ExitThreadCore();
        }
    }
    internal static partial class Program {
        static IEnumerable<AutomationElement> SelectionCandidates(IntPtr window, int x, int y) {
            AutomationElement candidate = null;
            // Start at the current selection gesture, not the first (possibly inactive) tab document.
            try { candidate = AutomationElement.FromPoint(new System.Windows.Point(x, y)); } catch { }
            if (candidate != null) yield return candidate;
            candidate = null;
            try { candidate = AutomationElement.FocusedElement; } catch { }
            if (candidate != null) yield return candidate;
            candidate = null;
            try {
                candidate = AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants,
                    new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
            } catch { }
            if (candidate != null) yield return candidate;
        }
        static bool BelongsToWindow(AutomationElement element, IntPtr window) {
            uint windowPid; Native.GetWindowThreadProcessId(window, out windowPid);
            string browser = Native.ProcessName((int)windowPid);
            bool sameBrowser = String.Equals(Native.ProcessName(element.Current.ProcessId), browser, StringComparison.OrdinalIgnoreCase);
            for (int depth = 0; element != null && depth < 32; depth++, element = TreeWalker.ControlViewWalker.GetParent(element)) {
                int handle = element.Current.NativeWindowHandle;
                if (handle != 0) {
                    IntPtr native = new IntPtr(handle);
                    return native == window || Native.GetAncestor(native, 2) == window;
                }
            }
            // Some accessibility providers expose no HWND anywhere in this ancestry.
            return sameBrowser;
        }
        internal static string Version { get { return ((System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(Program).Assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute))).InformationalVersion; } }
        [STAThread] static int Main(string[] args) {
            if (args.Length == 1 && args[0] == "--self-test-search-speed") {
                try {
                    var state = TinyCatalog.ReadSnapshot(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "current"));
                    foreach (var item in state.Items) Catalog.PrepareTitle(item);
                    foreach (string query in new[] { "Resident Evil", "Verschwoerung", "Truly Naked 2026 German AC3 DL HDR 1080p BluRay x265", "illion 2025 German AC3 DL 1080p BluRay x265 - FuN" }) {
                        MediaSearch.Find(state.Items, query);
                        var times = new List<double>(); int found = 0;
                        for (int run = 0; run < 5; run++) {
                            var watch = Stopwatch.StartNew(); found = MediaSearch.Find(state.Items, query).Count; watch.Stop(); times.Add(watch.Elapsed.TotalMilliseconds);
                        }
                        times.Sort();
                        Console.WriteLine("SEARCH: " + query + " | median=" + times[2].ToString("F1", CultureInfo.InvariantCulture) + " ms | rows=" + found);
                    }
                    return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            if (args.Length == 1 && args[0] == "--self-test-locked-exit") {
                Application.EnableVisualStyles();
                var tray = new Tray();
                using (var trigger = new System.Windows.Forms.Timer { Interval = 500 }) {
                    trigger.Tick += delegate {
                        trigger.Stop(); tray.ShowLockedAndExit();
                        foreach (var popup in Application.OpenForms.Cast<Form>().OfType<Notification>().ToArray()) MoveAway(popup);
                    };
                    trigger.Start(); Application.Run(tray);
                }
                Console.WriteLine("PASS: Sperrmeldung blendet aus und beendet die Anwendung vollständig."); return 0;
            }
            if (args.Length == 1 && args[0] == "--self-test-instance") {
                Application.EnableVisualStyles();
                InstanceControl.TestSuffix = ".test." + Process.GetCurrentProcess().Id;
                int result = 1; bool allowed = false; int requests = 0;
                using (var control = new Control()) {
                    var handle = control.Handle;
                    using (var listener = new InstanceControl(control, () => allowed, () => requests++))
                    using (var context = new ApplicationContext())
                    using (var timer = new System.Windows.Forms.Timer { Interval = 300 }) {
                        timer.Tick += async delegate {
                            timer.Stop();
                            try {
                                if (await Task.Run(() => InstanceControl.Send("ping")) != "ready") throw new Exception("Control pipe unreachable");
                                if (await Task.Run(() => InstanceControl.Send("restart")) != "busy") throw new Exception("Busy restart not blocked");
                                allowed = true;
                                if (await Task.Run(() => InstanceControl.Send("restart")) != "ok") throw new Exception("Restart not acknowledged");
                                await Task.Delay(100);
                                if (requests != 1) throw new Exception("Restart action not dispatched exactly once");
                                using (var popup = new Notification(Texts.Get("Instance.Title"), "", false, true)) {
                                    popup.AddRestartButton(() => { }); popup.Show(); Application.DoEvents();
                                    var button = popup.Controls.OfType<Button>().Single();
                                    if (button.Text != Texts.Get("Instance.Restart") || button.Bottom > popup.ClientSize.Height) throw new Exception("Restart button unavailable");
                                    using (var bitmap = new Bitmap(popup.Width, popup.Height)) {
                                        popup.DrawToBitmap(bitmap, new Rectangle(Point.Empty, popup.Size));
                                        bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "instance-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
                                    }
                                    popup.Close();
                                }
                                Console.WriteLine("PASS: Instanzkommunikation, Neustartsperre und Popup mit Neustart-Button."); result = 0;
                            } catch (Exception ex) { Console.Error.WriteLine(ex); }
                            finally { context.ExitThread(); }
                        };
                        timer.Start(); Application.Run(context);
                    }
                }
                return result;
            }
            if (args.Length == 2 && args[0] == "--wait-for-exit") {
                try { using (var prior = Process.GetProcessById(Int32.Parse(args[1]))) { if (!prior.WaitForExit(15000)) return 1; } } catch (ArgumentException) { }
            }
            if (args.Length == 1 && args[0] == "--self-test-fade") {
                Application.EnableVisualStyles();
                var original = AppSettings.Current;
                try {
                    AppSettings.Current = new AppSettings { FadePopups = false };
                    using (var popup = new Notification("MediaCheck", "Fade-Out-Test", false)) {
                        popup.ForceFade = true; popup.Show(); MoveAway(popup); popup.BeginFade(); Pump(120);
                        if (popup.IsDisposed || popup.Opacity >= 0.98 || popup.Opacity <= 0) throw new Exception("Fade did not start");
                        var cursor = Cursor.Position; popup.Location = new Point(cursor.X - 30, cursor.Y - 30); Application.DoEvents(); popup.UpdateLifetime();
                        if (!popup.PointerInside || popup.Opacity != 1) throw new Exception("Hover did not restore opacity");
                        Pump(500); if (popup.IsDisposed) throw new Exception("Popup closed while hovered");
                        MoveAway(popup); popup.BeginFade(); Pump(550);
                        if (!popup.IsDisposed) throw new Exception("Fade did not close popup");
                    }
                    using (var popup = new Notification("MediaCheck", "Fade-Out aus / off", false)) {
                        popup.Show(); MoveAway(popup); popup.BeginFade();
                        if (!popup.IsDisposed) throw new Exception("Disabled fade did not close immediately");
                    }
                    Console.WriteLine("PASS: Start-Fade, Hover-Unterbrechung und deaktiviertes Popup-Fade geprüft."); return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
                finally { AppSettings.Current = original; }
            }
            if (args.Length == 1 && args[0] == "--self-test-fast-start") {
                try {
                    var first = TinyCatalog.Refresh();
                    string current = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "current");
                    DateTime before = File.GetCreationTimeUtc(Path.Combine(current, "movies.db"));
                    var clock = Stopwatch.StartNew(); var second = TinyCatalog.Refresh(); clock.Stop();
                    if (!second.Reused || first.Items.Count != second.Items.Count || before != File.GetCreationTimeUtc(Path.Combine(current, "movies.db"))) throw new Exception("Snapshot not reused");
                    Console.WriteLine("PASS: Unveränderte Daten ohne Kopieren wiederverwendet: " + clock.ElapsedMilliseconds + " ms, " + second.Summary);
                    File.WriteAllText(Path.Combine(current, "index.bin"), "damaged test index");
                    var rebuilt = TinyCatalog.Refresh();
                    if (rebuilt.Items.Count != first.Items.Count) throw new Exception("Index recovery failed");
                    Console.WriteLine("PASS: Beschädigten Suchindex aus gültigem Datenbankstand wiederhergestellt.");
                    return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            if ((args.Length == 1 || args.Length == 2) && args[0] == "--preview-settings") {
                // Shows the real settings dialog for N seconds (default 4), e.g. for a screenshot.
                Application.EnableVisualStyles();
                AppSettings.Current = new AppSettings { Language = "de" };
                using (var dialog = new SettingsDialog()) {
                    dialog.Show();
                    var hold = DateTime.Now.AddSeconds(args.Length == 2 ? int.Parse(args[1]) : 4);
                    while (DateTime.Now < hold) { Application.DoEvents(); Thread.Sleep(20); }
                    dialog.Close();
                }
                return 0;
            }
            if (args.Length == 1 && args[0] == "--self-test-settings-ui") {
                Application.EnableVisualStyles();
                var original = AppSettings.Current;
                try {
                    foreach (string lang in new[] { "de", "en" }) {
                        AppSettings.Current = new AppSettings { Language = lang };
                        using (var dialog = new SettingsDialog()) {
                            dialog.Show(); Application.DoEvents();
                            if (!dialog.Visible || dialog.Text != Texts.Get("Menu.Settings")) throw new Exception("Settings dialog unavailable");
                            using (var bitmap = new Bitmap(dialog.Width, dialog.Height)) {
                                dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
                                bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings-" + lang + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            dialog.Close();
                        }
                        using (var setupDialog = new SettingsDialog(true)) {
                            setupDialog.Show(); Application.DoEvents();
                            if (!Screen.PrimaryScreen.WorkingArea.Contains(setupDialog.Bounds)) throw new Exception("First-run settings must appear on primary monitor");
                            var guide = setupDialog.OwnedForms.FirstOrDefault(f => f.Visible);
                            if (guide == null || guide.Text != Texts.Get("Settings.GuideLanguage")) throw new Exception("First-run guide unavailable");
                            using (var bitmap = new Bitmap(guide.Width, guide.Height)) {
                                guide.DrawToBitmap(bitmap, guide.ClientRectangle);
                                bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "setup-guide-" + lang + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            setupDialog.Close();
                            if (!guide.IsDisposed) throw new Exception("Guide must close with settings");
                        }
                    }
                    Console.WriteLine("PASS: Einstellungsdialog in Deutsch und Englisch sichtbar."); return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
                finally { AppSettings.Current = original; }
            }
            if (args.Length == 1 && args[0] == "--self-test-database") {
                try {
                    var state = TinyCatalog.Refresh();
                    if (state.Items.Count == 0) throw new Exception("Leere Bibliothek");
                    Console.WriteLine("PASS: " + state.Summary + "; Cache=" + state.Cached);
                    var show = state.Items.First(m => m.Kind == "S" && state.Items.Any(e => e.Kind == "E" && e.Parent == m.Id));
                    var episode = state.Items.First(e => e.Kind == "E" && e.Parent == show.Id);
                    var found = MediaSearch.Find(state.Items, show.Title + " S" + episode.Season.ToString("D2") + "E" + episode.Episode.ToString("D2"));
                    if (!found.Any(h => h.Media != null && h.Media.Kind == "E")) throw new Exception("Serienzuordnung fehlgeschlagen");
                    Console.WriteLine("PASS: Reale Episode über Serienname und SxxExx gefunden.");
                    return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            if (args.Length == 1 && args[0] == "--self-test-cache") {
                try {
                    using (var locked = new FileStream(Path.Combine(TinyCatalog.Installation, "data", "movies.db"), FileMode.Open, FileAccess.Read, FileShare.None)) {
                        var state = TinyCatalog.Refresh();
                        if (!state.Cached || state.Items.Count == 0) throw new Exception("Cache-Fallback bei Dateisperre fehlt");
                        Console.WriteLine("PASS: Gesperrte Quelle verwendet letzten gültigen Stand: " + state.Summary);
                    }
                    return 0;
                } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            }
            if (args.Length == 1 && args[0] == "--self-test-results") {
                Application.EnableVisualStyles();
                var tray = new Tray(); int result = 1;
                int attempts = 0;
                using (var verify = new System.Windows.Forms.Timer { Interval = 500 }) {
                    verify.Tick += async delegate {
                        if (!tray.DataReady && ++attempts < 50) return;
                        verify.Stop();
                        try {
                            foreach (var popup in Application.OpenForms.Cast<Form>().OfType<Notification>().ToArray()) popup.Close();
                            await tray.ShowSelection("Nihil Baxter", Native.GetForegroundWindow());
                            var visible = Application.OpenForms.Cast<Form>().OfType<Notification>().Where(f => f.Visible).ToArray();
                            if (visible.Length != 1 || !visible[0].Controls.OfType<RichTextBox>().Any(box => box.Text.Contains("Nihil Baxter"))) throw new Exception("Ergebnis-Popup fehlt");
                            Console.WriteLine("PASS: Filmliste durchsucht und Ergebnis-Popup sichtbar angezeigt."); result = 0;
                        } catch (Exception ex) { Console.Error.WriteLine(ex); }
                        finally { tray.ExitThread(); }
                    };
                    verify.Start(); Application.Run(tray);
                }
                return result;
            }
            if (args.Length == 1 && args[0] == "--self-test-startup") {
                Application.EnableVisualStyles();
                var tray = new Tray();
                int result = 1;
                int attempts = 0;
                using (var verify = new System.Windows.Forms.Timer { Interval = 500 }) {
                    verify.Tick += delegate {
                        if (!tray.DataReady && ++attempts < 50) return;
                        verify.Stop();
                        var popups = Application.OpenForms.Cast<Form>().OfType<Notification>().Where(f => f.Visible).ToArray();
                        if (popups.Length == 1 && popups[0].Controls.OfType<RichTextBox>().Any(box => Regex.IsMatch(box.Text, @"\(\d{2}\.\d{2}\.\d{4}\)") && box.Text.Contains("Serien") && box.Text.Contains("Episoden")) && popups[0].Controls.OfType<PictureBox>().Any(p => p.Image != null)) {
                            using (var bitmap = new Bitmap(popups[0].Width, popups[0].Height)) {
                                popups[0].DrawToBitmap(bitmap, new Rectangle(Point.Empty, popups[0].Size));
                                bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            Console.WriteLine("PASS: Sichtbares Start-Popup mit MediaCheck-Symbol, Filmzahl und Stand."); result = 0;
                        } else Console.Error.WriteLine("FAIL: Start-Popup fehlt oder ist mehrfach vorhanden.");
                        tray.ExitThread();
                    };
                    verify.Start(); Application.Run(tray);
                }
                return result;
            }
            if ((args.Length == 2 || args.Length == 3) && args[0] == "--preview-popup") {
                Application.EnableVisualStyles();
                using (var popup = new Notification(Texts.Get("Popup.ExactTitle"), "✓ Alien (2018)\n≈ Alien - Das unheimliche Wesen aus einer fremden Welt (1979)\n≈ Alien - Die Saat des Grauens kehrt zurück (1980)\n≈ Alien - Die Wiedergeburt (1997)\n\n" + Texts.Get("Popup.MoreHits", "count", "44"), true))
                {
                    popup.Show(); Application.DoEvents();
                    // Optional third argument: keep the popup on screen for N seconds, e.g. for a real screenshot.
                    if (args.Length == 3) { popup.KeepOpen = true; popup.UpdateLifetime(); var hold = DateTime.Now.AddSeconds(int.Parse(args[2])); while (DateTime.Now < hold) { Application.DoEvents(); Thread.Sleep(20); } }
                    using (var bitmap = new Bitmap(popup.Width, popup.Height)) {
                        popup.DrawToBitmap(bitmap, new Rectangle(Point.Empty, popup.Size));
                        bitmap.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    popup.Close();
                }
                return 0;
            }
            if (args.Length > 0 && args[0] == "--self-test") return Tests(args.Length > 1 ? args[1] : "Nothing found");
            if (args.Length == 4 && args[0] == "--probe") {
                // UIA runs in a disposable process: a blocked provider cannot freeze the tray.
                var trace = new StringBuilder();
                bool delivered = false;
                var thread = new Thread(() => {
                    try {
                        var hwnd = new IntPtr(long.Parse(args[1]));
                        if (Native.GetForegroundWindow() != hwnd || !Native.SupportedBrowser(hwnd)) { trace.AppendLine("window is not the foreground browser window"); return; }
                        uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
                        string browserName = Native.ProcessName((int)pid);
                        int candidateNumber = 0;
                        foreach (var candidate in SelectionCandidates(hwnd, int.Parse(args[2]), int.Parse(args[3]))) {
                            candidateNumber++;
                            int walked = 0, withText = 0; var details = new List<string>();
                            try {
                            if (candidate == null) { trace.AppendLine("candidate " + candidateNumber + ": none"); continue; }
                            if (!BelongsToWindow(candidate, hwnd)) { trace.AppendLine("candidate " + candidateNumber + ": belongs to another window"); continue; }
                            var element = candidate;
                            for (int depth = 0; element != null && depth < 24; depth++, element = TreeWalker.ControlViewWalker.GetParent(element)) {
                                walked++;
                                if (element.Current.IsPassword) { details.Add("password field at depth " + depth); break; }
                                if (element.Current.IsOffscreen) continue;
                                int elementPid = element.Current.ProcessId;
                                if (elementPid != 0 && !String.Equals(Native.ProcessName(elementPid), browserName, StringComparison.OrdinalIgnoreCase)) { details.Add("left the browser at depth " + depth); break; }
                                object pattern;
                                if (!element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) continue;
                                withText++;
                                var ranges = ((TextPattern)pattern).GetSelection();
                                if (ranges == null || ranges.Length != 1) { details.Add("TextPattern at depth " + depth + " returned " + (ranges == null ? "null" : ranges.Length + " ranges")); continue; }
                                string selected = ranges[0].GetText(513).Trim();
                                if (selected.Length == 0 || selected.Length > 512) { details.Add("TextPattern at depth " + depth + " returned " + (selected.Length == 0 ? "empty text" : "text longer than 512 characters")); continue; }
                                Console.Write(Convert.ToBase64String(Encoding.UTF8.GetBytes(selected))); delivered = true; return;
                            }
                            // Every finding is kept: the reason a text pattern gave nothing must not be replaced by how the walk ended.
                            trace.AppendLine("candidate " + candidateNumber + ": " + walked + " elements, " + withText + " with TextPattern" + (details.Count > 0 ? "; " + String.Join("; ", details) : ""));
                            } catch (Exception ex) { trace.AppendLine("candidate " + candidateNumber + " after " + walked + " elements: " + ex.GetType().Name + ": " + ex.Message); /* A stale candidate must not suppress the remaining candidates. */ }
                        }
                        if (candidateNumber == 0) trace.AppendLine("no candidates available");
                    } catch (Exception ex) { trace.AppendLine("probe: " + ex.GetType().Name + ": " + ex.Message); }
                });
                thread.SetApartmentState(ApartmentState.MTA); thread.Start(); thread.Join();
                if (!delivered && trace.Length > 0) Console.Write("\n#" + Convert.ToBase64String(Encoding.UTF8.GetBytes(trace.ToString())));
                return 0;
            }
            bool created;
            using (var mutex = new Mutex(true, "Local\\MediaCheck.Tray", out created)) {
                if (!created) {
                    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                    using (var popup = new Notification(Texts.Get("Instance.Title"), "", false, true)) {
                        popup.AddRestartButton(async delegate {
                            string reply = await Task.Run(() => InstanceControl.Send("restart"));
                            if (popup.IsDisposed) return;
                            if (reply == "ok") popup.Close();
                            else {
                                popup.Hide();
                                using (var notice = new Notification(Texts.Get("Application.Name"), Texts.Get(reply == "busy" ? "Instance.Busy" : "Instance.Failed"), false, true)) { notice.IsError = reply != "busy"; notice.ShowDialog(); }
                                popup.Close();
                            }
                        });
                        Application.Run(popup);
                    }
                    return 0;
                }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Tray()); return 0;
            }
        }
        static void Pump(int milliseconds) {
            var timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(10); }
        }
        static void MoveAway(Form popup) {
            var cursor = Cursor.Position; var area = Screen.FromPoint(cursor).WorkingArea;
            popup.Location = new Point(cursor.X < area.Left + area.Width / 2 ? area.Right - popup.Width - 8 : area.Left + 8,
                cursor.Y < area.Top + area.Height / 2 ? area.Bottom - popup.Height - 8 : area.Top + 8);
            Application.DoEvents();
        }
    }
}
