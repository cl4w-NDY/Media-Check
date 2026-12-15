using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MediaCheck {
    internal sealed class SettingsDialog : Form {
        readonly ComboBox language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        readonly TextBox directory = new TextBox { Width = 400 };
        internal AppSettings Saved;
        DropShadow shadow;
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            if (shadow == null) shadow = new DropShadow(this, 10, 3, 0.25, 2);
        }
        protected override void Dispose(bool disposing) {
            if (disposing && shadow != null) shadow.Dispose();
            base.Dispose(disposing);
        }
        internal Func<AppSettings, Task> ApplySettings;
        internal Func<Task> RefreshDatabase;
        internal Action<AppSettings> PreviewSettings;
        internal Action<int> PreviewOpacityChanged;
        // Summary of the loaded library ("19989 Filme | 332 Serien | ... (06.11.2026)"), set by the tray after each load.
        internal static string LibraryInfo = "";
        SetupGuide setupGuide;
        Button setupSave;
        Control guideTarget;
        string guideKey;
        void ShowSetupGuide(Control target, string key) {
            guideTarget = target; guideKey = key;
            if (setupGuide == null) setupGuide = new SetupGuide();
            setupGuide.SaveHint = key == "Settings.GuideSave";
            setupGuide.ArrowVariant = setupGuide.SaveHint ? 2 : 0;
            setupGuide.TipStyle = key == "Settings.GuideLanguage" ? 0 : key == "Settings.GuideDirectory" ? 1 : 2;
            PositionSetupGuide();
            if (!setupGuide.Visible) setupGuide.Show(this);
        }
        void PositionSetupGuide() {
            if (setupGuide == null || guideTarget == null || IsDisposed) return;
            setupGuide.Greeting = Texts.ForLanguage("Settings.GuideGreeting", language.SelectedIndex == 1 ? "en" : "de");
            setupGuide.Text = Texts.ForLanguage(guideKey, language.SelectedIndex == 1 ? "en" : "de");
            setupGuide.Place(guideTarget.RectangleToScreen(guideTarget.ClientRectangle));
        }
        bool firstRunPlacement;
        void PositionFirstRun() {
            if (!firstRunPlacement) return;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
        }
        // Opening: the size is final after construction. Creating the window handles would otherwise
        // re-run the nested auto-size layout dozens of times, so layout stays paused until the window exists.
        readonly System.Collections.Generic.List<Control> pausedContainers = new System.Collections.Generic.List<Control>();
        void CollectContainers(Control parent) {
            foreach (Control child in parent.Controls) if (child is Panel) { CollectContainers(child); pausedContainers.Add(child); }
        }
        void PauseLayoutForOpening() {
            if (pausedContainers.Count > 0) return;
            CollectContainers(this);
            foreach (var container in pausedContainers) container.SuspendLayout();
            SuspendLayout();
        }
        void ResumeLayoutAfterOpening() {
            if (pausedContainers.Count == 0) return;
            ResumeLayout(false);
            foreach (var container in pausedContainers) container.ResumeLayout(true);
            pausedContainers.Clear();
            PerformLayout();
        }
        static T Paused<T>(T container) where T : Control { container.SuspendLayout(); return container; }
        protected override void OnShown(EventArgs e) {
            ResumeLayoutAfterOpening();
            base.OnShown(e);
            BeginInvoke((Action)delegate {
                if (IsDisposed) return;
                PerformLayout(); PositionFirstRun(); PositionSetupGuide();
                // No fade-in: the window appears at once, but only after it has been positioned.
                Opacity = 1;
            });
        }
        public SettingsDialog(bool firstRun = false) {
            firstRunPlacement = firstRun;
            Opacity = 0;
            SuspendLayout();
            Func<string, string> translate = key => Texts.ForLanguage(key, language.SelectedIndex == 1 ? "en" : language.SelectedIndex == 0 ? "de" : AppSettings.Current.Language);
            Text = translate("Menu.Settings"); Font = new Font("Segoe UI", 9);
            AutoScaleMode = AutoScaleMode.Dpi; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; ShowInTaskbar = false;
            using (var stream = typeof(SettingsDialog).Assembly.GetManifestResourceStream("MediaCheck.ico"))
            using (var icon = new Icon(stream)) Icon = (Icon)icon.Clone();
            language.Items.AddRange(new object[] { "Deutsch", "English" }); language.SelectedIndex = AppSettings.Current.Language == "en" ? 1 : 0;
            directory.Text = AppSettings.Current.TinyDirectory;
            var layout = Paused(new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(20), Dock = DockStyle.Fill });
            // Rows: 0 language, 1 duration and opacity, 2 popup behavior, 3 columns, 4 extras, 5 heading search, 6 movies,
            // 7 shows, 8 heading library, 9 tinyMM folder, 10 folder hint, 11 database update, 12 buttons.
            Color quiet = Color.FromArgb(100, 115, 133);
            Func<string, Label> sectionHeading = key => new Label { Text = translate(key) + ":",AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(24, 40, 63), Margin = new Padding(3, 10, 3, 8) };
            // Every section has its own heading row, styled the same way; the controls sit on the rows below.
            var languageHeading = sectionHeading("Settings.Language"); layout.Controls.Add(languageHeading, 0, 0); layout.SetColumnSpan(languageHeading, 2);
            layout.Controls.Add(language, 0, 1); layout.SetColumnSpan(language, 2);
            var searchHeading = sectionHeading("Settings.SectionSearch"); layout.Controls.Add(searchHeading, 0, 9); layout.SetColumnSpan(searchHeading, 2);
            var libraryHeading = sectionHeading("Settings.SectionLibrary"); layout.Controls.Add(libraryHeading, 0, 12); layout.SetColumnSpan(libraryHeading, 2);
            var pathLabel = new Label { Text = translate("Settings.TinyPath"), AutoSize = true, Margin = new Padding(3, 7, 16, 12) };
            layout.Controls.Add(pathLabel, 0, 13);
            var pathRow = Paused(new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty });
            var browse = new Button { Text = "…", AccessibleName = translate("Settings.Browse"), Size = new Size(32, directory.PreferredHeight + 2), Margin = new Padding(4, 2, 0, 0) };
            // Small drawn folder instead of three dots; drawn here so it does not depend on an icon font.
            var folderIcon = new Bitmap(16, 16);
            using (var graphics = Graphics.FromImage(folderIcon))
            using (var fill = new SolidBrush(Color.FromArgb(232, 238, 247)))
            using (var outline = new Pen(Color.FromArgb(78, 96, 122))) {
                var shape = new[] { new Point(1, 13), new Point(1, 2), new Point(6, 2), new Point(8, 4), new Point(14, 4), new Point(14, 13) };
                graphics.FillPolygon(fill, shape); graphics.DrawPolygon(outline, shape);
                graphics.DrawLine(outline, 1, 6, 14, 6);
            }
            browse.Text = ""; browse.Image = folderIcon; browse.ImageAlign = ContentAlignment.MiddleCenter;
            FormClosed += delegate { folderIcon.Dispose(); };
            pathRow.Controls.Add(directory); pathRow.Controls.Add(browse);
            layout.Controls.Add(pathRow, 1, 13);
            browse.Click += delegate {
                Control previousGuideTarget = guideTarget;
                string previousGuideKey = guideKey;
                if (setupGuide != null) setupGuide.Hide();
                guideTarget = null;
                using (var dialog = new OpenFileDialog { Title = translate("Settings.SelectExe"), Filter = "tinyMediaManager.exe|tinyMediaManager.exe", FileName = "tinyMediaManager.exe", CheckFileExists = true, InitialDirectory = Directory.Exists(directory.Text) ? directory.Text : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }) {
                    if (dialog.ShowDialog(this) != DialogResult.OK) {
                        if (firstRun && previousGuideTarget != null) ShowSetupGuide(previousGuideTarget, previousGuideKey);
                        return;
                    }
                    if (!Path.GetFileName(dialog.FileName).Equals("tinyMediaManager.exe", StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, translate("Settings.InvalidPath"), Text); return; }
                    directory.Text = Path.GetDirectoryName(dialog.FileName);
                    if (firstRun && setupSave != null) ShowSetupGuide(setupSave, "Settings.GuideSave");
                }
            };
            var hintLabel = new Label { Text = translate("Settings.PathHint"), AutoSize = true, MaximumSize = new Size(400, 0), ForeColor = quiet, Margin = new Padding(3, 6, 3, 12) };
            layout.Controls.Add(hintLabel, 1, 14);
            var fade = new CheckBox { Text = translate("Settings.FadePopups"), AutoSize = true, Checked = AppSettings.Current.FadePopups, Margin = new Padding(14, 6, 3, 3) };
            var sounds = new CheckBox { Text = translate("Settings.PopupSounds"), AutoSize = true, Checked = AppSettings.Current.PopupSounds, Margin = new Padding(14, 6, 3, 3) };
            var duration = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            int[] seconds = { 3, 5, 8, 10 };
            foreach (int value in seconds) duration.Items.Add(translate("Settings.Seconds").Replace("{count}", value.ToString()));
            duration.SelectedIndex = Math.Max(0, Array.IndexOf(seconds, AppSettings.Current.PopupSeconds));
            var durationHeading = sectionHeading("Settings.PopupDuration"); layout.Controls.Add(durationHeading, 0, 2); layout.SetColumnSpan(durationHeading, 2);
            var popupRow = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 4, RowCount = 1, Font = Font, Margin = new Padding(0, 0, 0, 12) });
            popupRow.Controls.Add(duration);
            var behaviorRow = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 8) });
            fade.Margin = new Padding(3, 3, 14, 3); sounds.Margin = new Padding(3);
            var highlight = new CheckBox { Text = translate("Settings.HighlightSearchWords"), Checked = AppSettings.Current.HighlightSearchWords, AutoSize = true, Margin = new Padding(3, 4, 12, 8) };
            behaviorRow.ColumnCount = 3;
            behaviorRow.Controls.Add(fade, 0, 0); behaviorRow.Controls.Add(sounds, 1, 0);
            layout.Controls.Add(popupRow, 0, 3); layout.SetColumnSpan(popupRow, 2);
            layout.Controls.Add(behaviorRow, 0, 4); layout.SetColumnSpan(behaviorRow, 2);
            var resolution = new CheckBox { Text = translate("Settings.Resolution"), AutoSize = true, Checked = AppSettings.Current.ShowResolution };
            var runtime = new CheckBox { Text = translate("Settings.Runtime"), AutoSize = true, Checked = AppSettings.Current.ShowRuntime, Margin = new Padding(14, 3, 3, 3) };
            var codec = new CheckBox { Text = translate("Settings.Codec"), AutoSize = true, Checked = AppSettings.Current.ShowCodec, Margin = new Padding(14, 3, 3, 3) };
            var fileSize = new CheckBox { Text = translate("Settings.FileSize"), AutoSize = true, Checked = AppSettings.Current.ShowFileSize, Margin = new Padding(14, 3, 3, 3) };
            var source = new CheckBox { Text = translate("Settings.Source"), AutoSize = true, Checked = AppSettings.Current.ShowSource, Margin = new Padding(14, 3, 3, 3) };
            var detailRow = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 3, RowCount = 1, Font = Font, Margin = new Padding(0, 0, 0, 8) });
            CheckBox[] checkboxGrid = null;
            TableLayoutPanel extrasRow = null;
            Action alignCheckboxes = delegate {
                int columnWidth = 150;
                if (checkboxGrid != null) foreach (var checkbox in checkboxGrid)
                    columnWidth = Math.Max(columnWidth, checkbox.PreferredSize.Width + 24);
                // All three checkbox rows share one column grid.
                foreach (var row in new[] { behaviorRow, detailRow, extrasRow }) {
                    if (row == null) continue;
                    row.ColumnStyles.Clear();
                    for (int column = 0; column < 3; column++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));
                }
            };
            var columnsHeading = sectionHeading("Settings.Columns"); layout.Controls.Add(columnsHeading, 0, 5); layout.SetColumnSpan(columnsHeading, 2);
            layout.Controls.Add(detailRow, 0, 6); layout.SetColumnSpan(detailRow, 2);
            var imdb = new CheckBox { Text = translate("Settings.ImdbLinks"), AutoSize = true, Checked = AppSettings.Current.ImdbLinks, Margin = new Padding(3, 0, 3, 12) };
            var extended = new CheckBox { Text = translate("Settings.ExtendedSeriesInfo"), UseMnemonic = false, AutoSize = true, Checked = AppSettings.Current.ExtendedSeriesInfo, Margin = new Padding(14, 0, 3, 12) };

            var headings = new CheckBox { Text = translate("Settings.ShowCategoryHeadings"), AutoSize = true, Checked = AppSettings.Current.ShowCategoryHeadings };
            var upgrade = new CheckBox { Text = translate("Settings.UpgradeCheck"), AutoSize = true, Checked = AppSettings.Current.UpgradeCheck };
            var folderLink = new CheckBox { Text = translate("Settings.FolderLink"), AutoSize = true, Checked = AppSettings.Current.FolderLink };
            extrasRow = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 3, RowCount = 2, Font = Font, Margin = new Padding(0, 0, 0, 6) });
            var extrasHeading = sectionHeading("Settings.Extras"); layout.Controls.Add(extrasHeading, 0, 7); layout.SetColumnSpan(extrasHeading, 2);
            layout.Controls.Add(extrasRow, 0, 8); layout.SetColumnSpan(extrasRow, 2);
            // Columns in the order the popup shows them; everything else under extras.
            var columnBoxes = new[] { resolution, codec, source, fileSize, runtime, headings };
            var extraBoxes = new[] { imdb, extended, highlight, upgrade, folderLink };
            checkboxGrid = new[] { resolution, codec, source, fileSize, runtime, headings, imdb, extended, highlight, upgrade, folderLink, fade, sounds };
            detailRow.RowCount = 2;
            for (int index = 0; index < columnBoxes.Length; index++) {
                columnBoxes[index].Margin = new Padding(3, 3, 12, 4);
                detailRow.Controls.Add(columnBoxes[index], index % 3, index / 3);
            }
            for (int index = 0; index < extraBoxes.Length; index++) {
                extraBoxes[index].Margin = new Padding(3, 3, 12, 4);
                extrasRow.Controls.Add(extraBoxes[index], index % 3, index / 3);
            }
            fade.Margin = new Padding(3, 3, 12, 4); sounds.Margin = fade.Margin;
            behaviorRow.ColumnCount = 3;
            var movieSort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
            var seriesSort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
            string[] sortValues = { "year", "yearAsc", "title", "titleDesc" };
            Action localizeSort = delegate {
                foreach (var combo in new[] { movieSort, seriesSort }) {
                    int selected = combo.SelectedIndex;
                    combo.Items.Clear(); combo.Items.AddRange(new object[] { translate("Settings.SortYear"), translate("Settings.SortYearOldest"), translate("Settings.SortTitle"), translate("Settings.SortTitleReverse") });
                    combo.SelectedIndex = Math.Max(0, selected);
                }
            };
            localizeSort();
            movieSort.SelectedIndex = Math.Max(0, Array.IndexOf(sortValues, AppSettings.Current.MovieSort));
            seriesSort.SelectedIndex = Math.Max(0, Array.IndexOf(sortValues, AppSettings.Current.SeriesSort));
            // Search reads as a sentence: the category on the left, "sorted by" and its order on the right.
            var searchMovies = new CheckBox { Text = translate("Settings.SearchMovies"), Checked = AppSettings.Current.SearchMovies, AutoSize = true, Margin = new Padding(3, 5, 16, 8) };
            var sortedMovies = new Label { Text = translate("Settings.SortedBy"), AutoSize = true, ForeColor = quiet, Margin = new Padding(3, 7, 8, 0) };
            var movieSortRow = Paused(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            movieSortRow.Controls.Add(sortedMovies); movieSortRow.Controls.Add(movieSort);
            layout.Controls.Add(searchMovies, 0, 10); layout.Controls.Add(movieSortRow, 1, 10);
            var searchSeries = new CheckBox { Text = translate("Settings.SearchSeries"), Checked = AppSettings.Current.SearchSeries, AutoSize = true, Margin = new Padding(3, 5, 16, 8) };
            var sortedSeries = new Label { Text = translate("Settings.SortedBy"), AutoSize = true, ForeColor = quiet, Margin = new Padding(3, 7, 8, 0) };
            var seriesSortRow = Paused(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            seriesSortRow.Controls.Add(sortedSeries); seriesSortRow.Controls.Add(seriesSort);
            layout.Controls.Add(searchSeries, 0, 11); layout.Controls.Add(seriesSortRow, 1, 11);
            string[] updateValues = { "startup", "manual" };
            var updateMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
            var refresh = new Button { Text = translate("Settings.UpdateNow"), AutoSize = true };
            Action localizeUpdate = delegate {
                int selected = updateMode.SelectedIndex;
                updateMode.Items.Clear();
                updateMode.Items.AddRange(new object[] { translate("Settings.UpdateStartup"), translate("Settings.UpdateManual") });
                updateMode.SelectedIndex = Math.Max(0, selected);
            };
            localizeUpdate();
            updateMode.SelectedIndex = Math.Max(0, Array.IndexOf(updateValues, AppSettings.Current.DatabaseUpdate));
            refresh.Enabled = true;

            refresh.Click += async delegate {
                if (RefreshDatabase == null) return;
                refresh.Enabled = false;
                try { await RefreshDatabase(); }
                finally { if (!IsDisposed) refresh.Enabled = true; }
            };
            var updateRow = Paused(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) });
            updateRow.Controls.Add(updateMode); updateRow.Controls.Add(refresh);
            // No visible label for this row; screen readers still get one.
            updateMode.AccessibleName = translate("Settings.DatabaseUpdate");
            layout.Controls.Add(updateRow, 1, 15);
            var opacity = new NumericUpDown { Minimum = 10, Maximum = 100, Increment = 5, Value = AppSettings.Current.PopupOpacity, Width = 52 };
            Notification opacityPreview = null;
            Action showOpacityPreview = delegate {
                if (PreviewSettings != null) return;
                if (opacityPreview == null || opacityPreview.IsDisposed) {
                    // Shows the library summary, so the transparency can be judged against real text; falls back to the test sentence.
                    opacityPreview = new Notification("", String.IsNullOrEmpty(LibraryInfo) ? translate("Settings.OpacityTest") : LibraryInfo, false, true);
                    opacityPreview.SetPreviewOpacity((int)opacity.Value);
                    opacityPreview.Show();
                } else opacityPreview.SetPreviewOpacity((int)opacity.Value);
            };
            opacity.ValueChanged += delegate { showOpacityPreview(); };
            opacity.Click += delegate { showOpacityPreview(); };
            FormClosed += delegate { if (opacityPreview != null) opacityPreview.Dispose(); };
            var opacityRow = Paused(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            opacityRow.Controls.Add(opacity); opacityRow.Controls.Add(new Label { Text = "%", AutoSize = true, Margin = new Padding(3, 6, 3, 3) });
            var opacityLabel = new Label { Text = translate("Settings.PopupOpacity"), AutoSize = true, Margin = new Padding(14, 6, 6, 3) };
            popupRow.Controls.Add(opacityLabel);
            popupRow.Controls.Add(opacityRow);
            sounds.Margin = new Padding(3);
            var buttons = Paused(new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill });
            var save = new Button { Text = translate("Settings.Save"), AutoSize = true };
            setupSave = save;
            var apply = new Button { Text = translate("Settings.Apply"), AutoSize = true };
            var cancel = new Button { Text = translate("Settings.Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            Action localizeDialog = delegate {
                    Text = translate("Menu.Settings");
                    languageHeading.Text = translate("Settings.Language") + ":";
                    durationHeading.Text = translate("Settings.PopupDuration") + ":";
                    columnsHeading.Text = translate("Settings.Columns") + ":";
                    extrasHeading.Text = translate("Settings.Extras") + ":";
                    searchHeading.Text = translate("Settings.SectionSearch") + ":";
                    libraryHeading.Text = translate("Settings.SectionLibrary") + ":";
                    pathLabel.Text = translate("Settings.TinyPath");
                    hintLabel.Text = translate("Settings.PathHint");
                    upgrade.Text = translate("Settings.UpgradeCheck");
                    folderLink.Text = translate("Settings.FolderLink");
                    sortedMovies.Text = translate("Settings.SortedBy"); sortedSeries.Text = translate("Settings.SortedBy");
                    fade.Text = translate("Settings.FadePopups");
                    sounds.Text = translate("Settings.PopupSounds");
                    highlight.Text = translate("Settings.HighlightSearchWords");
                    resolution.Text = translate("Settings.Resolution"); runtime.Text = translate("Settings.Runtime"); codec.Text = translate("Settings.Codec");
                    fileSize.Text = translate("Settings.FileSize");
                    source.Text = translate("Settings.Source");
                    imdb.Text = translate("Settings.ImdbLinks");
                    extended.Text = translate("Settings.ExtendedSeriesInfo");
                    headings.Text = translate("Settings.ShowCategoryHeadings");
                    updateMode.AccessibleName = translate("Settings.DatabaseUpdate");
                    refresh.Text = translate("Settings.UpdateNow"); localizeUpdate();
                    opacityLabel.Text = translate("Settings.PopupOpacity");
                    searchMovies.Text = translate("Settings.SearchMovies"); searchSeries.Text = translate("Settings.SearchSeries");
                    localizeSort();
                    alignCheckboxes();
                    browse.AccessibleName = translate("Settings.Browse");
                    int selectedDuration = duration.SelectedIndex;
                    duration.Items.Clear();
                    foreach (int value in seconds) duration.Items.Add(translate("Settings.Seconds").Replace("{count}", value.ToString()));
                    duration.SelectedIndex = selectedDuration;
                    save.Text = translate("Settings.Save"); apply.Text = translate("Settings.Apply"); cancel.Text = translate("Settings.Cancel");
                    PositionSetupGuide();
            };
            Action localizeOnce = delegate {
                // One layout pass for all text changes instead of one per control.
                var containers = new Control[] { this, layout, behaviorRow, detailRow, extrasRow, movieSortRow, seriesSortRow, buttons };
                foreach (var container in containers) container.SuspendLayout();
                try { localizeDialog(); }
                finally { for (int index = containers.Length - 1; index >= 0; index--) containers[index].ResumeLayout(true); }
                PositionSetupGuide();
            };
            language.SelectedIndexChanged += delegate { localizeOnce(); };
            Func<AppSettings> readSettings = delegate {
                var settings = new AppSettings { Language = language.SelectedIndex == 1 ? "en" : "de", TinyDirectory = directory.Text.Trim(), FadePopups = fade.Checked, PopupSeconds = seconds[duration.SelectedIndex], PopupSounds = sounds.Checked, ShowResolution = resolution.Checked, ShowRuntime = runtime.Checked, ShowCodec = codec.Checked, ShowFileSize = fileSize.Checked, ShowSource = source.Checked, ImdbLinks = imdb.Checked };
                settings.HighlightSearchWords = highlight.Checked;
                settings.UpgradeCheck = upgrade.Checked;
                settings.FolderLink = folderLink.Checked;
                settings.SearchMovies = searchMovies.Checked; settings.SearchSeries = searchSeries.Checked;
                settings.MovieSort = sortValues[movieSort.SelectedIndex];
                settings.ExtendedSeriesInfo = extended.Checked;
                settings.ShowCategoryHeadings = headings.Checked;
                settings.DatabaseUpdate = updateValues[updateMode.SelectedIndex];
                settings.PopupOpacity = (int)opacity.Value;
                settings.SeriesSort = sortValues[seriesSort.SelectedIndex];
                return settings;
            };
            Func<bool, Task> commit = async closeAfterSave => {
                var settings = readSettings();
                try { settings.Save(); Saved = settings; }
                catch (Exception) { MessageBox.Show(this, AppSettings.ValidDirectory(settings.TinyDirectory) ? translate("Settings.SaveError") : translate("Settings.InvalidPath"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                if (Saved != settings) return;
                save.Enabled = false; apply.Enabled = false;
                try {
                    Task applied = ApplySettings == null ? Task.FromResult(0) : ApplySettings(settings);
                    AppSettings.Current = settings;
                    localizeOnce();
                    await applied;
                    if (closeAfterSave && !IsDisposed) { DialogResult = DialogResult.OK; Close(); }
                } finally { if (!IsDisposed) { save.Enabled = true; apply.Enabled = true; } }
            };
            save.Click += async delegate { await commit(true); };
            apply.Click += async delegate { await commit(false); };
            buttons.Controls.Add(save); buttons.Controls.Add(apply); buttons.Controls.Add(cancel); layout.Controls.Add(buttons, 1, 16);
            var header = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Padding = new Padding(22, 18, 22, 12), BackColor = Color.FromArgb(246, 248, 251), Margin = Padding.Empty });
            Bitmap headerImage;
            using (var stream = typeof(SettingsDialog).Assembly.GetManifestResourceStream("MediaCheck.png"))
            using (var image = Image.FromStream(stream)) headerImage = new Bitmap(image);
            var logo = new Notification.SmoothLogo { Image = headerImage, Size = new Size(52, 52), Margin = new Padding(0, 0, 16, 0), BackColor = header.BackColor };
            var brandText = Paused(new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty });
            var brandTitle = new FlushTitle { Text = translate("Application.Name"), Font = new Font("Segoe UI", 19, FontStyle.Bold), ForeColor = Color.FromArgb(24, 40, 63), AutoSize = true, Margin = Padding.Empty };
            var brandSubtitle = new Label { Text = "v" + Program.Version + "  ·  Dennis D. (2026)", ForeColor = Color.FromArgb(100, 115, 133), AutoSize = true, Margin = new Padding(0, 1, 0, 0) };
            brandText.Controls.Add(brandTitle); brandText.Controls.Add(brandSubtitle);
            header.Controls.Add(logo, 0, 0); header.Controls.Add(brandText, 1, 0);
            var root = Paused(new TableLayoutPanel { AutoSize = true, ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty });
            root.Controls.Add(header, 0, 0); root.Controls.Add(layout, 0, 1);
            Controls.Add(root); AcceptButton = save; CancelButton = cancel;
            TextChanged += delegate { brandSubtitle.Text = "v" + Program.Version + "  ·  Dennis D. (2026)"; };
            FormClosed += delegate { headerImage.Dispose(); };
            if (firstRun) {
                StartPosition = FormStartPosition.Manual;
                Load += delegate {
                    Rectangle primaryArea = Screen.PrimaryScreen.WorkingArea;
                    Location = new Point(primaryArea.Left + Math.Max(0, (primaryArea.Width - Width) / 2),
                        primaryArea.Top + Math.Max(0, (primaryArea.Height - Height) / 2));
                };
                Shown += delegate { ShowSetupGuide(language, "Settings.GuideLanguage"); };
                language.SelectionChangeCommitted += delegate {
                    if (guideKey == "Settings.GuideLanguage") ShowSetupGuide(browse, "Settings.GuideDirectory");
                };
                LocationChanged += delegate { PositionSetupGuide(); };
                SizeChanged += delegate { PositionSetupGuide(); };
                language.SelectedIndexChanged += delegate { PositionSetupGuide(); };
                FormClosed += delegate { if (setupGuide != null) setupGuide.Dispose(); };
            }
            var previewTimer = new Timer { Interval = 40 };
            EventHandler schedulePreview = delegate {
                if (PreviewSettings == null || !Visible) return;
                previewTimer.Stop(); previewTimer.Start();
            };
            previewTimer.Tick += delegate {
                previewTimer.Stop();
                if (PreviewSettings != null && !IsDisposed) PreviewSettings(readSettings());
            };
            foreach (var box in new[] { fade, sounds, resolution, runtime, codec, fileSize, source, imdb, extended, headings, searchMovies, searchSeries, highlight, upgrade, folderLink })
                box.CheckedChanged += schedulePreview;
            foreach (var combo in new[] { language, duration, movieSort, seriesSort, updateMode })
                combo.SelectedIndexChanged += schedulePreview;
            opacity.ValueChanged += delegate {
                if (PreviewOpacityChanged != null) PreviewOpacityChanged((int)opacity.Value);
                schedulePreview(opacity, EventArgs.Empty);
            };
            FormClosed += delegate { previewTimer.Stop(); previewTimer.Dispose(); };
            alignCheckboxes();
            // Every container was created paused: lay everything out once to get the final size, then pause again for opening.
            CollectContainers(this);
            ResumeLayoutAfterOpening();
            // Checkbox widths are only reliable once the controls have been laid out with the dialog font.
            alignCheckboxes(); PerformLayout();
            PauseLayoutForOpening();
        }
        sealed class FlushTitle : Label {
            protected override void OnPaint(PaintEventArgs e) {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Top | TextFormatFlags.Left);
            }
        }
        sealed class SetupGuide : Form {
            internal bool SaveHint;
            internal string Greeting = "Hey !";
            internal int TipStyle;
            internal bool DynamicWriting = true;
            internal int ArrowVariant;
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct LayerPoint { public int X, Y; }
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct LayerSize { public int Width, Height; }
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Operation, Flags, Alpha, Format; }
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
            [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
            [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
            [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destination, ref LayerPoint position, ref LayerSize size, IntPtr source, ref LayerPoint origin, int key, ref Blend blend, int flags);
            Bitmap GuideBitmap() {
                using (var large = new Bitmap(Width * 3, Height * 3, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) {
                    using (var graphics = Graphics.FromImage(large)) { graphics.Clear(Color.Transparent); DrawGuide(graphics); }
                    var result = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (var graphics = Graphics.FromImage(result)) {
                        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        graphics.DrawImage(large, new Rectangle(0, 0, Width, Height));
                    }
                    return result;
                }
            }
            void RenderLayer() {
                if (!IsHandleCreated || IsDisposed) return;
                using (var bitmap = GuideBitmap()) {
                    IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), image = bitmap.GetHbitmap(Color.FromArgb(0));
                    IntPtr previous = SelectObject(memory, image);
                    try {
                        var position = new LayerPoint { X = Left, Y = Top }; var origin = new LayerPoint();
                        var size = new LayerSize { Width = Width, Height = Height }; var blend = new Blend { Alpha = 255, Format = 1 };
                        UpdateLayeredWindow(Handle, screen, ref position, ref size, memory, ref origin, 0, ref blend, 2);
                    } finally { SelectObject(memory, previous); DeleteObject(image); DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen); }
                }
            }
            protected override void OnShown(EventArgs e) { base.OnShown(e); RenderLayer(); }
            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (IsHandleCreated) RenderLayer(); }
            protected override void OnPaint(PaintEventArgs e) { using (var bitmap = GuideBitmap()) e.Graphics.DrawImageUnscaled(bitmap, 0, 0); }
            Point arrowTip;
            Point restingLocation;
            bool leftSide;
            readonly Font handwriting = new Font("Ink Free", 15, FontStyle.Bold);
            readonly Timer bounce = new Timer { Interval = 40 };
            readonly System.Diagnostics.Stopwatch bounceClock = new System.Diagnostics.Stopwatch();
            internal SetupGuide() {
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
                BackColor = Color.White; DoubleBuffered = true;
                ClientSize = new Size(305, 145);
                bounce.Tick += delegate { if (Visible) {
                    Location = new Point(restingLocation.X, restingLocation.Y + (int)Math.Round(Math.Sin(bounceClock.Elapsed.TotalSeconds * Math.PI * 1.25) * 3));
                    if (TipStyle == 0 || TipStyle == 1) RenderLayer();
                } };
                VisibleChanged += delegate { if (Visible) { bounceClock.Restart(); bounce.Start(); } else { bounce.Stop(); bounceClock.Stop(); } };
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000; return p; } }
            internal void Place(Rectangle target) {
                Rectangle screen = Screen.FromRectangle(target).WorkingArea;
                leftSide = target.Right + Width + 6 > screen.Right;
                int x = leftSide ? target.Left - Width - 6 : target.Right + 6;
                int y = Math.Max(screen.Top, Math.Min(screen.Bottom - Height, target.Top - 88));
                restingLocation = new Point(Math.Max(screen.Left, x), y);
                Location = restingLocation;
                arrowTip = new Point(leftSide ? Width - 3 : 3, Math.Max(10, Math.Min(Height - 10, target.Top + target.Height / 2 - y)));
                Invalidate(); RenderLayer();
            }
            void DrawGuide(Graphics graphics) {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                foreach (bool shadow in new[] { true, false }) {
                graphics.ResetTransform(); graphics.ScaleTransform(3, 3);
                if (shadow) graphics.TranslateTransform(2, 2);
                using (var pen = new Pen(shadow ? Color.FromArgb(95, 40, 45, 55) : Color.FromArgb(220, 48, 55), 3.1f))
                using (var brush = new SolidBrush(shadow ? Color.FromArgb(95, 40, 45, 55) : Color.FromArgb(210, 40, 48))) {
                    pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    int direction = leftSide ? -1 : 1;
                    var start = new Point(arrowTip.X + direction * 65, 76);
                    if (ArrowVariant > 0) {
                        var p = arrowTip;
                        if (ArrowVariant == 1) {
                            graphics.DrawBezier(pen, start, new Point(p.X + direction * 46, p.Y - 20), new Point(p.X + direction * 25, p.Y - 2), p);
                            graphics.DrawBezier(pen, new Point(p.X + direction * 18, p.Y - 17), new Point(p.X + direction * 13, p.Y - 10), new Point(p.X + direction * 5, p.Y - 4), p);
                            graphics.DrawBezier(pen, p, new Point(p.X + direction * 7, p.Y + 4), new Point(p.X + direction * 16, p.Y + 9), new Point(p.X + direction * 24, p.Y + 8));
                        } else if (ArrowVariant == 2) {
                            graphics.DrawBezier(pen, start, new Point(p.X + direction * 50, p.Y + 3), new Point(p.X + direction * 19, p.Y + 7), p);
                            graphics.DrawBezier(pen, new Point(p.X + direction * 21, p.Y - 13), new Point(p.X + direction * 14, p.Y - 12), new Point(p.X + direction * 6, p.Y - 4), p);
                            graphics.DrawBezier(pen, p, new Point(p.X + direction * 6, p.Y + 6), new Point(p.X + direction * 9, p.Y + 15), new Point(p.X + direction * 18, p.Y + 18));
                        } else {
                            graphics.DrawBezier(pen, start, new Point(p.X + direction * 43, p.Y - 26), new Point(p.X + direction * 27, p.Y + 11), p);
                            graphics.DrawBezier(pen, new Point(p.X + direction * 14, p.Y - 19), new Point(p.X + direction * 9, p.Y - 13), new Point(p.X + direction * 6, p.Y - 4), p);
                            graphics.DrawBezier(pen, p, new Point(p.X + direction * 10, p.Y + 7), new Point(p.X + direction * 19, p.Y + 12), new Point(p.X + direction * 29, p.Y + 10));
                        }
                    } else {
                    // Keep the endpoints fixed; each guide has its own gently uneven pen stroke.
                    var middle = new Point(arrowTip.X + direction * 33, (start.Y + arrowTip.Y) / 2 - 5);
                    if (TipStyle == 0) {
                        graphics.DrawBezier(pen, start, new Point(start.X - direction * 10, start.Y - 3), new Point(middle.X + direction * 10, middle.Y - 2), middle);
                        graphics.DrawBezier(pen, middle, new Point(middle.X - direction * 9, middle.Y + 2), new Point(arrowTip.X + direction * 12, arrowTip.Y - 9), arrowTip);
                    } else if (TipStyle == 1) {
                        middle.Y += 3;
                        graphics.DrawBezier(pen, start, new Point(start.X - direction * 13, start.Y + 2), new Point(middle.X + direction * 8, middle.Y - 4), middle);
                        graphics.DrawBezier(pen, middle, new Point(middle.X - direction * 10, middle.Y + 5), new Point(arrowTip.X + direction * 13, arrowTip.Y - 6), arrowTip);
                    } else {
                        middle.Y = arrowTip.Y - 1;
                        graphics.DrawBezier(pen, start, new Point(start.X - direction * 12, start.Y + 2), new Point(middle.X + direction * 10, middle.Y - 2), middle);
                        graphics.DrawBezier(pen, middle, new Point(middle.X - direction * 8, middle.Y - 1), new Point(arrowTip.X + direction * 11, arrowTip.Y - 3), arrowTip);
                    }
                    if (TipStyle == 0) {
                        graphics.DrawBezier(pen, new Point(arrowTip.X + direction * 21, arrowTip.Y - 28), new Point(arrowTip.X + direction * 22, arrowTip.Y - 17), new Point(arrowTip.X + direction * 5, arrowTip.Y - 11), arrowTip);
                        graphics.DrawBezier(pen, arrowTip, new Point(arrowTip.X + direction * 7, arrowTip.Y + 5), new Point(arrowTip.X + direction * 20, arrowTip.Y + 1), new Point(arrowTip.X + direction * 29, arrowTip.Y + 4));
                    } else if (TipStyle == 1) {
                        graphics.DrawBezier(pen, new Point(arrowTip.X + direction * 27, arrowTip.Y - 21), new Point(arrowTip.X + direction * 16, arrowTip.Y - 19), new Point(arrowTip.X + direction * 9, arrowTip.Y - 4), arrowTip);
                        graphics.DrawBezier(pen, arrowTip, new Point(arrowTip.X + direction * 11, arrowTip.Y + 1), new Point(arrowTip.X + direction * 21, arrowTip.Y + 6), new Point(arrowTip.X + direction * 34, arrowTip.Y + 2));
                    } else {
                        graphics.DrawBezier(pen, new Point(arrowTip.X + direction * 23, arrowTip.Y - 19), new Point(arrowTip.X + direction * 17, arrowTip.Y - 15), new Point(arrowTip.X + direction * 7, arrowTip.Y - 6), arrowTip);
                        graphics.DrawBezier(pen, arrowTip, new Point(arrowTip.X + direction * 8, arrowTip.Y + 1), new Point(arrowTip.X + direction * 20, arrowTip.Y + 4), new Point(arrowTip.X + direction * 29, arrowTip.Y + 3));
                    }
                    }
                    float textTop = SaveHint ? 61 : TipStyle == 0 ? 50 : 28;
                    var textArea = leftSide ? new RectangleF(5, textTop, 225, 80) : new RectangleF(75, textTop, 225, 80);
                    var textState = graphics.Save();
                    float textAngle = TipStyle == 0 ? -4 : TipStyle == 1 ? 4 : -3;
                    graphics.TranslateTransform(textArea.X, textArea.Y);
                    graphics.RotateTransform(textAngle);
                    graphics.TranslateTransform(-textArea.X, -textArea.Y);
                    if (DynamicWriting) DrawHandwriting(graphics, brush, textArea);
                    else graphics.DrawString(Text, handwriting, brush, textArea);
                    if (TipStyle == 0) {
                        var greetingState = graphics.Save();
                        var greetingArea = new RectangleF(textArea.X - 16, textArea.Y - 23, 100, 40);
                        graphics.TranslateTransform(greetingArea.X, greetingArea.Y);
                        graphics.RotateTransform(-10);
                        graphics.TranslateTransform(-greetingArea.X, -greetingArea.Y);
                        DrawHandwriting(graphics, brush, greetingArea, Greeting);
                        graphics.Restore(greetingState);
                    }
                    graphics.Restore(textState);
                }
                }
                graphics.ResetTransform(); graphics.ScaleTransform(3, 3);
            }
            void DrawHandwriting(Graphics graphics, Brush brush, RectangleF area, string content = null) {
                float x = area.X, y = area.Y;
                int index = 0, dotIndex = 0;
                using (var format = (StringFormat)StringFormat.GenericTypographic.Clone()) {
                    format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                    foreach (string word in (content ?? Text).Split(' ')) {
                        float wordWidth = graphics.MeasureString(word, handwriting, Int32.MaxValue, format).Width;
                        if (x > area.X && x + wordWidth > area.Right) { x = area.X; y += 30; }
                        foreach (char letter in word + " ") {
                            float angle = (float)Math.Sin(index * 2.13 + TipStyle) * 4.5f;
                            float shift = (float)Math.Sin(index * 1.71) * 0.9f + (float)Math.Sin(index * 0.43 + TipStyle) * 1.1f;
                            float scale = 1 + (float)Math.Sin(index * 1.37) * 0.03f;
                            if (content != null && letter == '!') {
                                float wobble = (float)Math.Sin(bounceClock.Elapsed.TotalSeconds * Math.PI * 2.4);
                                double phase = bounceClock.Elapsed.TotalSeconds * Math.PI * 2.4;
                                float livingTilt = (float)(0.65 * Math.Sin(phase) +
                                    0.25 * Math.Sin(phase * 0.71 + 0.7) +
                                    0.10 * Math.Sin(phase * 1.37 + 1.8));
                                angle += livingTilt * 2;
                                shift += wobble * 0.8f;
                            }
                            if (content == null && TipStyle == 1 && word == "." && letter == '.') {
                                double phase = bounceClock.Elapsed.TotalSeconds * Math.PI * 1.25;
                                double dotPhase = (bounceClock.Elapsed.TotalSeconds - (dotIndex + 1) * 0.1) * Math.PI * 1.25;
                                shift += (float)(Math.Sin(dotPhase) * 4 - Math.Round(Math.Sin(phase) * 3));
                                dotIndex++;
                            }
                            var state = graphics.Save();
                            graphics.TranslateTransform(x, y + shift);
                            if (content != null && letter == '!') {
                                graphics.TranslateTransform(0, 23);
                                graphics.RotateTransform(angle);
                                graphics.TranslateTransform(0, -23);
                            } else graphics.RotateTransform(angle);
                            graphics.ScaleTransform(scale, scale);
                            if (content != null && letter == '!') {
                                using (var exclamationFont = new Font(handwriting.FontFamily, 26, FontStyle.Bold))
                                    graphics.DrawString(letter.ToString(), exclamationFont, brush, new PointF(3, -8), format);
                            } else graphics.DrawString(letter.ToString(), handwriting, brush, PointF.Empty, format);
                            graphics.Restore(state);
                            x += graphics.MeasureString(letter.ToString(), handwriting, Int32.MaxValue, format).Width + (float)Math.Sin(index * 1.19) * 0.35f;
                            index++;
                        }
                    }
                }
            }
            protected override void Dispose(bool disposing) { if (disposing) { bounce.Dispose(); handwriting.Dispose(); } base.Dispose(disposing); }
        }
    }
}
