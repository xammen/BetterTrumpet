using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EarTrumpet.Diagnosis
{
    internal static class PathSanitizer
    {
        /// <summary>Cheap test for whether <see cref="Sanitize"/> could change anything.</summary>
        public static bool ContainsUserPath(string text) =>
            text != null && text.IndexOf(@"\Users\", StringComparison.OrdinalIgnoreCase) >= 0;

        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            // Temp is normally below LocalApplicationData. Replace it first so the
            // more specific token is not swallowed by the broader parent path.
            text = ReplacePath(text, Path.GetTempPath(), "%TEMP%");
            text = ReplacePath(text, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "%LOCALAPPDATA%");
            text = ReplacePath(text, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "%APPDATA%");
            text = ReplacePath(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");

            // Windows audio session ids spell the path as \Device\HarddiskVolume3\Users\name\...,
            // which none of the folders above match. Replace the exact folder name first: it can
            // contain spaces, where the pattern below stops.
            var profile = Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (!string.IsNullOrEmpty(profile))
            {
                text = ReplaceIgnoreCase(text, $@"\Users\{profile}\", @"\Users\%USERNAME%\");
            }

            return Regex.Replace(
                text,
                @"(\\Users\\)([^\\\/\s""']+)",
                "$1%USERNAME%",
                RegexOptions.IgnoreCase);
        }

        private static string ReplacePath(string text, string path, string token)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return text;
            }

            path = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (path.Length < 4)
            {
                return text;
            }

            return ReplaceIgnoreCase(text, path, token);
        }

        private static string ReplaceIgnoreCase(string text, string oldValue, string newValue)
        {
            var result = new StringBuilder(text.Length);
            var start = 0;
            while (true)
            {
                var index = text.IndexOf(oldValue, start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    result.Append(text, start, text.Length - start);
                    return result.ToString();
                }

                result.Append(text, start, index - start);
                result.Append(newValue);
                start = index + oldValue.Length;
            }
        }
    }
}
