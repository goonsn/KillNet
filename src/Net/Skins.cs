using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Killcraft
{
    // How a player's V1 looks to the others (and to themselves, in third person and first-person arms):
    // V1's body and arms use ULTRAKILL's native custom-color shaders driven by a cached _IDTex mask
    // and per-submesh MaterialPropertyBlock (_CustomColor1 body, _CustomColor2 lights/wings,
    // _CustomColor3 metal, alpha shininess), and its guns use GunColorGetter's paint and variant.
    internal static class Skins
    {
        // The parts ULTRAKILL colours by variant (WeaponIcon's variationColoredRenderers; the
        // railcannon's body, as Railcannon does).
        private static readonly HashSet<string> VariantParts = new HashSet<string>
        {
            "Revolver_Cylinder", "MinosRevolver", "MinosRevolver_Cyllinder", "Barrel_L", "Barrel_R", "Nailgun New", "ImpactHammer", "Railcannon",
        };

        private static readonly Color[] DefaultVariants =
        {
            new Color(0.25f, 0.65f, 1f), new Color(0.3f, 1f, 0.3f), new Color(1f, 0.2f, 0.2f), new Color(1f, 0.85f, 0.2f),
        };

        public static Color VariantColor(int v)
        {
            try
            {
                ColorBlindSettings cbs = MonoSingleton<ColorBlindSettings>.Instance;
                if (cbs != null && cbs.variationColors != null && v >= 0 && v < cbs.variationColors.Length)
                {
                    return cbs.variationColors[v];
                }
            }
            catch
            {
            }
            return DefaultVariants[Mathf.Clamp(v, 0, DefaultVariants.Length - 1)];
        }

        // ---- guns ----

        public sealed class Part
        {
            public Renderer R;
            public Material[] Default, Colored;
            public int Weapon;
            public bool Alt;
            public bool Variant;
        }

        // A copied V1's guns' parts, read from their GunColorGetters before those go.
        public static List<Part> Collect(GameObject root)
        {
            var parts = new List<Part>();
            foreach (GunColorGetter g in root.GetComponentsInChildren<GunColorGetter>(true))
            {
                Renderer r = g.GetComponent<Renderer>();
                if (r == null)
                {
                    continue;
                }
                parts.Add(new Part
                {
                    R = r,
                    Default = g.defaultMaterials != null && g.defaultMaterials.Length > 0 ? (Material[])g.defaultMaterials.Clone() : r.sharedMaterials,
                    Colored = g.coloredMaterials != null ? (Material[])g.coloredMaterials.Clone() : new Material[0],
                    Weapon = g.weaponNumber,
                    Alt = g.altVersion,
                    Variant = VariantParts.Contains(r.name),
                });
            }
            return parts;
        }

        // The gun they have out (weapon 0-4, alternate or not), painted as theirs, its variant's colour.
        public static void Paint(List<Part> parts, Profiles.Info who, int weapon, bool alt, int variant)
        {
            if (parts == null || weapon < 0 || weapon > 4)
            {
                return;
            }
            int slot = weapon + (alt ? 5 : 0);
            bool painted = who != null && who.Painted[slot];
            var block = new MaterialPropertyBlock();
            foreach (Part p in parts)
            {
                if (p.R == null || p.Weapon != weapon + 1 || p.Alt != alt)
                {
                    continue;
                }
                try
                {
                    Material[] mats = painted && p.Colored.Length > 0 ? p.Colored : p.Default;
                    if (mats != null && mats.Length > 0)
                    {
                        p.R.sharedMaterials = mats;
                    }
                    block.Clear();
                    if (painted && p.Colored.Length > 0)
                    {
                        block.SetColor("_CustomColor1", who.Paint[slot * 3]);
                        block.SetColor("_CustomColor2", who.Paint[slot * 3 + 1]);
                        block.SetColor("_CustomColor3", who.Paint[slot * 3 + 2]);
                    }
                    if (p.Variant && variant >= 0)
                    {
                        Color c = VariantColor(variant);
                        Material m = p.R.sharedMaterial;
                        block.SetColor(m != null && m.HasProperty("_EmissiveColor") ? "_EmissiveColor" : "_Color", c);
                    }
                    p.R.SetPropertyBlock(block);
                }
                catch
                {
                }
            }
        }

        // This player's own third-person V1 (F5): its gun in its variant's colour (ULTRAKILL paints it itself).
        private static float ownAt = -100f;

        public static void OwnFrame(bool inLevel)
        {
            if (!inLevel || Time.unscaledTime - ownAt < 0.5f)
            {
                return;
            }
            ownAt = Time.unscaledTime;
            try
            {
                var pa = MonoSingleton.GetInstance(typeof(PlayerAnimations)) as PlayerAnimations;
                if (pa == null)
                {
                    return;
                }
                int variant = CurrentVariant();
                var block = new MaterialPropertyBlock();
                foreach (Renderer r in pa.GetComponentsInChildren<Renderer>(false))
                {
                    if (!VariantParts.Contains(r.name) || variant < 0)
                    {
                        continue;
                    }
                    r.GetPropertyBlock(block);
                    Material m = r.sharedMaterial;
                    block.SetColor(m != null && m.HasProperty("_EmissiveColor") ? "_EmissiveColor" : "_Color", VariantColor(variant));
                    r.SetPropertyBlock(block);
                }
                SkinBody(pa.gameObject, Profiles.Mine, ownBody);
            }
            catch
            {
            }
        }

        // The variant of the gun this player has out (-1: none).
        public static int CurrentVariant()
        {
            try
            {
                var gc = MonoSingleton.GetInstance(typeof(GunControl)) as GunControl;
                GameObject w = gc != null ? gc.currentWeapon : null;
                if (w != null && w.TryGetComponent(out WeaponIcon icon) && icon.weaponDescriptor != null)
                {
                    return (int)icon.weaponDescriptor.variationColor;
                }
            }
            catch
            {
            }
            return -1;
        }

        // ---- V1's colours ----

        // V1's own meshes, shaded with ULTRAKILL's native custom-color shaders: one cached template
        // material and _IDTex mask per source material, and all colour/shininess changes applied via
        // MaterialPropertyBlock (_CustomColor1 body, _CustomColor2 lights/wings, _CustomColor3 metal,
        // with shininess in alpha).
        public sealed class Body
        {
            public Renderer R;
            public Material[] Original;
            public string Shown = "";
            // (What this put on it last: something else putting others on since is seen.)
            public Material[] Applied;
        }

        private sealed class MaskPair
        {
            public Texture2D Neutral;
            public Texture2D Id;
        }

        private const string ShaderVertexLit = "Assets/Shaders/Special/ULTRAKILL-vertexlit-customcolors.shader";
        private const string ShaderVertexLitEmissive = "Assets/Shaders/Special/ULTRAKILL-vertexlit-customcolors-emissive.shader";
        private const string ShaderUnlit = "Assets/Shaders/Main/ULTRAKILL-unlit-customcolors.shader";

        private static readonly Color DefaultBody = new Color(0.24f, 0.42f, 1f);
        private static readonly Color DefaultLights = new Color(1f, 0.8f, 0.2f);
        private static readonly Color DefaultWings = new Color(1f, 0.5f, 0.15f);
        private static readonly Color DefaultMetal = new Color(0.55f, 0.55f, 0.55f);

        private static readonly Body ownBody = new Body();
        private static readonly MaterialPropertyBlock bodyBlock = new MaterialPropertyBlock();
        private static readonly Dictionary<int, Material> customMats = new Dictionary<int, Material>();
        private static readonly Dictionary<int, MaskPair> masks = new Dictionary<int, MaskPair>();
        private static readonly Dictionary<string, Shader> shaderCache = new Dictionary<string, Shader>();
        private static readonly Dictionary<string, float> shaderFailedAt = new Dictionary<string, float>();
        private static Cubemap fallbackCube;
        // Each custom-shaded template's own V1 material. A body copied from this player's (another
        // player's V1 is a copy of it: V1Body) carries this player's look on it; its "original"
        // materials have to be V1's own, or the others would build templates from our template.
        private static readonly Dictionary<Material, Material> originOf = new Dictionary<Material, Material>();

        private static Material Origin(Material m)
        {
            for (int i = 0; i < 4 && m != null && originOf.TryGetValue(m, out Material o) && o != null; i++)
            {
                m = o;
            }
            return m;
        }

        private static Material[] Origins(Material[] ms)
        {
            var o = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++)
            {
                o[i] = Origin(ms[i]);
            }
            return o;
        }

        public static string LookKey(Profiles.Info who) => who == null ? "" :
            $"{K(who.Body)}|{K(who.Lights)}|{K(who.Wings)}|{K(who.Metal)}|{Mathf.RoundToInt(Mathf.Clamp01(who.Shininess) * 100f)}";

        private static string K(Color32 c) => c.a == 0 ? "-" : ColorUtility.ToHtmlStringRGB(c);

        public static bool Plain(Profiles.Info who) => who == null
            || (who.Body.a == 0 && who.Lights.a == 0 && who.Wings.a == 0 && who.Metal.a == 0 && who.Shininess <= 0.001f);

        // V1's body (v1_mdl) in a player's colours (none set: as it is).
        public static void SkinBody(GameObject root, Profiles.Info who, Body body)
        {
            if (body.R == null)
            {
                foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.name == "v1_mdl")
                    {
                        body.R = r;
                        body.Original = Origins(r.sharedMaterials);
                        body.Shown = "";
                        body.Applied = null;
                        break;
                    }
                }
                if (body.R == null)
                {
                    return;
                }
            }
            string key = LookKey(who);
            Material[] now = body.R.sharedMaterials;
            if (body.Applied != null && !Same(now, body.Applied))
            {
                // (ULTRAKILL, or a respawn, put its own on since: those are the originals now.)
                body.Original = Origins(now);
                body.Shown = "";
            }
            if (body.Shown == key)
            {
                return;
            }
            body.Shown = key;
            if (Plain(who))
            {
                if (!Same(now, body.Original))
                {
                    body.R.sharedMaterials = body.Original;
                }
                body.Applied = body.Original;
                for (int i = 0; i < body.Original.Length; i++)
                {
                    body.R.SetPropertyBlock(null, i);
                }
                return;
            }
            var mats = new Material[body.Original.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                Material orig = body.Original[i];
                bool wing = orig != null && orig.name.IndexOf("Wing", StringComparison.OrdinalIgnoreCase) >= 0;
                mats[i] = CustomMaterial(orig, wing) ?? orig;
            }
            if (!Same(now, mats))
            {
                body.R.sharedMaterials = mats;
            }
            body.Applied = mats;
            for (int i = 0; i < mats.Length; i++)
            {
                Material orig = body.Original[i];
                bool wing = orig != null && orig.name.IndexOf("Wing", StringComparison.OrdinalIgnoreCase) >= 0;
                if (mats[i] != null && mats[i] != orig)
                {
                    ApplyBlock(body.R, i, orig, who, wing);
                }
            }
        }

        private static Shader LoadShader(string address)
        {
            if (shaderCache.TryGetValue(address, out Shader s) && s != null)
            {
                return s;
            }
            if (shaderFailedAt.TryGetValue(address, out float at) && Time.unscaledTime - at < 2f)
            {
                return null;
            }
            try
            {
                s = Addressables.LoadAssetAsync<Shader>(address).WaitForCompletion();
                if (s != null)
                {
                    shaderCache[address] = s;
                    return s;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"skins: couldn't load shader {address} ({e.Message})");
            }
            shaderFailedAt[address] = Time.unscaledTime;
            return null;
        }

        private static Shader ChooseShader(Material orig, bool wing)
        {
            bool emissive = wing || orig.HasProperty("_EmissiveColor") || orig.HasProperty("_EmissiveTex");
            bool unlit = orig.shader != null && orig.shader.name.IndexOf("unlit", StringComparison.OrdinalIgnoreCase) >= 0;
            if (emissive)
            {
                return LoadShader(ShaderVertexLitEmissive) ?? LoadShader(ShaderVertexLit) ?? LoadShader(ShaderUnlit);
            }
            if (unlit)
            {
                return LoadShader(ShaderUnlit) ?? LoadShader(ShaderVertexLit);
            }
            return LoadShader(ShaderVertexLit) ?? LoadShader(ShaderUnlit);
        }

        private static Cubemap GetCubemap()
        {
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m != null && m.HasProperty("_Cube"))
                {
                    Cubemap c = m.GetTexture("_Cube") as Cubemap;
                    if (c != null)
                    {
                        return c;
                    }
                }
            }
            if (fallbackCube == null)
            {
                const int size = 16;
                fallbackCube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "Killcraft fallback cube" };
                var px = new Color[size * size];
                for (int f = 0; f < 6; f++)
                {
                    for (int y = 0; y < size; y++)
                    {
                        float t = y / (float)(size - 1);
                        // (Brighter towards the top hemisphere for subtle metallic highlights.)
                        float v = f == 2 ? 0.85f : f == 3 ? 0.2f : Mathf.Lerp(0.25f, 0.8f, t);
                        Color col = new Color(v, v, v, 1f);
                        for (int x = 0; x < size; x++)
                        {
                            px[y * size + x] = col;
                        }
                    }
                    fallbackCube.SetPixels(px, (CubemapFace)f);
                }
                fallbackCube.Apply(true);
            }
            return fallbackCube;
        }

        private static Material CustomMaterial(Material orig, bool wing)
        {
            orig = Origin(orig);
            if (orig == null)
            {
                return null;
            }
            int key = orig.GetInstanceID();
            if (customMats.TryGetValue(key, out Material done) && done != null)
            {
                return done;
            }
            Texture tex = orig.HasProperty("_MainTex") ? orig.GetTexture("_MainTex") : null;
            if (tex == null)
            {
                return null;
            }
            Shader shader = ChooseShader(orig, wing);
            if (shader == null)
            {
                return null;
            }
            MaskPair pair = BuildMask(tex);
            var copy = new Material(orig)
            {
                name = orig.name + " (Killcraft customcolors)",
                shader = shader,
            };
            copy.SetTexture("_MainTex", pair.Neutral);
            if (copy.HasProperty("_IDTex"))
            {
                copy.SetTexture("_IDTex", pair.Id);
            }
            if (copy.HasProperty("_Cube"))
            {
                copy.SetTexture("_Cube", GetCubemap());
            }
            customMats[key] = copy;
            originOf[copy] = orig;
            return copy;
        }

        private static MaskPair BuildMask(Texture tex)
        {
            int key = tex.GetInstanceID();
            if (masks.TryGetValue(key, out MaskPair had) && had.Neutral != null && had.Id != null)
            {
                return had;
            }
            int w = Mathf.Min(tex.width, 1024), h = Mathf.Min(tex.height, 1024);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture was = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var neutral = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                name = tex.name + " (Killcraft neutral)",
                filterMode = tex.filterMode,
                wrapMode = tex.wrapMode,
            };
            neutral.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);

            Color32[] px = neutral.GetPixels32();
            var idPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                Color32 src = px[i];
                Color.RGBToHSV(src, out float hue, out float sat, out float val);
                if (sat > 0.18f && hue > 0.5f && hue < 0.78f)
                {
                    byte lum = Math.Max(src.r, Math.Max(src.g, src.b));
                    idPx[i] = new Color32(255, 0, 0, 255);
                    px[i] = new Color32(lum, lum, lum, src.a);
                }
                else if (sat > 0.3f && val > 0.3f && hue > 0.04f && hue < 0.2f)
                {
                    byte lum = Math.Max(src.r, Math.Max(src.g, src.b));
                    idPx[i] = new Color32(0, 255, 0, 255);
                    px[i] = new Color32(lum, lum, lum, src.a);
                }
                else if (sat <= 0.18f && val >= 0.08f)
                {
                    byte lum = (byte)Mathf.Clamp(Mathf.RoundToInt(val / 0.55f * 255f), 0, 255);
                    idPx[i] = new Color32(0, 0, 255, 255);
                    px[i] = new Color32(lum, lum, lum, src.a);
                }
                else
                {
                    idPx[i] = new Color32(0, 0, 0, 255);
                }
            }
            neutral.SetPixels32(px);
            neutral.Apply(true);

            var idTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = tex.name + " (Killcraft IDTex)",
                filterMode = tex.filterMode,
                wrapMode = tex.wrapMode,
            };
            idTex.SetPixels32(idPx);
            idTex.Apply(false);

            var pair = new MaskPair { Neutral = neutral, Id = idTex };
            masks[key] = pair;
            return pair;
        }

        private static void ApplyBlock(Renderer r, int index, Material orig, Profiles.Info who, bool wing)
        {
            float shiny = Mathf.Clamp01(who.Shininess);
            Color c1 = who.Body.a != 0 ? (Color)who.Body : DefaultBody;
            c1.a = shiny;
            Color c2 = wing
                ? (who.Wings.a != 0 ? (Color)who.Wings : DefaultWings)
                : (who.Lights.a != 0 ? (Color)who.Lights : DefaultLights);
            c2.a = shiny;
            Color c3 = who.Metal.a != 0 ? (Color)who.Metal : DefaultMetal;
            c3.a = shiny;

            bodyBlock.Clear();
            bodyBlock.SetColor("_CustomColor1", c1);
            bodyBlock.SetColor("_CustomColor2", c2);
            bodyBlock.SetColor("_CustomColor3", c3);
            if (wing && orig != null && orig.HasProperty("_EmissiveColor"))
            {
                bodyBlock.SetColor("_EmissiveColor", who.Wings.a != 0 ? (Color)who.Wings : orig.GetColor("_EmissiveColor"));
            }
            r.SetPropertyBlock(bodyBlock, index);
        }

        // ---- this player's own arms in first person, in their V1's colour ----
        // The arm holding the guns (T_MainArm, in each gun's model), the Feedbacker (T_Feedbacker) and
        // the blue arm (Blue Arm): their plates use the same custom-color shader and masks as V1's body.
        // The whiplash's green arm, the Knuckleblaster and the guns themselves keep their own colours.
        private static readonly HashSet<string> ArmTextures = new HashSet<string> { "T_MainArm", "T_Feedbacker", "Blue Arm" };
        private static readonly Dictionary<Renderer, (Material[] Original, Material[] Shown)> arms = new Dictionary<Renderer, (Material[], Material[])>();
        private static readonly Profiles.Info ownLook = new Profiles.Info();
        private static readonly List<Renderer> found = new List<Renderer>();
        private static string armsKey;
        private static float armsAt = -100f;

        public static void OwnArms()
        {
            ownLook.Body = Profiles.ParseColor(Plugin.BodyColour.Value);
            ownLook.Lights = Profiles.ParseColor(Plugin.LightsColour.Value);
            ownLook.Wings = Profiles.ParseColor(Plugin.WingsColour.Value);
            ownLook.Metal = Profiles.ParseColor(Plugin.MetalColour.Value);
            ownLook.Shininess = Mathf.Clamp01(Plugin.BodyShininess.Value);
            string key = LookKey(ownLook);
            float now = Time.unscaledTime;
            // (Each half second: a gun picked up or an arm switched to is a new model.)
            if (key == armsKey && now - armsAt < 0.5f)
            {
                return;
            }
            armsKey = key;
            armsAt = now;
            try
            {
                found.Clear();
                GunControl gc = MonoSingleton<GunControl>.Instance;
                FistControl fc = MonoSingleton<FistControl>.Instance;
                if (gc != null)
                {
                    found.AddRange(gc.GetComponentsInChildren<Renderer>(true));
                }
                if (fc != null)
                {
                    found.AddRange(fc.GetComponentsInChildren<Renderer>(true));
                }
                var gone = new List<Renderer>();
                foreach (Renderer r in arms.Keys)
                {
                    if (r == null)
                    {
                        gone.Add(r);
                    }
                }
                foreach (Renderer r in gone)
                {
                    arms.Remove(r);
                }
                bool plain = Plain(ownLook);
                foreach (Renderer r in found)
                {
                    if (r == null || !(r is SkinnedMeshRenderer || r is MeshRenderer))
                    {
                        continue;
                    }
                    Material[] has = r.sharedMaterials;
                    arms.TryGetValue(r, out var was);
                    // (Its materials as ours left them, or new ones ULTRAKILL put on since.)
                    Material[] original = was.Shown != null && Same(has, was.Shown) ? was.Original : Origins(has);
                    if (!AnyArm(original))
                    {
                        arms.Remove(r);
                        continue;
                    }
                    Material[] want = original;
                    if (!plain)
                    {
                        want = new Material[original.Length];
                        for (int i = 0; i < original.Length; i++)
                        {
                            want[i] = IsArm(original[i]) ? (CustomMaterial(original[i], false) ?? original[i]) : original[i];
                        }
                    }
                    if (!Same(has, want))
                    {
                        r.sharedMaterials = want;
                    }
                    arms[r] = (original, want);
                    for (int i = 0; i < original.Length; i++)
                    {
                        if (!IsArm(original[i]))
                        {
                            continue;
                        }
                        if (plain || want[i] == original[i])
                        {
                            r.SetPropertyBlock(null, i);
                        }
                        else
                        {
                            ApplyBlock(r, i, original[i], ownLook, false);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"skins: couldn't colour the arms ({e.Message})");
            }
        }

        private static bool IsArm(Material m)
        {
            if (m == null || !m.HasProperty("_MainTex"))
            {
                return false;
            }
            Texture t = m.GetTexture("_MainTex");
            return t != null && ArmTextures.Contains(t.name);
        }

        private static bool AnyArm(Material[] ms)
        {
            foreach (Material m in ms)
            {
                if (IsArm(m))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Same(Material[] a, Material[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
