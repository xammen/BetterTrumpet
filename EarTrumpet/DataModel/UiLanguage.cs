using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace EarTrumpet.DataModel
{
    /// <summary>The interface languages BetterTrumpet ships, and the switch between them (#91).</summary>
    public static class UiLanguage
    {
        // English lives in the neutral resources; every other entry has a Resources.<code>.resx.
        private static readonly string[] s_codes =
        {
            "en-US", "af-ZA", "ar-SA", "bs-Latn-BA", "ca-ES", "cs-CZ", "da-DK", "de-DE", "el-GR", "es-ES",
            "fi-FI", "fr-FR", "he-IL", "hr-HR", "hu-HU", "it-IT", "ja-JP", "ko-KR", "nl-NL", "no-NO", "pl-PL",
            "pt-BR", "pt-PT", "ro-RO", "ru-RU", "sl-SI", "sv-SE", "ta-IN", "th-TH", "tr-TR", "uk-UA", "vi-VN",
            "zh-CN", "zh-TW",
        };

        /// <summary>Code and native name of each language, sorted by name.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> All { get; } = s_codes
            .Select(code => new KeyValuePair<string, string>(code, GetNativeName(code)))
            .OrderBy(language => language.Value, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        public static bool IsSupported(string code) =>
            string.IsNullOrEmpty(code) || s_codes.Contains(code, StringComparer.OrdinalIgnoreCase);

        /// <summary>Applies a stored choice. Must run before any window or menu reads its text.</summary>
        public static void Apply(string code)
        {
            if (string.IsNullOrEmpty(code) || !IsSupported(code))
            {
                return;
            }

            try
            {
                var culture = CultureInfo.GetCultureInfo(code);
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                CultureInfo.CurrentUICulture = culture;
                Properties.Resources.Culture = culture;
                Trace.WriteLine($"UiLanguage: {code}");
            }
            catch (CultureNotFoundException ex)
            {
                Trace.WriteLine($"UiLanguage: {code} unavailable - {ex.Message}");
            }
        }

        private static string GetNativeName(string code)
        {
            try
            {
                var name = CultureInfo.GetCultureInfo(code).NativeName;
                // Drop the country except where it tells two of our languages apart.
                var isVariant = code.StartsWith("pt-", StringComparison.Ordinal) || code.StartsWith("zh-", StringComparison.Ordinal);
                var paren = name.IndexOf('(');
                name = isVariant || paren <= 0 ? name : name.Substring(0, paren).Trim();
                return char.ToUpper(name[0], CultureInfo.InvariantCulture) + name.Substring(1);
            }
            catch (CultureNotFoundException)
            {
                return code;
            }
        }
    }
}
