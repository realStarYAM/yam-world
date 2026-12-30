using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Métadonnées, classification BlendShapes et sanitisation de l'éditeur d'avatars temps réel (VRM 0.x et 1.0).
    /// Toutes les personnalisations sont stockées à part (JSON) : les fichiers .vrm originaux ne sont jamais modifiés.
    public static class EditeurAvatar
    {
        public enum Region { Visage, Yeux, Sourcils, Nez, Bouche }

        public class FormeItem
        {
            public string Key, Label;
            public Region Region;
        }

        public readonly struct BoneSpec
        {
            public readonly string Key, Label;
            public readonly float Low, High, Default;
            public readonly bool PercentDelta, Signed;

            public BoneSpec(string key, string label, float low, float high, float def = 1f, bool percentDelta = false, bool signed = false)
            {
                Key = key;
                Label = label;
                Low = low;
                High = high;
                Default = def;
                PercentDelta = percentDelta;
                Signed = signed;
            }
        }

        public static readonly BoneSpec[] BoneSpecs =
        {
            new BoneSpec("height", "Taille", 0.80f, 1.20f, 1f),
            new BoneSpec("head", "Tête", 0.82f, 1.22f, 1f),
            new BoneSpec("neck", "Cou", 0.80f, 1.25f, 1f),
            new BoneSpec("shoulders", "Épaules", 0.82f, 1.22f, 1f),
            new BoneSpec("chest", "Buste", 0.84f, 1.22f, 1f),
            new BoneSpec("waist", "Bassin", 0.82f, 1.20f, 1f),
            new BoneSpec("arms", "Longueur des bras", 0.85f, 1.18f, 1f),
            new BoneSpec("legs", "Longueur des jambes", 0.85f, 1.18f, 1f),
            new BoneSpec("eyes", "Taille des yeux", 0.75f, 1.30f, 1f),
            new BoneSpec("eye_gap", "Écartement des yeux", -0.012f, 0.012f, 0f, true, true),
            new BoneSpec("eye_y", "Hauteur des yeux", -0.012f, 0.012f, 0f, true, true),
            new BoneSpec("jaw", "Mâchoire", 0.85f, 1.18f, 1f),
        };

        /// Palette de teintes de lèvres naturelles et esthétiques.
        public static readonly Color[] LipColors =
        {
            Catalogue.Col("e28fa0"), // Rosé doux
            Catalogue.Col("df7b73"), // Corail
            Catalogue.Col("be4d73"), // Framboise
            Catalogue.Col("e69a82"), // Pêche
            Catalogue.Col("8f4668"), // Prune
            Catalogue.Col("c4424b"), // Rouge doux
            Catalogue.Col("b66756"), // Terracotta
            Catalogue.Col("9b6359"), // Brun naturel
        };

        public static readonly string[] LipNames =
        {
            "Rosé doux", "Corail", "Framboise", "Pêche", "Prune", "Rouge doux", "Terracotta", "Brun naturel"
        };

        static readonly Dictionary<string, (string label, Region region)> KnownShapes = new Dictionary<string, (string, Region)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Neutral"] = ("Neutre", Region.Visage),
            ["Joy"] = ("Sourire / Joie", Region.Visage),
            ["happy"] = ("Sourire / Joie", Region.Visage),
            ["Fun"] = ("Détente / Sourire doux", Region.Visage),
            ["relaxed"] = ("Détente / Sourire doux", Region.Visage),
            ["Sorrow"] = ("Tristesse", Region.Visage),
            ["sad"] = ("Tristesse", Region.Visage),
            ["Angry"] = ("Colère", Region.Visage),
            ["Surprised"] = ("Surprise", Region.Visage),
            ["EYE_Close"] = ("Fermeture des yeux", Region.Yeux),
            ["blink"] = ("Clignement", Region.Yeux),
            ["EYE_Close_L"] = ("Clin d'œil gauche", Region.Yeux),
            ["blinkLeft"] = ("Clin d'œil gauche", Region.Yeux),
            ["EYE_Close_R"] = ("Clin d'œil droit", Region.Yeux),
            ["blinkRight"] = ("Clin d'œil droit", Region.Yeux),
            ["EYE_Extra"] = ("Reflet / Yeux expressifs", Region.Yeux),
            ["MTH_A"] = ("Bouche A", Region.Bouche),
            ["aa"] = ("Bouche A", Region.Bouche),
            ["MTH_I"] = ("Bouche I", Region.Bouche),
            ["ih"] = ("Bouche I", Region.Bouche),
            ["MTH_U"] = ("Bouche U", Region.Bouche),
            ["ou"] = ("Bouche U", Region.Bouche),
            ["MTH_E"] = ("Bouche E", Region.Bouche),
            ["ee"] = ("Bouche E", Region.Bouche),
            ["MTH_O"] = ("Bouche O", Region.Bouche),
            ["oh"] = ("Bouche O", Region.Bouche),
        };

        public static bool CanEdit(Modele m, Obj style) =>
            m != null && !VroidHub.Is(m.Path_) && !(m.Data.Locked && !(style?.B("author") ?? false));

        public static Obj EmptyEditor() => new Obj { ["bones"] = new Obj(), ["shapes"] = new Obj(), ["tones"] = new Obj() };

        public static BoneSpec? Spec(string key)
        {
            for (int i = 0; i < BoneSpecs.Length; i++)
                if (BoneSpecs[i].Key == key) return BoneSpecs[i];
            return null;
        }

        public static float BoneValue(Obj editor, string key)
        {
            var spec = Spec(key);
            if (spec == null) return 0f;
            var bones = editor?.O("bones");
            if (bones == null || !bones.ContainsKey(key) || !Obj.IsNum(bones[key])) return spec.Value.Default;
            return Mathf.Clamp((float)bones.F(key, spec.Value.Default), spec.Value.Low, spec.Value.High);
        }

        public static Obj CleanEditor(Obj raw)
        {
            var o = EmptyEditor();
            if (raw == null) return o;
            if (raw.O("bones") is Obj bones)
            {
                var dst = o.O("bones");
                foreach (var spec in BoneSpecs)
                {
                    if (!bones.TryGetValue(spec.Key, out var val) || !Obj.IsNum(val)) continue;
                    float v = Mathf.Clamp((float)Obj.Num(val, spec.Default), spec.Low, spec.High);
                    if (Mathf.Abs(v - spec.Default) > 0.0005f) dst[spec.Key] = (double)v;
                }
            }
            if (raw.O("shapes") is Obj shapes)
            {
                var dst = o.O("shapes");
                foreach (var kv in shapes)
                {
                    if (dst.Count >= 64) break;
                    if (string.IsNullOrEmpty(kv.Key) || kv.Key.Length > 80 || !Obj.IsNum(kv.Value)) continue;
                    float v = Mathf.Clamp01((float)Obj.Num(kv.Value, 0));
                    if (v > 0.001f) dst[kv.Key] = (double)v;
                }
            }
            if (raw.O("tones") is Obj tones)
            {
                var dst = o.O("tones");
                void Flt(string k, float lo, float hi)
                {
                    if (!tones.TryGetValue(k, out var val) || !Obj.IsNum(val)) return;
                    float v = Mathf.Clamp((float)Obj.Num(val, 0), lo, hi);
                    if (Mathf.Abs(v) > 0.001f) dst[k] = (double)v;
                }
                void IntOpt(string k, int max)
                {
                    if (!tones.TryGetValue(k, out var val) || !Obj.IsNum(val)) return;
                    int v = Mathf.Clamp(Obj.Int(val, -1), -1, max);
                    if (v >= 0) dst[k] = v;
                }
                Flt("skin_light", -0.35f, 0.35f);
                Flt("skin_warm", -0.30f, 0.30f);
                Flt("eye_light", -0.30f, 0.30f);
                Flt("hair_light", -0.30f, 0.30f);
                Flt("lip_strength", 0f, 1f);
                int skins = Catalogue.Data != null ? Catalogue.Data.L("SKINS").Count - 1 : 12;
                int eyes = Catalogue.Data != null ? Catalogue.Data.L("EYE_COLORS").Count - 1 : 12;
                int hairs = Catalogue.Data != null ? Catalogue.Data.L("HAIR_COLORS").Count - 1 : 16;
                IntOpt("skin_hue", Mathf.Max(0, skins));
                IntOpt("eye_hue", Mathf.Max(0, eyes));
                IntOpt("brow_hue", Mathf.Max(0, hairs));
                IntOpt("lip_hue", LipColors.Length - 1);
            }
            return o;
        }

        public static bool IsDefault(Obj ed)
        {
            if (ed == null) return true;
            var bones = ed.O("bones");
            var shapes = ed.O("shapes");
            var tones = ed.O("tones");
            return (bones == null || bones.Count == 0) && (shapes == null || shapes.Count == 0) && (tones == null || tones.Count == 0);
        }

        public static bool HasTones(Obj ed) => ed?.O("tones") is Obj t && t.Count > 0;

        /// Ajuste luminosité et chaleur d'un multiplicateur de carnation / teinte sans brûler l'image.
        public static Vector3 AdjustTone(Vector3 baseTone, float light, float warm)
        {
            float mul = Mathf.Clamp(1f + light, 0.45f, 1.45f);
            var r = Mathf.Clamp(baseTone.x * mul * (1f + warm * 0.45f), 0.15f, 1.4f);
            var g = Mathf.Clamp(baseTone.y * mul * (1f + warm * 0.08f), 0.15f, 1.4f);
            var b = Mathf.Clamp(baseTone.z * mul * (1f - warm * 0.45f), 0.15f, 1.4f);
            return new Vector3(r, g, b);
        }

        /// Découvre tous les BlendShapes réellement disponibles sur le modèle VRM 0.x / 1.0 et les range par zone.
        public static List<FormeItem> DiscoverShapes(Corps body)
        {
            var res = new List<FormeItem>();
            if (body == null) return res;
            var seen = new HashSet<string>();
            foreach (var p in body.Own)
            {
                var s = p.Own;
                if (s == null || s.Morphs.Count == 0) continue;
                foreach (var f in s.Morphs)
                {
                    var key = s.MorphNames.TryGetValue(f.index, out var got) && got != "" ? got : "f" + f.index;
                    if (!seen.Add(key)) continue;
                    var (label, region) = Classify(key);
                    res.Add(new FormeItem { Key = key, Label = label, Region = region });
                }
            }
            return res.OrderBy(x => x.Region).ThenBy(x => x.Label, StringComparer.CurrentCulture).ToList();
        }

        static (string label, Region region) Classify(string key)
        {
            var clean = key;
            int fcl = clean.IndexOf("Fcl_", StringComparison.OrdinalIgnoreCase);
            if (fcl >= 0) clean = clean.Substring(fcl + 4);
            if (clean.StartsWith("ALL_", StringComparison.OrdinalIgnoreCase)) clean = clean.Substring(4);
            if (KnownShapes.TryGetValue(clean, out var known)) return known;
            if (KnownShapes.TryGetValue(key, out known)) return known;
            var low = key.ToLowerInvariant();
            Region region = Region.Visage;
            if (low.Contains("brow") || low.Contains("sourcil") || low.Contains("brw") || low.Contains("眉")) region = Region.Sourcils;
            else if (low.Contains("nose") || low.Contains("nez") || low.Contains("sneer") || low.Contains("nostril") || low.Contains("鼻")) region = Region.Nez;
            else if (low.Contains("eye") || low.Contains("blink") || low.Contains("iris") || low.Contains("pupil") || low.Contains("wink") || low.Contains("lid") || low.Contains("squint") || low.Contains("look") || low.Contains("目") || low.Contains("眼")) region = Region.Yeux;
            else if (low.Contains("mth") || low.Contains("mouth") || low.Contains("lip") || low.Contains("jaw") || low.Contains("cheek") || low.Contains("chin") || low.Contains("smile") || low.Contains("frown") || low.Contains("tongue") || low.Contains("teeth") || low.Contains("bouche") || low.Contains("口") || low.Contains("pucker") || low.Contains("funnel") || low.Contains("shrug") || low.Contains("aa") || low.Contains("ih") || low.Contains("ou") || low.Contains("ee") || low.Contains("oh")) region = Region.Bouche;
            var label = clean.Replace("_", " ").Replace(".", " ").Trim();
            if (label.Length > 0 && char.IsLower(label[0])) label = char.ToUpperInvariant(label[0]) + label.Substring(1);
            return (label == "" ? key : label, region);
        }

        public static string FormatBone(BoneSpec spec, float value)
        {
            if (spec.PercentDelta)
            {
                int pct = Mathf.RoundToInt(value / spec.High * 100f);
                return pct > 0 ? $"+{pct} %" : $"{pct} %";
            }
            return $"{Mathf.RoundToInt(value * 100f)} %";
        }
    }
}
