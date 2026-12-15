using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace MediaCheck {
    internal sealed class TinyLockedException : IOException {
        internal TinyLockedException(Exception inner) : base(Texts.Get("TinyError.LockedBody"), inner) { }
    }
    internal sealed class LibraryState {
        public List<Movie> Items;
        public DateTime Updated;
        public bool Cached;
        public bool Reused;
        public string Reason;
        public string Summary { get { return Texts.Get("Library.Summary", "movies", Items.Count(m => m.Kind == "M").ToString(), "shows", Items.Count(m => m.Kind == "S").ToString(), "episodes", Items.Where(m => m.Kind == "E" && m.Season != 0).Select(m => m.Id).Distinct().Count().ToString()); } }
    }
    internal static class TinyCatalog {
        internal static bool IsTinyManagerRunning() {
            foreach (string name in new[] { "tinyMediaManager", "tinyMediaManager64" }) {
                var processes = Process.GetProcessesByName(name);
                bool running = processes.Length > 0;
                foreach (var process in processes) process.Dispose();
                if (running) return true;
            }
            return false;
        }
        internal static string Installation { get { return AppSettings.Current.TinyDirectory; } }
        static readonly string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
        static string Quote(string value) { if (value.Contains("\"")) throw new ArgumentException("Ungültiger Pfad"); return "\"" + value + "\""; }
        internal static bool SameFileMetadata(string original, string snapshot) {
            var source = new FileInfo(original); var copy = new FileInfo(snapshot);
            return source.Exists && copy.Exists && source.Length == copy.Length && source.LastWriteTimeUtc == copy.LastWriteTimeUtc;
        }
        static bool SameSource(string folder) {
            string marker = Path.Combine(folder, "source.txt");
            string expected = File.Exists(marker) ? File.ReadAllText(marker).Trim() : AppSettings.DefaultDirectory;
            return String.Equals(Path.GetFullPath(expected), Path.GetFullPath(Installation), StringComparison.OrdinalIgnoreCase);
        }
        static void RemoveOwned(string path) {
            string full = Path.GetFullPath(path), root = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException("Ungültiger Cachepfad");
            if (Directory.Exists(full)) Directory.Delete(full, true);
        }
        internal static void CopyStable(string source, string target, Action<int> copied = null) {
            var before = new FileInfo(source); long length = before.Length; DateTime modified = before.LastWriteTimeUtc;
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                byte[] buffer = new byte[1024 * 1024]; int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0) {
                    output.Write(buffer, 0, read);
                    if (copied != null) copied(read);
                }
            }
            var after = new FileInfo(source);
            if (after.Length != length || after.LastWriteTimeUtc != modified) throw new IOException(Texts.Get("TinyError.Changed"));
            File.SetLastWriteTimeUtc(target, modified);
        }
        internal static void CheckReadable(string file) {
            // File metadata can be accessible while tinyMM holds a byte-range lock.
            // Read one byte to detect that lock without copying the database.
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
                if (input.ReadByte() < 0) throw new InvalidDataException(Texts.Get("TinyError.Response"));
            }
        }
        internal static bool IsSharingViolation(Exception error) {
            var io = error as IOException;
            return io != null && ((io.HResult & 0xffff) == 32 || (io.HResult & 0xffff) == 33);
        }
        internal static LibraryState LoadLocal() {
            string folder = Path.Combine(Root, "current");
            if (!Directory.Exists(folder) || !SameSource(folder)) throw new IOException(Texts.Get("Library.NoLocalData"));
            var state = ReadSnapshot(folder); state.Reused = true; return state;
        }
        public static LibraryState Refresh(Action copying = null, Action<int, string> progress = null) {
            Directory.CreateDirectory(Root);
            string current = Path.Combine(Root, "current"), staging = Path.Combine(Root, "pending"), previous = Path.Combine(Root, "previous");
            // Recover the last committed snapshot after an interrupted promotion.
            if (!Directory.Exists(current) && Directory.Exists(previous)) Directory.Move(previous, current);
            try {
                foreach (string name in new[] { "movies.db", "tvshows.db" }) CheckReadable(Path.Combine(Installation, "data", name));
                if (Directory.Exists(current) && SameSource(current) && new[] { "movies.db", "tvshows.db" }.All(name => SameFileMetadata(Path.Combine(Installation, "data", name), Path.Combine(current, name)))) {
                    try {
                        var unchanged = ReadSnapshot(current); unchanged.Reused = true; return unchanged;
                    } catch { /* Rebuild a damaged local snapshot from the original source. */ }
                }
                if (copying != null) copying();
                if (progress != null) progress(0, "Copying");
                RemoveOwned(staging); Directory.CreateDirectory(staging);
                long totalBytes = new[] { "movies.db", "tvshows.db" }.Sum(name => new FileInfo(Path.Combine(Installation, "data", name)).Length);
                long copiedBytes = 0; int lastPercent = -1;
                foreach (string name in new[] { "movies.db", "tvshows.db" }) CopyStable(Path.Combine(Installation, "data", name), Path.Combine(staging, name), delegate(int bytes) {
                    copiedBytes += bytes;
                    int percent = (int)Math.Min(75, totalBytes > 0 ? copiedBytes * 75 / totalBytes : 0);
                    if (progress != null && percent != lastPercent) { lastPercent = percent; progress(percent, "Copying"); }
                });
                if (progress != null) progress(75, "Reading");
                var state = ReadSnapshot(staging);
                if (progress != null) progress(95, "Saving");
                File.WriteAllText(Path.Combine(staging, "source.txt"), Path.GetFullPath(Installation), new UTF8Encoding(false));
                RemoveOwned(previous);
                if (Directory.Exists(current)) Directory.Move(current, previous);
                try { Directory.Move(staging, current); }
                catch { if (Directory.Exists(previous) && !Directory.Exists(current)) Directory.Move(previous, current); throw; }
                try { RemoveOwned(previous); } catch { }
                if (progress != null) progress(98, "Preparing");
                return state;
            } catch (Exception ex) {
                try { RemoveOwned(staging); } catch { }
                if (IsSharingViolation(ex)) {
                    try {
                        if (Directory.Exists(current) && SameSource(current)) {
                            var cached = ReadSnapshot(current);
                            cached.Cached = true;
                            cached.Reason = Texts.Get("Library.Fallback");
                            return cached;
                        }
                    } catch { /* A missing or invalid local copy cannot replace a locked source. */ }
                    throw new TinyLockedException(ex);
                }
                string sourceFile = Path.Combine(current, "source.txt");
                string expectedSource = File.Exists(sourceFile) ? File.ReadAllText(sourceFile).Trim() : AppSettings.DefaultDirectory;
                if (!Directory.Exists(current) || !String.Equals(Path.GetFullPath(expectedSource), Path.GetFullPath(Installation), StringComparison.OrdinalIgnoreCase)) throw new IOException(Texts.Get("TinyError.NoSnapshot"), ex);
                var state = ReadSnapshot(current); state.Cached = true;
                state.Reason = Texts.Get("Library.Fallback");
                return state;
            }
        }
        internal static LibraryState ReadSnapshot(string folder) {
            var indexed = ReadIndex(folder);
            if (indexed != null) return indexed;
            string helper = Path.Combine(Root, "helper"); Directory.CreateDirectory(helper);
            using (var source = typeof(TinyCatalog).Assembly.GetManifestResourceStream("TinyReader.class"))
            using (var target = File.Create(Path.Combine(helper, "TinyReader.class"))) source.CopyTo(target);
            string classpath = helper + Path.PathSeparator + Path.Combine(Installation, "lib", "*");
            var start = new ProcessStartInfo(Path.Combine(Installation, "jre", "bin", "java.exe"), "-Xmx384m -cp " + Quote(classpath) + " TinyReader " + Quote(Path.Combine(folder, "movies.db")) + " " + Quote(Path.Combine(folder, "tvshows.db"))) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            string output;
            using (var child = Process.Start(start)) {
                var stdout = child.StandardOutput.ReadToEndAsync(); var stderr = child.StandardError.ReadToEndAsync();
                if (!child.WaitForExit(60000)) { try { child.Kill(); } catch { } throw new TimeoutException(Texts.Get("TinyError.Timeout")); }
                output = stdout.GetAwaiter().GetResult(); string error = stderr.GetAwaiter().GetResult();
                if (child.ExitCode != 0) throw new InvalidDataException(Texts.Get("TinyError.Format"));
            }
            var items = ParseExport(output);
            var shows = items.Where(m => m.Kind == "S").ToDictionary(m => m.Id);
            foreach (var episode in items.Where(m => m.Kind == "E")) {
                Movie show; if (!shows.TryGetValue(episode.Parent, out show)) throw new InvalidDataException(Texts.Get("TinyError.Orphan"));
                episode.SeriesTitle = show.Title;
            }
            DateTime stamp = new[] { "movies.db", "tvshows.db" }.Select(name => File.GetLastWriteTimeUtc(Path.Combine(folder, name))).Max();
            var state = new LibraryState { Items = items, Updated = stamp };
            try { WriteIndex(folder, state); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return state;
        }
        // Reads the export of TinyReader: 16 fields from older helpers, 17 with the folder.
        internal static List<Movie> ParseExport(string output) {
            var items = new List<Movie>();
            using (var reader = new StringReader(output)) {
                string line;
                while ((line = reader.ReadLine()) != null) {
                    string[] fields = line.Split('\t');
                    if (fields.Length != 16 && fields.Length != 17) throw new InvalidDataException(Texts.Get("TinyError.Response"));
                    items.Add(new Movie { Kind = fields[0], Id = Decode(fields[1]), Title = Decode(fields[2]), Year = Decode(fields[3]), Parent = Decode(fields[4]), Season = Int32.Parse(fields[5]), Episode = Int32.Parse(fields[6]), Resolution = Decode(fields[7]), Runtime = Decode(fields[8]), Codec = Decode(fields[9]), ImdbId = Decode(fields[10]), FileSize = Int64.Parse(fields[11], System.Globalization.CultureInfo.InvariantCulture), MediaSource = Decode(fields[12]), MissingEpisodeCount = Int32.Parse(fields[13]), SeasonStats = Decode(fields[14]), EndYear = Decode(fields[15]), Folder = fields.Length == 17 ? Decode(fields[16]) : "" });
                }
            }
            return items;
        }
        // Index layout version. Bumped when the stored fields change, so older index files are rebuilt from the export.
        internal const string IndexTag = "MediaCheck.Index.11";
        internal static LibraryState ReadIndex(string folder) {
            try {
                string filename = Path.Combine(folder, "index.bin");
                if (!File.Exists(filename) || new FileInfo(filename).Length > 100000000) return null;
                using (var reader = new BinaryReader(File.OpenRead(filename), Encoding.UTF8)) {
                    if (reader.ReadString() != IndexTag) return null;
                    foreach (string name in new[] { "movies.db", "tvshows.db" }) {
                        var file = new FileInfo(Path.Combine(folder, name));
                        if (!file.Exists || reader.ReadInt64() != file.Length || reader.ReadInt64() != file.LastWriteTimeUtc.Ticks) return null;
                    }
                    int count = reader.ReadInt32(); if (count < 0 || count > 1000000) return null;
                    var items = new List<Movie>(count);
                    for (int index = 0; index < count; index++) items.Add(new Movie { Kind = reader.ReadString(), Id = reader.ReadString(), Title = reader.ReadString(), Year = reader.ReadString(), Parent = reader.ReadString(), SeriesTitle = reader.ReadString(), Season = reader.ReadInt32(), Episode = reader.ReadInt32(), Resolution = reader.ReadString(), Runtime = reader.ReadString(), Codec = reader.ReadString(), ImdbId = reader.ReadString(), FileSize = reader.ReadInt64(), MediaSource = reader.ReadString(), MissingEpisodeCount = reader.ReadInt32(), SeasonStats = reader.ReadString(), EndYear = reader.ReadString(), Folder = reader.ReadString() });
                    if (reader.BaseStream.Position != reader.BaseStream.Length) return null;
                    return new LibraryState { Items = items, Updated = new[] { "movies.db", "tvshows.db" }.Select(name => File.GetLastWriteTimeUtc(Path.Combine(folder, name))).Max() };
                }
            } catch { return null; }
        }
        internal static void WriteIndex(string folder, LibraryState state) {
            string filename = Path.Combine(folder, "index.bin"), temporary = filename + ".new";
            using (var writer = new BinaryWriter(File.Create(temporary), Encoding.UTF8)) {
                writer.Write(IndexTag);
                foreach (string name in new[] { "movies.db", "tvshows.db" }) {
                    var file = new FileInfo(Path.Combine(folder, name)); writer.Write(file.Length); writer.Write(file.LastWriteTimeUtc.Ticks);
                }
                writer.Write(state.Items.Count);
                foreach (var item in state.Items) {
                    writer.Write(item.Kind ?? ""); writer.Write(item.Id ?? ""); writer.Write(item.Title ?? ""); writer.Write(item.Year ?? ""); writer.Write(item.Parent ?? ""); writer.Write(item.SeriesTitle ?? ""); writer.Write(item.Season); writer.Write(item.Episode); writer.Write(item.Resolution ?? ""); writer.Write(item.Runtime ?? ""); writer.Write(item.Codec ?? ""); writer.Write(item.ImdbId ?? ""); writer.Write(item.FileSize); writer.Write(item.MediaSource ?? ""); writer.Write(item.MissingEpisodeCount); writer.Write(item.SeasonStats ?? ""); writer.Write(item.EndYear ?? ""); writer.Write(item.Folder ?? "");
                }
            }
            if (File.Exists(filename)) File.Replace(temporary, filename, null); else File.Move(temporary, filename);
        }
        static string Decode(string value) { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
    }
}
