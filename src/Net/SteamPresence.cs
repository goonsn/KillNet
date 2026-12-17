using System;
using HarmonyLib;
using Steamworks;
using UnityEngine;
using Lobby = Steamworks.Data.Lobby;

namespace Killcraft
{
    // Shows the current level and party slot count in Steam Friends Rich Presence whenever the player
    // is in a non-private party and Steam Rich Presence is enabled.
    [HarmonyPatch(typeof(SteamController))]
    internal static class SteamPresence
    {
        private static string lastKey = "";
        private static bool active;

        [HarmonyPatch(nameof(SteamController.FetchSceneActivity)), HarmonyPostfix]
        private static void AfterFetch(string scene) => Apply(scene);

        private static bool VisibleParty(out Lobby lobby, out int count, out int max)
        {
            lobby = default;
            count = 0;
            max = 0;
            if (!ServerList.SteamUp || !Plugin.SteamRichPresence.Value || !ServerList.InParty || ServerList.Party == null)
            {
                return false;
            }
            try
            {
                lobby = ServerList.Party.Value;
                if (lobby.GetData("listed") == "0" || (ServerList.PartyOwner && Plugin.ListWorld.Value == 0))
                {
                    return false;
                }
                count = Mathf.Max(1, lobby.MemberCount);
                max = Mathf.Max(count, ServerList.PartyMax);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void Apply(string scene)
        {
            if (!ServerList.SteamUp)
            {
                return;
            }
            try
            {
                if (!VisibleParty(out Lobby lobby, out int count, out int max))
                {
                    SteamFriends.SetRichPresence("steam_player_group", null);
                    SteamFriends.SetRichPresence("steam_player_group_size", null);
                    return;
                }
                SteamFriends.SetRichPresence("steam_player_group", lobby.Id.Value.ToString());
                SteamFriends.SetRichPresence("steam_player_group_size", count.ToString());
                StockMapInfo map = StockMapInfo.Instance;
                if (map != null)
                {
                    string largeText = map.assets.Deserialize().LargeText;
                    if (!string.IsNullOrEmpty(largeText))
                    {
                        SteamFriends.SetRichPresence("level", $"{largeText} ({count}/{max} In {Brand.Title} Party)");
                    }
                }
            }
            catch
            {
            }
        }

        public static void Frame()
        {
            if (!ServerList.SteamUp)
            {
                lastKey = "";
                active = false;
                return;
            }
            bool visible = VisibleParty(out Lobby lobby, out int count, out int max);
            string scene = SceneHelper.CurrentScene ?? "";
            string key = visible
                ? $"1|{lobby.Id.Value}|{count}|{max}|{scene}|{Brand.Title}"
                : $"0|{scene}|{Plugin.SteamRichPresence.Value}";
            if (key == lastKey)
            {
                return;
            }
            lastKey = key;
            bool wasActive = active;
            active = visible;
            if (visible)
            {
                Apply(scene);
            }
            else if (wasActive)
            {
                try
                {
                    SteamFriends.SetRichPresence("steam_player_group", null);
                    SteamFriends.SetRichPresence("steam_player_group_size", null);
                    SteamController sc = SteamController.Instance;
                    if (sc != null)
                    {
                        sc.FetchSceneActivity(scene);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
