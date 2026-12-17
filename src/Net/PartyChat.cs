using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Killcraft
{
    // The party's text chat (KillNet, to everyone in the world), with Killcraft's own notices ([SYSTEM]:
    // who joined, left, became the party host, invites, ...) and Minecraft's chat lines among them; and
    // a log of what happened, timestamped. Shown in the party menu, and in a level at the bottom left
    // (ChatBox): Enter (or T, with Minecraft off) to type there.
    internal static class PartyChat
    {
        public const byte ChatMessage = 33;
        public enum Kind { Chat, System, Tip, Minecraft }

        public sealed class Line
        {
            public string Text;
            public float At;
            public Kind Kind;
        }

        public static readonly List<Line> Lines = new List<Line>();
        public static readonly List<string> Log = new List<string>();
        public static int Version { get; private set; }

        private static readonly Dictionary<int, string> known = new Dictionary<int, string>();
        private static int lastHost = -1, knownFor = int.MinValue;
        private static bool tipped;
        private static float lastSaidAt = -100f;

        public static void Say(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                return;
            }
            if (text[0] == '/')
            {
                RunCommand(text);
                return;
            }
            if (text.Length > 200)
            {
                text = text.Substring(0, 200);
            }
            if (Time.unscaledTime - lastSaidAt < 0.3f)
            {
                return;
            }
            lastSaidAt = Time.unscaledTime;
            string t = text;
            KillNet.Send(ChatMessage, KillNet.ToEveryone, w => w.Write(t));
            int me = Room.MyId;
            string name = me != 0 ? Profiles.Colored(me) : $"<color=#{Ui.Hex(Profiles.Mine.Color)}>{Typing.Escape(Profiles.Mine.SteamName)}</color>";
            Add($"{name}: {Typing.Escape(text)}", Kind.Chat);
            if (Plugin.ChatTts.Value >= 2)
            {
                Voice.SpeakTts(me != 0 ? me : 1, text, true);
            }
            Plugin.Log.LogInfo($"chat: {text}");
        }

        private static void RunCommand(string raw)
        {
            int space = raw.IndexOf(' ');
            string cmd = (space < 0 ? raw : raw.Substring(0, space)).ToLowerInvariant();
            string arg = space < 0 ? "" : raw.Substring(space + 1).Trim();
            switch (cmd)
            {
                case "/help":
                case "/?":
                    System("Commands: /help, /players, /code, /clear, /level <X-X|name>, /pvp [on|off], /kick <name>");
                    return;
                case "/clear":
                    Lines.Clear();
                    Version++;
                    return;
                case "/code":
                    string code = Profiles.PartyCode();
                    if (string.IsNullOrEmpty(code))
                    {
                        System("No active party code.");
                    }
                    else
                    {
                        GUIUtility.systemCopyBuffer = code;
                        System($"Party code: {Typing.Escape(code)} (copied to clipboard).");
                    }
                    return;
                case "/players":
                case "/list":
                case "/who":
                    ListPlayersCommand();
                    return;
                case "/level":
                case "/lvl":
                case "/map":
                    LevelCommand(arg);
                    return;
                case "/pvp":
                    PvpCommand(arg);
                    return;
                case "/kick":
                    KickCommand(arg);
                    return;
                default:
                    System($"Unknown command '{Typing.Escape(cmd)}'. Type /help for available commands.");
                    return;
            }
        }

        private static void ListPlayersCommand()
        {
            if (!Party.Heard || Party.Members.Count == 0)
            {
                System("Not connected to a party.");
                return;
            }
            var parts = new List<string>(Party.Members.Count);
            foreach (Party.Member m in Party.Members)
            {
                string tag = m.PartyHost ? " [HOST]" : "";
                string where = Typing.Escape(Party.LevelName(m.Scene));
                parts.Add($"{Profiles.Colored(m.Id)}{tag} ({where})");
            }
            System($"Party ({Party.Members.Count}): {string.Join(", ", parts)}");
        }

        private static void LevelCommand(string arg)
        {
            if (!Party.IAmHost)
            {
                System("Only the party host can change the level.");
                return;
            }
            if (arg.Length == 0)
            {
                System("Usage: /level <code or name> (e.g. /level 1-4, /level p-1, /level sandbox, /level cg)");
                return;
            }
            if (!TryResolveLevel(arg, out string scene, out string display, out string error))
            {
                System(error);
                return;
            }
            System($"Loading {Typing.Escape(display)} for the party...");
            Party.TakeEveryone(scene);
        }

        private static void PvpCommand(string arg)
        {
            if (arg.Length == 0)
            {
                System($"PvP is {(PvpSetting.On ? $"ON ({Mathf.RoundToInt(PvpSetting.Damage * 100f)}% damage)" : "OFF")}.");
                return;
            }
            if (!Party.IAmHost)
            {
                System("Only the party host can change PvP.");
                return;
            }
            string v = arg.ToLowerInvariant();
            if (v == "on" || v == "1" || v == "true")
            {
                PvpSetting.Set(true);
                System("PvP turned ON.");
            }
            else if (v == "off" || v == "0" || v == "false")
            {
                PvpSetting.Set(false);
                System("PvP turned OFF.");
            }
            else
            {
                System("Usage: /pvp [on|off]");
            }
        }

        private static void KickCommand(string arg)
        {
            if (!Party.IAmHost)
            {
                System("Only the party host can kick players.");
                return;
            }
            if (arg.Length == 0)
            {
                System("Usage: /kick <player name>");
                return;
            }
            var exact = new List<Party.Member>();
            var prefix = new List<Party.Member>();
            foreach (Party.Member m in Party.Members)
            {
                if (m.Id == Room.MyId || m.WorldHost)
                {
                    continue;
                }
                string name = Profiles.NameOf(m.Id);
                if (string.Equals(name, arg, StringComparison.OrdinalIgnoreCase))
                {
                    exact.Add(m);
                }
                else if (name.StartsWith(arg, StringComparison.OrdinalIgnoreCase))
                {
                    prefix.Add(m);
                }
            }
            List<Party.Member> hits = exact.Count > 0 ? exact : prefix;
            if (hits.Count == 0)
            {
                System($"No player matching '{Typing.Escape(arg)}' found.");
                return;
            }
            if (hits.Count > 1)
            {
                var names = new List<string>();
                foreach (Party.Member m in hits)
                {
                    names.Add(Typing.Escape(Profiles.NameOf(m.Id)));
                }
                System($"Multiple players match '{Typing.Escape(arg)}': {string.Join(", ", names)}");
                return;
            }
            Party.Member target = hits[0];
            System($"Kicking {Profiles.Colored(target.Id)} from the party...");
            Party.KickOut(target);
        }

        private static bool TryResolveLevel(string query, out string scene, out string display, out string error)
        {
            scene = "";
            display = "";
            error = "";
            string q = query.Trim();
            string lower = q.ToLowerInvariant();
            if (lower == "sandbox" || lower == "construct" || lower == "uk_construct")
            {
                scene = "uk_construct";
                display = "Sandbox";
                return true;
            }
            if (lower == "cg" || lower == "cybergrind" || lower == "cyber grind" || lower == "the cyber grind" || lower == "endless")
            {
                scene = "Endless";
                display = "The Cyber Grind";
                return true;
            }
            string stripped = lower.StartsWith("level ", StringComparison.Ordinal) ? q.Substring(6).Trim() : q;
            var partial = new List<(string Scene, string Name)>();
            foreach (var (s, name) in Party.Levels())
            {
                int colon = name.IndexOf(':');
                string num = colon > 0 ? name.Substring(0, colon).Trim() : "";
                string title = colon > 0 ? name.Substring(colon + 1).Trim() : name;
                if (string.Equals(s, q, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(num) && (string.Equals(num, q, StringComparison.OrdinalIgnoreCase) || string.Equals(num, stripped, StringComparison.OrdinalIgnoreCase)))
                    || string.Equals(title, q, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, q, StringComparison.OrdinalIgnoreCase))
                {
                    scene = s;
                    display = name;
                    return true;
                }
                if (name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    partial.Add((s, name));
                }
            }
            if (partial.Count == 1)
            {
                scene = partial[0].Scene;
                display = partial[0].Name;
                return true;
            }
            if (partial.Count > 1)
            {
                var shown = new List<string>();
                for (int i = 0; i < partial.Count && i < 5; i++)
                {
                    shown.Add(Typing.Escape(partial[i].Name));
                }
                error = $"Multiple levels match '{Typing.Escape(q)}': {string.Join(", ", shown)}{(partial.Count > 5 ? ", ..." : "")}";
                return false;
            }
            error = $"Unknown level '{Typing.Escape(q)}'. Try e.g. /level 1-4, /level p-1, /level sandbox, /level cg.";
            return false;
        }

        public static void Handle(int from, BinaryReader r)
        {
            string text = r.ReadString();
            if (text.Length > 200)
            {
                text = text.Substring(0, 200);
            }
            Add($"{Profiles.Colored(from)}: {Typing.Escape(text)}", Kind.Chat);
            if (Plugin.ChatTts.Value >= 1)
            {
                Voice.SpeakTts(from, text, false);
            }
            Plugin.Log.LogInfo($"chat: {Profiles.NameOf(from)}: {text}");
        }

        public static void System(string text) => Add($"<color=#FFD02E>[SYSTEM]: {text}</color>", Kind.System);

        public static void Tip(string text) => Add($"<color=#4FE6FF>[TIP]: {text}</color>", Kind.Tip);

        public static void FromMinecraft(string text) => Add($"<color=#BBBBBB>{Typing.Escape(text)}</color>", Kind.Minecraft);

        public static void Event(string text)
        {
            Log.Add($"<color=#888888>{DateTime.Now:HH:mm:ss}</color>  {text}");
            if (Log.Count > 30)
            {
                Log.RemoveAt(0);
            }
            Version++;
        }

        private static void Add(string text, Kind kind)
        {
            Lines.Add(new Line { Text = text, At = Time.unscaledTime, Kind = kind });
            if (Lines.Count > 80)
            {
                Lines.RemoveAt(0);
            }
            Version++;
        }

        public static void ResetRoster()
        {
            known.Clear();
            lastHost = -1;
        }

        // Each frame: who's come and gone (the party's members), who's the host.
        public static void Frame()
        {
            if (!tipped)
            {
                tipped = true;
                Event($"<color=#DB5447>[ {Brand.Name} ]</color> LINK ESTABLISHED");
                Tip($"Voice chat and every {Brand.Name} setting are in the pause menu > {Brand.Name}. Enter to chat in a level.");
            }
            if (!Party.Heard)
            {
                return;
            }
            var now = new HashSet<int>();
            int host = -1;
            // (Coming into a party (another world: this player's id there is new): those already there aren't news.)
            if (Room.MyId != knownFor)
            {
                knownFor = Room.MyId;
                known.Clear();
            }
            bool first = known.Count == 0;
            foreach (Party.Member m in Party.Members)
            {
                now.Add(m.Id);
                if (m.PartyHost)
                {
                    host = m.Id;
                }
                if (!known.ContainsKey(m.Id))
                {
                    known[m.Id] = m.Name;
                    if (m.Id != Room.MyId && Room.MyId != 0 && !first)
                    {
                        System($"{Typing.Escape(m.Name)} has joined this party");
                        Event($"NODE '{Typing.Escape(m.Name).ToUpperInvariant()}' CONNECTED");
                    }
                }
            }
            var gone = new List<int>();
            foreach (var kv in known)
            {
                if (!now.Contains(kv.Key))
                {
                    gone.Add(kv.Key);
                }
            }
            foreach (int id in gone)
            {
                string name = known[id];
                known.Remove(id);
                if (id != Room.MyId && !first)
                {
                    System($"{Typing.Escape(name)} has left this party");
                    Event($"NODE '{Typing.Escape(name).ToUpperInvariant()}' DISCONNECTED");
                }
            }
            if (host != lastHost && host != -1)
            {
                if (lastHost != -1)
                {
                    System($"{Profiles.Colored(host)} is the party host now");
                }
                lastHost = host;
            }
        }
    }

    // The chat in a level: the latest lines at the bottom left, fading after a while; Enter (or T,
    // Minecraft off) to type, Enter to send, Esc to stop. While typing, V1 doesn't move.
    internal static class ChatBox
    {
        private const int Shown = 8;
        private const float Stay = 10f, Fade = 1.5f;
        private const string StateKey = "killcraft-chat";

        private static Canvas canvas;
        private static RectTransform box;
        private static Image back, inputBack;
        private static TextMeshProUGUI lines, input;
        private static int shownVersion = -1;
        private static bool locked;
        private static readonly object owner = new object();

        public static bool Typing => global::Killcraft.Typing.Owner == owner;

        public static void Frame(bool inLevel, bool paused, bool minecraftOff)
        {
            bool want = inLevel && !paused && Plugin.ShowChat.Value;
            if (!want)
            {
                if (Typing)
                {
                    global::Killcraft.Typing.End();
                }
                Unlock();
                if (canvas != null && canvas.gameObject.activeSelf)
                {
                    canvas.gameObject.SetActive(false);
                }
                return;
            }
            if (canvas == null)
            {
                Build();
            }
            if (!canvas.gameObject.activeSelf)
            {
                canvas.gameObject.SetActive(true);
                shownVersion = -1;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!global::Killcraft.Typing.Active && global::Killcraft.Typing.EndedFrame != Time.frameCount && kb != null && !Patches.McScreenOpen && !McCommand.Busy
                && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || (minecraftOff && kb.tKey.wasPressedThisFrame)))
            {
                global::Killcraft.Typing.Begin(owner, 200, PartyChat.Say);
            }
            if (Typing)
            {
                Lock();
            }
            else
            {
                Unlock();
            }
            Draw(minecraftOff);
        }

        private static void Build()
        {
            canvas = Ui.Canvas("Killcraft chat", 20, true);
            box = Ui.Rect(canvas.transform, "Chat", 24f, 0f, 760f, 330f);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0f);
            box.pivot = new Vector2(0f, 0f);
            box.anchoredPosition = new Vector2(24f, 300f);
            back = Ui.Picture(Ui.Fill(box, "Back"), null, new Color(0f, 0f, 0f, 0.5f));
            RectTransform lr = Ui.Fill(box, "Lines", 10f);
            lr.offsetMin = new Vector2(10f, 46f);
            lines = Ui.Label(lr, "", 22f, Color.white, TextAlignmentOptions.BottomLeft);
            lines.enableWordWrapping = true;
            lines.overflowMode = TextOverflowModes.Truncate;
            lines.outlineWidth = 0.18f;
            lines.outlineColor = new Color32(0, 0, 0, 255);
            RectTransform ir = Ui.Rect(box, "Input", 0f, 0f, 760f, 40f);
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 0f);
            ir.pivot = new Vector2(0f, 0f);
            ir.anchoredPosition = Vector2.zero;
            inputBack = Ui.Picture(ir, Ui.RoundLine, Color.white);
            RectTransform it = Ui.Fill(ir, "Text");
            it.offsetMin = new Vector2(14f, 0f);
            it.offsetMax = new Vector2(-14f, 0f);
            input = Ui.Label(it, "", 22f, Color.white, TextAlignmentOptions.MidlineLeft);
        }

        private static void Draw(bool minecraftOff)
        {
            bool typing = Typing;
            back.enabled = typing;
            inputBack.gameObject.SetActive(typing);
            if (typing)
            {
                input.text = global::Killcraft.Typing.ShownIn(input, "> ", "TYPE HERE...");
            }
            var sb = new System.Text.StringBuilder();
            int n = 0;
            float now = Time.unscaledTime;
            var shown = new List<string>();
            for (int i = PartyChat.Lines.Count - 1; i >= 0 && n < (typing ? 12 : Shown); i--)
            {
                PartyChat.Line l = PartyChat.Lines[i];
                // (Minecraft's own chat shows its lines while it has the screen.)
                if (l.Kind == PartyChat.Kind.Minecraft && !minecraftOff)
                {
                    continue;
                }
                float age = now - l.At;
                if (!typing && age > Stay + Fade)
                {
                    break;
                }
                float alpha = typing || age < Stay ? 1f : 1f - (age - Stay) / Fade;
                // (No band behind: the letters' black outline keeps them readable over the gun and the HUD.)
                shown.Insert(0, $"<alpha=#{(int)(alpha * 255f):X2}>{l.Text}");
                n++;
            }
            // (Only as many as fit, the newest kept: the box cut its last lines off - the newest - when
            // long ones wrapped, so what was just typed sometimes never showed.)
            int keep = Fit(shown, typing);
            for (int i = shown.Count - keep; i < shown.Count; i++)
            {
                sb.AppendLine(shown[i]);
            }
            lines.text = sb.ToString();
        }

        private static string fitKey = "";
        private static int fitKept;

        private static int Fit(List<string> shown, bool typing)
        {
            if (shown.Count == 0)
            {
                return 0;
            }
            RectTransform rt = lines.rectTransform;
            float w = rt.rect.width, h = rt.rect.height;
            string key = $"{PartyChat.Version}|{shown.Count}|{typing}|{w:0}|{h:0}";
            if (key == fitKey)
            {
                return Mathf.Min(fitKept, shown.Count);
            }
            fitKey = key;
            fitKept = shown.Count;
            if (w < 10f || h < 10f)
            {
                return fitKept;
            }
            var sb = new System.Text.StringBuilder();
            for (int keep = shown.Count; keep >= 1; keep--)
            {
                sb.Clear();
                for (int i = shown.Count - keep; i < shown.Count; i++)
                {
                    sb.AppendLine(shown[i]);
                }
                if (keep == 1 || lines.GetPreferredValues(sb.ToString(), w, 0f).y <= h)
                {
                    fitKept = keep;
                    break;
                }
            }
            return fitKept;
        }

        private static void Lock()
        {
            if (locked)
            {
                return;
            }
            try
            {
                GameStateManager.Instance.RegisterState(new GameState(StateKey)
                {
                    playerInputLock = LockMode.Lock,
                    cameraInputLock = LockMode.Lock,
                    priority = 100,
                });
                locked = true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"chat: couldn't hold V1 still while typing ({e.Message})");
                locked = true;
            }
        }

        private static void Unlock()
        {
            if (!locked)
            {
                return;
            }
            locked = false;
            try
            {
                GameStateManager.Instance.PopState(StateKey);
            }
            catch
            {
            }
        }
    }
}
