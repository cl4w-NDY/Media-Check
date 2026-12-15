using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaCheck {
    internal sealed class MediaHit {
        public int Rank;
        public string Display;
        public string Group = "Series";
        public Movie Media;
        // Episode rows of a possible series match. Hidden until the user expands the series in the popup.
        public List<MediaHit> Children;
        // Technical details read from the selected text, and how that release compares with this library copy.
        public ReleaseQuality Marked;
        public int Verdict;
        internal string ImdbUrl { get { return Media != null && Regex.IsMatch(Media.ImdbId ?? "", @"\Att[0-9]{7,10}\z") ? "https://www.imdb.com/title/" + Media.ImdbId + "/" : ""; } }
    }
    // Resolution, codec and source named in a selected release name, e.g. "Title 2026 German DL 2160p UHD BluRay x265".
    internal sealed class ReleaseQuality {
        internal const int None = 0, Better = 1, Equal = 2, Worse = 3, Mixed = 4;
        // Ranks; 0 means the text does not say.
        public int Resolution, Codec, Source;
        // Display values in the form the library uses, so the popup can show them in its columns.
        public string ResolutionText = "", CodecText = "", SourceKey = "";
        public bool Known { get { return Resolution > 0 || Codec > 0 || Source > 0; } }
        internal static int ResolutionRank(string value) {
            string text = (value ?? "").Trim().ToUpperInvariant();
            if (text == "4K" || text == "UHD") return 2160;
            if (text == "8K") return 4320;
            var match = Regex.Match(text, @"\A(\d{3,4})[PI]?\z");
            int lines;
            return match.Success && Int32.TryParse(match.Groups[1].Value, out lines) ? lines : 0;
        }
        internal static int CodecRank(string value) {
            switch (Regex.Replace((value ?? "").ToUpperInvariant(), @"[^A-Z0-9]", "")) {
                case "AV1": return 4;
                case "H265": case "X265": case "HEVC": return 3;
                case "H264": case "X264": case "AVC": return 2;
                case "XVID": case "DIVX": case "MPEG4": case "MPEG2": case "MPEG1": case "MPEG": return 1;
                default: return 0;
            }
        }
        // The picture source decides first: a better source beats a higher resolution from a weaker one.
        internal static int SourceRank(string value) {
            switch (Regex.Replace((value ?? "").ToUpperInvariant(), @"[^A-Z0-9]", "")) {
                case "UHDBLURAY": return 90;
                case "BLURAY": return 80;
                case "HDDVD": return 70;
                case "WEBDL": return 60;
                case "STREAM": return 55;
                case "WEBRIP": return 50;
                case "HDRIP": return 45;
                case "TV": return 40;
                case "DVD": return 30;
                case "DVHS": return 25;
                case "LASERDISC": return 20;
                case "DVDSCREENER": return 15;
                case "TELECINE": return 12;
                case "TELESYNC": return 10;
                case "VHS": return 5;
                default: return 0;
            }
        }
        internal static ReleaseQuality Parse(string selection) {
            var quality = new ReleaseQuality();
            string text = Catalog.UnwrapSelection(selection ?? "").ToUpperInvariant();
            text = Regex.Replace(text, @"BLU[\s.\-]+RAY", "BLURAY");
            text = Regex.Replace(text, @"WEB[\s.\-]+(DL|RIP|HD)\b", "WEB$1");
            text = Regex.Replace(text, @"\bHD[\s.\-]+DVD\b", "HDDVD");
            text = Regex.Replace(text, @"\bDVD[\s.\-]+(RIP|SCR)\b", "DVD$1");
            text = Regex.Replace(text, @"\b([HX])[\s.]?26([45])\b", "${1}26$2");
            string[] words = Regex.Split(text, @"[^A-Z0-9]+").Where(word => word.Length > 0).ToArray();
            foreach (string word in words) {
                if (quality.Resolution == 0 && Regex.IsMatch(word, @"\A(?:480|576|720|1080|1440|2160|4320)[PI]\z")) { quality.Resolution = ResolutionRank(word); quality.ResolutionText = word.ToLowerInvariant(); }
                if (quality.Codec > 0) continue;
                switch (word) {
                    case "X265": case "H265": case "HEVC": quality.CodecText = "H.265"; break;
                    case "X264": case "H264": case "AVC": quality.CodecText = "H.264"; break;
                    case "AV1": quality.CodecText = "AV1"; break;
                    case "XVID": quality.CodecText = "XviD"; break;
                    case "DIVX": quality.CodecText = "DivX"; break;
                }
                quality.Codec = CodecRank(quality.CodecText);
            }
            if (quality.Resolution == 0 && (words.Contains("4K") || words.Contains("UHD"))) { quality.Resolution = 2160; quality.ResolutionText = "2160p"; }
            if (quality.Resolution == 0 && words.Contains("8K")) { quality.Resolution = 4320; quality.ResolutionText = "4320p"; }
            // Bare WEB and DVD also occur in ordinary titles; they only count next to other technical details.
            bool technical = quality.Resolution > 0 || quality.Codec > 0;
            foreach (string word in words) {
                string key = "";
                switch (word) {
                    case "BLURAY": case "BDRIP": case "BRRIP": case "BDREMUX": key = quality.Resolution >= 2160 || words.Contains("UHD") ? "UHD_BLURAY" : "BLURAY"; break;
                    case "HDDVD": key = "HDDVD"; break;
                    case "WEBDL": case "WEBHD": key = "WEB_DL"; break;
                    case "WEBRIP": key = "WEBRIP"; break;
                    case "HDTV": key = "TV"; break;
                    case "DVDRIP": case "DVDR": case "DVD5": case "DVD9": key = "DVD"; break;
                    case "DVDSCR": case "SCREENER": key = "DVD_SCREENER"; break;
                    case "TELESYNC": case "HDTS": key = "TELESYNC"; break;
                    case "TELECINE": key = "TELECINE"; break;
                    case "WEB": if (technical) key = "WEB_DL"; break;
                    case "DVD": if (technical) key = "DVD"; break;
                }
                if (key.Length == 0) continue;
                quality.SourceKey = key; quality.Source = SourceRank(key);
                break;
            }
            return quality;
        }
        // Compares the selected release with a library copy, using only what both sides state.
        internal int Compare(Movie owned) {
            if (!Known || owned == null) return None;
            int source = Source > 0 && SourceRank(owned.MediaSource) > 0 ? Math.Sign(Source - SourceRank(owned.MediaSource)) : 0;
            int resolution = Resolution > 0 && ResolutionRank(owned.Resolution) > 0 ? Math.Sign(Resolution - ResolutionRank(owned.Resolution)) : 0;
            bool sourceKnown = Source > 0 && SourceRank(owned.MediaSource) > 0, resolutionKnown = Resolution > 0 && ResolutionRank(owned.Resolution) > 0;
            bool codecKnown = Codec > 0 && CodecRank(owned.Codec) > 0;
            if (!sourceKnown && !resolutionKnown && !codecKnown) return None;
            // Source and resolution pulling in opposite directions is a matter of taste: say so instead of judging.
            if ((source > 0 && resolution < 0) || (source < 0 && resolution > 0)) return Mixed;
            if (source > 0 || resolution > 0) return Better;
            if (source < 0 || resolution < 0) return Worse;
            // The codec only breaks a tie.
            int codec = codecKnown ? Math.Sign(Codec - CodecRank(owned.Codec)) : 0;
            return codec > 0 ? Better : codec < 0 ? Worse : Equal;
        }
    }
    internal static class MediaSearch {
        internal static string DatabaseDate = "—";
        internal static List<MediaHit> Find(IEnumerable<Movie> library, string selection) {
            string episodeSelection = Regex.Replace(Catalog.ReleaseTitle(selection), @"[.\[\]_]", " ").Trim();
            var specification = Regex.Match(episodeSelection, @"^(.*?)\s+(?:S(?<s>\d{1,3})(?:\s*E(?<e>\d{1,4}))?|(?<s>\d{1,3})x(?<e>\d{1,4}))\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!specification.Success) {
                // Explicit season labels may carry an anthology subtitle and disc-release metadata.
                specification = Regex.Match(Catalog.UnwrapSelection(selection), @"^(.*?)\s+(?:[-–—]\s*)?(?:Staffel|Season)\s+(?<s>\d{1,3})(?:\s*\([^\r\n()]*\))?(?:\s*[-–—|]\s*(?:Untouched|Complete|Komplett)(?:\s*\|\s*\d+\s*x\s*BD(?:25|50|66|100))?)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            string title = specification.Success ? specification.Groups[1].Value.Trim() : selection;
            var titleQuery = Catalog.Prepare(title);
            var episodeQuery = title == selection ? titleQuery : Catalog.Prepare(selection);
            int? season = specification.Success ? (int?)Int32.Parse(specification.Groups["s"].Value) : null;
            int? number = specification.Groups["e"].Success ? (int?)Int32.Parse(specification.Groups["e"].Value) : null;
            bool explicitSpecial = season == 0 && number.HasValue;
            var all = library.Where(item => item.Kind == "M" ? AppSettings.Current.SearchMovies : AppSettings.Current.SearchSeries).Where(item => item.Kind != "E" || item.Season != 0 || explicitSpecial).ToArray();
            var result = new List<MediaHit>();
            var episodes = all.Where(m => m.Kind == "E").ToLookup(m => m.Parent);
            var matches = all.Where(m => m.Kind == "S" || (!season.HasValue && m.Kind == "M"))
                .Select(m => new { Item = m, Rank = Catalog.Rank(titleQuery, m) }).Where(m => m.Rank > 0)
                .OrderByDescending(m => Catalog.YearKey(m.Item.Year)).ThenBy(m => m.Item.Title).ToArray();
            var matchedShows = new HashSet<string>();
            foreach (var match in matches) {
                var item = match.Item;
                if (item.Kind == "M") {
                    result.Add(new MediaHit { Media = item, Group = "Movies", Rank = match.Rank, Display = Texts.Get(match.Rank == 3 ? "Popup.ExactItem" : "Popup.PossibleItem", "title", item.Title, "year", item.Year) + Details(item) });
                    continue;
                }
                matchedShows.Add(item.Id);
                var available = episodes[item.Id].Where(e => (!season.HasValue || e.Season == season.Value) && (!number.HasValue || e.Episode == number.Value))
                    .GroupBy(e => new { e.Season, e.Episode, UnknownId = e.Season < 0 || e.Episode < 0 ? e.Id : "" }).Select(group => group.First()).OrderBy(e => e.Season < 0 ? Int32.MaxValue : e.Season).ThenBy(e => e.Episode).ToArray();
                if (season.HasValue && available.Length == 0) continue;
                string count = Texts.Get("Media.Available", "seasons", available.Where(e => e.Season >= 0).Select(e => e.Season).Distinct().Count().ToString(), "episodes", available.Length.ToString());
                string info = AppSettings.Current.ExtendedSeriesInfo ? "\t" + count : "";
                var seriesHit = new MediaHit { Media = item, Rank = match.Rank, Display = (match.Rank == 3 ? "✓ " : "? ") + item.Title + "  (" + item.DisplayYear + ")" + info };
                result.Add(seriesHit);
                if (match.Rank != 3 && available.Length > 0) {
                    // Same order and branch prefixes as the tree of an exact series match.
                    var hidden = available.OrderBy(e => Catalog.YearKey(e.Year)).ThenBy(e => e.Season).ThenBy(e => e.Episode).ToArray();
                    seriesHit.Children = hidden.Select((episode, position) => new MediaHit { Media = episode, Rank = match.Rank, Display = "  " + (position + 1 < hidden.Length ? "├─ " : "└─ ") + EpisodeRow(episode, false, match.Rank) }).ToList();
                }
                if (match.Rank == 3)
                foreach (var episode in available) result.Add(new MediaHit { Media = episode, Rank = match.Rank, Display = EpisodeRow(episode, false, match.Rank) });
            }
            if (!season.HasValue) {
                var episodeMatches = all.Where(m => m.Kind == "E" && !matchedShows.Contains(m.Parent))
                    .Select(m => new { Item = m, Rank = Catalog.Rank(episodeQuery, m) }).Where(m => m.Rank > 0)
                    .GroupBy(m => new { m.Item.Parent, m.Item.Season, m.Item.Episode, UnknownId = m.Item.Season < 0 || m.Item.Episode < 0 ? m.Item.Id : "" }).Select(group => group.First())
                    .GroupBy(m => m.Item.Parent)
                    .OrderBy(g => g.First().Item.SeriesTitle, StringComparer.CurrentCultureIgnoreCase).ThenBy(g => g.Key)
                    .SelectMany(g => g.OrderBy(m => m.Item.Season).ThenBy(m => m.Item.Episode));
                foreach (var match in episodeMatches) result.Add(new MediaHit { Media = match.Item, Rank = match.Rank, Display = EpisodeRow(match.Item, true, match.Rank) });
            }
            var showInfo = all.Where(m => m.Kind == "S").GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.First());
            var ordered = result.GroupBy(h => h.Media.Kind == "M" ? "M:" + h.Media.Id + ":" + h.Media.Title + ":" + h.Media.Year : "S:" + (h.Media.Kind == "S" ? h.Media.Id : h.Media.Parent))
                .Select(g => {
                    var first = g.First().Media;
                    bool film = first.Kind == "M";
                    string parent = first.Kind == "S" ? first.Id : first.Parent;
                    Movie info = !film && showInfo.ContainsKey(parent) ? showInfo[parent] : first;
                    string sort = film ? AppSettings.Current.MovieSort : AppSettings.Current.SeriesSort;
                    return new { Hits = g, Film = film, Sort = sort, Exact = film && g.Any(h => h.Rank == 3), Year = sort == "year" ? Catalog.YearKey(info.Year) : sort == "yearAsc" ? -Catalog.YearKey(info.Year) : 0,
                        Title = film || info.Kind == "S" ? info.Title : info.SeriesTitle };
                }).OrderBy(g => g.Film ? 0 : 1).ThenByDescending(g => g.Exact).ThenByDescending(g => g.Year)
                .ThenBy(g => g.Sort == "titleDesc" ? "" : g.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(g => g.Sort == "titleDesc" ? g.Title : "", StringComparer.CurrentCultureIgnoreCase)
                .SelectMany(g => g.Hits.OrderBy(h => h.Media.Kind == "E" ? 1 : 0)
                    .ThenBy(h => h.Media.Kind == "E" ? Catalog.YearKey(h.Media.Year) : 0)
                    .ThenBy(h => h.Media.Season).ThenBy(h => h.Media.Episode)).ToList();
            for (int index = 0; index < ordered.Count; index++) {
                var hit = ordered[index];
                if (hit.Media == null || hit.Media.Kind != "E") continue;
                if (!ordered.Any(other => other.Media != null && other.Media.Kind == "S" && other.Media.Id == hit.Media.Parent)) {
                    hit.Display = "\t" + hit.Display;
                    continue;
                }
                bool continues = index + 1 < ordered.Count && ordered[index + 1].Media != null && ordered[index + 1].Media.Kind == "E" && ordered[index + 1].Media.Parent == hit.Media.Parent;
                hit.Display = "  " + (continues ? "├─ " : "└─ ") + hit.Display;
            }
            var marked = ReleaseQuality.Parse(selection);
            if (marked.Known) {
                foreach (var hit in ordered.Concat(ordered.Where(h => h.Children != null).SelectMany(h => h.Children)).ToArray()) {
                    hit.Marked = marked;
                    // The verdict speaks only for exact matches; a possible match stays silent.
                    if (hit.Media != null && hit.Media.Kind != "S" && hit.Rank == 3) hit.Verdict = marked.Compare(hit.Media);
                }
            }
            return ordered;
        }
        static string EpisodeRow(Movie episode, bool includeSeries, int rank) {
            string number = episode.Season < 0 || episode.Episode < 0 ? Texts.Get("Media.Unnumbered") : "S" + episode.Season.ToString("D2") + "E" + episode.Episode.ToString("D2");
            return (includeSeries ? episode.SeriesTitle + " · " : "") + number + " · " + episode.Title + " · (" + episode.Year + ")" + Details(episode);
        }
        internal static string Details(Movie item) {
            var parts = new List<string>();
            if (AppSettings.Current.ShowResolution && !String.IsNullOrWhiteSpace(item.Resolution)) parts.Add(item.Resolution);
            if (AppSettings.Current.ShowCodec && !String.IsNullOrWhiteSpace(item.Codec)) parts.Add(item.Codec);
            string source = FormatSource(item.MediaSource);
            if (AppSettings.Current.ShowSource && source.Length > 0) parts.Add(source);
            if (AppSettings.Current.ShowFileSize && item.FileSize > 0) parts.Add(FormatFileSize(item.FileSize));
            if (AppSettings.Current.ShowRuntime && !String.IsNullOrWhiteSpace(item.Runtime)) parts.Add(FormatRuntime(item.Runtime));
            return parts.Count == 0 ? "" : " · " + String.Join(" · ", parts);
        }
        internal static string FormatRuntime(string runtime) {
            var match = Regex.Match(runtime, @"^(\d+):(\d{2})$");
            int hours, minutes;
            if (match.Success && Int32.TryParse(match.Groups[1].Value, out hours) && Int32.TryParse(match.Groups[2].Value, out minutes) && minutes < 60)
                return hours + "h " + minutes + "m";
            return runtime;
        }
        internal static string FormatFileSize(long bytes) {
            if (bytes <= 0) return "";
            double value = bytes / 1000000000.0;
            var culture = System.Globalization.CultureInfo.GetCultureInfo(AppSettings.Current.Language == "de" ? "de-DE" : "en-US");
            return value.ToString("0.##", culture) + " GB";
        }
        internal static string FormatSource(string source) {
            if (String.IsNullOrWhiteSpace(source)) return "";
            string key = source.Trim().ToUpperInvariant().Replace("_", "").Replace("-", "").Replace(" ", "");
            switch (key) {
                case "UNKNOWN": case "NONE": return "";
                case "BLURAY": return "Blu-ray";
                case "UHDBLURAY": return "UHD Blu-ray";
                case "WEBDL": return "Web-DL";
                case "WEBRIP": return "Webrip";
                case "DVD": return "DVD";
                case "DVDSCREENER": return "DVD Screener";
                case "VHS": return "VHS";
                case "DVHS": return "D-VHS";
                case "HDDVD": return "HDDVD";
                case "HDRIP": return "HDRip";
                case "LASERDISC": return "LaserDisc";
                case "TV": return "TV";
                case "STREAM": return "Stream";
                case "TELECINE": return "Telecine";
                case "TELESYNC": return "Telesync";
                default: return source.Trim();
            }
        }
    }
}
