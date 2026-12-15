using System;
using System.Drawing;
using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MediaCheck {
    internal sealed class Notification : Form {
        [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr window, bool enabled);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
        internal void EnableSettingsInteraction() { if (!IsDisposed && IsHandleCreated) EnableWindow(Handle, true); }
        internal bool SettingsInteractionEnabled { get { return IsHandleCreated && IsWindowEnabled(Handle); } }
        bool settingsPreview;
        AppSettings renderSettings = AppSettings.Current;
        internal void UpdatePreviewContent(Notification template) {
            Point position = Location;
            renderSettings = template.renderSettings;
            results = template.results;
            groups = template.groups; linkRows = template.linkRows; query = template.query;
            baseResults = template.baseResults; baseLinks = template.baseLinks;
            RebuildRows();
            Rectangle visibleArea = Screen.FromRectangle(Bounds).WorkingArea;
            LayoutResults();
            Location = new Point(
                Math.Max(visibleArea.Left, visibleArea.Right - Width - 8),
                Math.Max(visibleArea.Top, visibleArea.Bottom - Height - 8));
        }
        // Every series with episodes gets a clickable mark behind its row that shows or hides the episode tree.
        // Exact matches list their episodes right after the series row and start open; possible matches carry
        // them as hidden children and start closed.
        const string ExpandMark = "⊞", CollapseMark = "⊟";
        // A result list shows all rows; beyond this many it scrolls instead of growing further.
        internal const int MaxVisibleRows = 12;
        // True while at least one series tree is open in the list.
        bool seriesOpen;
        string[] baseResults;
        MediaHit[] baseLinks;
        // Series the user switched away from their default state.
        readonly System.Collections.Generic.HashSet<string> toggledSeries = new System.Collections.Generic.HashSet<string>();
        readonly System.Collections.Generic.HashSet<string> expandableSeries = new System.Collections.Generic.HashSet<string>();
        readonly System.Collections.Generic.List<SeriesToggle> seriesToggles = new System.Collections.Generic.List<SeriesToggle>();
        sealed class SeriesToggle { internal int Start, Length; internal string Id; }
        static string FormatRow(string item, MediaHit hit) {
            // Same preparation the constructors apply to the initial rows.
            string row = Regex.Replace(Regex.Replace(Regex.Replace(item, @"(^|\n)([✓?]) ", "$1$2\t"), @"(^|\n)  (?=[├└]─)", "$1\t"), @"(\(\d{4}(?:–\d{4})?\))\s*·\s*", "$1\t");
            var stock = Regex.Match(row, @"(?<=\(\d{4}(?:–\d{4})?\))\t((?:\d+ (?:Staffel|season)|S\d{2,3} ).+)$");
            if (stock.Success) row = row.Substring(0, stock.Index).TrimEnd() + " - " + stock.Groups[1].Value;
            if (hit != null && hit.Media != null && hit.Media.Kind != "S") row = Regex.Replace(row, @"(\(\d{4}\))\t[^\r\n]+$", "$1");
            return row;
        }
        void RebuildRows() {
            if (baseResults == null || baseLinks == null) return;
            var rows = new System.Collections.Generic.List<string>();
            var links = new System.Collections.Generic.List<MediaHit>();
            expandableSeries.Clear(); seriesOpen = false;
            // Upgrade check: a first row shows what was read from the selected release name, so a misread is visible at once.
            var marked = baseLinks.Where(hit => hit != null && hit.Marked != null).Select(hit => hit.Marked).FirstOrDefault();
            var shown = settingsPreview ? renderSettings : AppSettings.Current;
            if (marked != null && shown.UpgradeCheck && ((shown.ShowResolution && marked.Resolution > 0) || (shown.ShowCodec && marked.Codec > 0) || (shown.ShowSource && marked.Source > 0))) {
                var first = baseLinks.FirstOrDefault(hit => hit != null);
                rows.Add("\t" + PopupText("Popup.Marked"));
                links.Add(new MediaHit { Rank = 3, Group = first == null ? "Series" : first.Group, Media = new Movie { Kind = "Q", Title = "", Year = "", Resolution = marked.ResolutionText, Codec = marked.CodecText, MediaSource = marked.SourceKey } });
            }
            for (int index = 0; index < baseResults.Length; index++) {
                var hit = index < baseLinks.Length ? baseLinks[index] : null;
                bool series = hit != null && hit.Media != null && hit.Media.Kind == "S";
                string id = series ? hit.Media.Id ?? "" : "";
                // Episodes of an exact match follow the series row directly.
                int listed = 0;
                while (series && index + 1 + listed < baseResults.Length && index + 1 + listed < baseLinks.Length) {
                    var next = baseLinks[index + 1 + listed];
                    if (next == null || next.Media == null || next.Media.Kind != "E" || (next.Media.Parent ?? "") != id) break;
                    listed++;
                }
                bool hidden = series && listed == 0 && hit.Children != null && hit.Children.Count > 0;
                bool expandable = listed > 0 || hidden;
                bool open = expandable && ((listed > 0) != toggledSeries.Contains(id));
                if (open) seriesOpen = true;
                if (expandable) expandableSeries.Add(id);
                rows.Add(expandable ? baseResults[index] + "  " + (open ? CollapseMark : ExpandMark) : baseResults[index]);
                links.Add(hit);
                if (open && listed > 0) for (int offset = 1; offset <= listed; offset++) { rows.Add(baseResults[index + offset]); links.Add(baseLinks[index + offset]); }
                else if (open) foreach (var child in hit.Children) { rows.Add(FormatRow(child.Display, child)); links.Add(child); }
                index += listed;
            }
            results = rows.ToArray(); linkRows = links.ToArray();
        }
        internal int SeriesToggleCount { get { return seriesToggles.Count; } }
        internal bool ToggleSeries(string id) {
            id = id ?? "";
            if (baseLinks == null || !expandableSeries.Contains(id)) return false;
            if (!toggledSeries.Add(id)) toggledSeries.Remove(id);
            // The rebuilt list is scrolled back to this position while drawing is still frozen (see RestoreScroll).
            pendingScroll = message.ScrollBars == RichTextBoxScrollBars.Vertical ? ScrollOffset() : 0;
            pendingScrollSeries = id;
            RebuildRows();
            lifetime.Stop(); LayoutResults();
            UpdateLifetime();
            return true;
        }
        int? pendingScroll;
        string pendingScrollSeries;
        void RestoreScroll() {
            if (pendingScroll == null) return;
            int previousScroll = pendingScroll.Value; string id = pendingScrollSeries;
            pendingScroll = null; pendingScrollSeries = null;
            if (message.ScrollBars != RichTextBoxScrollBars.Vertical) return;
            // Stay where the user was instead of jumping back to the top, and keep the series row in view.
            var info = new ScrollInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollInfo)), Mask = 0x17 };
            GetScrollInfo(message.Handle, 1, ref info);
            int maximum = Math.Max(0, info.Max - (int)info.Page + 1);
            int target = Math.Min(previousScroll, maximum);
            var toggle = seriesToggles.FirstOrDefault(entry => entry.Id == id);
            if (toggle != null) {
                int rowTop = message.GetPositionFromCharIndex(toggle.Start).Y + ScrollOffset();
                int rowHeight = (int)Math.Ceiling(emphasisFont.GetHeight()) + 3;
                if (rowTop < target) target = rowTop;
                else if (rowTop + rowHeight > target + message.ClientSize.Height) target = Math.Min(maximum, rowTop + rowHeight - message.ClientSize.Height);
            }
            var position = new Native.Point { X = 0, Y = target };
            ReadScrollPosition(message.Handle, 0x04DE, IntPtr.Zero, ref position);
            PositionMetadata();
            if (quietScroll != null) quietScroll.Invalidate();
        }
        string SeriesToggleAt(Point point) {
            if (!message.ClientRectangle.Contains(point) || message.TextLength == 0) return null;
            // A single symbol is a small target: accept a comfortable area around it on its own row.
            int rowHeight = (int)Math.Ceiling(bodyFont.GetHeight()) + 2;
            foreach (var toggle in seriesToggles) {
                Point mark = message.GetPositionFromCharIndex(toggle.Start);
                if (new Rectangle(mark.X - 8, mark.Y, 30, rowHeight).Contains(point)) return toggle.Id;
            }
            return null;
        }
        internal void BeginSettingsPreview(int opacity) {
            settingsPreview = true; KeepOpen = true; TopMost = false;
            ClearWheelTarget(); SetPreviewOpacity(opacity);
        }
        internal void EndSettingsPreview() {
            settingsPreview = false; KeepOpen = false; previewOpacity = null; TopMost = true;
            displayDuration = AppSettings.Current.PopupSeconds * 1000;
            fadeTimer.Stop(); fadeClock.Reset(); visibleClock.Reset(); lifetime.Stop();
            Opacity = TargetOpacity; UpdateWheelTarget(); UpdateLifetime();
        }
        double? previewOpacity;
        double TargetOpacity { get { return previewOpacity ?? AppSettings.Current.PopupOpacity / 100.0; } }
        internal void SetPreviewOpacity(int percent) {
            previewOpacity = Math.Max(10, Math.Min(100, percent)) / 100.0;
            Opacity = TargetOpacity;
            fadeTimer.Stop(); fadeClock.Reset(); visibleClock.Reset(); lifetime.Stop(); UpdateLifetime();
        }
        const int RoutedWheel = 0x804D;
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr ReadScrollPosition(IntPtr handle, int message, IntPtr wParam, ref Native.Point point);
        int ScrollOffset() { var point = new Native.Point(); ReadScrollPosition(message.Handle, 0x04DD, IntPtr.Zero, ref point); return point.Y; }
        bool scrollUpdatePending;
        void ScheduleScrollUpdate() {
            if (scrollUpdatePending || IsDisposed || !IsHandleCreated) return;
            scrollUpdatePending = true;
            BeginInvoke((Action)delegate {
                scrollUpdatePending = false;
                if (IsDisposed) return;
                if (quietScroll != null) quietScroll.Invalidate();
                PositionMetadata();
            });
        }
        [DllImport("user32.dll")] static extern bool HideCaret(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
        [StructLayout(LayoutKind.Sequential)] struct ScrollInfo {
            public uint Size, Mask; public int Min, Max; public uint Page; public int Pos, Track;
        }
        [DllImport("user32.dll")] static extern bool GetScrollInfo(IntPtr handle, int bar, ref ScrollInfo info);
        QuietScroll quietScroll;
        sealed class WheelTarget {
            internal readonly IntPtr Handle;
            internal readonly Rectangle Bounds;
            internal WheelTarget(IntPtr handle, Rectangle bounds) { Handle = handle; Bounds = bounds; }
        }
        static WheelTarget wheelTarget;
        WheelTarget ownWheelTarget;
        internal static bool RouteWheel(Native.MouseData data) {
            var target = System.Threading.Volatile.Read(ref wheelTarget);
            if (target == null || !target.Bounds.Contains(data.Point.X, data.Point.Y)) return false;
            int delta = unchecked((short)(data.Data >> 16));
            return PostMessage(target.Handle, RoutedWheel, new IntPtr(delta), IntPtr.Zero);
        }
        void UpdateWheelTarget() {
            if (!settingsPreview && Visible && !IsDisposed && message.IsHandleCreated && message.ScrollBars == RichTextBoxScrollBars.Vertical) {
                ownWheelTarget = new WheelTarget(message.Handle, RectangleToScreen(ClientRectangle));
                System.Threading.Interlocked.Exchange(ref wheelTarget, ownWheelTarget);
            } else ClearWheelTarget();
        }
        void ClearWheelTarget() {
            System.Threading.Interlocked.CompareExchange(ref wheelTarget, null, ownWheelTarget);
            ownWheelTarget = null;
        }
        readonly Timer lifetime = new Timer { Interval = AppSettings.Current.PopupSeconds * 1000 };
        readonly Timer fadeTimer = new Timer { Interval = 16 };
        readonly Stopwatch fadeClock = new Stopwatch();
        readonly Stopwatch visibleClock = new Stopwatch();
        int displayDuration = AppSettings.Current.PopupSeconds * 1000;
        internal bool ForceFade;
        internal bool KeepOpen;
        bool isError, errorSoundPlayed;
        internal bool IsError { set { isError = value; displayDuration = value ? 5000 : AppSettings.Current.PopupSeconds * 1000; lifetime.Interval = displayDuration; } }
        internal void ExtendDatabaseLockNotice() { displayDuration = 8000; lifetime.Interval = displayDuration; }
        bool compactStartup;
        readonly Font headingFont = new Font("Segoe UI", 11, FontStyle.Bold);
        readonly Font symbolFont = new Font("Segoe UI Symbol", 25, FontStyle.Bold);
        readonly Font bodyFont = new Font("Segoe UI", 10);
        readonly Font emphasisFont = new Font("Segoe UI", 10, FontStyle.Bold);
        readonly Font sectionFont = new Font("Segoe UI", 11, FontStyle.Bold | FontStyle.Underline);
        readonly Font linkFont = new Font("Segoe UI", 10, FontStyle.Underline);
        readonly Font strongLinkFont = new Font("Segoe UI", 10, FontStyle.Bold | FontStyle.Underline);
        readonly Font treeFont = new Font("Consolas", 10);
        internal static Action SettingsRequested;
        readonly SettingsDots settingsDots;
        readonly Label heading, close, symbolPlaceholder;
        readonly RichTextBox message;
        string[] results;
        readonly System.Collections.Generic.List<MetadataLine> metadataFields = new System.Collections.Generic.List<MetadataLine>();
        int metadataLeft, badgeWidth;
        int[] metadataColumns = new int[0], metadataWidths = new int[0];
        readonly string[] metadataKeys = { "Settings.Resolution", "Settings.Codec", "Settings.Source", "Settings.FileSize", "Settings.Runtime" };
        string[] MetadataValues(Movie item) {
            return new[] { item.Resolution ?? "", item.Codec ?? "", MediaSearch.FormatSource(item.MediaSource), MediaSearch.FormatFileSize(item.FileSize), MediaSearch.FormatRuntime(item.Runtime ?? "") };
        }
        string[] groups;
        MediaHit[] linkRows;
        readonly System.Collections.Generic.List<TitleLink> titleLinks = new System.Collections.Generic.List<TitleLink>();
        sealed class TitleLink { internal int Start, Length; internal string Url; }
        string query;
        readonly bool resultList;
        readonly Rectangle area;
        Image brandImage;
        PictureBox brandLogo;
        Button restartButton;
        CopyProgress progressDisplay;
        internal void SetProgress(int percent, string phase) {
            if (IsDisposed) return;
            if (progressDisplay == null) {
                message.Visible = false;
                progressDisplay = new CopyProgress { Bounds = new Rectangle(64, heading.Bottom + 1, Math.Max(100, ClientSize.Width - 80), 39) };
                Controls.Add(progressDisplay); TrackPointer(progressDisplay);
                ClientSize = new Size(ClientSize.Width, progressDisplay.Bottom + 10);
                Location = new Point(area.Right - Width - 8, area.Bottom - Height - 8);
            }
            KeepOpen = true; UpdateLifetime();
            progressDisplay.Percent = Math.Max(0, Math.Min(100, percent));
            progressDisplay.Text = phase;
            progressDisplay.Invalidate();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }
        public Notification(string title, string body, bool hit) : this(title, new[] { body }, hit, "", false) { }
        public Notification(string title, string body, bool hit, bool branded) : this(title, body, hit) {
            compactStartup = true;
            UseBrandIcon(); LayoutResults();
        }
        void UseBrandIcon() {
            if (brandLogo != null) return;
            var symbol = symbolPlaceholder;
            using (var stream = typeof(Notification).Assembly.GetManifestResourceStream("MediaCheck.png"))
            using (var original = Image.FromStream(stream)) brandImage = new Bitmap(original);
            var logo = brandLogo = new SmoothLogo { Image = brandImage, Bounds = new Rectangle(12, 12, 44, 44), BackColor = Color.White };
            Controls.Remove(symbol); symbol.Dispose();
            Controls.Add(logo); Controls.SetChildIndex(logo, 0);
            ClientSizeChanged += delegate { CenterBrandLogo(); };
        }
        internal sealed class SmoothLogo : PictureBox {
            internal SmoothLogo() { DoubleBuffered = true; }
            protected override void OnPaint(PaintEventArgs e) {
                if (Image == null) return;
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                e.Graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                float scale = Math.Min((float)ClientSize.Width / Image.Width, (float)ClientSize.Height / Image.Height);
                float width = Image.Width * scale, height = Image.Height * scale;
                using (var attributes = new System.Drawing.Imaging.ImageAttributes()) {
                    attributes.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                    var target = Rectangle.Round(new RectangleF((ClientSize.Width - width) / 2, (ClientSize.Height - height) / 2, width, height));
                    e.Graphics.DrawImage(Image, target, 0, 0, Image.Width, Image.Height, GraphicsUnit.Pixel, attributes);
                }
            }
        }
        void CenterBrandLogo() {
            if (brandLogo != null) brandLogo.Top = resultList ? 14 : Math.Max(1, (ClientSize.Height - brandLogo.Height) / 2);
        }
        public Notification(string title, string[] items, string search, string[] sections = null, MediaHit[] links = null) : this(title, items, true, search, true) {
            linkRows = links;
            if (linkRows != null) for (int index = 0; index < results.Length && index < linkRows.Length; index++) {
                if (linkRows[index] == null || linkRows[index].Media == null || linkRows[index].Media.Kind == "S") continue;
                results[index] = Regex.Replace(results[index], @"(\(\d{4}\))\t[^\r\n]+$", "$1");
            }
            baseResults = results; baseLinks = linkRows;
            RebuildRows();
            UseBrandIcon();
            groups = null;
            LayoutResults();
        }
        Notification(string title, string[] items, bool hit, string search, bool list) {
            results = list ? items.Select(item => Regex.Replace(Regex.Replace(Regex.Replace(item, @"(^|\n)([✓?]) ", "$1$2\t"), @"(^|\n)  (?=[├└]─)", "$1\t"), @"(\(\d{4}(?:–\d{4})?\))\s*·\s*", "$1\t")).ToArray() : items;
            query = search; resultList = list;
            Opacity = TargetOpacity;

            if (list) for (int index = 0; index < results.Length; index++) {
                string row = results[index];
                var stock = Regex.Match(row, @"(?<=\(\d{4}(?:–\d{4})?\))\t((?:\d+ (?:Staffel|season)|S\d{2,3} ).+)$");
                if (stock.Success) { row = row.Substring(0, stock.Index).TrimEnd() + " - " + stock.Groups[1].Value; }
                results[index] = row;
            }
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Color.White; AutoScaleMode = AutoScaleMode.Dpi;
            AccessibleName = title; Text = title;
            area = Screen.PrimaryScreen.WorkingArea;
            var symbol = symbolPlaceholder = new Label { Text = hit ? "✓" : "i", Font = symbolFont, ForeColor = hit ? Color.FromArgb(22, 166, 106) : Color.FromArgb(75, 94, 120), Bounds = new Rectangle(14, 13, 48, 55), UseMnemonic = false };
            heading = new Label { Text = title, Font = headingFont, ForeColor = Color.FromArgb(24, 40, 63), UseMnemonic = false };
            message = new ResultText { Font = bodyFont, ForeColor = Color.FromArgb(45, 55, 68), BackColor = Color.White, BorderStyle = BorderStyle.None, ReadOnly = true, DetectUrls = false, ShortcutsEnabled = false, TabStop = false, WordWrap = true };
            message.Cursor = Cursors.Default;
            ((ResultText)message).IsTitleLink = point => TitleUrlAt(point).Length > 0 || SeriesToggleAt(point) != null;
            ((ResultText)message).WheelScrolled += delegate { UpdateLifetime(); ScheduleScrollUpdate(); };
            message.VScroll += delegate { ScheduleScrollUpdate(); };
            LocationChanged += delegate { UpdateWheelTarget(); };
            VisibleChanged += delegate { UpdateWheelTarget(); };
            FormClosed += delegate { ClearWheelTarget(); };
            message.MouseMove += delegate(object sender, MouseEventArgs e) { message.Cursor = TitleUrlAt(e.Location).Length > 0 || SeriesToggleAt(e.Location) != null ? Cursors.Hand : Cursors.Default; };
            message.MouseClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left || e.Clicks != 1) return;
                string series = SeriesToggleAt(e.Location);
                if (series != null) { ToggleSeries(series); return; }
                string url = TitleUrlAt(e.Location);
                if (url.Length == 0) return;
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch { MessageBox.Show(Texts.Get("Popup.ImdbOpenError"), Texts.Get("Application.Name"), MessageBoxButtons.OK, MessageBoxIcon.Information); }
            };
            close = new Label { Text = "×", Font = bodyFont, ForeColor = Color.DimGray, Cursor = Cursors.Hand, AccessibleName = Texts.Get("Popup.Close"), UseMnemonic = false };
            settingsDots = new SettingsDots { Cursor = Cursors.Hand, AccessibleName = Texts.Get("Menu.Settings"), TabStop = false, Visible = SettingsRequested != null };
            Action positionSettingsDots = delegate {
                settingsDots.Bounds = new Rectangle(close.Left - close.Width, close.Top, close.Width, close.Height);
                settingsDots.BringToFront(); close.BringToFront();
            };
            close.LocationChanged += delegate { positionSettingsDots(); };
            close.SizeChanged += delegate { positionSettingsDots(); };
            settingsDots.Click += delegate { if (SettingsRequested != null) SettingsRequested(); };
            Controls.Add(settingsDots);
            close.Click += delegate { Close(); };
            Controls.Add(symbol); Controls.Add(heading); Controls.Add(message); Controls.Add(close);
            UseBrandIcon(); LayoutResults(); TrackPointer(this);
            lifetime.Tick += delegate { if (PointerInside) UpdateLifetime(); else BeginFade(); };
            fadeTimer.Tick += delegate {
                if (PointerInside) { UpdateLifetime(); return; }
                double remaining = 1.0 - fadeClock.Elapsed.TotalMilliseconds / 400.0;
                if (remaining <= 0) { fadeTimer.Stop(); Close(); }
                else Opacity = remaining * TargetOpacity;
            };
            Shown += delegate {
                UpdateLifetime();
                if (isError && !errorSoundPlayed) {
                    errorSoundPlayed = true;
                    try { SystemSounds.Asterisk.Play(); } catch { }
                }
            };
        }
        internal void AddRestartButton(Action action) {
            restartButton = new Button { Text = Texts.Get("Instance.Restart"), AutoSize = true, MinimumSize = new Size(96, 27), Font = bodyFont, ForeColor = Color.FromArgb(34, 83, 180), FlatStyle = FlatStyle.Flat, BackColor = Color.White, TabStop = false };
            heading.Visible = true; message.Visible = false;
            heading.Font = bodyFont; heading.ForeColor = message.ForeColor;
            restartButton.FlatAppearance.BorderColor = Color.FromArgb(220, 225, 231);
            restartButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(246, 248, 251);
            int popupWidth = Math.Min(area.Width - 16, Math.Max(280, LongestLineWidth(heading.Text, bodyFont) + 108));
            ClientSize = new Size(popupWidth, 88);
            heading.Bounds = new Rectangle(64, 16, Math.Max(1, popupWidth - 96), 24);
            restartButton.Size = restartButton.PreferredSize;
            restartButton.Location = new Point(64, 46);
            close.Bounds = new Rectangle(Width - 20, 2, 18, 20);
            Location = new Point(area.Right - Width - 8, area.Bottom - Height - 8);
            restartButton.Click += delegate { restartButton.Enabled = false; action(); };
            Controls.Add(restartButton); TrackPointer(restartButton);
        }
        void LayoutResults() {
            // A visible popup is frozen as a whole while it is rebuilt, so no half-built list, no jump to the top
            // and no resizing in steps is ever drawn. Only the finished state appears.
            bool frozen = IsHandleCreated && Visible && !IsDisposed;
            if (frozen) SendMessage(Handle, 0x000B, IntPtr.Zero, IntPtr.Zero);
            SendMessage(message.Handle, 0x000B, IntPtr.Zero, IntPtr.Zero);
            var committedSettings = AppSettings.Current;
            if (settingsPreview) AppSettings.Current = renderSettings;
            // The layout sets size and position several times while it measures; the window itself moves only once at the end.
            deferBounds = frozen;
            try { LayoutResultsCore(); RestoreScroll(); }
            finally {
                AppSettings.Current = committedSettings;
                pendingScroll = null; pendingScrollSeries = null;
                deferBounds = false;
                SendMessage(message.Handle, 0x000B, new IntPtr(1), IntPtr.Zero);
                ResumeLayout();
                if (frozen) {
                    SetWindowPos(Handle, IntPtr.Zero, Left, Top, Width, Height, 0x0014);
                    UpdateWheelTarget();
                    SendMessage(Handle, 0x000B, new IntPtr(1), IntPtr.Zero); Refresh();
                } else { message.Invalidate(); Invalidate(true); }
            }
        }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        bool deferBounds;
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            // While deferred, only the bookkeeping changes; LayoutResults applies the final bounds in one step.
            if (deferBounds && IsHandleCreated) { UpdateBounds(x, y, width, height); return; }
            base.SetBoundsCore(x, y, width, height, specified);
        }
        void LayoutResultsCore() {
            string body = String.Join("\n", results);
            if (resultList && linkRows != null) {
                var lines = new System.Collections.Generic.List<string>();
                int count = results.Length;
                for (int index = 0; index < count; index++) {
                    if (index > 0 && index < linkRows.Length && linkRows[index] != null && linkRows[index - 1] != null) {
                        var current = linkRows[index]; var previous = linkRows[index - 1];
                        bool categoryBreak = current.Group != previous.Group;
                        bool exactFilmBreak = current.Group == "Movies" && previous.Group == "Movies" && previous.Rank == 3 && current.Rank != 3;
                        string currentSeries = current.Media == null ? "" : (current.Media.Kind == "S" ? current.Media.Id : current.Media.Parent);
                        string previousSeries = previous.Media == null ? "" : (previous.Media.Kind == "S" ? previous.Media.Id : previous.Media.Parent);
                        bool seriesBreak = current.Group == "Series" && previous.Group == "Series" && currentSeries != previousSeries;
                        // The row with the selected release's details belongs directly above the first result.
                        bool afterMarked = previous.Media != null && previous.Media.Kind == "Q";
                        if (!afterMarked && (categoryBreak || exactFilmBreak || seriesBreak)) lines.Add("");
                    }
                    lines.Add(results[index]);
                }
                body = String.Join("\n", lines);
            }
            if (linkRows != null) {
                bool[] enabled = { AppSettings.Current.ShowResolution, AppSettings.Current.ShowCodec, AppSettings.Current.ShowSource, AppSettings.Current.ShowFileSize, AppSettings.Current.ShowRuntime };
                metadataColumns = AppSettings.Current.ColumnOrderIndices().Where(i => enabled[i]).ToArray();
                metadataWidths = new int[metadataColumns.Length]; metadataLeft = 18;
                int visibleCount = results.Length;
                badgeWidth = 0;
                for (int index = 0; index < visibleCount; index++) {
                    if (linkRows[index] == null || linkRows[index].Media == null || linkRows[index].Media.Kind == "S") continue;
                    if (AppSettings.Current.UpgradeCheck && linkRows[index].Verdict > 0) badgeWidth = Math.Max(badgeWidth, LongestLineWidth(VerdictLabel(linkRows[index].Verdict), bodyFont) + 22);
                    metadataLeft = Math.Max(metadataLeft, LongestLineWidth(results[index].Split('\n')[0].Replace("\t", "  "), emphasisFont) + 24);
                    var values = MetadataValues(linkRows[index].Media);
                    for (int column = 0; column < metadataColumns.Length; column++)
                        metadataWidths[column] = Math.Max(metadataWidths[column], LongestLineWidth(values[metadataColumns[column]], bodyFont) + 8);
                }
                for (int column = 0; column < metadataColumns.Length; column++)
                    metadataWidths[column] = Math.Max(metadataWidths[column], AppSettings.Current.ShowCategoryHeadings ? LongestLineWidth(Texts.Get(metadataKeys[metadataColumns[column]]), bodyFont) + 8 : 36);
                int sourceColumn = Array.IndexOf(metadataColumns, 2);
                if (sourceColumn >= 0 && Array.IndexOf(metadataColumns, 3) >= 0)
                    metadataWidths[sourceColumn] = Math.Max(24, metadataWidths[sourceColumn] - 6);
                if (metadataColumns.Length > 0 && AppSettings.Current.ShowCategoryHeadings && groups == null) body = "\u200d\n\u2060\n" + body;
            }
            int desiredWidth = Math.Max(LongestLineWidth(heading.Text, headingFont), LongestLineWidth(body, emphasisFont));
            if (linkRows != null && (metadataColumns.Length > 0 || badgeWidth > 0)) desiredWidth = Math.Max(desiredWidth, metadataLeft + metadataWidths.Sum() + badgeWidth + 12);
            // Room for the folder symbol at the right end of the rows.
            if (resultList && AppSettings.Current.FolderLink && linkRows != null && linkRows.Any(hit => hit != null && hit.Media != null && (hit.Media.Kind == "M" || hit.Media.Kind == "S") && !String.IsNullOrEmpty(hit.Media.Folder)))
                desiredWidth += 26;
            int detailsColumn = 48;
            var detailRows = Regex.Matches(body, @"^(.+\(\d{4}(?:–\d{4})?\))\t([^\r\n]+)$", RegexOptions.Multiline).Cast<Match>().ToArray();
            foreach (var detailRow in detailRows) {
                string prefix = detailRow.Groups[1].Value;
                int firstTab = prefix.IndexOf('\t');
                int prefixWidth = firstTab >= 0 ? 18 + LongestLineWidth(prefix.Substring(firstTab + 1), emphasisFont) : LongestLineWidth(prefix, emphasisFont);
                detailsColumn = Math.Max(detailsColumn, prefixWidth + 8);
            }
            foreach (var detailRow in detailRows)
                desiredWidth = Math.Max(desiredWidth, detailsColumn + LongestLineWidth(detailRow.Groups[2].Value, bodyFont));
            // Result lists show every row; beyond MaxVisibleRows the list scrolls instead of growing.
            int headerLines = body.StartsWith("‍\n⁠\n", StringComparison.Ordinal) ? 2 : 0;
            int capIndex = -1;
            if (resultList) {
                int position = 0;
                // With a series expanded, the list may grow to twice the rows before it scrolls.
                int rowLimit = seriesOpen ? MaxVisibleRows * 2 : MaxVisibleRows;
                for (int line = 0; line < headerLines + rowLimit && position >= 0; line++) { position = body.IndexOf('\n', position); if (position >= 0) position++; }
                if (position > 0 && position < body.Length) capIndex = position;
            }
            int scrollAllowance = capIndex >= 0 ? SystemInformation.VerticalScrollBarWidth + 10 : 0;
            int width = Math.Min(Math.Max(300, desiredWidth + 88 + scrollAllowance), area.Width - 16);
            int contentWidth = Math.Max(1, width - 80);
            int titleHeight = Math.Max(30, TextRenderer.MeasureText(heading.Text, headingFont, new Size(contentWidth, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
            int desiredBodyHeight = Math.Max(26, TextRenderer.MeasureText(body, emphasisFont, new Size(Math.Max(1, contentWidth - 24), Int32.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 10);
            int height = Math.Min(area.Height - 16, 40 + titleHeight + desiredBodyHeight);
            int bodyHeight = Math.Max(1, height - 40 - titleHeight);
            SuspendLayout();
            ClientSize = new Size(width, height);
            Location = new Point(area.Right - width - 8, area.Bottom - height - 8);
            heading.Bounds = new Rectangle(61, 18, contentWidth + 3, titleHeight);
            message.Bounds = new Rectangle(64, 24 + titleHeight, contentWidth, bodyHeight);
            message.ScrollBars = desiredBodyHeight > bodyHeight ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;
            message.Text = body;
            message.SelectAll(); message.SelectionFont = bodyFont; message.SelectionBackColor = Color.White; message.SelectionColor = message.ForeColor;
            if (resultList) message.SelectionTabs = new[] { 18, detailsColumn };
            if (body.StartsWith("\u200d\n\u2060\n", StringComparison.Ordinal)) {
                // The two placeholder lines for the column headings must not leave a mark: in the tiny gap font
                // Windows draws the supposedly invisible character as a single dot in the text color.
                message.Select(0, 4); message.SelectionColor = Color.White;
                message.Select(2, 2);
                using (var metrics = message.CreateGraphics())
                using (var gapFont = new Font(bodyFont.FontFamily, 3 + 3 * 72f / metrics.DpiY, FontStyle.Regular))
                    message.SelectionFont = gapFont;
            }
            foreach (Match branch in Regex.Matches(body, @"^\t[├└]─", RegexOptions.Multiline)) {
                message.Select(branch.Index, branch.Length); message.SelectionFont = treeFont;
            }
            if (resultList) {
                foreach (Match marker in Regex.Matches(body, @"^[ \t]*([✓?])(?=[ \t])", RegexOptions.Multiline)) {
                    var mark = marker.Groups[1];
                    message.Select(mark.Index, mark.Length); message.SelectionFont = emphasisFont;
                    message.SelectionColor = mark.Value == "✓" ? Color.FromArgb(22, 166, 106) : Color.FromArgb(190, 45, 45);
                }
            }
            if (groups != null) {
                foreach (Match line in Regex.Matches(body, @"^.+$", RegexOptions.Multiline)) {
                    if (line.Value == Texts.Get("Media.Movies") || line.Value == Texts.Get("Media.SeriesResults")) {
                        message.Select(line.Index, line.Length); message.SelectionFont = sectionFont;
                    }
                }
            }
            var exactRanges = new System.Collections.Generic.List<Tuple<int, int>>();
            if (linkRows != null) {
                int cursor = 0, count = results.Length;
                for (int index = 0; index < count && index < linkRows.Length; index++) {
                    int start = body.IndexOf(results[index], cursor, StringComparison.Ordinal);
                    if (start < 0) continue;
                    cursor = start + results[index].Length;
                    if (linkRows[index] != null && linkRows[index].Rank == 3) exactRanges.Add(Tuple.Create(start, cursor));
                }
            }
            foreach (Match word in Regex.Matches(body, @"[\p{L}\p{N}]+")) {
                if (exactRanges.Any(range => word.Index >= range.Item1 && word.Index < range.Item2)) continue;
                if (!AppSettings.Current.HighlightSearchWords || !HighlightWord(query, word.Value)) continue;
                message.Select(word.Index, word.Length); message.SelectionFont = emphasisFont;
                message.SelectionBackColor = Color.FromArgb(255, 238, 156);
            }
            if (resultList) {
                foreach (Match year in Regex.Matches(body, @"\(\d{4}(?:–\d{4})?\)(?=\t|\s*(?:·|—|-|⊞|⊟|\r?$))", RegexOptions.Multiline)) {
                    message.Select(year.Index, year.Length);
                    message.SelectionFont = emphasisFont;
                    message.SelectionColor = Color.FromArgb(185, 85, 15);
                    int detailsStart = year.Index + year.Length;
                    int detailsEnd = body.IndexOf('\n', detailsStart);
                    if (detailsEnd < 0) detailsEnd = body.Length;
                    if (detailsStart >= body.Length || (body[detailsStart] != '\t' && !body.Substring(detailsStart, detailsEnd - detailsStart).TrimStart().StartsWith("·", StringComparison.Ordinal))) continue;
                    message.Select(detailsStart, detailsEnd - detailsStart);
                    message.SelectionColor = Color.FromArgb(34, 83, 180);
                    for (int character = body.IndexOf('·', detailsStart); character >= 0 && character < detailsEnd; character = body.IndexOf('·', character + 1)) {
                        message.Select(character, 1); message.SelectionColor = message.ForeColor;
                    }
                }
            }
            if (!resultList) {
                foreach (Match date in Regex.Matches(body, @"\(\d{2}\.\d{2}\.\d{4}(?:–\d{4})?\)")) {
                    message.Select(date.Index, date.Length);
                    message.SelectionColor = Color.FromArgb(110, 110, 110);
                }
            }
            if (resultList && linkRows != null) {
                int episodeCursor = 0;
                int episodeCount = results.Length;
                for (int index = 0; index < episodeCount && index < linkRows.Length; index++) {
                    int rowStart = body.IndexOf(results[index], episodeCursor, StringComparison.Ordinal);
                    if (rowStart < 0) continue;
                    episodeCursor = rowStart + results[index].Length;
                    var hit = linkRows[index];
                    if (hit == null || hit.Media == null || hit.Media.Kind != "E") continue;
                    var episodeNumber = Regex.Match(results[index], @"\bS\d{2,3}E\d{2,4}\b");
                    if (!episodeNumber.Success) continue;
                    message.Select(rowStart + episodeNumber.Index, episodeNumber.Length);
                    message.SelectionColor = Color.FromArgb(34, 83, 180);
                }
            }
            titleLinks.Clear();
            if (linkRows != null) {
                int cursor = 0, count = results.Length;
                for (int index = 0; index < count && index < linkRows.Length; index++) {
                    int rowStart = body.IndexOf(results[index], cursor, StringComparison.Ordinal);
                    if (rowStart < 0) continue;
                    cursor = rowStart + results[index].Length;
                    var hit = linkRows[index];
                    if (hit == null || hit.Media == null || String.IsNullOrEmpty(hit.Media.Title)) continue;
                    if (hit.Media.Kind == "E" && !String.IsNullOrEmpty(hit.Media.SeriesTitle)) {
                        int seriesOffset = results[index].IndexOf(hit.Media.SeriesTitle + " · ", StringComparison.Ordinal);
                        if (seriesOffset >= 0) {
                            message.Select(rowStart + seriesOffset, hit.Media.SeriesTitle.Length);
                            message.SelectionFont = emphasisFont;
                        }
                    }
                    int offset = results[index].LastIndexOf(hit.Media.Title, StringComparison.Ordinal);
                    if (offset < 0) continue;
                    int start = rowStart + offset;
                    bool linked = AppSettings.Current.ImdbLinks && hit.ImdbUrl.Length > 0;
                    if (linked) titleLinks.Add(new TitleLink { Start = start, Length = hit.Media.Title.Length, Url = hit.ImdbUrl });
                    message.Select(start, hit.Media.Title.Length);
                    message.SelectionFont = linked ? strongLinkFont : emphasisFont;
                }
            }
            seriesToggles.Clear();
            if (linkRows != null) {
                int cursor = 0, count = results.Length;
                for (int index = 0; index < count && index < linkRows.Length; index++) {
                    int rowStart = body.IndexOf(results[index], cursor, StringComparison.Ordinal);
                    if (rowStart < 0) continue;
                    cursor = rowStart + results[index].Length;
                    var hit = linkRows[index];
                    if (hit != null && hit.Media != null && hit.Media.Kind == "Q") {
                        message.Select(rowStart, results[index].Length);
                        message.SelectionFont = bodyFont; message.SelectionBackColor = Color.White;
                        message.SelectionColor = Color.FromArgb(130, 140, 150);
                        continue;
                    }
                    if (hit == null || hit.Media == null || hit.Media.Kind != "S" || !expandableSeries.Contains(hit.Media.Id ?? "")) continue;
                    string mark = results[index].EndsWith("  " + ExpandMark, StringComparison.Ordinal) ? ExpandMark : results[index].EndsWith("  " + CollapseMark, StringComparison.Ordinal) ? CollapseMark : null;
                    if (mark == null) continue;
                    var toggle = new SeriesToggle { Start = cursor - mark.Length, Length = mark.Length, Id = hit.Media.Id ?? "" };
                    seriesToggles.Add(toggle);
                    // The character only reserves the place; a drawn box with a plus or minus sits on top of it.
                    message.Select(toggle.Start, toggle.Length);
                    message.SelectionFont = emphasisFont; message.SelectionBackColor = Color.White;
                    message.SelectionColor = Color.White;
                    var box = new ExpandBox { Open = mark == CollapseMark, SeriesId = toggle.Id, CharacterIndex = toggle.Start, Cursor = Cursors.Hand, Size = new Size(13, 13), Location = new Point(-200, -200) };
                    box.Click += delegate {
                        string series = box.SeriesId;
                        // Toggling rebuilds the list and disposes this box, so it must not happen inside its own click.
                        BeginInvoke((Action)delegate { if (!IsDisposed) ToggleSeries(series); });
                    };
                    pendingBoxes.Add(box);
                }
            }
            foreach (var box in expandBoxes) box.Dispose(); expandBoxes.Clear();
            foreach (var box in pendingBoxes) {
                Point mark = message.GetPositionFromCharIndex(box.CharacterIndex);
                box.DocumentX = mark.X; box.DocumentY = mark.Y + ScrollOffset();
                expandBoxes.Add(box); message.Controls.Add(box); TrackPointer(box);
            }
            pendingBoxes.Clear();
            // Folder symbol at the end of movie and series rows only; single episodes stay without it.
            foreach (var old in folderBoxes) old.Dispose(); folderBoxes.Clear();
            if (resultList && linkRows != null && AppSettings.Current.FolderLink) {
                int folderCursor = 0;
                for (int index = 0; index < results.Length && index < linkRows.Length; index++) {
                    int rowStart = body.IndexOf(results[index], folderCursor, StringComparison.Ordinal);
                    if (rowStart < 0) continue;
                    folderCursor = rowStart + results[index].Length;
                    var hit = linkRows[index];
                    if (hit == null || hit.Media == null || String.IsNullOrEmpty(hit.Media.Folder)) continue;
                    if (hit.Media.Kind != "M" && hit.Media.Kind != "S") continue;
                    var folderBox = new FolderBox { Folder = hit.Media.Folder, Cursor = Cursors.Hand, Size = new Size(16, 13), Location = new Point(-200, -200) };
                    folderBox.Click += delegate { OpenFolder(folderBox.Folder); };
                    folderBox.DocumentY = message.GetPositionFromCharIndex(rowStart).Y + ScrollOffset();
                    folderBoxes.Add(folderBox); message.Controls.Add(folderBox); TrackPointer(folderBox);
                }
            }
            message.Select(0, 0); message.ScrollToCaret();
            if (resultList) {
                heading.Top = 14;
                message.Top = heading.Bottom;
                int renderedHeight = message.GetPositionFromCharIndex(message.TextLength).Y + (int)Math.Ceiling(emphasisFont.GetHeight()) + 3;
                // Cut exactly at a row boundary so no half row shows at the bottom.
                int cappedHeight = capIndex >= 0 ? message.GetPositionFromCharIndex(capIndex).Y + 1 : renderedHeight;
                message.Height = Math.Min(Math.Max(22, Math.Min(renderedHeight, cappedHeight)), Math.Max(1, area.Height - message.Top - 30));
                message.ScrollBars = renderedHeight > message.Height ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;
                height = Math.Min(area.Height - 16, Math.Max(78, message.Bottom + 12));
                ClientSize = new Size(width, height);
                Location = new Point(area.Right - width - 8, area.Bottom - height - 8);
            }
            close.Bounds = new Rectangle(width - 24, 5, 20, 22);
            if (!resultList && !compactStartup) {
                heading.Top = 14;
                message.Top = heading.Bottom + 2;
                int renderedHeight = message.GetPositionFromCharIndex(message.TextLength).Y + (int)Math.Ceiling(bodyFont.GetHeight()) + 3;
                message.Height = Math.Min(Math.Max(22, renderedHeight), Math.Max(1, area.Height - message.Top - 30));
                message.ScrollBars = renderedHeight > message.Height ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;
                height = Math.Min(area.Height - 16, Math.Max(78, message.Bottom + 14));
                ClientSize = new Size(width, height);
                Location = new Point(area.Right - width - 8, area.Bottom - height - 8);
            }
            if (compactStartup) {
                int compactWidth = Math.Min(Math.Max(280, Math.Max(LongestLineWidth(heading.Text, headingFont), LongestLineWidth(body, bodyFont)) + 88), area.Width - 16);
                int compactContent = Math.Max(1, compactWidth - 80);
                int compactBodyHeight = Math.Max(22, TextRenderer.MeasureText(body, bodyFont, new Size(compactContent, Int32.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 3);
                int compactHeight = Math.Min(area.Height - 16, Math.Max(66, 46 + compactBodyHeight));
                ClientSize = new Size(compactWidth, compactHeight);
                Location = new Point(area.Right - compactWidth - 8, area.Bottom - compactHeight - 8);
                heading.Bounds = new Rectangle(61, 12, compactContent + 3, 22);
                message.Bounds = new Rectangle(64, 34, compactContent, Math.Max(1, compactHeight - 46));
                close.Bounds = new Rectangle(compactWidth - 20, 2, 18, 20);
            }
            if (String.IsNullOrEmpty(heading.Text)) {
                heading.Visible = false;
                int removedHeight = Math.Max(0, message.Top - 16);
                message.Top -= removedHeight;
                ClientSize = new Size(ClientSize.Width, Math.Max(66, ClientSize.Height - removedHeight));
                Location = new Point(area.Right - Width - 8, area.Bottom - Height - 8);
                if (results.Length == 1 && groups == null) {
                    int textHeight = message.GetPositionFromCharIndex(message.TextLength).Y + (int)Math.Ceiling(bodyFont.GetHeight()) + 3;
                    message.Height = Math.Min(textHeight, ClientSize.Height - 16);
                    message.Top = Math.Max(8, (ClientSize.Height - textHeight) / 2);
                }
            }
            BuildMetadata(body);
            PositionExpandBoxes();
            CenterBrandLogo();
            ResumeLayout();
            UpdateQuietScroll();
            UpdateWheelTarget();
        }
        void UpdateQuietScroll() {
            if (quietScroll == null) {
                quietScroll = new QuietScroll(message);
                Controls.Add(quietScroll); TrackPointer(quietScroll);
            }
            quietScroll.Visible = message.Visible && message.ScrollBars == RichTextBoxScrollBars.Vertical;
            quietScroll.Bounds = new Rectangle(message.Right - SystemInformation.VerticalScrollBarWidth - 1, message.Top, SystemInformation.VerticalScrollBarWidth + 1, message.Height);
            quietScroll.TrackTop = Math.Min(Math.Max(0, close.Bottom + 4 - message.Top) + 50, Math.Max(0, (message.Height - 24) / 2));
            quietScroll.TrackBottom = Math.Min(50, Math.Max(0, message.Height - quietScroll.TrackTop - 24));
            if (quietScroll.Visible && brandLogo != null) quietScroll.BringToFront(); quietScroll.Invalidate();
            if (settingsDots != null) settingsDots.BringToFront();
            close.BringToFront();
            if (brandLogo != null) brandLogo.BringToFront();
        }
        void BuildMetadata(string body) {
            foreach (var field in metadataFields) field.Dispose(); metadataFields.Clear();
            if (linkRows == null || (metadataColumns.Length == 0 && badgeWidth == 0)) return;
            if (metadataColumns.Length > 0 && AppSettings.Current.ShowCategoryHeadings) {
                if (groups == null) AddMetadata(new string[5], 0, true);
                else foreach (Match line in Regex.Matches(body, @"^.+$", RegexOptions.Multiline))
                    if (line.Value == Texts.Get("Media.Movies") || line.Value == Texts.Get("Media.SeriesResults")) { AddMetadata(new string[5], line.Index, true); break; }
            }
            int cursor = 0;
            for (int index = 0; index < results.Length; index++) {
                int start = body.IndexOf(results[index], cursor, StringComparison.Ordinal); if (start < 0) continue;
                cursor = start + results[index].Length;
                var hit = linkRows[index];
                if (hit == null || hit.Media == null || hit.Media.Kind == "S") continue;
                var field = AddMetadata(MetadataValues(hit.Media), start, false);
                field.Muted = hit.Media.Kind == "Q";
                if (hit.Verdict > 0 && badgeWidth > 0) {
                    field.Badge = VerdictLabel(hit.Verdict); field.BadgeWidth = badgeWidth;
                    switch (hit.Verdict) {
                        case ReleaseQuality.Better: field.BadgeBack = Color.FromArgb(225, 245, 238); field.BadgeFore = Color.FromArgb(15, 110, 86); break;
                        case ReleaseQuality.Worse: field.BadgeBack = Color.FromArgb(252, 235, 235); field.BadgeFore = Color.FromArgb(163, 45, 45); break;
                        case ReleaseQuality.Mixed: field.BadgeBack = Color.FromArgb(250, 238, 218); field.BadgeFore = Color.FromArgb(133, 79, 11); break;
                        default: field.BadgeBack = Color.FromArgb(238, 240, 243); field.BadgeFore = Color.FromArgb(95, 105, 115); break;
                    }
                }
            }
            PositionMetadata();
        }
        // Verdict of the upgrade check, in the language the popup currently renders in.
        string PopupText(string key) { return Texts.ForLanguage(key, (settingsPreview ? renderSettings : AppSettings.Current).Language == "en" ? "en" : "de"); }
        string VerdictLabel(int verdict) {
            switch (verdict) {
                case ReleaseQuality.Better: return "↑ " + PopupText("Popup.VerdictBetter");
                case ReleaseQuality.Equal: return "= " + PopupText("Popup.VerdictEqual");
                case ReleaseQuality.Worse: return "↓ " + PopupText("Popup.VerdictWorse");
                case ReleaseQuality.Mixed: return "↕ " + PopupText("Popup.VerdictMixed");
                default: return "";
            }
        }
        internal string VerdictTextAt(int resultIndex) {
            var field = metadataFields.Where(f => !f.Header && !f.Muted).ElementAtOrDefault(resultIndex);
            return field == null ? "" : field.Badge;
        }
        internal bool MarkedRowVisible { get { return metadataFields.Any(f => f.Muted); } }
        MetadataLine AddMetadata(string[] values, int index, bool header) {
            if (header) values = metadataKeys.Select(key => Texts.Get(key)).ToArray();
            var field = new MetadataLine { Values = values, Columns = metadataColumns, Widths = metadataWidths, CharacterIndex = index, Header = header, Font = bodyFont, BackColor = Color.White };
            if (header) field.ColumnMoved = delegate(int from, int to) { MoveMetadataColumn(from, to); };
            field.DocumentY = message.GetPositionFromCharIndex(index).Y + ScrollOffset();
            metadataFields.Add(field); message.Controls.Add(field); TrackPointer(field);
            return field;
        }
        readonly System.Collections.Generic.List<ExpandBox> expandBoxes = new System.Collections.Generic.List<ExpandBox>(), pendingBoxes = new System.Collections.Generic.List<ExpandBox>();
        internal int ExpandBoxCount { get { return expandBoxes.Count; } }
        // Drawn expander behind a series row: a small circle with a plus (closed) or minus (open).
        sealed class ExpandBox : Control {
            internal bool Open; internal string SeriesId; internal int CharacterIndex, DocumentX, DocumentY;
            bool hovered;
            internal ExpandBox() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, false); BackColor = Color.White; }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                var frame = new Rectangle(0, 0, Width - 1, Height - 1);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var fill = new SolidBrush(hovered ? Color.FromArgb(226, 236, 252) : Color.White)) e.Graphics.FillEllipse(fill, frame);
                using (var border = new Pen(hovered ? Color.FromArgb(34, 83, 180) : Color.FromArgb(110, 140, 195))) e.Graphics.DrawEllipse(border, frame);
                // The sign itself is drawn on whole pixels so it stays crisp.
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                using (var sign = new Pen(Color.FromArgb(34, 83, 180))) {
                    int middle = Width / 2, reach = Math.Max(2, Width / 2 - 3);
                    e.Graphics.DrawLine(sign, middle - reach, Height / 2, middle + reach, Height / 2);
                    if (!Open) e.Graphics.DrawLine(sign, middle, Height / 2 - reach, middle, Height / 2 + reach);
                }
            }
        }
        // Folder symbol: a drawn folder that opens the folder of its row, but only after the source has been checked.
        readonly System.Collections.Generic.List<FolderBox> folderBoxes = new System.Collections.Generic.List<FolderBox>();
        internal int FolderBoxCount { get { return folderBoxes.Count; } }
        sealed class FolderBox : Control {
            internal string Folder; internal int DocumentY;
            bool hovered;
            internal FolderBox() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, false); BackColor = Color.White; }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color line = hovered ? Color.FromArgb(34, 83, 180) : Color.FromArgb(110, 140, 195);
                using (var fill = new SolidBrush(hovered ? Color.FromArgb(226, 236, 252) : Color.FromArgb(240, 244, 250)))
                using (var outline = new Pen(line)) {
                    var tab = new[] { new PointF(1.5f, 11.5f), new PointF(1.5f, 2.5f), new PointF(6f, 2.5f), new PointF(7.5f, 4.5f), new PointF(14.5f, 4.5f), new PointF(14.5f, 11.5f) };
                    e.Graphics.FillPolygon(fill, tab); e.Graphics.DrawPolygon(outline, tab);
                }
            }
        }
        // Checks reachability on a worker thread with a time limit, so an offline NAS cannot freeze the popup.
        internal static bool FolderReachable(string folder, int timeoutMs) {
            var check = System.Threading.Tasks.Task.Run(() => { try { return System.IO.Directory.Exists(folder); } catch { return false; } });
            return check.Wait(timeoutMs) && check.Result;
        }
        // Only one folder check at a time: further clicks are ignored until the check and any message are finished.
        bool folderCheckBusy;
        async void OpenFolder(string folder) {
            if (folderCheckBusy) return;
            folderCheckBusy = true;
            try {
                bool reachable = await System.Threading.Tasks.Task.Run(() => FolderReachable(folder, 3000));
                if (IsDisposed) return;
                if (!reachable) { MessageBox.Show(this, Texts.Get("Popup.SourceOffline"), Texts.Get("Application.Name"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = false }); }
                catch { MessageBox.Show(this, Texts.Get("Popup.SourceOffline"), Texts.Get("Application.Name"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            } finally { folderCheckBusy = false; }
        }
        void PositionExpandBoxes() {
            int scroll = ScrollOffset(), rowHeight = (int)Math.Ceiling(bodyFont.GetHeight()) + 3;
            foreach (var box in folderBoxes) {
                int y = box.DocumentY - scroll + Math.Max(0, (rowHeight - box.Height) / 2);
                bool visible = y + box.Height > 0 && y < message.ClientSize.Height;
                box.Location = visible ? new Point(message.ClientSize.Width - box.Width - 6, y) : new Point(-200, -200);
                box.Visible = visible;
            }
            foreach (var box in expandBoxes) {
                int y = box.DocumentY - scroll + Math.Max(0, (rowHeight - box.Height) / 2);
                bool visible = y + box.Height > 0 && y < message.ClientSize.Height;
                // A box whose row is scrolled out of view is parked outside the list as well as hidden: while the popup
                // itself is not shown yet, Visible reads false for every child, so hiding alone cannot be relied on.
                box.Location = visible ? new Point(box.DocumentX, y) : new Point(-200, -200);
                box.Visible = visible;
            }
        }
        internal bool ExpandBoxesInPlace {
            get {
                int scroll = ScrollOffset();
                return expandBoxes.All(box => {
                    int rowTop = box.DocumentY - scroll;
                    bool rowInView = rowTop + box.Height > 0 && rowTop < message.ClientSize.Height;
                    return rowInView ? Math.Abs(box.Top - rowTop) <= 8 && box.Left == box.DocumentX : !message.ClientRectangle.IntersectsWith(box.Bounds);
                });
            }
        }
        void PositionMetadata() {
            PositionExpandBoxes();
            int scroll = ScrollOffset(), rowHeight = (int)Math.Ceiling(bodyFont.GetHeight()) + 3, totalWidth = metadataWidths.Sum();
            message.SuspendLayout();
            try {
            foreach (var field in metadataFields) {
                int y = field.DocumentY - scroll;
                bool visible = y + rowHeight > 0 && y < message.ClientSize.Height;
                if (visible) {
                    int left = field.Header ? 0 : metadataLeft;
                    field.TextOffset = field.Header ? metadataLeft : 0;
                    int width = field.Header ? Math.Max(1, ClientSize.Width - 30 - message.Left) : Math.Max(1, totalWidth + badgeWidth);
                    field.Bounds = new Rectangle(left, y, width, rowHeight);
                }
                if (field.Visible != visible) field.Visible = visible;
            }
            } finally { message.ResumeLayout(false); }
        }
        internal Point MetadataValuePosition(string value) {
            foreach (var field in metadataFields.Where(f => !f.Header)) {
                int x = field.Left;
                for (int column = 0; column < field.Columns.Length; column++) {
                    if (field.Values[field.Columns[column]] == value) return new Point(x, field.Top);
                    x += field.Widths[column];
                }
            }
            return new Point(-1, -1);
        }
        internal int MetadataHeaderCount { get { return metadataFields.Count(f => f.Header); } }
        // Moves one detail column in the popup: positions refer to the visible columns, the hidden ones keep their place.
        internal static int[] MoveColumn(int[] order, int from, int to) {
            if (from < 0 || from >= order.Length || to < 0 || to >= order.Length || from == to) return (int[])order.Clone();
            var result = new System.Collections.Generic.List<int>(order);
            int item = result[from]; result.RemoveAt(from); result.Insert(to, item);
            return result.ToArray();
        }
        void MoveMetadataColumn(int from, int to) {
            // The full order is the visible columns in their new order, followed by the hidden ones in their stored order.
            int[] stored = AppSettings.Current.ColumnOrderIndices();
            int[] moved = MoveColumn(metadataColumns, from, to);
            var full = new System.Collections.Generic.List<int>(moved);
            foreach (int key in stored) if (!full.Contains(key)) full.Add(key);
            AppSettings.Current.ColumnOrder = String.Join(",", full);
            try { AppSettings.Current.Save(); } catch (Exception) { }
            BeginInvoke((Action)delegate { if (!IsDisposed) LayoutResults(); });
        }
        sealed class MetadataLine : Control {
            internal string[] Values; internal int[] Columns, Widths; internal int CharacterIndex, DocumentY; internal bool Header;
            internal int FadeLeft = 30, FadeRight = 10, TextOffset;
            // Muted: the row with the selected release's own details. Badge: verdict pill behind the columns.
            internal bool Muted; internal string Badge = ""; internal int BadgeWidth; internal Color BadgeBack, BadgeFore;
            // Header only: dragging a column heading moves that column (widths stay fixed).
            internal Action<int, int> ColumnMoved;
            int dragFrom = -1, dropColumn = -1;
            internal MetadataLine() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, false); }
            // While a heading is dragged: the column it would land on is tinted, with a line where it would be inserted.
            void PaintDropTarget(Graphics graphics) {
                if (dragFrom < 0 || dropColumn < 0 || dropColumn >= Columns.Length) return;
                int left = TextOffset;
                for (int column = 0; column < dropColumn; column++) left += Widths[column];
                var target = new Rectangle(left, 1, Widths[dropColumn] - 2, Height - 2);
                using (var tint = new SolidBrush(Color.FromArgb(226, 236, 252))) graphics.FillRectangle(tint, target);
                // A soft outline around the tinted column, no hard line.
                using (var outline = new Pen(Color.FromArgb(170, 195, 232))) graphics.DrawRectangle(outline, target);
            }
            protected override void OnMouseMove(MouseEventArgs e) {
                base.OnMouseMove(e);
                if (dragFrom < 0) return;
                int column = ColumnAt(e.X);
                if (column != dropColumn) { dropColumn = column; Invalidate(); }
            }
            int ColumnAt(int x) {
                int position = TextOffset;
                for (int column = 0; column < Columns.Length; column++) {
                    if (x < position + Widths[column]) return column;
                    position += Widths[column];
                }
                return -1;
            }
            protected override void OnMouseDown(MouseEventArgs e) {
                base.OnMouseDown(e);
                if (Header && ColumnMoved != null && e.Button == MouseButtons.Left) { int column = ColumnAt(e.X); if (column >= 0) { dragFrom = column; Capture = true; Cursor = Cursors.SizeWE; } }
            }
            protected override void OnMouseUp(MouseEventArgs e) {
                base.OnMouseUp(e);
                if (dragFrom < 0) return;
                int from = dragFrom, to = ColumnAt(e.X);
                dragFrom = -1; dropColumn = -1; Capture = false; Cursor = Cursors.Default; Invalidate();
                if (to >= 0 && to != from) ColumnMoved(from, to);
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e); int x = TextOffset;
                if (Header) PaintDropTarget(e.Graphics);
                using (var headerFont = new Font(Font.FontFamily, 9)) {
                    for (int column = 0; column < Columns.Length; column++) {
                        int key = Columns[column];
                        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                        // All detail columns, headings included, are centred.
                        flags |= TextFormatFlags.HorizontalCenter;
                        TextRenderer.DrawText(e.Graphics, Values[key] ?? "", Header ? headerFont : Font, new Rectangle(x, 0, Widths[column] - 8, Height), Header || Muted ? Color.FromArgb(130, 140, 150) : Color.FromArgb(34, 83, 180), flags);
                        x += Widths[column];
                    }
                    if (Badge.Length > 0 && BadgeWidth > 8) {
                        var pill = new Rectangle(x + 2, 1, BadgeWidth - 8, Math.Max(1, Height - 4));
                        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                        using (var brush = new SolidBrush(BadgeBack)) {
                            int corner = 8;
                            path.AddArc(pill.Left, pill.Top, corner, corner, 180, 90); path.AddArc(pill.Right - corner, pill.Top, corner, corner, 270, 90);
                            path.AddArc(pill.Right - corner, pill.Bottom - corner, corner, corner, 0, 90); path.AddArc(pill.Left, pill.Bottom - corner, corner, corner, 90, 90);
                            path.CloseFigure(); e.Graphics.FillPath(brush, path);
                        }
                        TextRenderer.DrawText(e.Graphics, Badge, headerFont, pill, BadgeFore, BadgeBack, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
                if (Header) {
                    Color lineColor = Color.FromArgb(230, 233, 237);
                    for (int pixel = 0; pixel < Width; pixel++) {
                        float alpha = Math.Min(1f, Math.Min((float)pixel / Math.Max(1, FadeLeft), (float)(Width - 1 - pixel) / Math.Max(1, FadeRight)));
                        using (var brush = new SolidBrush(Color.FromArgb((int)(255 * alpha), lineColor)))
                            e.Graphics.FillRectangle(brush, pixel, Height - 2, 1, 1);
                    }
                }
            }
        }
        sealed class SettingsDots : Control {
            bool hovered;
            internal SettingsDots() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, false); }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(hovered ? Color.FromArgb(34, 83, 180) : Color.FromArgb(130, 140, 150)))
                    for (int dot = 0; dot < 3; dot++)
                        e.Graphics.FillRectangle(brush, Width / 2 - 5 + dot * 4, Height / 2 - 1, 2, 2);
            }
        }
        sealed class QuietScroll : Control {
            readonly RichTextBox target;
            bool hover; int dragOffset;
            internal int TrackTop, TrackBottom;
            internal QuietScroll(RichTextBox target) {
                this.target = target; BackColor = Color.White; DoubleBuffered = true; TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
            }
            ScrollInfo Info() {
                var info = new ScrollInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollInfo)), Mask = 0x17 };
                GetScrollInfo(target.Handle, 1, ref info); return info;
            }
            Rectangle Thumb(ScrollInfo info) {
                int range = Math.Max(1, info.Max - info.Min + 1);
                int trackHeight = Math.Max(1, Height - TrackTop - TrackBottom);
                int size = Math.Min(trackHeight, Math.Max(24, (int)((long)trackHeight * info.Page / range)));
                int travel = Math.Max(0, trackHeight - size);
                int maxPos = Math.Max(1, range - (int)info.Page);
                return new Rectangle(Width - 7, TrackTop + (int)((long)travel * (info.Pos - info.Min) / maxPos), 3, size);
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                using (var brush = new SolidBrush(hover || Capture ? Color.FromArgb(185, 191, 198) : Color.FromArgb(224, 228, 232)))
                    e.Graphics.FillRectangle(brush, Thumb(Info()));
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) {
                base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
                var thumb = Thumb(Info()); dragOffset = thumb.Contains(e.Location) ? e.Y - thumb.Top : thumb.Height / 2;
                Capture = true; MoveThumb(e.Y);
            }
            void MoveThumb(int y) {
                var info = Info(); var thumb = Thumb(info);
                int travel = Math.Max(1, Height - TrackTop - TrackBottom - thumb.Height);
                int pos = info.Min + (int)((long)Math.Max(0, Math.Min(travel, y - TrackTop - dragOffset)) * Math.Max(0, info.Max - info.Min + 1 - (int)info.Page) / travel);
                SendMessage(target.Handle, 0x0115, new IntPtr((pos << 16) | 4), IntPtr.Zero); Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Capture) MoveThumb(e.Y); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Capture = false; Invalidate(); }
        }
        internal static bool HighlightWord(string search, string word) {
            string normalized = Catalog.Normalize(word);
            var terms = Regex.Matches(Catalog.Normalize(search), @"[\p{L}\p{N}]+").Cast<Match>().ToArray();
            return terms.Any(term => normalized == term.Value || (term.Length >= 5 && normalized.StartsWith(term.Value, StringComparison.Ordinal))) ||
                (terms.Length > 1 && terms[0].Length >= 3 && normalized.EndsWith(terms[0].Value, StringComparison.Ordinal));
        }
        static int LongestLineWidth(string text, Font font) {
            int width = 0;
            foreach (string line in text.Replace("\r", "").Split('\n'))
                width = Math.Max(width, TextRenderer.MeasureText(line, font, new Size(Int32.MaxValue, Int32.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
            return width;
        }
        internal bool PointerInside { get { return RectangleToScreen(ClientRectangle).Contains(Cursor.Position); } }
        int CharIndexAt(Point point) {
            if (!message.ClientRectangle.Contains(point) || message.TextLength == 0) return -1;
            int index = message.GetCharIndexFromPosition(point);
            Point position = message.GetPositionFromCharIndex(index);
            int width = TextRenderer.MeasureText(message.Text[index].ToString(), bodyFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2;
            if (point.X < position.X || point.X > position.X + width || point.Y < position.Y || point.Y >= position.Y + (int)Math.Ceiling(bodyFont.GetHeight()) + 2) return -1;
            return index;
        }
        internal string TitleUrlAt(Point point) {
            int index = CharIndexAt(point);
            if (index < 0) return "";
            foreach (var link in titleLinks) if (index >= link.Start && index < link.Start + link.Length) return link.Url;
            return "";
        }
        void TrackPointer(Control control) {
            control.MouseEnter += delegate { UpdateLifetime(); };
            control.MouseLeave += delegate { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)delegate { if (!IsDisposed) UpdateLifetime(); }); };
            foreach (Control child in control.Controls) TrackPointer(child);
        }
        internal void BeginFade() {
            lifetime.Stop();
            visibleClock.Stop();
            if (PointerInside) { UpdateLifetime(); return; }
            if (!ForceFade && !AppSettings.Current.FadePopups) { Close(); return; }
            fadeClock.Restart(); fadeTimer.Start();
        }
        internal void UpdateLifetime() {
            if (KeepOpen) { visibleClock.Stop(); lifetime.Stop(); fadeTimer.Stop(); Opacity = TargetOpacity; return; }
            if (PointerInside) { visibleClock.Stop(); lifetime.Stop(); fadeTimer.Stop(); fadeClock.Reset(); Opacity = TargetOpacity; }
            else if (!lifetime.Enabled && !fadeTimer.Enabled) {
                int remaining = (int)Math.Max(1, displayDuration - visibleClock.ElapsedMilliseconds);
                lifetime.Interval = remaining;
                visibleClock.Start();
                lifetime.Start();
            }
        }
        // Windows 11: rounded corners with a matching rounded border. Older systems keep the square border.
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        bool roundedCorners;
        DropShadow shadow;
        internal bool RoundedCorners { get { return roundedCorners; } }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            if (shadow == null) shadow = new DropShadow(this, 12, 4, 0.45, 8);
            roundedCorners = false;
            try {
                int round = 2; // DWMWCP_ROUND
                if (DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)) != 0) return;
                roundedCorners = true;
                int border = 207 | (216 << 8) | (225 << 16); // COLORREF of the previous border color
                DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            if (!roundedCorners) ControlPaint.DrawBorder(e.Graphics, ClientRectangle, Color.FromArgb(207, 216, 225), ButtonBorderStyle.Solid);
        }
        protected override void Dispose(bool disposing) {
            if (disposing) ClearWheelTarget();
            if (disposing && shadow != null) shadow.Dispose();
            if (disposing) { lifetime.Dispose(); fadeTimer.Dispose(); }
            base.Dispose(disposing);
            if (disposing && brandImage != null) brandImage.Dispose();
            if (disposing) { headingFont.Dispose(); symbolFont.Dispose(); bodyFont.Dispose(); emphasisFont.Dispose(); sectionFont.Dispose(); linkFont.Dispose(); strongLinkFont.Dispose(); treeFont.Dispose(); }
        }
        sealed class CopyProgress : Control {
            internal int Percent;
            internal CopyProgress() { DoubleBuffered = true; BackColor = Color.White; Font = new Font("Segoe UI", 9); }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                var label = new Rectangle(0, 0, Math.Max(1, Width - 45), 20);
                TextRenderer.DrawText(e.Graphics, Text, Font, label, Color.FromArgb(75, 94, 120), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics, Percent + "%", Font, new Rectangle(Width - 45, 0, 45, 20), Color.FromArgb(22, 140, 100), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                var track = new Rectangle(0, 25, Width, 7);
                using (var brush = new SolidBrush(Color.FromArgb(231, 236, 242))) e.Graphics.FillRectangle(brush, track);
                int fill = (int)(Width * (Percent / 100.0));
                if (fill > 0) using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(track, Color.FromArgb(31, 155, 187), Color.FromArgb(22, 166, 106), 0f)) e.Graphics.FillRectangle(brush, new Rectangle(0, 25, fill, 7));
            }
            protected override void Dispose(bool disposing) { if (disposing) Font.Dispose(); base.Dispose(disposing); }
        }
        sealed class ResultText : RichTextBox {
            int wheelRemainder;
            Point clickOrigin;
            bool titlePressed;
            internal event Action WheelScrolled;
            internal Func<Point, bool> IsTitleLink;
            // The text box base class raises its own click on every mouse-up; only the click verified below may count,
            // otherwise each physical click arrives twice.
            bool deliberateClick;
            protected override void OnMouseClick(MouseEventArgs e) { if (deliberateClick) base.OnMouseClick(e); }
            protected override void WndProc(ref Message m) {
                if (m.Msg == 0x0020 && (m.LParam.ToInt64() & 0xffff) == 1) {
                    var cursor = IsTitleLink != null && IsTitleLink(PointToClient(System.Windows.Forms.Cursor.Position)) ? Cursors.Hand : Cursors.Default;
                    SetCursor(cursor.Handle); m.Result = new IntPtr(1); return;
                }
                if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
                if (m.Msg == 0x0301 || m.Msg == 0x007B || m.Msg == 0x0100 || m.Msg == 0x0102) { m.Result = IntPtr.Zero; return; }
                if (m.Msg == 0x0201 || m.Msg == 0x0203) {
                    clickOrigin = new Point(unchecked((short)m.LParam.ToInt64()), unchecked((short)(m.LParam.ToInt64() >> 16)));
                    titlePressed = m.Msg == 0x0201;
                    Capture = true;
                    OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, clickOrigin.X, clickOrigin.Y, 0));
                    HideCaret(Handle); m.Result = IntPtr.Zero; return;
                }
                if (m.Msg == 0x0202) {
                    var point = new Point(unchecked((short)m.LParam.ToInt64()), unchecked((short)(m.LParam.ToInt64() >> 16)));
                    bool click = titlePressed && ClientRectangle.Contains(point) && Math.Abs(point.X - clickOrigin.X) <= 3 && Math.Abs(point.Y - clickOrigin.Y) <= 3;
                    titlePressed = false; Capture = false;
                    OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
                    if (click) {
                        deliberateClick = true;
                        try { OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0)); }
                        finally { deliberateClick = false; }
                    }
                    HideCaret(Handle); m.Result = IntPtr.Zero; return;
                }
                if (m.Msg == 0x0200 && Capture) {
                    var point = new Point(unchecked((short)m.LParam.ToInt64()), unchecked((short)(m.LParam.ToInt64() >> 16)));
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, point.X, point.Y, 0));
                    m.Result = IntPtr.Zero; return;
                }
                if (m.Msg == RoutedWheel) {
                    wheelRemainder += m.WParam.ToInt32();
                    int notches = wheelRemainder / 120; wheelRemainder %= 120;
                    int lines = SystemInformation.MouseWheelScrollLines;
                    if (lines < 0) lines = Math.Max(1, ClientSize.Height / Math.Max(1, Font.Height) - 1);
                    if (notches != 0 && lines > 0) SendMessage(Handle, 0x00B6, IntPtr.Zero, new IntPtr(-notches * lines));
                    if (WheelScrolled != null) WheelScrolled();
                    m.Result = IntPtr.Zero; return;
                }
                base.WndProc(ref m);
                if (m.Msg == 0x000F && Text.IndexOf('\u200b') >= 0) {
                    using (var graphics = CreateGraphics())
                    using (var pen = new Pen(Color.FromArgb(225, 229, 234))) {
                        int marker = Text.IndexOf('\u200b');
                        Point position = GetPositionFromCharIndex(marker);
                        int y = position.Y + (int)Math.Ceiling(Font.GetHeight() / 2);
                        if (y >= 0 && y < ClientSize.Height)
                            graphics.DrawLine(pen, 18, y, Math.Max(18, ClientSize.Width - 12), y);
                    }
                }
                if (m.Msg == 0x0007 || m.Msg == 0x000F) HideCaret(Handle);
            }
        }
    }
}
