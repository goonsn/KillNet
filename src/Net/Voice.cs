using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace Killcraft
{
    // Voice chat between the players in this world. Steam records and compresses this player's
    // microphone (its own voice chat's: Steam's input device and levels), sent to everyone in the world
    // (KillNet's route 4), and played back per player: from their V1 when they're in this level
    // (it's heard from where they are), plainly otherwise. Supports Off, Push-to-Talk, Open Mic,
    // Toggle-to-Talk, and an optional robotic V1 Chat TTS fallback.
    internal static class Voice
    {
        public const byte VoiceMessage = 30;
        private const int Rate = 48000;

        private sealed class Speaker
        {
            public GameObject Go;
            public AudioSource Source;
            public readonly object Lock = new object();
            public float[] Ring = new float[Rate * 2];
            public int Read, Write, Count;
            public bool Started;
            public readonly Queue<float[]> TtsQueue = new Queue<float[]>();
            public int TtsPos;
            public volatile bool TtsPlaying;
            public float HeardAt = -100f;
            public float Level;
            // (Echo in big rooms, muffled underwater: ECHO & UNDERWATER.)
            public AudioLowPassFilter Muffle;
            public AudioReverbFilter Echo;
            public float RoomAt = -100f;
            public float Room;

            public void OnRead(float[] data)
            {
                lock (Lock)
                {
                    // (Waits for a little to be there first: a steady stream, not stutter.)
                    if (!Started && Count >= Rate / 10)
                    {
                        Started = true;
                    }
                    for (int i = 0; i < data.Length; i++)
                    {
                        float voice = 0f;
                        if (Started && Count > 0)
                        {
                            voice = Ring[Read];
                            Read = (Read + 1) % Ring.Length;
                            Count--;
                        }
                        else
                        {
                            Started = false;
                        }
                        float tts = 0f;
                        if (TtsQueue.Count > 0)
                        {
                            float[] cur = TtsQueue.Peek();
                            if (TtsPos < cur.Length)
                            {
                                tts = cur[TtsPos++];
                            }
                            if (TtsPos >= cur.Length)
                            {
                                TtsQueue.Dequeue();
                                TtsPos = 0;
                            }
                        }
                        TtsPlaying = TtsQueue.Count > 0;
                        data[i] = Mathf.Clamp(voice + tts, -1f, 1f);
                    }
                }
            }
        }

        private static readonly Dictionary<int, Speaker> speakers = new Dictionary<int, Speaker>();
        private static readonly ConcurrentQueue<(int Id, float[] Samples)> pendingTts = new ConcurrentQueue<(int, float[])>();
        private static bool recording, toggleOpen, failed;
        private static readonly MicTransmission mic = new MicTransmission();
        private static float sentAt = -100f;
        private static UnityEngine.InputSystem.Key key = UnityEngine.InputSystem.Key.None;
        private static string keyName = "";
        private static readonly MemoryStream pcm = new MemoryStream();

        // Deafened: nobody's heard (this player still talks). Testing the mic: this player hears themselves.
        public static bool Deafened;
        public static bool TestingMic;
        private const int MeId = -77, SelfTtsId = -78;

        public static bool IsSpeaking(int id) => speakers.TryGetValue(id, out Speaker s) && Time.unscaledTime - s.HeardAt < 0.35f;

        // This player's microphone is on (and Steam's sending what it hears).
        public static bool Talking => mic.Open && Time.unscaledTime - sentAt < 0.4f;
        public static bool MicOpen => mic.Open;
        public static bool ToggleOpen => toggleOpen;

        // Whose voice is coming in now.
        public static IEnumerable<int> Speaking()
        {
            foreach (var kv in speakers)
            {
                if (Time.unscaledTime - kv.Value.HeardAt < 0.35f)
                {
                    yield return kv.Key;
                }
            }
        }

        public static void ResetLobby()
        {
            mic.Reset();
            toggleOpen = TestingMic = false;
            sentAt = -100f;
        }

        public static void Frame(bool typing)
        {
            if (!PartyMenu.Open && !KillcraftPanel.Open)
            {
                TestingMic = false;
            }
            if (!failed)
            {
                try
                {
                    Record(typing);
                }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogWarning($"voice: Steam's voice chat failed ({e.Message}); mic disabled this session");
                }
            }
            try
            {
                DrainTts();
                Place();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"voice: speaker update failed ({e.Message})");
            }
        }

        private static void Record(bool typing)
        {
            bool steam = ServerList.SteamUp;
            int mode = Plugin.VoiceMode.Value;
            // Steam's recording stays on all the while voice chat can be used (in a party, voice on), not
            // switched with the push-to-talk key: starting it opens the microphone, and the game waited
            // for that (130 to 220 ms) at each press. What comes in while the key isn't held is thrown away.
            bool armed = steam && (KillNet.Connected || TestingMic) && (mode != 0 || TestingMic);
            if (mode != 3 || !armed || TestingMic)
            {
                toggleOpen = false;
            }
            else if (!typing && KeyState(justPressed: true))
            {
                toggleOpen = !toggleOpen;
                Plugin.Log.LogInfo($"voice: toggle mic {(toggleOpen ? "on" : "off")}");
            }
            bool talk = mode == 2 || (mode == 3 && toggleOpen) || (mode == 1 && armed && KeyState(justPressed: false));
            bool sending = mic.Update(Time.unscaledTime, armed, TestingMic, typing, talk);
            if (armed != recording && steam)
            {
                SteamUser.VoiceRecord = armed;
                recording = armed;
            }
            if (!steam)
            {
                recording = toggleOpen = false;
                return;
            }
            if (recording && SteamUser.HasVoiceData)
            {
                byte[] data = SteamUser.ReadVoiceDataBytes();
                if (data == null || data.Length == 0 || data.Length >= 20000)
                {
                    return;
                }
                if (TestingMic)
                {
                    Hear(MeId, data);
                    return;
                }
                if (sending)
                {
                    KillNet.Send(VoiceMessage, KillNet.ToEveryone, w =>
                    {
                        w.Write((ushort)data.Length);
                        w.Write(data);
                    });
                    sentAt = Time.unscaledTime;
                }
            }
        }

        private static bool KeyState(bool justPressed)
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            string name = Plugin.VoiceKey.Value ?? "";
            if (name != keyName)
            {
                keyName = name;
                if (!Enum.TryParse(name, true, out key))
                {
                    key = UnityEngine.InputSystem.Key.None;
                }
            }
            if (mouse != null)
            {
                if (name.Equals("Mouse4", StringComparison.OrdinalIgnoreCase))
                {
                    return justPressed ? mouse.backButton.wasPressedThisFrame : mouse.backButton.isPressed;
                }
                if (name.Equals("Mouse5", StringComparison.OrdinalIgnoreCase))
                {
                    return justPressed ? mouse.forwardButton.wasPressedThisFrame : mouse.forwardButton.isPressed;
                }
            }
            if (keyboard != null && key != UnityEngine.InputSystem.Key.None)
            {
                var ctrl = keyboard[key];
                return justPressed ? ctrl.wasPressedThisFrame : ctrl.isPressed;
            }
            return false;
        }

        public static void SpeakTts(int from, string text, bool isSelf)
        {
            if (string.IsNullOrWhiteSpace(text) || Deafened)
            {
                return;
            }
            if (!isSelf && Profiles.Of(from).Muted)
            {
                return;
            }
            int target = isSelf ? SelfTtsId : from;
            int seed = from != 0 ? from : 1;
            Task.Run(() =>
            {
                try
                {
                    float[] samples = ChatTts.Synthesize(text, seed, Rate);
                    if (samples != null && samples.Length > 0)
                    {
                        pendingTts.Enqueue((target, samples));
                    }
                }
                catch
                {
                }
            });
        }

        public static void TestTts() => SpeakTts(Room.MyId != 0 ? Room.MyId : 1, "KillNet voice synthesizer online.", true);

        private static void DrainTts()
        {
            while (pendingTts.TryDequeue(out var item))
            {
                Speaker s = SpeakerOf(item.Id);
                lock (s.Lock)
                {
                    if (s.TtsQueue.Count < 3)
                    {
                        s.TtsQueue.Enqueue(item.Samples);
                        s.TtsPlaying = true;
                    }
                }
            }
        }

        // Another player's voice: decompressed (Steam's), into their speaker.
        public static void Handle(int from, BinaryReader r)
        {
            int n = r.ReadUInt16();
            byte[] data = r.ReadBytes(n);
            if (failed || !ServerList.SteamUp || Plugin.VoiceMode.Value == 0 || Deafened || Profiles.Of(from).Muted)
            {
                return;
            }
            Hear(from, data);
        }

        private static void Hear(int from, byte[] data)
        {
            pcm.SetLength(0);
            int bytes;
            try
            {
                // (Steam decodes at its "optimal" rate, 24000 or so, unless told: played back at 48000,
                // that was twice as fast and an octave up.)
                if (SteamUser.SampleRate != Rate)
                {
                    SteamUser.SampleRate = Rate;
                }
                bytes = SteamUser.DecompressVoice(data, pcm);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"voice: couldn't decode player {from}'s voice ({e.Message})");
                return;
            }
            if (bytes <= 0)
            {
                return;
            }
            Speaker s = SpeakerOf(from);
            byte[] raw = pcm.GetBuffer();
            int samples = bytes / 2;
            float peak = 0f;
            lock (s.Lock)
            {
                for (int i = 0; i < samples; i++)
                {
                    float v = (short)(raw[2 * i] | raw[2 * i + 1] << 8) / 32768f;
                    peak = Mathf.Max(peak, Mathf.Abs(v));
                    if (s.Count == s.Ring.Length)
                    {
                        // (Too far behind: the oldest goes.)
                        s.Read = (s.Read + 1) % s.Ring.Length;
                        s.Count--;
                    }
                    s.Ring[s.Write] = v;
                    s.Write = (s.Write + 1) % s.Ring.Length;
                    s.Count++;
                }
                // (More than half a second waiting: catch up.)
                while (s.Count > Rate / 2)
                {
                    s.Read = (s.Read + 1) % s.Ring.Length;
                    s.Count--;
                }
            }
            if (peak > 0.02f)
            {
                s.HeardAt = Time.unscaledTime;
            }
        }

        private static Speaker SpeakerOf(int id)
        {
            if (speakers.TryGetValue(id, out Speaker s) && s.Go != null)
            {
                return s;
            }
            s = new Speaker();
            s.Go = new GameObject($"Killcraft voice {id}");
            UnityEngine.Object.DontDestroyOnLoad(s.Go);
            s.Go.hideFlags = HideFlags.HideAndDontSave;
            s.Source = s.Go.AddComponent<AudioSource>();
            Speaker captured = s;
            s.Source.clip = AudioClip.Create($"voice {id}", Rate, 1, Rate, true, captured.OnRead);
            s.Source.loop = true;
            s.Source.ignoreListenerPause = true;
            s.Source.ignoreListenerVolume = false;
            s.Source.dopplerLevel = 0f;
            s.Source.rolloffMode = AudioRolloffMode.Linear;
            s.Muffle = s.Go.AddComponent<AudioLowPassFilter>();
            s.Muffle.cutoffFrequency = 22000f;
            s.Echo = s.Go.AddComponent<AudioReverbFilter>();
            s.Echo.reverbPreset = AudioReverbPreset.Off;
            s.Source.Play();
            speakers[id] = s;
            return s;
        }

        // Each speaker where its player is (in this level), or everywhere.
        private static void Place()
        {
            float volume = Mathf.Clamp(Plugin.VoiceVolume.Value, 0f, 3f);
            try
            {
                volume *= MonoSingleton<PrefsManager>.Instance.GetFloat("allVolume", 1f);
            }
            catch
            {
            }
            List<int> stale = null;
            foreach (var kv in speakers)
            {
                Speaker s = kv.Value;
                if (s.Go == null)
                {
                    (stale ??= new List<int>()).Add(kv.Key);
                    continue;
                }
                if (s.TtsPlaying)
                {
                    s.HeardAt = Time.unscaledTime;
                }
                bool self = kv.Key == MeId || kv.Key == SelfTtsId;
                bool near = !self && Plugin.VoiceProximity.Value && RemotePlayers.HeadOf(kv.Key, out Vector3 at);
                if (near)
                {
                    RemotePlayers.HeadOf(kv.Key, out at);
                    s.Go.transform.position = at;
                    s.Source.spatialBlend = 0.85f;
                    s.Source.minDistance = 6f * Coords.U;
                    s.Source.maxDistance = 90f * Coords.U;
                }
                else
                {
                    s.Source.spatialBlend = 0f;
                }
                float own = kv.Key == MeId ? (TestingMic ? 1f : 0f)
                    : kv.Key == SelfTtsId ? (Deafened ? 0f : 1f)
                    : Deafened ? 0f
                    : Profiles.Of(kv.Key).Muted ? 0f
                    : Mathf.Clamp(Profiles.Of(kv.Key).Volume, 0f, 2f);
                s.Source.volume = volume * own;
                Effects(kv.Key, s, near);
            }
            if (stale != null)
            {
                foreach (int id in stale)
                {
                    speakers.Remove(id);
                }
            }
        }

        // Underwater (them, or this player): muffled. In a big closed room (round them): an echo.
        private static void Effects(int id, Speaker s, bool near)
        {
            if (s.Muffle == null || s.Echo == null)
            {
                return;
            }
            bool on = Plugin.VoiceEffects.Value && id != MeId && id != SelfTtsId;
            bool under = false;
            if (on)
            {
                try
                {
                    UnderwaterController uw = MonoSingleton<UnderwaterController>.Instance;
                    under = uw != null && uw.inWater;
                }
                catch
                {
                }
                under |= near && (Profiles.Of(id).Flags & Profiles.FlagUnderwater) != 0;
            }
            s.Muffle.cutoffFrequency = Mathf.MoveTowards(s.Muffle.cutoffFrequency, under ? 700f : 22000f, Time.unscaledDeltaTime * 60000f);
            if (on && near && Time.unscaledTime - s.RoomAt > 0.5f)
            {
                s.RoomAt = Time.unscaledTime;
                s.Room = RoomSize(s.Go.transform.position);
            }
            AudioReverbPreset want = !on || !near ? AudioReverbPreset.Off
                : s.Room > 45f * Coords.U ? AudioReverbPreset.Arena
                : s.Room > 22f * Coords.U ? AudioReverbPreset.Hallway
                : s.Room > 9f * Coords.U ? AudioReverbPreset.Room : AudioReverbPreset.Off;
            if (s.Echo.reverbPreset != want)
            {
                s.Echo.reverbPreset = want;
            }
        }

        // How big the closed room round a point is (0: open, the rays don't all hit).
        private static readonly Vector3[] Rays = { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, new Vector3(1f, 0f, 1f).normalized, new Vector3(-1f, 0f, -1f).normalized };

        private static float RoomSize(Vector3 at)
        {
            float max = 80f * Coords.U, sum = 0f;
            int hits = 0;
            int mask = LayerMaskDefaults.Get(LMD.Environment);
            foreach (Vector3 d in Rays)
            {
                if (Physics.Raycast(at, d, out RaycastHit hit, max, mask, QueryTriggerInteraction.Ignore))
                {
                    sum += hit.distance;
                    hits++;
                }
            }
            return hits >= Rays.Length - 1 ? sum / hits : 0f;
        }

        // ---- who's talking: a line at the top left ----

        private static GUIStyle style;

        public static void Gui()
        {
            string line = "";
            if (!failed && (Talking || (mic.Open && (Plugin.VoiceMode.Value == 1 || Plugin.VoiceMode.Value == 3))))
            {
                line = Plugin.VoiceMode.Value == 3 && toggleOpen ? "<color=#ff3030>● MIC (LIVE)</color>" : "<color=#ff3030>● MIC</color>";
            }
            foreach (int id in Speaking())
            {
                if (id == MeId || id == SelfTtsId)
                {
                    continue;
                }
                line += (line.Length > 0 ? "   " : "") + "<color=#ffffff>♪ " + Profiles.NameOf(id) + "</color>";
            }
            if (line.Length == 0)
            {
                return;
            }
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, richText = true };
            var r = new Rect(14f, Screen.height - 140f, 600f, 26f);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), System.Text.RegularExpressions.Regex.Replace(line, "<.*?>", ""), style);
            GUI.color = Color.white;
            GUI.Label(r, line, style);
        }
    }
}
