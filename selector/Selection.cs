using System;
using System.Collections.Generic;
using System.Linq;
using static KillNetSelector.MultiplayerMods;

namespace KillNetSelector
{
    internal static class Selection
    {
        private static readonly (string Id, string Name)[] Choices =
        {
            (KillNet, "KILLNET"), (Polarite, "POLARITE"), (Testrite, "TESTRITE"),
            (Bloodlink, "BLOODLINK"), (UltrakillPvp, "ULTRAKILL PVP"), (Jaket, "JAKET")
        };

        internal static string Name(string id) => Choices.First(choice => choice.Id == id).Name;

        // Only filter this launch's discovery result. Never edit the files or BepInEx's plugin cache.
        internal static void Choose<T>(IEnumerable<List<T>> files, Func<T, string> guid,
            Func<string[], string> prompt)
        {
            var present = new HashSet<string>(files.SelectMany(file => file).Select(guid));
            if (!present.Contains(KillNet)) return;
            string[] options = Choices.Select(choice => choice.Id).Where(present.Contains).ToArray();
            if (options.Length < 2) return;
            string selected = prompt(options);
            foreach (var plugins in files)
            {
                plugins.RemoveAll(plugin => options.Contains(guid(plugin)) && guid(plugin) != selected);
            }
        }
    }
}
