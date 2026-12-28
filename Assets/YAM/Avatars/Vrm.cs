using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Lit la partie VRM d'un fichier glTF (0.x ou 1.0) et la ramène à une seule description, celle de VRM 1.0.
    /// Référence : spécifications VRMC_vrm, VRMC_materials_mtoon, VRMC_springBone et VRM 0.0.
    /// Les fichiers viennent de l'extérieur : aucun champ n'est supposé présent ni du bon type.
    public class Vrm
    {
        public class Lien { public int Node = -1, Mesh = -1, Index; public float Weight; }
        public class Teinte { public int Material; public string Param; public Color Value; }
        public class Expression
        {
            public List<Lien> Binds = new List<Lien>();
            public List<Teinte> Colors = new List<Teinte>();
            public bool Binary, BlockBlink, BlockMouth;
        }
        public class Maillon { public int Node; public float Radius, Stiffness, Gravity, Drag; public Vector3 Dir; }
        public class Chaine { public List<Maillon> Joints = new List<Maillon>(); public bool Tree; public List<int> Colliders = new List<int>(); public int Center = -1; }
        public class Obstacle { public int Node; public Vector3 Offset, Tail; public float Radius; }
        public class Toon
        {
            public string Mode = "OPAQUE", Outline = "none";
            public bool ZWrite, Plain, Unlit;
            public int Cull = 2, Order;
            public Dictionary<string, Color> Colors = new Dictionary<string, Color>(); // en couleurs affichées
            public Dictionary<string, float> Floats = new Dictionary<string, float>();
            public Dictionary<string, Vector4> Vectors = new Dictionary<string, Vector4>();
            public Dictionary<string, int> Textures = new Dictionary<string, int>();
        }

        public string Kind = ""; // "VRM 0.x", "VRM 1.0" ou "" pour un glTF simple
        public Dictionary<string, int> Human = new Dictionary<string, int>();
        public string Title = "", Author = "";
        public List<(string, string)> Rules = new List<(string, string)>();
        public bool OnlyAuthor, Locked; // Locked : l'auteur interdit les modifications
        public Dictionary<string, Expression> Expressions = new Dictionary<string, Expression>();
        public List<Chaine> Springs = new List<Chaine>();
        public List<Obstacle> Colliders = new List<Obstacle>();
        public Dictionary<int, Toon> Materials = new Dictionary<int, Toon>();
        public bool LookBones = true;
        public Vector2 LookH = new Vector2(90, 10), LookV = new Vector2(90, 10);
        public HashSet<int> Hidden = new HashSet<int>();

        static readonly Dictionary<string, string> Presets = new Dictionary<string, string>
        {
            ["joy"] = "happy", ["angry"] = "angry", ["sorrow"] = "sad", ["fun"] = "relaxed", ["a"] = "aa", ["i"] = "ih", ["u"] = "ou", ["e"] = "ee", ["o"] = "oh", ["blink"] = "blink", ["blink_l"] = "blinkLeft",
            ["blink_r"] = "blinkRight", ["neutral"] = "neutral", ["lookup"] = "lookUp", ["lookdown"] = "lookDown", ["lookleft"] = "lookLeft", ["lookright"] = "lookRight",
        };
        static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>
        {
            ["onlyauthor"] = "l'auteur seulement", ["explicitlylicensedperson"] = "les personnes autorisées", ["onlyseparatelylicensedperson"] = "les personnes autorisées", ["everyone"] = "tout le monde",
            ["disallow"] = "non", ["allow"] = "oui", ["personalnonprofit"] = "personnel, sans but lucratif", ["personalprofit"] = "personnel, lucratif permis", ["corporation"] = "entreprises comprises",
            ["required"] = "à mentionner", ["unnecessary"] = "facultatif", ["prohibited"] = "interdites", ["allowmodification"] = "permises", ["allowmodificationredistribution"] = "permises, partage compris",
        };

        static Obj D(object v) => v as Obj ?? new Obj();
        static Obj D(Obj o, string k) => o.O(k) ?? new Obj();
        static List<object> L(Obj o, string k) => o.L(k) ?? new List<object>();
        static float F(Obj o, string k, float d = 0) => (float)o.F(k, d);
        static float N(object v, float d = 0) => (float)Obj.Num(v, d);
        static string Cut(string s, int n) => s.Length > n ? s.Substring(0, n) : s;

        static Vector3 V(object v, Vector3 by)
        {
            if (v is Obj o) return new Vector3(F(o, "x"), F(o, "y"), F(o, "z"));
            return v is List<object> l && l.Count >= 3 ? new Vector3(N(l[0]), N(l[1]), N(l[2])) : by;
        }

        static Color C(List<object> l, Color by, bool linear)
        {
            if (l == null || l.Count < 3) return by;
            var c = new Color(N(l[0]), N(l[1]), N(l[2]), l.Count > 3 ? N(l[3], 1) : 1);
            return linear ? c.gamma : c;
        }

        public static Vrm Parse(Obj json)
        {
            var d = new Vrm();
            var ext = D(json, "extensions");
            if (ext.O("VRMC_vrm") != null) { d.Kind = "VRM 1.0"; d.Read1(json, ext.O("VRMC_vrm"), D(ext, "VRMC_springBone")); }
            else if (ext.O("VRM") != null) { d.Kind = "VRM 0.x"; d.Read0(json, ext.O("VRM")); }
            var mats = L(json, "materials");
            for (int i = 0; i < mats.Count; i++) if (!d.Materials.ContainsKey(i)) d.Materials[i] = Standard(D(mats[i]));
            return d;
        }

        static string Key(string k) => k == "" ? "" : char.ToUpperInvariant(k[0]) + k.Substring(1);
        void Rule(string label, string v) { if (v != "") Rules.Add((label, Allowed.TryGetValue(v.ToLowerInvariant(), out var t) ? t : Cut(v, 120))); }

        // --- VRM 1.0 ---------------------------------------------------------------------------

        void Read1(Obj json, Obj vrm, Obj spring)
        {
            foreach (var b in D(D(vrm, "humanoid"), "humanBones")) Human[Key(b.Key)] = D(b.Value).I("node", -1);
            var m = D(vrm, "meta");
            Title = Cut(m.S("name"), 60);
            Author = Cut(string.Join(", ", L(m, "authors").Select(a => a + "")), 120);
            var who = m.S("avatarPermission", "onlyAuthor");
            OnlyAuthor = who != "everyone";
            Rule("Peut l'utiliser", who);
            Rule("Usage commercial", m.S("commercialUsage", "personalNonProfit"));
            Rule("Modifications", m.S("modification", "prohibited"));
            Locked = m.S("modification", "prohibited") == "prohibited";
            Rule("Redistribution", m.B("allowRedistribution") ? "oui" : "non");
            Rule("Crédit de l'auteur", m.S("creditNotation", "required"));
            Rule("Licence", m.S("licenseUrl"));
            foreach (var group in new[] { "preset", "custom" })
                foreach (var pair in D(D(vrm, "expressions"), group))
                {
                    var e = D(pair.Value);
                    var o = new Expression { Binary = e.B("isBinary"), BlockBlink = e.S("overrideBlink", "none") != "none", BlockMouth = e.S("overrideMouth", "none") != "none" };
                    foreach (var b in L(e, "morphTargetBinds").Select(D)) o.Binds.Add(new Lien { Node = b.I("node", -1), Index = b.I("index", -1), Weight = Mathf.Clamp01(F(b, "weight")) });
                    foreach (var c in L(e, "materialColorBinds").Select(D))
                    {
                        var p = c.S("type") switch { "color" => "_BaseColor", "shadeColor" => "_ShadeColor", "emissionColor" => "_EmissionColor", "matcapColor" => "_MatcapColor", "rimColor" => "_RimColor", "outlineColor" => "_OutlineColor", _ => "" };
                        if (p != "") o.Colors.Add(new Teinte { Material = c.I("material", -1), Param = p, Value = C(c.L("targetValue"), Color.black, true) });
                    }
                    Expressions[pair.Key] = o;
                }
            var la = D(vrm, "lookAt");
            LookBones = la.S("type", "bone") != "expression";
            LookH = Range(D(la, "rangeMapHorizontalOuter"), "inputMaxValue", "outputScale");
            LookV = Range(D(la, "rangeMapVerticalDown"), "inputMaxValue", "outputScale");
            foreach (var a in L(D(vrm, "firstPerson"), "meshAnnotations").Select(D)) if (a.S("type") == "firstPersonOnly") Hidden.Add(a.I("node", -1));
            foreach (var c in L(spring, "colliders").Select(D))
            {
                var shape = D(c, "shape");
                var s = shape.O("capsule") ?? D(shape, "sphere");
                var at = V(s.TryGetValue("offset", out var q) ? q : null, Vector3.zero);
                Colliders.Add(new Obstacle { Node = c.I("node", -1), Offset = at, Tail = V(s.TryGetValue("tail", out var t) ? t : null, at), Radius = Mathf.Max(F(s, "radius"), 0) });
            }
            var groups = L(spring, "colliderGroups").Select(g => L(D(g), "colliders").Select(v => Obj.Int(v, -1)).ToList()).ToList();
            foreach (var s in L(spring, "springs").Select(D))
            {
                var ch = new Chaine { Colliders = Pick(groups, L(s, "colliderGroups")), Center = s.I("center", -1) };
                foreach (var j in L(s, "joints").Select(D))
                    ch.Joints.Add(new Maillon { Node = j.I("node", -1), Radius = F(j, "hitRadius"), Stiffness = F(j, "stiffness", 1), Gravity = F(j, "gravityPower"), Dir = V(j.TryGetValue("gravityDir", out var g) ? g : null, Vector3.down), Drag = Mathf.Clamp01(F(j, "dragForce", 0.5f)) });
                if (ch.Joints.Count > 1) Springs.Add(ch);
            }
            var mats = L(json, "materials");
            for (int i = 0; i < mats.Count; i++)
                if (D(D(mats[i]), "extensions").O("VRMC_materials_mtoon") is Obj t) Materials[i] = Toon1(D(mats[i]), t);
        }

        static Vector2 Range(Obj o, string a, string b) => new Vector2(F(o, a, 90), F(o, b, 10));
        static List<int> Pick(List<List<int>> groups, List<object> wanted) => wanted.Select(v => Obj.Int(v, -1)).Where(g => g >= 0 && g < groups.Count).SelectMany(g => groups[g]).Distinct().ToList();
        static int Tex(Obj o, string k) => D(o, k).I("index", -1);

        /// Matériau glTF ordinaire.
        static Toon Standard(Obj g)
        {
            var pbr = D(g, "pbrMetallicRoughness");
            var t = new Toon { Plain = true, Unlit = D(g, "extensions").ContainsKey("KHR_materials_unlit"), Mode = g.S("alphaMode", "OPAQUE"), Cull = g.B("doubleSided") ? 0 : 2 };
            t.Colors["_BaseColor"] = C(pbr.L("baseColorFactor"), Color.white, true);
            t.Colors["_EmissionColor"] = C(g.L("emissiveFactor"), Color.black, true);
            t.Floats["_Cutoff"] = F(g, "alphaCutoff", 0.5f);
            t.Floats["_NormalScale"] = F(D(g, "normalTexture"), "scale", 1);
            t.Floats["_Metal"] = F(pbr, "metallicFactor", 1);
            t.Floats["_Rough"] = F(pbr, "roughnessFactor", 1);
            t.Textures["_BaseTex"] = Tex(pbr, "baseColorTexture");
            t.Textures["_NormalTex"] = Tex(g, "normalTexture");
            t.Textures["_EmissionTex"] = Tex(g, "emissiveTexture");
            t.Textures["_MetalTex"] = Tex(pbr, "metallicRoughnessTexture");
            return t;
        }

        static Toon Toon1(Obj g, Obj t)
        {
            var pbr = D(g, "pbrMetallicRoughness");
            var move = D(D(D(pbr, "baseColorTexture"), "extensions"), "KHR_texture_transform");
            List<object> off = L(move, "offset"), scl = L(move, "scale");
            var m = new Toon { Mode = g.S("alphaMode", "OPAQUE"), ZWrite = t.B("transparentWithZWrite"), Cull = g.B("doubleSided") ? 0 : 2, Outline = t.S("outlineWidthMode", "none") };
            m.Order = t.I("renderQueueOffsetNumber") + (m.ZWrite ? 0 : 20);
            m.Colors["_BaseColor"] = C(pbr.L("baseColorFactor"), Color.white, true);
            m.Colors["_ShadeColor"] = C(t.L("shadeColorFactor"), Color.black, true);
            m.Colors["_MatcapColor"] = C(t.L("matcapFactor"), Color.white, true);
            m.Colors["_RimColor"] = C(t.L("parametricRimColorFactor"), Color.black, true);
            m.Colors["_EmissionColor"] = C(g.L("emissiveFactor"), Color.black, true);
            m.Colors["_OutlineColor"] = C(t.L("outlineColorFactor"), Color.black, true);
            m.Floats["_Shift"] = F(t, "shadingShiftFactor");
            m.Floats["_Toony"] = F(t, "shadingToonyFactor", 0.9f);
            m.Floats["_ShiftScale"] = F(D(t, "shadingShiftTexture"), "scale", 1);
            m.Floats["_NormalScale"] = F(D(g, "normalTexture"), "scale", 1);
            m.Floats["_RimPower"] = Mathf.Max(F(t, "parametricRimFresnelPowerFactor", 5), 0.001f);
            m.Floats["_RimLift"] = F(t, "parametricRimLiftFactor");
            m.Floats["_RimMix"] = F(t, "rimLightingMixFactor", 1);
            m.Floats["_EmissionStrength"] = Mathf.Min(F(D(D(g, "extensions"), "KHR_materials_emissive_strength"), "emissiveStrength", 1), 8);
            m.Floats["_Cutoff"] = F(g, "alphaCutoff", 0.5f);
            m.Floats["_OutlineWidth"] = F(t, "outlineWidthFactor");
            m.Floats["_OutlineMix"] = F(t, "outlineLightingMixFactor", 1);
            m.Vectors["_UvMove"] = new Vector4(F(t, "uvAnimationScrollXSpeedFactor"), F(t, "uvAnimationScrollYSpeedFactor"), F(t, "uvAnimationRotationSpeedFactor"));
            m.Vectors["_UvSt"] = new Vector4(off.Count > 1 ? N(off[0]) : 0, off.Count > 1 ? N(off[1]) : 0, scl.Count > 1 ? N(scl[0], 1) : 1, scl.Count > 1 ? N(scl[1], 1) : 1);
            m.Textures["_BaseTex"] = Tex(pbr, "baseColorTexture");
            m.Textures["_ShadeTex"] = Tex(t, "shadeMultiplyTexture");
            m.Textures["_ShiftTex"] = Tex(t, "shadingShiftTexture");
            m.Textures["_NormalTex"] = Tex(g, "normalTexture");
            m.Textures["_MatcapTex"] = Tex(t, "matcapTexture");
            m.Textures["_RimTex"] = Tex(t, "rimMultiplyTexture");
            m.Textures["_EmissionTex"] = Tex(g, "emissiveTexture");
            m.Textures["_OutlineTex"] = Tex(t, "outlineWidthMultiplyTexture");
            m.Textures["_UvMask"] = Tex(t, "uvAnimationMaskTexture");
            return m;
        }

        // --- VRM 0.x ---------------------------------------------------------------------------

        void Read0(Obj json, Obj vrm)
        {
            foreach (var e in L(D(vrm, "humanoid"), "humanBones").Select(D)) Human[Key(e.S("bone"))] = e.I("node", -1);
            var m = D(vrm, "meta");
            Title = Cut(m.S("title"), 60);
            Author = Cut(m.S("author"), 120);
            var who = m.S("allowedUserName", "OnlyAuthor");
            OnlyAuthor = who != "Everyone";
            Rule("Peut l'utiliser", who);
            Rule("Usage commercial", m.S("commercialUssageName", "Disallow"));
            Rule("Licence", m.S("licenseName").Replace("_", " "));
            var other = m.S("otherLicenseUrl");
            Rule("Autre licence", other);
            // VRoid Hub inscrit ses conditions dans l'adresse de la licence.
            Locked = other.Contains("modification=disallow") || m.S("licenseName").Contains("ND");
            if (other.Contains("modification=")) Rule("Modifications", Locked ? "prohibited" : "allowModification");
            var mats = L(json, "materials");
            foreach (var g in L(D(vrm, "blendShapeMaster"), "blendShapeGroups").Select(D))
            {
                var label = Presets.TryGetValue(g.S("presetName", "unknown").ToLowerInvariant(), out var p) ? p : g.S("name");
                if (label.ToLowerInvariant() == "surprised") label = "surprised";
                if (label == "") continue;
                var o = new Expression { Binary = g.B("isBinary"), BlockBlink = label == "happy" || label == "relaxed" };
                foreach (var b in L(g, "binds").Select(D)) o.Binds.Add(new Lien { Mesh = b.I("mesh", -1), Index = b.I("index", -1), Weight = Mathf.Clamp01(F(b, "weight") / 100) });
                foreach (var c in L(g, "materialValues").Select(D))
                {
                    var param = c.S("propertyName") switch { "_Color" => "_BaseColor", "_ShadeColor" => "_ShadeColor", "_EmissionColor" => "_EmissionColor", "_RimColor" => "_RimColor", "_OutlineColor" => "_OutlineColor", _ => "" };
                    for (int i = 0; i < mats.Count; i++)
                        if (param != "" && D(mats[i]).S("name") == c.S("materialName", "?")) o.Colors.Add(new Teinte { Material = i, Param = param, Value = C(c.L("targetValue"), Color.black, false) });
                }
                Expressions[label] = o;
            }
            var fp = D(vrm, "firstPerson");
            LookBones = fp.S("lookAtTypeName", "Bone") != "BlendShape";
            LookH = Range(D(fp, "lookAtHorizontalOuter"), "xRange", "yRange");
            LookV = Range(D(fp, "lookAtVerticalDown"), "xRange", "yRange");
            // Physique : une chaîne par racine, avec tous ses descendants.
            var sec = D(vrm, "secondaryAnimation");
            var groups = new List<List<int>>();
            foreach (var g in L(sec, "colliderGroups").Select(D))
            {
                var ids = new List<int>();
                foreach (var c in L(g, "colliders").Select(D))
                {
                    var at = V(c.TryGetValue("offset", out var q) ? q : null, Vector3.zero);
                    at.z = -at.z; // VRM 0.x garde ici le repère de Unity
                    ids.Add(Colliders.Count);
                    Colliders.Add(new Obstacle { Node = g.I("node", -1), Offset = at, Tail = at, Radius = Mathf.Max(F(c, "radius"), 0) });
                }
                groups.Add(ids);
            }
            foreach (var g in L(sec, "boneGroups").Select(D))
                foreach (var root in L(g, "bones"))
                    Springs.Add(new Chaine
                    {
                        Tree = true, Colliders = Pick(groups, L(g, "colliderGroups")), Center = g.I("center", -1),
                        Joints = { new Maillon { Node = Obj.Int(root, -1), Radius = F(g, "hitRadius"), Stiffness = F(g, "stiffiness", F(g, "stiffness", 1)), Gravity = F(g, "gravityPower"), Dir = V(g.TryGetValue("gravityDir", out var q) ? q : null, Vector3.down), Drag = Mathf.Clamp01(F(g, "dragForce", 0.4f)) } },
                    });
            var props = L(vrm, "materialProperties").Select(D).ToList();
            var steps = props.Select(p => p.I("renderQueue", 2000)).OrderBy(q => q).ToList();
            for (int i = 0; i < props.Count; i++)
                if (props[i].S("shader").ToLowerInvariant().Contains("mtoon"))
                {
                    Materials[i] = Toon0(props[i]);
                    Materials[i].Order = Mathf.Min(steps.IndexOf(props[i].I("renderQueue", 2000)), 60);
                }
        }

        /// Conversion MToon 0.x vers 1.0, avec la même remise à l'échelle des ombres que la bibliothèque de référence UniVRM.
        static Toon Toon0(Obj p)
        {
            Obj f = D(p, "floatProperties"), v = D(p, "vectorProperties"), t = D(p, "textureProperties");
            float shift = F(f, "_ShadeShift"), top = Mathf.Lerp(1, shift, Mathf.Clamp01(F(f, "_ShadeToony", 0.9f)));
            int blend = Mathf.Clamp((int)F(f, "_BlendMode"), 0, 3), mode = Mathf.Clamp((int)F(f, "_OutlineWidthMode"), 0, 2);
            var glow = L(v, "_EmissionColor").Select(c => N(c)).ToList();
            float peak = glow.Count >= 3 ? Mathf.Max(1, glow[0], glow[1], glow[2]) : 1;
            var st = L(v, "_MainTex");
            var m = new Toon { Mode = new[] { "OPAQUE", "MASK", "BLEND", "BLEND" }[blend], ZWrite = blend == 3, Cull = Mathf.Clamp((int)F(f, "_CullMode", 2), 0, 2), Outline = new[] { "none", "worldCoordinates", "screenCoordinates" }[mode] };
            m.Colors["_BaseColor"] = C(v.L("_Color"), Color.white, false);
            m.Colors["_ShadeColor"] = C(v.L("_ShadeColor"), new Color(0.97f, 0.81f, 0.86f), false);
            m.Colors["_RimColor"] = C(v.L("_RimColor"), Color.black, false);
            m.Colors["_EmissionColor"] = glow.Count >= 3 ? new Color(glow[0] / peak, glow[1] / peak, glow[2] / peak).gamma : Color.black;
            m.Colors["_OutlineColor"] = C(v.L("_OutlineColor"), Color.black, false);
            m.Floats["_Shift"] = Mathf.Clamp(-(top + shift) * 0.5f, -1, 1);
            m.Floats["_Toony"] = Mathf.Clamp01((2 - (top - shift)) * 0.5f);
            m.Floats["_NormalScale"] = F(f, "_BumpScale", 1);
            m.Floats["_RimPower"] = Mathf.Max(F(f, "_RimFresnelPower", 1), 0.001f);
            m.Floats["_RimLift"] = F(f, "_RimLift");
            m.Floats["_RimMix"] = F(f, "_RimLightingMix");
            m.Floats["_EmissionStrength"] = Mathf.Min(peak, 8);
            m.Floats["_Cutoff"] = F(f, "_Cutoff", 0.5f);
            m.Floats["_OutlineWidth"] = F(f, "_OutlineWidth") * (mode == 1 ? 0.01f : 0.005f);
            m.Floats["_OutlineMix"] = (int)F(f, "_OutlineColorMode") == 1 ? F(f, "_OutlineLightingMix", 1) : 0;
            m.Vectors["_UvMove"] = new Vector4(F(f, "_UvAnimScrollX"), -F(f, "_UvAnimScrollY"), F(f, "_UvAnimRotation") * Mathf.PI * 2);
            m.Vectors["_UvSt"] = st.Count > 3 ? new Vector4(N(st[0]), N(st[1]), N(st[2], 1), N(st[3], 1)) : new Vector4(0, 0, 1, 1);
            foreach (var (to, from) in new[] { ("_BaseTex", "_MainTex"), ("_ShadeTex", "_ShadeTexture"), ("_NormalTex", "_BumpMap"), ("_MatcapTex", "_SphereAdd"), ("_RimTex", "_RimTexture"), ("_EmissionTex", "_EmissionMap"), ("_OutlineTex", "_OutlineWidthTexture"), ("_UvMask", "_UvAnimMaskTexture") })
                m.Textures[to] = t.I(from, -1);
            return m;
        }

        // --- glTF simple -----------------------------------------------------------------------

        static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>
        {
            ["blink"] = new[] { "blink", "eyesclosed", "fcleyeclose", "eyeblinkleft", "eyeblinkright" }, ["happy"] = new[] { "happy", "joy", "smile", "fclalljoy", "mouthsmileleft", "mouthsmileright" },
            ["sad"] = new[] { "sad", "sorrow", "fclallsorrow", "mouthfrownleft", "mouthfrownright" }, ["angry"] = new[] { "angry", "fclallangry", "browdownleft", "browdownright" },
            ["relaxed"] = new[] { "relaxed", "fun", "fclallfun" }, ["surprised"] = new[] { "surprised", "fclallsurprised", "browinnerup" },
            ["aa"] = new[] { "aa", "a", "fclmtha", "jawopen", "mouthopen" }, ["ih"] = new[] { "ih", "i", "fclmthi" }, ["ou"] = new[] { "ou", "u", "fclmthu", "mouthpucker" }, ["ee"] = new[] { "ee", "e", "fclmthe" }, ["oh"] = new[] { "oh", "o", "fclmtho", "mouthfunnel" },
        };

        /// Sans données VRM, on reconnaît les formes de visage par leur nom (VRoid, ARKit, noms courants).
        public void Guess(IEnumerable<(string name, int mesh, int index)> shapes)
        {
            foreach (var s in shapes)
            {
                var raw = s.name.ToLowerInvariant().Replace("_", "").Replace(" ", "").Replace(".", "");
                foreach (var k in Known)
                {
                    if (!k.Value.Contains(raw)) continue;
                    if (!Expressions.TryGetValue(k.Key, out var e)) Expressions[k.Key] = e = new Expression { BlockBlink = k.Key == "happy" };
                    e.Binds.Add(new Lien { Mesh = s.mesh, Index = s.index, Weight = 1 });
                }
            }
        }
    }
}
