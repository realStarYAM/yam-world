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
        /// Voix prévue avec l'avatar : F ou M.
        public static string Voice(Obj look) => Base(look).S("sex") == "M" ? "M" : "F";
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

        /// Peint l'avatar du jeu : carnation, yeux, sourcils, bas et collants, puis chaque pièce.
        public static void Paint(Corps m, Obj look, Obj style)
        {
            var skin = new Facon { Tone = SkinTone(look, false) };
            var tone = SkinTone(look, true);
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
                else if (n.Contains("Face_00_SKIN")) Put(m, p, new Facon { Tone = tone, Layer = look.S("face") == "face_rousseur" ? Matiere.Drawing("visage_rousseur") : null });
                else if (n.Contains("FaceMouth")) Put(m, p, new Facon { Tone = Vector3.Lerp(tone, Vector3.one, 0.6f) });
                else if (n.Contains("FaceBrow")) Put(m, p, new Facon { Color = Calc.Dark(Catalogue.Col("HAIR_COLORS", look.I("hair_color")), 0.3f), Ref = Ref(file, n) });
                else if (n.Contains("EyeIris")) Put(m, p, new Facon { Color = Calc.Light(Catalogue.Col("EYE_COLORS", look.I("eye_color")), 0.18f), Ref = Ref(file, n) });
            }
            foreach (var p in m.Parts) Put(m, p, p.Part.Slot == "skin" ? skin : Printed(Fabric(look, p.Part.Slot, p.Part.Id, p.Part.File, p.Part.Material), style?.O("paint")?.O(p.Part.Slot), p.Part.Id));
            Finish(m, look, style);
        }

        /// Avatar importé : seules les surfaces retouchées changent, le reste garde le dessin de son auteur.
        public static void PaintOwn(Corps m, Obj look, Obj style)
        {
            var paint = style.O("paint") ?? None;
            foreach (var p in m.Own)
            {
                if (!(paint.O(p.Own.Material) is Obj t)) continue;
                var how = Touch(t);
                if (how.Color != null) how.Ref = Penderie.Clarity(m.M, p.Own);
                Put(m, p, how);
            }
            foreach (var p in m.Parts) if (p.Part.Slot != "skin") Put(m, p, Printed(Fabric(look, p.Part.Slot, p.Part.Id, p.Part.File, p.Part.Material), paint.O(p.Part.Slot), p.Part.Id));
            Finish(m, look, style);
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
