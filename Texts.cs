using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MediaCheck {
    internal static class Texts {
        static readonly Dictionary<string, string> defaults = ReadDefaults();
        static readonly Dictionary<string, string> english = ReadLanguage("interface-en.ini");
        static Dictionary<string, string> ReadDefaults() { return ReadLanguage("interface.ini"); }
        static Dictionary<string, string> ReadLanguage(string name) {
            using (var stream = typeof(Texts).Assembly.GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream, Encoding.UTF8)) return Parse(reader.ReadToEnd());
        }
        internal static Dictionary<string, string> Parse(string content) {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string section = "";
            using (var reader = new StringReader(content)) {
                string line;
                while ((line = reader.ReadLine()) != null) {
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                    int equal = line.IndexOf('=');
                    if (equal < 1 || section.Length == 0) continue;
                    string key = section + "." + line.Substring(0, equal).Trim();
                    string value = line.Substring(equal + 1).Trim();
                    if (value.Length > 0) result[key] = Regex.Replace(value, @"\\([nrt\\])", m => m.Groups[1].Value == "n" ? "\n" : m.Groups[1].Value == "r" ? "\r" : m.Groups[1].Value == "t" ? "\t" : "\\");
                }
            }
            return result;
        }
        internal static string Expand(string template, params string[] values) {
            var tokens = new Dictionary<string, string>();
            for (int i = 0; i + 1 < values.Length; i += 2) tokens[values[i]] = values[i + 1] ?? "";
            return Regex.Replace(template, @"\{([a-zA-Z]+)\}", m => tokens.ContainsKey(m.Groups[1].Value) ? tokens[m.Groups[1].Value] : m.Value);
        }
        internal static string Get(string key, params string[] values) {
            string text;
            if (AppSettings.Current.Language != "en" || !english.TryGetValue(key, out text)) {
                if (!defaults.TryGetValue(key, out text)) text = key;
            }
            return Expand(text, values);
        }
        internal static string ForLanguage(string key, string language) {
            string text;
            if (language == "en" && english.TryGetValue(key, out text)) return text;
            return defaults.TryGetValue(key, out text) ? text : key;
        }
        internal static string LockedMessage(bool hasSettings) {
            if (hasSettings) return Get("TinyError.LockedBody");
            return english["TinyError.LockedBody"];
        }
        internal static string Error(Exception ex) {
            if (ex is TimeoutException) return Get("Error.Timeout");
            if (ex is InvalidDataException || ex is XmlException) return Get("Error.InvalidFormat");
            if (ex is IOException || ex is UnauthorizedAccessException) return Get("Error.File");
            return Get("Error.General");
        }
    }
}
