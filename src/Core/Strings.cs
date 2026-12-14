// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System.Globalization;

namespace QuickRes.Core
{
    public static class Strings
    {
        public static bool IsChinese
        {
            get
            {
                string lang = ConfigStore.Current.Language;
                if (string.Equals(lang, "zh", System.StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(lang, "en", System.StringComparison.OrdinalIgnoreCase)) return false;
                return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
            }
        }

        public static string T(string zh, string en)
        {
            return IsChinese ? zh : en;
        }
    }
}
