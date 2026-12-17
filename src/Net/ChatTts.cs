using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Killcraft
{
    // Lightweight, zero-dependency SAM-inspired formant synthesizer for optional V1-style chat TTS.
    // Generates 48 kHz mono float PCM on a background thread so Voice.cs can route it through each
    // player's spatial AudioSource + underwater/reverb DSP filters.
    internal static class ChatTts
    {
        private const int SynthRate = 24000;
        private const int MaxInputChars = 140;
        private const float MaxOutputSeconds = 10f;

        private enum Phoneme
        {
            SilShort, SilLong,
            IY, IH, EY, EH, AE, AA, AO, OW, UH, UW, AH, ER, AY, AW, OY,
            M, N, NG, L, R, W, Y,
            P, B, T, D, K, G,
            F, V, TH, DH, S, Z, SH, ZH, HH, CH, JH
        }

        private readonly struct Spec
        {
            public readonly float F1, F2, F3;
            public readonly float F1End, F2End;
            public readonly float Voiced, Noise, FricHz;
            public readonly float Ms, PreSilMs;
            public readonly bool Diphthong, Stop;

            public Spec(float f1, float f2, float f3, float voiced, float noise, float fricHz, float ms,
                float preSilMs = 0f, bool stop = false, float f1End = 0f, float f2End = 0f)
            {
                F1 = f1; F2 = f2; F3 = f3;
                F1End = f1End > 0f ? f1End : f1;
                F2End = f2End > 0f ? f2End : f2;
                Voiced = voiced; Noise = noise; FricHz = fricHz;
                Ms = ms; PreSilMs = preSilMs;
                Stop = stop;
                Diphthong = f1End > 0f || f2End > 0f;
            }
        }

        private static readonly Dictionary<Phoneme, Spec> Specs = new Dictionary<Phoneme, Spec>
        {
            { Phoneme.SilShort, new Spec(300f, 1200f, 2400f, 0f, 0f, 1500f, 55f) },
            { Phoneme.SilLong,  new Spec(300f, 1200f, 2400f, 0f, 0f, 1500f, 140f) },

            { Phoneme.IY, new Spec(280f, 2250f, 3000f, 1.0f, 0f, 2500f, 95f) },
            { Phoneme.IH, new Spec(400f, 1950f, 2600f, 1.0f, 0f, 2500f, 75f) },
            { Phoneme.EY, new Spec(480f, 1900f, 2650f, 1.0f, 0f, 2500f, 115f, f1End: 320f, f2End: 2200f) },
            { Phoneme.EH, new Spec(550f, 1800f, 2550f, 1.0f, 0f, 2500f, 80f) },
            { Phoneme.AE, new Spec(690f, 1680f, 2500f, 1.0f, 0f, 2500f, 95f) },
            { Phoneme.AA, new Spec(730f, 1100f, 2450f, 1.0f, 0f, 2500f, 100f) },
            { Phoneme.AO, new Spec(570f, 860f, 2400f, 1.0f, 0f, 2500f, 100f) },
            { Phoneme.OW, new Spec(500f, 900f, 2400f, 1.0f, 0f, 2500f, 115f, f1End: 350f, f2End: 720f) },
            { Phoneme.UH, new Spec(440f, 1020f, 2300f, 1.0f, 0f, 2500f, 75f) },
            { Phoneme.UW, new Spec(310f, 870f, 2250f, 1.0f, 0f, 2500f, 100f) },
            { Phoneme.AH, new Spec(620f, 1220f, 2450f, 1.0f, 0f, 2500f, 75f) },
            { Phoneme.ER, new Spec(490f, 1350f, 1690f, 1.0f, 0f, 2500f, 105f) },
            { Phoneme.AY, new Spec(730f, 1100f, 2500f, 1.0f, 0f, 2500f, 125f, f1End: 340f, f2End: 2150f) },
            { Phoneme.AW, new Spec(720f, 1150f, 2450f, 1.0f, 0f, 2500f, 125f, f1End: 360f, f2End: 820f) },
            { Phoneme.OY, new Spec(560f, 880f, 2450f, 1.0f, 0f, 2500f, 125f, f1End: 320f, f2End: 2150f) },

            { Phoneme.M,  new Spec(280f, 1050f, 2250f, 0.72f, 0f, 1500f, 70f) },
            { Phoneme.N,  new Spec(280f, 1450f, 2450f, 0.72f, 0f, 1500f, 68f) },
            { Phoneme.NG, new Spec(280f, 1850f, 2450f, 0.70f, 0f, 1500f, 75f) },
            { Phoneme.L,  new Spec(360f, 1150f, 2650f, 0.80f, 0f, 2000f, 68f) },
            { Phoneme.R,  new Spec(420f, 1280f, 1650f, 0.80f, 0f, 2000f, 68f) },
            { Phoneme.W,  new Spec(300f, 760f, 2250f, 0.82f, 0f, 1500f, 70f, f1End: 460f, f2End: 1180f) },
            { Phoneme.Y,  new Spec(280f, 2150f, 2900f, 0.82f, 0f, 2500f, 68f, f1End: 420f, f2End: 1550f) },

            { Phoneme.P,  new Spec(320f, 950f, 2200f, 0f, 0.52f, 1600f, 34f, preSilMs: 38f, stop: true) },
            { Phoneme.B,  new Spec(320f, 950f, 2200f, 0.42f, 0.25f, 1500f, 36f, preSilMs: 26f, stop: true) },
            { Phoneme.T,  new Spec(350f, 1650f, 2600f, 0f, 0.65f, 3800f, 36f, preSilMs: 36f, stop: true) },
            { Phoneme.D,  new Spec(350f, 1650f, 2600f, 0.44f, 0.28f, 3200f, 36f, preSilMs: 24f, stop: true) },
            { Phoneme.K,  new Spec(340f, 1950f, 2500f, 0f, 0.62f, 2300f, 38f, preSilMs: 40f, stop: true) },
            { Phoneme.G,  new Spec(340f, 1950f, 2500f, 0.44f, 0.28f, 2100f, 38f, preSilMs: 26f, stop: true) },

            { Phoneme.F,  new Spec(340f, 1100f, 2300f, 0f, 0.38f, 4100f, 72f) },
            { Phoneme.V,  new Spec(340f, 1100f, 2300f, 0.55f, 0.24f, 3800f, 68f) },
            { Phoneme.TH, new Spec(360f, 1400f, 2500f, 0f, 0.36f, 4200f, 72f) },
            { Phoneme.DH, new Spec(360f, 1400f, 2500f, 0.55f, 0.22f, 3700f, 64f) },
            { Phoneme.S,  new Spec(360f, 1550f, 2600f, 0f, 0.62f, 5400f, 82f) },
            { Phoneme.Z,  new Spec(360f, 1550f, 2600f, 0.52f, 0.42f, 5100f, 75f) },
            { Phoneme.SH, new Spec(360f, 1850f, 2550f, 0f, 0.62f, 2600f, 88f) },
            { Phoneme.ZH, new Spec(360f, 1850f, 2550f, 0.52f, 0.40f, 2600f, 76f) },
            { Phoneme.HH, new Spec(480f, 1450f, 2500f, 0f, 0.40f, 1800f, 60f) },
            { Phoneme.CH, new Spec(360f, 1850f, 2600f, 0f, 0.72f, 3200f, 62f, preSilMs: 28f, stop: true) },
            { Phoneme.JH, new Spec(360f, 1850f, 2600f, 0.48f, 0.46f, 3000f, 60f, preSilMs: 22f, stop: true) },
        };

        private static readonly string[] DigitWords =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"
        };

        private sealed class Resonator
        {
            private float y1, y2;

            public float Step(float x, float freqHz, float bwHz, float sampleRate)
            {
                float f = Mathf.Clamp(freqHz, 60f, sampleRate * 0.42f);
                float r = Mathf.Exp(-Mathf.PI * Mathf.Max(bwHz, 40f) / sampleRate);
                float a1 = -2f * r * Mathf.Cos(2f * Mathf.PI * f / sampleRate);
                float a2 = r * r;
                float g = 1f - r;
                float y = g * x - a1 * y1 - a2 * y2;
                if (float.IsNaN(y) || float.IsInfinity(y))
                {
                    y1 = y2 = 0f;
                    return 0f;
                }
                y2 = y1;
                y1 = y;
                return y;
            }
        }

        public static float[] Synthesize(string text, int seed = 0, int targetSampleRate = 48000)
        {
            string clean = Normalize(text, out bool question);
            if (clean.Length == 0)
            {
                return Array.Empty<float>();
            }
            List<Phoneme> phonemes = ToPhonemes(clean);
            if (phonemes.Count == 0)
            {
                return Array.Empty<float>();
            }

            float[] raw = Render(phonemes, seed, question);
            if (raw.Length == 0)
            {
                return raw;
            }
            float[] resampled = targetSampleRate == SynthRate ? raw : Resample(raw, SynthRate, Mathf.Max(8000, targetSampleRate));
            int maxSamples = Mathf.RoundToInt(MaxOutputSeconds * Mathf.Max(8000, targetSampleRate));
            if (resampled.Length > maxSamples)
            {
                Array.Resize(ref resampled, maxSamples);
                int fade = Mathf.Min(600, maxSamples);
                for (int i = 0; i < fade; i++)
                {
                    resampled[maxSamples - 1 - i] *= i / (float)fade;
                }
            }
            return resampled;
        }

        private static string Normalize(string text, out bool question)
        {
            question = false;
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }
            string s = Regex.Replace(text, "<.*?>", " ");
            s = Regex.Replace(s, @"https?://\S+", " link ", RegexOptions.IgnoreCase);
            s = s.Trim();
            question = s.EndsWith("?", StringComparison.Ordinal);
            if (s.Length > MaxInputChars)
            {
                s = s.Substring(0, MaxInputChars);
            }
            var sb = new StringBuilder(s.Length * 2);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }
                    sb.Append(DigitWords[c - '0']).Append(' ');
                }
                else if (char.IsLetter(c) || c == ' ' || c == '\'' || c == '.' || c == ',' || c == '!' || c == '?' || c == ':' || c == ';')
                {
                    sb.Append(char.ToLowerInvariant(c));
                }
                else if (c == '-' || c == '/' || c == '_')
                {
                    sb.Append(' ');
                }
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static List<Phoneme> ToPhonemes(string s)
        {
            var outList = new List<Phoneme>(s.Length * 2);
            string[] tokens = s.Split(' ');
            foreach (string rawTok in tokens)
            {
                if (rawTok.Length == 0)
                {
                    continue;
                }
                bool endPause = false, longPause = false;
                string tok = rawTok;
                while (tok.Length > 0 && ".!?,:;".IndexOf(tok[tok.Length - 1]) >= 0)
                {
                    char p = tok[tok.Length - 1];
                    if (p == '.' || p == '!' || p == '?')
                    {
                        longPause = true;
                    }
                    else
                    {
                        endPause = true;
                    }
                    tok = tok.Substring(0, tok.Length - 1);
                }
                if (tok.Length > 0)
                {
                    AppendWordPhonemes(tok.Replace("'", ""), outList);
                }
                if (longPause)
                {
                    outList.Add(Phoneme.SilLong);
                }
                else if (endPause)
                {
                    outList.Add(Phoneme.SilShort);
                }
                else if (outList.Count > 0 && outList[outList.Count - 1] != Phoneme.SilShort && outList[outList.Count - 1] != Phoneme.SilLong)
                {
                    outList.Add(Phoneme.SilShort);
                }
            }
            while (outList.Count > 0 && (outList[outList.Count - 1] == Phoneme.SilShort || outList[outList.Count - 1] == Phoneme.SilLong))
            {
                outList.RemoveAt(outList.Count - 1);
            }
            return outList;
        }

        private static bool IsVowel(char c) => c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y';

        private static void AppendWordPhonemes(string w, List<Phoneme> dst)
        {
            if (w.Length == 0)
            {
                return;
            }
            // Common ULTRAKILL / chat shorthand & irregular words.
            switch (w)
            {
                case "i": dst.Add(Phoneme.AY); return;
                case "a": dst.Add(Phoneme.AH); return;
                case "the": dst.Add(Phoneme.DH); dst.Add(Phoneme.AH); return;
                case "you": dst.Add(Phoneme.Y); dst.Add(Phoneme.UW); return;
                case "are": dst.Add(Phoneme.AA); dst.Add(Phoneme.R); return;
                case "to": case "too": case "two": dst.Add(Phoneme.T); dst.Add(Phoneme.UW); return;
                case "ok": case "okay": dst.Add(Phoneme.OW); dst.Add(Phoneme.K); dst.Add(Phoneme.EY); return;
                case "gg": dst.Add(Phoneme.JH); dst.Add(Phoneme.IY); dst.Add(Phoneme.JH); dst.Add(Phoneme.IY); return;
                case "v1": dst.Add(Phoneme.V); dst.Add(Phoneme.IY); dst.Add(Phoneme.W); dst.Add(Phoneme.AH); dst.Add(Phoneme.N); return;
                case "pvp": dst.Add(Phoneme.P); dst.Add(Phoneme.IY); dst.Add(Phoneme.V); dst.Add(Phoneme.IY); dst.Add(Phoneme.P); dst.Add(Phoneme.IY); return;
                case "tts": dst.Add(Phoneme.T); dst.Add(Phoneme.IY); dst.Add(Phoneme.T); dst.Add(Phoneme.IY); dst.Add(Phoneme.EH); dst.Add(Phoneme.S); return;
                case "killnet":
                    dst.Add(Phoneme.K); dst.Add(Phoneme.IH); dst.Add(Phoneme.L);
                    dst.Add(Phoneme.N); dst.Add(Phoneme.EH); dst.Add(Phoneme.T); return;
            }

            int i = 0;
            int n = w.Length;
            while (i < n)
            {
                bool At(string sub) => i + sub.Length <= n && string.Compare(w, i, sub, 0, sub.Length, StringComparison.Ordinal) == 0;
                char c = w[i];
                char next = i + 1 < n ? w[i + 1] : '\0';

                if (At("tion")) { dst.Add(Phoneme.SH); dst.Add(Phoneme.AH); dst.Add(Phoneme.N); i += 4; continue; }
                if (At("sion")) { dst.Add(Phoneme.ZH); dst.Add(Phoneme.AH); dst.Add(Phoneme.N); i += 4; continue; }
                if (At("ough")) { dst.Add(Phoneme.OW); i += 4; continue; }
                if (At("igh")) { dst.Add(Phoneme.AY); i += 3; continue; }
                if (At("tch")) { dst.Add(Phoneme.CH); i += 3; continue; }

                if (At("ch")) { dst.Add(Phoneme.CH); i += 2; continue; }
                if (At("sh")) { dst.Add(Phoneme.SH); i += 2; continue; }
                if (At("th")) { dst.Add(i == 0 && (n <= 4 || At("the") || At("thi") || At("tha")) ? Phoneme.DH : Phoneme.TH); i += 2; continue; }
                if (At("ph")) { dst.Add(Phoneme.F); i += 2; continue; }
                if (At("wh")) { dst.Add(Phoneme.W); i += 2; continue; }
                if (At("ng")) { dst.Add(Phoneme.NG); i += 2; continue; }
                if (At("ck")) { dst.Add(Phoneme.K); i += 2; continue; }
                if (At("qu")) { dst.Add(Phoneme.K); dst.Add(Phoneme.W); i += 2; continue; }
                if (i == 0 && At("kn")) { dst.Add(Phoneme.N); i += 2; continue; }
                if (i == 0 && At("wr")) { dst.Add(Phoneme.R); i += 2; continue; }

                if (At("ee") || At("ea")) { dst.Add(Phoneme.IY); i += 2; continue; }
                if (At("oo")) { dst.Add(Phoneme.UW); i += 2; continue; }
                if (At("ai") || At("ay")) { dst.Add(Phoneme.EY); i += 2; continue; }
                if (At("oa")) { dst.Add(Phoneme.OW); i += 2; continue; }
                if (At("ou") || At("ow")) { dst.Add(Phoneme.AW); i += 2; continue; }
                if (At("oi") || At("oy")) { dst.Add(Phoneme.OY); i += 2; continue; }
                if (At("au") || At("aw")) { dst.Add(Phoneme.AO); i += 2; continue; }
                if (At("ar")) { dst.Add(Phoneme.AA); dst.Add(Phoneme.R); i += 2; continue; }
                if (At("er") || At("ir") || At("ur")) { dst.Add(Phoneme.ER); i += 2; continue; }
                if (At("or")) { dst.Add(Phoneme.AO); dst.Add(Phoneme.R); i += 2; continue; }

                // Skip doubled consonants (e.g. "tt", "ll", "ss").
                if (!IsVowel(c) && next == c)
                {
                    i++;
                    continue;
                }

                // Silent trailing 'e' on multi-syllable/CVCe words.
                if (c == 'e' && i == n - 1 && n > 2 && !IsVowel(w[i - 1]))
                {
                    i++;
                    continue;
                }

                bool openNext = i + 2 < n && !IsVowel(next) && w[i + 2] == 'e' && i + 2 == n - 1;
                switch (c)
                {
                    case 'a': dst.Add(openNext ? Phoneme.EY : Phoneme.AE); break;
                    case 'e': dst.Add(openNext ? Phoneme.IY : Phoneme.EH); break;
                    case 'i': dst.Add(openNext ? Phoneme.AY : Phoneme.IH); break;
                    case 'o': dst.Add(openNext ? Phoneme.OW : Phoneme.AA); break;
                    case 'u': dst.Add(openNext ? Phoneme.UW : Phoneme.AH); break;
                    case 'y': dst.Add(i == 0 ? Phoneme.Y : Phoneme.IY); break;
                    case 'b': dst.Add(Phoneme.B); break;
                    case 'c': dst.Add(next == 'e' || next == 'i' || next == 'y' ? Phoneme.S : Phoneme.K); break;
                    case 'd': dst.Add(Phoneme.D); break;
                    case 'f': dst.Add(Phoneme.F); break;
                    case 'g': dst.Add(next == 'e' || next == 'i' || next == 'y' ? Phoneme.JH : Phoneme.G); break;
                    case 'h': dst.Add(Phoneme.HH); break;
                    case 'j': dst.Add(Phoneme.JH); break;
                    case 'k': dst.Add(Phoneme.K); break;
                    case 'l': dst.Add(Phoneme.L); break;
                    case 'm': dst.Add(Phoneme.M); break;
                    case 'n': dst.Add(Phoneme.N); break;
                    case 'p': dst.Add(Phoneme.P); break;
                    case 'q': dst.Add(Phoneme.K); break;
                    case 'r': dst.Add(Phoneme.R); break;
                    case 's': dst.Add(Phoneme.S); break;
                    case 't': dst.Add(Phoneme.T); break;
                    case 'v': dst.Add(Phoneme.V); break;
                    case 'w': dst.Add(Phoneme.W); break;
                    case 'x': dst.Add(Phoneme.K); dst.Add(Phoneme.S); break;
                    case 'z': dst.Add(Phoneme.Z); break;
                }
                i++;
            }
        }

        private static float[] Render(List<Phoneme> phonemes, int seed, bool question)
        {
            float basePitch = 106f + (Math.Abs(seed) % 7) * 4f;
            int totalSamples = 0;
            for (int k = 0; k < phonemes.Count; k++)
            {
                Spec sp = Specs[phonemes[k]];
                totalSamples += Mathf.RoundToInt((sp.PreSilMs + sp.Ms) * 0.001f * SynthRate);
            }
            if (totalSamples <= 0)
            {
                return Array.Empty<float>();
            }
            totalSamples = Mathf.Min(totalSamples, Mathf.RoundToInt(MaxOutputSeconds * SynthRate));

            var output = new float[totalSamples];
            var r1 = new Resonator();
            var r2 = new Resonator();
            var r3 = new Resonator();
            var rFric = new Resonator();

            uint rng = (uint)(seed ^ 0x51A7F321);
            if (rng == 0)
            {
                rng = 1u;
            }
            float phase = 0f;
            int cursor = 0;
            int coartSamples = Mathf.RoundToInt(0.015f * SynthRate);

            for (int k = 0; k < phonemes.Count && cursor < totalSamples; k++)
            {
                Spec cur = Specs[phonemes[k]];
                Spec prev = k > 0 ? Specs[phonemes[k - 1]] : cur;
                Spec next = k + 1 < phonemes.Count ? Specs[phonemes[k + 1]] : cur;

                int preCount = Mathf.RoundToInt(cur.PreSilMs * 0.001f * SynthRate);
                for (int p = 0; p < preCount && cursor < totalSamples; p++)
                {
                    output[cursor++] = 0f;
                }

                int segLen = Mathf.RoundToInt(cur.Ms * 0.001f * SynthRate);
                for (int j = 0; j < segLen && cursor < totalSamples; j++)
                {
                    float u = segLen > 1 ? j / (float)(segLen - 1) : 1f;
                    float utt = cursor / (float)Mathf.Max(1, totalSamples - 1);
                    float pitch = basePitch * (question && utt > 0.7f
                        ? Mathf.Lerp(1f, 1.18f, (utt - 0.7f) / 0.3f)
                        : Mathf.Lerp(1.03f, 0.90f, utt));

                    phase += pitch / SynthRate;
                    if (phase >= 1f)
                    {
                        phase -= 1f;
                    }
                    // Classic buzzy SAM-like glottal pulse/sawtooth hybrid.
                    float glottal = phase < 0.14f ? (1f - phase / 0.14f) : -0.25f * (1f - phase);

                    rng ^= rng << 13;
                    rng ^= rng >> 17;
                    rng ^= rng << 5;
                    float noise = ((rng & 0xFFFF) / 32768f) - 1f;

                    float f1 = cur.Diphthong ? Mathf.Lerp(cur.F1, cur.F1End, u) : cur.F1;
                    float f2 = cur.Diphthong ? Mathf.Lerp(cur.F2, cur.F2End, u) : cur.F2;
                    float f3 = cur.F3;

                    if (j < coartSamples && prev.Voiced > 0f && cur.Voiced > 0f)
                    {
                        float blend = j / (float)coartSamples;
                        f1 = Mathf.Lerp(prev.F1End, f1, blend);
                        f2 = Mathf.Lerp(prev.F2End, f2, blend);
                    }
                    else if (segLen - j < coartSamples && next.Voiced > 0f && cur.Voiced > 0f)
                    {
                        float blend = (segLen - j) / (float)coartSamples;
                        f1 = Mathf.Lerp(next.F1, f1, blend);
                        f2 = Mathf.Lerp(next.F2, f2, blend);
                    }

                    float env = 1f;
                    if (cur.Stop)
                    {
                        env = Mathf.Exp(-3.8f * u);
                    }
                    else
                    {
                        int edge = Mathf.Min(90, segLen / 4);
                        if (j < edge)
                        {
                            env = j / (float)Mathf.Max(1, edge);
                        }
                        else if (segLen - 1 - j < edge)
                        {
                            env = (segLen - 1 - j) / (float)Mathf.Max(1, edge);
                        }
                    }

                    float voicedSig = 0f;
                    if (cur.Voiced > 0f)
                    {
                        float v1 = r1.Step(glottal, f1, 80f, SynthRate);
                        float v2 = r2.Step(glottal, f2, 110f, SynthRate);
                        float v3 = r3.Step(glottal, f3, 150f, SynthRate);
                        voicedSig = (v1 * 0.72f + v2 * 0.45f + v3 * 0.24f) * cur.Voiced;
                    }

                    float fricSig = 0f;
                    if (cur.Noise > 0f)
                    {
                        fricSig = rFric.Step(noise, cur.FricHz, cur.FricHz * 0.28f, SynthRate) * cur.Noise * 0.55f;
                    }

                    float sample = (voicedSig + fricSig) * env;
                    // Subtle 8-bit grit + soft saturation for V1 terminal character.
                    float crushed = Mathf.Round(sample * 48f) / 48f;
                    sample = Mathf.Lerp(sample, crushed, 0.25f);
                    sample = (float)Math.Tanh(sample * 1.4f) * 0.65f;
                    output[cursor++] = float.IsNaN(sample) || float.IsInfinity(sample) ? 0f : Mathf.Clamp(sample, -1f, 1f);
                }
            }

            // Smooth start/end edges so clips never pop.
            int capFade = Mathf.Min(160, cursor / 2);
            for (int i = 0; i < capFade; i++)
            {
                float gain = i / (float)Mathf.Max(1, capFade);
                output[i] *= gain;
                output[cursor - 1 - i] *= gain;
            }
            if (cursor < output.Length)
            {
                Array.Resize(ref output, cursor);
            }
            return output;
        }

        private static float[] Resample(float[] src, int srcRate, int dstRate)
        {
            if (src.Length < 2)
            {
                return src;
            }
            int dstLen = Mathf.Max(1, (int)((long)src.Length * dstRate / srcRate));
            var dst = new float[dstLen];
            double step = (src.Length - 1) / (double)Math.Max(1, dstLen - 1);
            for (int i = 0; i < dstLen; i++)
            {
                double pos = i * step;
                int lo = (int)pos;
                int hi = Math.Min(lo + 1, src.Length - 1);
                float t = (float)(pos - lo);
                dst[i] = Mathf.Lerp(src[lo], src[hi], t);
            }
            return dst;
        }
    }
}
