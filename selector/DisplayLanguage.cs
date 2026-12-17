using System;
using System.Runtime.InteropServices;

namespace KillNetSelector
{
    // Shared by the preloader and the replay bar. A Proton prefix can keep reporting
    // en-US to both Win32 and Unity even when Steam passes a French host locale.
    internal static class DisplayLanguage
    {
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern ushort GetUserDefaultUILanguage();

        internal static bool French()
        {
            ushort id = 0;
            try { id = GetUserDefaultUILanguage(); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }

            string locale = Environment.GetEnvironmentVariable("HOST_LC_ALL");
            if (string.IsNullOrEmpty(locale) && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("STEAM_COMPAT_DATA_PATH")))
            {
                foreach (string key in new[] { "LC_ALL", "LC_MESSAGES", "LANG" })
                {
                    locale = Environment.GetEnvironmentVariable(key);
                    if (!string.IsNullOrEmpty(locale)) break;
                }
            }
            return IsFrench(id, locale);
        }

        internal static bool IsFrench(ushort languageId, string locale = null)
        {
            // PRIMARYLANGID covers all regional variants of French.
            if ((languageId & 0x03ff) == 0x0c) return true;
            return !string.IsNullOrEmpty(locale) && locale.StartsWith("fr", StringComparison.OrdinalIgnoreCase)
                && (locale.Length == 2 || "_-.@".IndexOf(locale[2]) >= 0);
        }
    }
}
