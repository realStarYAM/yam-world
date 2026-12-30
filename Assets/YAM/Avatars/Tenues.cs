using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Traduit une tenue YAM (identifiants et couleurs partagés entre joueurs) en avatar, pièces 3D et matières.
    public static class Tenues
    {
        static readonly Dictionary<string, string> Paints = new Dictionary<string, string> { ["hair"] = "hair_color", ["head"] = "head_color", ["top"] = "top_color", ["bottom"] = "bottom_color", ["shoes"] = "shoes_color", ["jacket"] = "jacket_color", ["neck"] = "neck_color" };
        /// Rôles des surfaces d'origine que la garde-robe remplace toujours sur les avatars du jeu.
        public static readonly string[] Replaced = { "top", "bottom", "shoes", "dress", "jacket", "hair", "accessory", "other" };
        public const float ClothRef = 0.8f;
        static readonly Obj None = new Obj();
        static Obj _book, _refs;

        static Obj Book
        {
            get
            {
                if (_book == null)
                {
                    _refs = Catalogue.Read("fashion/teintes");
                    _book = Catalogue.Read("fashion/catalogue");
                }
                return _book;
            }
        }

        static Obj Base(Obj look) => Book.O("bases").O(look.S("base")) ?? Book.O("bases").O("base_mina") ?? new Obj { ["sex"] = "F", ["file"] = "avatars/mina" };
        public static string BaseFile(Obj look) => Path.Combine(Catalogue.Root, Base(look).S("file") + ".vrm");
        static string Shipped(object v, string sex) => v is string s && Path.IsPathRooted(s) ? s : Path.Combine(Catalogue.Root, (v is Obj o ? o.S(sex) : v + "") + ".vrm");
        public static Obj Piece(string id) => id.StartsWith("p:") ? Penderie.Piece(id) ?? None : Book.O("pieces").O(id) ?? None;

        /// Pièce à ajuster, telle que l'attend le tailleur. Null si l'article n'en est pas une.
        static Voulu Want(string id, string slot, string sex)
        {
            var p = Piece(id);
            if (!p.ContainsKey("parts") || p.S("slot") == "gear") return null;
            return new Voulu { Id = id, Slot = slot, File = Shipped(p["file"], sex), Body = p.ContainsKey("body") ? Shipped(p["body"], sex) : "", Parts = p.L("parts").Select(x => x + "").ToList(), Exact = p.B("exact") };
        }

        /// Pièces portées, de la plus proche du corps à la plus éloignée.
        public static List<Voulu> Pieces(Obj look)
        {
            var sex = Base(look).S("sex");
            var low = look.S("bottom");
            var order = new[] { "shoes", "bottom", "top", "jacket", "neck", "hair", "head" };
            if (low == "bottom_legging" || low == "bottom_short" || low == "street_short" || low == "bottom_jupe") (order[0], order[1]) = (order[1], order[0]);
            var o = new List<Voulu>();
            foreach (var slot in order)
            {
                if (slot == "bottom" && Piece(look.S("top")).B("full") || slot == "hair" && look.S("head") == "head_foulard") continue;
                var w = Want(look.S(slot), slot, sex);
                if (slot == "hair" && w == null && look.S("hair") != "") w = Want("hair_rase", slot, sex); // base courte sous les coiffures en volume
                if (w == null) continue;
                if (slot == "hair" && (Accessoires.Covers(look.S("head")))) w.Cap = look.S("head");
                o.Add(w);
            }
            return o;
        }

        // --- Couleurs -----------------------------------------------------------------------------

        static Color Rgb(List<object> l) => new Color((float)Obj.Num(l[0]), (float)Obj.Num(l[1]), (float)Obj.Num(l[2]));
        static Obj Refs(string file) { _ = Book; return _refs.O(Path.GetFileNameWithoutExtension(file))?.O("refs") ?? None; }

        static float Ref(string file, string material)
        {
            var r = Refs(file).L(material);
            return r != null && r.Count == 3 ? Calc.Clear(Rgb(r)) : ClothRef;
        }

        static Vector3 SkinTone(Obj look, bool face)
        {
            var from = new Color(0.9535f, 0.8037f, 0.7182f); // peau VRoid ordinaire, commune à tous les corps
            if (face) foreach (var r in Refs(BaseFile(look))) if (r.Key.Contains("Face_00_SKIN")) from = Rgb((List<object>)r.Value);
            Color a = from.linear, b = Catalogue.Col("SKINS", look.I("skin")).linear;
            var t = new Vector3(b.r / a.r, b.g / a.g, b.b / a.b);
            return t / Mathf.Max(1, t.x, t.y, t.z); // jamais plus clair que le dessin d'origine
        }

        /// Matière d'une pièce portée, d'après la tenue.
        static Facon Fabric(Obj look, string slot, string id, string file, string material)
        {
            if (!Paints.TryGetValue(slot, out var paint)) return new Facon { Finish = 0 };
            var how = new Facon { Finish = look.I(slot + "_mat", 1) };
            if (how.Finish == 0) return how;
            how.Color = Catalogue.Col(slot == "hair" ? "HAIR_COLORS" : "CLOTH_COLORS", look.I(paint));
            how.Ref = Ref(file, material);
            how.Motif = look.I(slot + "_tex");
            if (slot == "top" && how.Motif == 0) how.Motif = Piece(id).I("motif");
            how.Color2 = Catalogue.Col("CLOTH_COLORS", look.I(slot + "_color2"));
            if (how.Color2 == how.Color) how.Color2 = Catalogue.Col("CLOTH_COLORS", look.I(paint) != 7 ? 7 : 0); // un motif ton sur ton ne se verrait pas
            how.Size = (float)Piece(id).F("uv", 7);
            return how;
        }

        static Facon Printed(Facon how, Obj p, string id = "")
        {
            if (id != "" && Piece(id).S("print") != "" && !(p?.ContainsKey("picture") ?? false))
            {
                how.Print = Matiere.Picture(Path.Combine(Catalogue.Root, Piece(id).S("print") + ".png"));
                how.PrintSize = (float)Piece(id).F("print_size", 7);
                return how;
            }
            if (p == null || !p.ContainsKey("picture")) return how;
            how.Print = Matiere.Picture(Penderie.ImagePath(p.S("picture")));
            how.PrintSize = (float)p.F("size", 4);
            return how;
        }

        static void Put(Corps m, Corps.Porte p, Facon how)
        {
            var now = m.Keep(Matiere.Dress(p.Base, how));
            // Le contour d'une peau découpée se verrait dans les manches.
            if (p.Part?.Slot == "skin")
            {
                now.SetShaderPassEnabled("SRPDefaultUnlit", false);
                now.SetFloat("_Recul", 0.014f);
            }
            p.R.sharedMaterial = now;
        }

        static Color AdjustLight(Color c, float light)
        {
            if (Mathf.Abs(light) < 0.001f) return c;
            return light >= 0 ? Calc.Light(c, light * 0.85f) : Calc.Dark(c, -light * 0.85f);
        }

        static Obj Tones(Corps m, Obj style) => EditeurAvatar.CanEdit(m.M, style) ? style?.O("editor")?.O("tones") : null;

        /// Peint l'avatar du jeu : carnation, yeux, sourcils, lèvres, bas et collants, puis chaque pièce.
        public static void Paint(Corps m, Obj look, Obj style)
        {
            var tones = Tones(m, style);
            float skinLight = (float)(tones?.F("skin_light") ?? 0);
            float skinWarm = (float)(tones?.F("skin_warm") ?? 0);
            float eyeLight = (float)(tones?.F("eye_light") ?? 0);
            float hairLight = (float)(tones?.F("hair_light") ?? 0);
            int browHue = tones != null && tones.ContainsKey("brow_hue") ? tones.I("brow_hue", -1) : -1;
            int lipHue = tones != null && tones.ContainsKey("lip_hue") ? tones.I("lip_hue", -1) : -1;
            float lipStr = Mathf.Clamp01((float)(tones?.F("lip_strength", lipHue >= 0 ? 0.55 : 0) ?? 0));
            var skinTone = EditeurAvatar.AdjustTone(SkinTone(look, false), skinLight, skinWarm);
            var faceTone = EditeurAvatar.AdjustTone(SkinTone(look, true), skinLight, skinWarm);
            var skin = new Facon { Tone = skinTone };
            var over = Piece(look.S("legs")).S("skin");
            if (over != "")
            {
                skin.Layer = Matiere.Drawing("peau_" + over);
                if (over != "combinaison")
                {
                    skin.LayerColor = Catalogue.Col("CLOTH_COLORS", look.I("legs_color"));
                    skin.LayerRef = Calc.Clear(Rgb(_refs.O("couches").L(over)));
                }
            }
            var file = BaseFile(look);
            foreach (var p in m.Own)
            {
                var n = p.Own.Material;
                if (n.Contains("Body")) Put(m, p, skin);
                else if (n.Contains("Face_00_SKIN")) Put(m, p, new Facon { Tone = faceTone, Layer = look.S("face") == "face_rousseur" ? Matiere.Drawing("visage_rousseur") : null });
                else if (n.Contains("FaceMouth"))
                {
                    var mouthTone = Vector3.Lerp(faceTone, Vector3.one, 0.6f);
                    if (lipHue >= 0 && lipHue < EditeurAvatar.LipColors.Length && lipStr > 0.01f)
                    {
                        var lc = EditeurAvatar.LipColors[lipHue].linear;
                        var lt = new Vector3(Mathf.Clamp(lc.r * 1.15f, 0.15f, 1.35f), Mathf.Clamp(lc.g * 1.15f, 0.15f, 1.35f), Mathf.Clamp(lc.b * 1.15f, 0.15f, 1.35f));
                        mouthTone = Vector3.Lerp(mouthTone, lt, lipStr * 0.85f);
                    }
                    Put(m, p, new Facon { Tone = mouthTone });
                }
                else if (n.Contains("FaceBrow"))
                {
                    int idx = browHue >= 0 && browHue < Catalogue.Data.L("HAIR_COLORS").Count ? browHue : look.I("hair_color");
                    Put(m, p, new Facon { Color = AdjustLight(Calc.Dark(Catalogue.Col("HAIR_COLORS", idx), 0.3f), hairLight), Ref = Ref(file, n) });
                }
                else if (n.Contains("EyeIris")) Put(m, p, new Facon { Color = AdjustLight(Calc.Light(Catalogue.Col("EYE_COLORS", look.I("eye_color")), 0.18f), eyeLight), Ref = Ref(file, n) });
            }
            foreach (var p in m.Parts)
            {
                if (p.Part.Slot == "skin") { Put(m, p, skin); continue; }
                var how = Printed(Fabric(look, p.Part.Slot, p.Part.Id, p.Part.File, p.Part.Material), style?.O("paint")?.O(p.Part.Slot), p.Part.Id);
                if (p.Part.Slot == "hair" && Mathf.Abs(hairLight) > 0.001f)
                {
                    if (how.Color is Color hc) how.Color = AdjustLight(hc, hairLight);
                    else how.Tone = EditeurAvatar.AdjustTone(Vector3.one, hairLight, 0f);
                }
                Put(m, p, how);
            }
            Finish(m, look, style);
        }

        /// Avatar importé : seules les surfaces retouchées changent, le reste garde le dessin de son auteur.
        public static void PaintOwn(Corps m, Obj look, Obj style)
        {
            var paint = style.O("paint") ?? None;
            var tones = Tones(m, style);
            foreach (var p in m.Own)
            {
                if (paint.O(p.Own.Material) is Obj t)
                {
                    var how = Touch(t);
                    if (how.Color != null) how.Ref = Penderie.Clarity(m.M, p.Own);
                    Put(m, p, how);
                    continue;
                }
                if (tones != null && OwnTone(m.M, p.Own, tones) is Facon ed && !ed.Plain) Put(m, p, ed);
            }
            foreach (var p in m.Parts) if (p.Part.Slot != "skin") Put(m, p, Printed(Fabric(look, p.Part.Slot, p.Part.Id, p.Part.File, p.Part.Material), paint.O(p.Part.Slot), p.Part.Id));
            Finish(m, look, style);
        }

        /// Calcule une retouche de teinte non destructive sur un matériau d'origine d'avatar VRM importé.
        static Facon OwnTone(Modele model, Nappe s, Obj tones)
        {
            if (tones == null || tones.Count == 0) return null;
            var low = (s.Material + " " + s.MeshName).ToLowerInvariant();
            bool isSkin = s.Role == "skin" || (s.Role == "face" && (low.Contains("face") || low.Contains("skin") || low.Contains("peau")) && !low.Contains("brow") && !low.Contains("mouth") && !low.Contains("lip") && !low.Contains("eye") && !low.Contains("lash") && !low.Contains("teeth"));
            bool isEye = s.Role == "eye";
            bool isBrow = low.Contains("brow") || low.Contains("sourcil");
            bool isMouth = low.Contains("mouth") || low.Contains("lip");
            bool isHair = s.Role == "hair";
            var how = new Facon { Finish = 1 };
            if (isSkin)
            {
                float sl = (float)tones.F("skin_light"), sw = (float)tones.F("skin_warm");
                int sh = tones.ContainsKey("skin_hue") ? tones.I("skin_hue", -1) : -1;
                if (sh >= 0 && sh < Catalogue.Data.L("SKINS").Count)
                {
                    var from = new Color(0.9535f, 0.8037f, 0.7182f).linear;
                    var to = Catalogue.Col("SKINS", sh).linear;
                    var baseT = new Vector3(to.r / Mathf.Max(from.r, 0.05f), to.g / Mathf.Max(from.g, 0.05f), to.b / Mathf.Max(from.b, 0.05f));
                    baseT /= Mathf.Max(1f, baseT.x, baseT.y, baseT.z);
                    how.Tone = EditeurAvatar.AdjustTone(baseT, sl, sw);
                }
                else if (Mathf.Abs(sl) > 0.001f || Mathf.Abs(sw) > 0.001f) how.Tone = EditeurAvatar.AdjustTone(Vector3.one, sl, sw);
                else return null;
                return how;
            }
            if (isEye)
            {
                int eh = tones.ContainsKey("eye_hue") ? tones.I("eye_hue", -1) : -1;
                float el = (float)tones.F("eye_light");
                if (eh >= 0 && eh < Catalogue.Data.L("EYE_COLORS").Count)
                {
                    how.Color = AdjustLight(Calc.Light(Catalogue.Col("EYE_COLORS", eh), 0.12f), el);
                    how.Ref = Penderie.Clarity(model, s);
                    return how;
                }
                if (Mathf.Abs(el) > 0.001f) { how.Tone = EditeurAvatar.AdjustTone(Vector3.one, el, 0f); return how; }
                return null;
            }
            if (isBrow)
            {
                int bh = tones.ContainsKey("brow_hue") ? tones.I("brow_hue", -1) : -1;
                if (bh >= 0 && bh < Catalogue.Data.L("HAIR_COLORS").Count)
                {
                    how.Color = Calc.Dark(Catalogue.Col("HAIR_COLORS", bh), 0.25f);
                    how.Ref = Penderie.Clarity(model, s);
                    return how;
                }
                return null;
            }
            if (isMouth)
            {
                int lh = tones.ContainsKey("lip_hue") ? tones.I("lip_hue", -1) : -1;
                float ls = Mathf.Clamp01((float)tones.F("lip_strength", lh >= 0 ? 0.55 : 0));
                if (lh >= 0 && lh < EditeurAvatar.LipColors.Length && ls > 0.01f)
                {
                    var lc = EditeurAvatar.LipColors[lh].linear;
                    how.Tone = Vector3.Lerp(Vector3.one, new Vector3(Mathf.Clamp(lc.r * 1.15f, 0.2f, 1.3f), Mathf.Clamp(lc.g * 1.15f, 0.2f, 1.3f), Mathf.Clamp(lc.b * 1.15f, 0.2f, 1.3f)), ls * 0.85f);
                    return how;
                }
                return null;
            }
            if (isHair)
            {
                float hl = (float)tones.F("hair_light");
                if (Mathf.Abs(hl) > 0.001f) { how.Tone = EditeurAvatar.AdjustTone(Vector3.one, hl, 0f); return how; }
                return null;
            }
            return null;
        }

        /// Mise à jour fluide en direct des teintes d'éditeur (sans reconstruire de maillage ni fuir de matériau).
        public static void UpdateEditorTones(Corps m, Obj look, Obj style, bool imported)
        {
            if (m == null) return;
            var tones = Tones(m, style);
            if (!imported)
            {
                float skinLight = (float)(tones?.F("skin_light") ?? 0);
                float skinWarm = (float)(tones?.F("skin_warm") ?? 0);
                float eyeLight = (float)(tones?.F("eye_light") ?? 0);
                float hairLight = (float)(tones?.F("hair_light") ?? 0);
                int browHue = tones != null && tones.ContainsKey("brow_hue") ? tones.I("brow_hue", -1) : -1;
                int lipHue = tones != null && tones.ContainsKey("lip_hue") ? tones.I("lip_hue", -1) : -1;
                float lipStr = Mathf.Clamp01((float)(tones?.F("lip_strength", lipHue >= 0 ? 0.55 : 0) ?? 0));
                var skinTone = EditeurAvatar.AdjustTone(SkinTone(look, false), skinLight, skinWarm);
                var faceTone = EditeurAvatar.AdjustTone(SkinTone(look, true), skinLight, skinWarm);
                void SetVec(Corps.Porte p, string prop, Vector3 v)
                {
                    if (p.R.sharedMaterial == p.Base) p.R.sharedMaterial = m.Keep(Matiere.Dress(p.Base, new Facon { Finish = 1 }));
                    p.R.sharedMaterial.SetFloat("_Dressed", 1);
                    p.R.sharedMaterial.SetVector(prop, new Vector4(v.x, v.y, v.z, 1));
                }
                void SetDye(Corps.Porte p, Color c)
                {
                    if (p.R.sharedMaterial == p.Base) p.R.sharedMaterial = m.Keep(Matiere.Dress(p.Base, new Facon { Finish = 1, Color = c }));
                    p.R.sharedMaterial.SetFloat("_Dressed", 1);
                    p.R.sharedMaterial.SetFloat("_DyeOn", 1);
                    p.R.sharedMaterial.SetColor("_Dye", c);
                }
                foreach (var p in m.Own)
                {
                    var n = p.Own.Material;
                    if (n.Contains("Body")) SetVec(p, "_Tone", skinTone);
                    else if (n.Contains("Face_00_SKIN")) SetVec(p, "_Tone", faceTone);
                    else if (n.Contains("FaceMouth"))
                    {
                        var mt = Vector3.Lerp(faceTone, Vector3.one, 0.6f);
                        if (lipHue >= 0 && lipHue < EditeurAvatar.LipColors.Length && lipStr > 0.01f)
                        {
                            var lc = EditeurAvatar.LipColors[lipHue].linear;
                            mt = Vector3.Lerp(mt, new Vector3(Mathf.Clamp(lc.r * 1.15f, 0.15f, 1.35f), Mathf.Clamp(lc.g * 1.15f, 0.15f, 1.35f), Mathf.Clamp(lc.b * 1.15f, 0.15f, 1.35f)), lipStr * 0.85f);
                        }
                        SetVec(p, "_Tone", mt);
                    }
                    else if (n.Contains("FaceBrow"))
                    {
                        int idx = browHue >= 0 && browHue < Catalogue.Data.L("HAIR_COLORS").Count ? browHue : look.I("hair_color");
                        SetDye(p, AdjustLight(Calc.Dark(Catalogue.Col("HAIR_COLORS", idx), 0.3f), hairLight));
                    }
                    else if (n.Contains("EyeIris")) SetDye(p, AdjustLight(Calc.Light(Catalogue.Col("EYE_COLORS", look.I("eye_color")), 0.18f), eyeLight));
                }
                foreach (var p in m.Parts)
                {
                    if (p.Part.Slot == "skin") SetVec(p, "_Tone", skinTone);
                    else if (p.Part.Slot == "hair")
                    {
                        var baseCol = Catalogue.Col("HAIR_COLORS", look.I("hair_color"));
                        if (look.I("hair_mat", 1) == 0) SetVec(p, "_Tone", EditeurAvatar.AdjustTone(Vector3.one, hairLight, 0f));
                        else SetDye(p, AdjustLight(baseCol, hairLight));
                    }
                }
                return;
            }
            var paint = style?.O("paint") ?? None;
            foreach (var p in m.Own)
            {
                if (paint.O(p.Own.Material) != null) continue;
                var ed = tones != null ? OwnTone(m.M, p.Own, tones) : null;
                if (ed == null || ed.Plain)
                {
                    if (p.R.sharedMaterial != p.Base) p.R.sharedMaterial = p.Base;
                    continue;
                }
                if (p.R.sharedMaterial == p.Base)
                {
                    if (ed.Color != null) ed.Ref = Penderie.Clarity(m.M, p.Own);
                    p.R.sharedMaterial = m.Keep(Matiere.Dress(p.Base, ed));
                }
                else
                {
                    var mat = p.R.sharedMaterial;
                    mat.SetFloat("_Dressed", 1);
                    if (ed.Tone is Vector3 tv) { mat.SetFloat("_DyeOn", 0); mat.SetVector("_Tone", new Vector4(tv.x, tv.y, tv.z, 1)); }
                    if (ed.Color is Color cv) { mat.SetVector("_Tone", Vector4.one); mat.SetFloat("_DyeOn", 1); mat.SetColor("_Dye", cv); mat.SetFloat("_DyeRef", Penderie.Clarity(m.M, p.Own)); }
                }
            }
        }

        static void Finish(Corps m, Obj look, Obj style)
        {
            m.Unhang();
            Accessoires.PutOn(m, look);
            Accessoires.Gear(m, style?.L("gear"));
            m.FaceUp();
        }

        /// Retouche d'une surface, en numéros du catalogue.
        static Facon Touch(Obj p)
        {
            var how = new Facon { Finish = p.I("finish") };
            if (p.ContainsKey("color"))
            {
                how.Color = Catalogue.Col("CLOTH_COLORS", p.I("color"));
                how.Color2 = Catalogue.Col("CLOTH_COLORS", p.I("color2"));
                how.Motif = p.I("motif");
                how.Size = 5;
            }
            return Printed(how, p);
        }
    }
}
