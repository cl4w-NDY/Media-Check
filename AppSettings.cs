using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaCheck {
    internal sealed class AppSettings {
        internal static readonly string DefaultDirectory = "";
        internal static AppSettings Current = Load();
        public string Language = "en", TinyDirectory = DefaultDirectory;
        public bool SearchMovies = true, SearchSeries = true, HighlightSearchWords = true;
        public bool FadePopups = true;
        public bool PopupSounds = true;
        public bool ShowResolution = true, ShowRuntime = false, ShowCodec = true;
        public bool ShowFileSize = false;
        public bool ShowSource = true;
        public bool ImdbLinks = true;
        public bool ExtendedSeriesInfo = true;
        public bool ShowCategoryHeadings = true;
        // Upgrade check: verdict badges and the row with the selected release's details.
        public bool UpgradeCheck = true;
        // Folder symbol at the end of movie and series rows; opens the folder after checking that the source is reachable.
        public bool FolderLink = true;
        // Order of the detail columns in the popup: indices 0 resolution, 1 codec, 2 source, 3 file size, 4 runtime.
        public string ColumnOrder = "0,1,2,3,4";
        internal int[] ColumnOrderIndices() {
            var result = new System.Collections.Generic.List<int>();
            foreach (string part in (ColumnOrder ?? "").Split(',')) { int value; if (Int32.TryParse(part.Trim(), out value) && value >= 0 && value <= 4 && !result.Contains(value)) result.Add(value); }
            for (int value = 0; value <= 4; value++) if (!result.Contains(value)) result.Add(value);
            return result.ToArray();
        }
        public string DatabaseUpdate = "startup";
        public int PopupSeconds = 5;
        public int PopupOpacity = 100;
        public string MovieSort = "title", SeriesSort = "title";
        static readonly string Filename = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        internal static bool HasSettingsFile { get { return File.Exists(Filename); } }
        static AppSettings Load() {
            try { return Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"), Encoding.UTF8)); }
            catch { return new AppSettings(); }
        }
        internal static AppSettings Parse(string content) {
            var settings = new AppSettings();
            try {
                foreach (string line in content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                    int index = line.IndexOf('='); if (index < 1) continue;
                    string key = line.Substring(0, index).Trim(), value = line.Substring(index + 1).Trim();
                    if (key == "Language" && (value == "en" || value == "de")) settings.Language = value;
                    if (key == "DatabaseUpdate" && (value == "never" || value == "startup" || value == "manual")) settings.DatabaseUpdate = value == "never" ? "manual" : value;
                    if (key == "MovieSort" && (value == "year" || value == "yearAsc" || value == "title" || value == "titleDesc")) settings.MovieSort = value;
                    if (key == "SeriesSort" && (value == "year" || value == "yearAsc" || value == "title" || value == "titleDesc")) settings.SeriesSort = value;
                    bool fade;
                    if (key == "HighlightSearchWords" && Boolean.TryParse(value, out fade)) settings.HighlightSearchWords = fade;
                    if (key == "SearchMovies" && Boolean.TryParse(value, out fade)) settings.SearchMovies = fade;
                    if (key == "SearchSeries" && Boolean.TryParse(value, out fade)) settings.SearchSeries = fade;
                    int seconds;
                    if (key == "PopupOpacity" && Int32.TryParse(value, out seconds) && seconds >= 10 && seconds <= 100) settings.PopupOpacity = seconds;
                    if (key == "PopupSeconds" && Int32.TryParse(value, out seconds) && (seconds == 3 || seconds == 5 || seconds == 8 || seconds == 10)) settings.PopupSeconds = seconds;
                    if (key == "FadePopups" && Boolean.TryParse(value, out fade)) settings.FadePopups = fade;
                    if (key == "PopupSounds" && Boolean.TryParse(value, out fade)) settings.PopupSounds = fade;
                    if (key == "ShowResolution" && Boolean.TryParse(value, out fade)) settings.ShowResolution = fade;
                    if (key == "ShowRuntime" && Boolean.TryParse(value, out fade)) settings.ShowRuntime = fade;
                    if (key == "ShowCodec" && Boolean.TryParse(value, out fade)) settings.ShowCodec = fade;
                    if (key == "ShowFileSize" && Boolean.TryParse(value, out fade)) settings.ShowFileSize = fade;
                    if (key == "ShowSource" && Boolean.TryParse(value, out fade)) settings.ShowSource = fade;
                    if (key == "ImdbLinks" && Boolean.TryParse(value, out fade)) settings.ImdbLinks = fade;
                    if (key == "ExtendedSeriesInfo" && Boolean.TryParse(value, out fade)) settings.ExtendedSeriesInfo = fade;
                    if (key == "ShowCategoryHeadings" && Boolean.TryParse(value, out fade)) settings.ShowCategoryHeadings = fade;
                    if (key == "UpgradeCheck" && Boolean.TryParse(value, out fade)) settings.UpgradeCheck = fade;
                    if (key == "FolderLink" && Boolean.TryParse(value, out fade)) settings.FolderLink = fade;
                    if (key == "ColumnOrder" && Regex.IsMatch(value, @"\A[0-4](,[0-4]){0,4}\z")) settings.ColumnOrder = value;
                    if (key == "TinyMMDirectory" && value.Length > 0) settings.TinyDirectory = value;
                }
            } catch { }
            return settings;
        }
        internal string Serialize() { return "[Settings]\r\nHighlightSearchWords=" + HighlightSearchWords.ToString().ToLowerInvariant() + "\r\nSearchMovies=" + SearchMovies.ToString().ToLowerInvariant() + "\r\nSearchSeries=" + SearchSeries.ToString().ToLowerInvariant() + "\r\nShowCategoryHeadings=" + ShowCategoryHeadings.ToString().ToLowerInvariant() + "\r\nUpgradeCheck=" + UpgradeCheck.ToString().ToLowerInvariant() + "\r\nFolderLink=" + FolderLink.ToString().ToLowerInvariant() + "\r\nColumnOrder=" + ColumnOrder + "\r\nPopupOpacity=" + PopupOpacity + "\r\nDatabaseUpdate=" + DatabaseUpdate + "\r\nExtendedSeriesInfo=" + ExtendedSeriesInfo.ToString().ToLowerInvariant() + "\r\nMovieSort=" + MovieSort + "\r\nSeriesSort=" + SeriesSort + "\r\nLanguage=" + Language + "\r\nTinyMMDirectory=" + TinyDirectory + "\r\nFadePopups=" + FadePopups.ToString().ToLowerInvariant() + "\r\nPopupSeconds=" + PopupSeconds + "\r\nPopupSounds=" + PopupSounds.ToString().ToLowerInvariant() + "\r\nShowResolution=" + ShowResolution.ToString().ToLowerInvariant() + "\r\nShowRuntime=" + ShowRuntime.ToString().ToLowerInvariant() + "\r\nShowCodec=" + ShowCodec.ToString().ToLowerInvariant() + "\r\nShowFileSize=" + ShowFileSize.ToString().ToLowerInvariant() + "\r\nShowSource=" + ShowSource.ToString().ToLowerInvariant() + "\r\nImdbLinks=" + ImdbLinks.ToString().ToLowerInvariant() + "\r\n"; }
        internal static bool ValidDirectory(string directory) {
            if (String.IsNullOrWhiteSpace(directory)) return false;
            try { return File.Exists(Path.Combine(directory, "tinyMediaManager.exe")); } catch { return false; }
        }
        internal void Save() {
            if (!ValidDirectory(TinyDirectory)) throw new InvalidDataException(Texts.Get("Settings.InvalidPath"));
            TinyDirectory = Path.GetFullPath(TinyDirectory).TrimEnd(Path.DirectorySeparatorChar);
            if (TinyDirectory.Contains("\n") || TinyDirectory.Contains("\r")) throw new InvalidDataException(Texts.Get("Settings.InvalidPath"));
            string temporary = Filename + ".new";
            File.WriteAllText(temporary, Serialize(), new UTF8Encoding(false));
            if (File.Exists(Filename)) File.Replace(temporary, Filename, null); else File.Move(temporary, Filename);
        }
    }
}
