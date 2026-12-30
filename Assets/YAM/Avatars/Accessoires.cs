using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Chapeaux, lunettes, sacs, cape, ailes et coiffures en volume, façonnés pour la tête et le dos mesurés de chaque avatar.
    public static class Accessoires
    {
        public static readonly Vector3 Head = new Vector3(0, 1.25f, 0);
        public static readonly string[] Volumes = { "hair_boucles", "hair_afro", "hair_tresses", "hair_crete" };
        static readonly Vector3[] Radii = { new Vector3(0.315f, 0.3f, 0.3f), new Vector3(0.295f, 0.325f, 0.295f), new Vector3(0.325f, 0.295f, 0.305f), new Vector3(0.315f, 0.31f, 0.295f) };

        /// Chapeaux qui recouvrent le dessus de la coiffure.
        public static bool Covers(string hat) => hat == "head_bonnet" || hat == "head_paille" || hat == "street_casquette";

        static Color Cloth(Obj look, string k) => Catalogue.Col("CLOTH_COLORS", look.I(k));

        public static void PutOn(Corps m, Obj look)
        {
            var o = m.Worn;
            if (!m.Bones.ContainsKey("Head")) return;
            if (o == null)
            {
                // Avatar importé ou VRoid Hub sans retouches : seuls les appareils auditifs sont accrochés, sans toucher aux maillages ni aux matériaux.
                if (look.S("ear") == "ear_appareils")
                {
                    var fm = m.M.Frame ?? Tailleur.Frame(m.M);
                    if (fm != null && fm.Head.Any) Hang(m, "Head", Hearing(fm, Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), 0.008f), Matrix4x4.identity);
                }
                return;
            }
            if (!o.M.Head.Any) return;
            string hair = look.S("hair"), head = look.S("head"), face = look.S("face"), back = look.S("back");
            if (Volumes.Contains(hair) && head != "head_foulard")
            {
                var g = Hair(hair, Catalogue.Col("HAIR_COLORS", look.I("hair_color")), Covers(head));
                Material[] own = null;
                if (look.I("hair_mat") >= 2) own = new[] { m.Keep(Matiere.Dress(null, new Facon { Finish = look.I("hair_mat"), Color = Catalogue.Col("HAIR_COLORS", look.I("hair_color")), Ref = 1 })) };
                Hang(m, "Head", g, Cranium(o), own);
            }
            if (head != "" && !Tenues.Piece(head).ContainsKey("parts")) Hang(m, "Head", Headwear(head, Cloth(look, "head_color"), Radii[Mathf.Clamp(look.I("face_shape"), 0, 3)]), Hat(o, head, hair));
            if (face == "face_rondes" || face == "face_soleil" || face == "vip_lunettes") Hang(m, "Head", Glasses(o, face != "face_rondes", face == "vip_lunettes" ? Catalogue.Col("f0c95a") : Cloth(look, "face_color"), face == "vip_lunettes" ? "gold" : "gloss"), Matrix4x4.identity);
            else if (face == "face_etoile") Hang(m, "Head", StarGlasses(o, Cloth(look, "face_color")), Matrix4x4.identity);
            if (look.S("ear") == "ear_appareils") Hang(m, "Head", Hearing(o.M, Catalogue.Col("CLOTH_COLORS", look.I("chair_color"))), Matrix4x4.identity);
            if (back == "back_cape") Hang(m, Chest(m), Cape(o, Cloth(look, "back_color")), Matrix4x4.identity);
            else if (back != "") Hang(m, Chest(m), Back(back, Cloth(look, "back_color")), Spine(o));
        }

        /// Contours d'oreille colorés, avec leur fil jusqu'à l'oreille.
        static Forme Hearing(Mesure fm, Color col, float outExtra = 0)
        {
            var g = new Forme();
            var box = fm.Head;
            float side = box.Size.x * 0.5f + outExtra, y = fm.Eye.y, z = box.Center.z - 0.012f;
            for (int s = -1; s < 2; s += 2)
            {
                g.Tube("gloss", new[] { new Vector3((side + 0.004f) * s, y - 0.022f, z - 0.026f), new Vector3((side + 0.006f) * s, y + 0.006f, z - 0.026f), new Vector3((side + 0.006f) * s, y + 0.026f, z - 0.014f) }, new[] { 0.0085f, 0.0085f, 0.006f }, col, 10);
                g.Tube("gloss", new[] { new Vector3((side + 0.006f) * s, y + 0.026f, z - 0.014f), new Vector3((side + 0.012f) * s, y + 0.026f, z + 0.004f), new Vector3((side + 0.012f) * s, y - 0.006f, z + 0.01f) }, new[] { 0.0035f, 0.0025f, 0.0025f }, Light(col, 0.4f), 6);
                g.Ball("gloss", new Vector3((side + 0.008f) * s, y - 0.008f, z + 0.008f), Vector3.one * 0.006f, col, null, 8);
            }
            return g;
        }

        static string Chest(Corps m) => m.Bones.ContainsKey("UpperChest") ? "UpperChest" : m.Bones.ContainsKey("Chest") ? "Chest" : "Spine";

        /// Accroche des formes exprimées dans nos axes à un os, en gardant leur place au repos.
        static void Hang(Corps m, string bone, Forme g, Matrix4x4 at, Material[] own = null)
        {
            if (g.Empty) return;
            var (mesh, mats) = g.Build((m.To * m.RestG(m.Bones[bone])).Inverse.M * at);
            if (own != null) mats = Enumerable.Repeat(own[0], mats.Length).ToArray();
            m.Attach(m.Bones[bone], mesh, mats);
        }

        /// Accessoires importés, accrochés à un os et réglés par le joueur.
        public static void Gear(Corps m, List<object> list)
        {
            var o = m.Worn;
            if (o == null || list == null) return;
            foreach (var g in list.OfType<Obj>())
            {
                var place = g.S("bone", "Head");
                var bone = place == "Chest" ? Chest(m) : place;
                if (!m.Bones.ContainsKey(bone) || !(Penderie.Rigid(g.S("id")) is Penderie.Objet n)) continue;
                float wide = o.M.Head.Any ? o.M.Head.Size.x : 0.2f;
                var at = o.M.At[bone];
                switch (place)
                {
                    case "Head": at = new Vector3(o.M.Head.Center.x, o.Crown + wide * 0.2f, o.M.Head.Center.z); break;
                    case "Chest": at = new Vector3(0, o.M.At["LeftUpperArm"].y - wide * 0.6f, o.Back - wide * 0.4f); break;
                    case "Hips": at += new Vector3(-at.x, 0, wide * 0.7f); break;
                    case "LeftHand": case "RightHand": at += (at - (o.M.At.TryGetValue(place.Replace("Hand", "LowerArm"), out var e) ? e : at)).normalized * wide * 0.35f; break;
                }
                at += new Vector3((float)g.F("x"), (float)g.F("y"), (float)g.F("z"));
                var t = (m.To * m.RestG(m.Bones[bone])).Inverse * new Pos(at, Rot((float)g.F("rx"), (float)g.F("ry")), wide * 1.3f * (float)g.F("s", 1));
                foreach (var part in n.Parts) m.Attach(m.Bones[bone], part.mesh, part.mats, t * n.Center, false);
            }
        }

        /// La tête des anciens dessins est une boule de rayon 0,3 : on la ramène au crâne mesuré, coiffure comprise.
        public static Matrix4x4 Hat(Tenue o, string hat, string hair)
        {
            var head = o.M.Head;
            float wide = head.Size.x, crown = head.max.y;
            Boite box = new Boite(new Vector3(head.min.x, 0, head.min.z), new Vector3(head.max.x, 1, head.max.z)).Grow(0.006f);
            if (hat != "head_foulard")
            {
                if (Volumes.Contains(hair))
                {
                    box = box.Grow(wide * (hair == "hair_afro" ? 0.13f : 0.07f));
                    crown += wide * (Covers(hat) ? 0.06f : 0.14f);
                }
                else if (o.Hair.Any)
                {
                    box.Add(o.Hair.min);
                    box.Add(o.Hair.max);
                    crown = Mathf.Max(o.Crown, crown);
                }
            }
            float inner = hat switch { "head_bonnet" => 0.345f, "street_casquette" => 0.345f, "head_paille" => 0.31f, "head_casque" => 0.33f, "head_feuilles" => 0.32f, "head_fleurs" => 0.32f, "fete_givre" => 0.32f, "head_beret" => 0.33f, _ => 0.33f };
            float kx = box.Size.x * 0.5f / inner * 1.03f, kz = box.Size.z * 0.5f / inner * 1.03f;
            if (hat == "head_casque") kz = kx;
            else if (hat == "head_bonnet" || hat == "street_casquette") { kx *= 1.1f; kz *= 1.12f; } // une coiffure en épis est plus carrée qu'un bonnet
            float k = (kx + kz) * 0.5f;
            var at = new Vector3(box.Center.x, o.M.Eye.y + wide * 0.12f, box.Center.z);
            float top = hat switch { "head_bonnet" => 0.385f, "street_casquette" => 0.385f, "head_paille" => 0.37f, "head_casque" => 0.35f, "head_foulard" => 0.325f, "head_beret" => 0.33f, "fete_chapeau" => 0.3f, "vip_couronne" => 0.27f, _ => 0 };
            if (top > 0) at.y = crown + 0.012f - top * k; // le dessus du chapeau touche celui de la coiffure
            var s = new Vector3(kx, k, kz);
            return Matrix4x4.TRS(at - Vector3.Scale(Head, s), Quaternion.identity, s);
        }

        /// Repère du crâne : sphère de rayon 1 ramenée à la tête mesurée.
        static Matrix4x4 Cranium(Tenue o)
        {
            var box = o.M.Head;
            var r = new Vector3(box.Size.x * 0.5f, box.Size.x * 0.55f, box.Size.z * 0.5f);
            return Matrix4x4.TRS(new Vector3(box.Center.x, box.max.y - r.y, box.Center.z), Quaternion.identity, r);
        }

        static Matrix4x4 Spine(Tenue o)
        {
            float k = Vector3.Distance(o.M.At["LeftUpperArm"], o.M.At["RightUpperArm"]) / 0.3f;
            // Haut du dos au niveau des épaules, contre le vêtement mesuré.
            float deep = Mathf.Clamp((o.Front - o.Back) / 0.25f, k, 1.6f);
            return Matrix4x4.TRS(new Vector3(0, o.M.At["LeftUpperArm"].y - 0.9f * k, o.Back + 0.112f * deep), Quaternion.identity, new Vector3(k, k, deep));
        }

        /// Coiffures en volume, faites de boucles, de tresses ou de mèches, sur un crâne de rayon 1.
        static Forme Hair(string id, Color col, bool hat)
        {
            var g = new Forme();
            var lite = Light(col, 0.09f);
            if (id == "hair_boucles" || id == "hair_afro")
            {
                bool afro = id == "hair_afro";
                int many = afro ? 230 : 120;
                for (int i = 0; i < many; i++)
                {
                    // Répartition régulière sur la sphère, le visage et la nuque restent dégagés.
                    float y = 1 - 1.45f * (i + 0.5f) / many, a = i * 2.39996f, r = Mathf.Sqrt(1 - y * y);
                    var d = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                    if (d.z > 0.28f && d.y < 0.62f || d.z > -0.05f && d.y < 0 || hat && d.y > 0.35f) continue;
                    g.Ball("hair", d * (afro ? 1.24f : 1.05f), Vector3.one * ((afro ? 0.25f : 0.2f) + i * 7 % 5 * 0.012f), i % 3 != 0 ? col : lite, null, 9);
                    if (afro) g.Ball("hair", d, Vector3.one * 0.24f, col, null, 7);
                }
                return g;
            }
            if (id == "hair_crete")
            {
                for (int i = 0; i < 11 && !hat; i++)
                {
                    float deg = -34 + i * 15, a = deg * Mathf.Deg2Rad;
                    g.Ball("hair", new Vector3(0, Mathf.Cos(a), -Mathf.Sin(a)) * 1.12f, new Vector3(0.13f, 0.42f - Mathf.Abs(i - 3.5f) * 0.028f, 0.19f), i % 2 != 0 ? col : lite, Rot(-deg - 14), 10);
                }
                return g;
            }
            // Nattes plaquées d'avant en arrière, puis deux tresses devant les épaules.
            for (int row = -3; row < 4 && !hat; row++)
                for (int i = 0; i < 15; i++)
                {
                    float x = row * 0.27f, a = (-38 + i * 10.5f) * Mathf.Deg2Rad, w = Mathf.Sqrt(Mathf.Max(1 - x * x, 0.05f));
                    g.Ball("hair", new Vector3(x, Mathf.Cos(a) * w, -Mathf.Sin(a) * w) * 1.02f, new Vector3(0.115f, 0.1f, 0.13f), (i + row) % 2 != 0 ? col : lite, Rot(0, i % 2 != 0 ? 20 : -20), 7);
                }
            for (int s = -1; s < 2; s += 2)
            {
                for (int i = 0; i < 13; i++)
                    g.Ball("hair", new Vector3(s * (1.02f + 0.02f * i - 0.004f * i * i), -0.05f - i * 0.2f, -0.25f + 0.035f * i), new Vector3(0.17f - i * 0.005f, 0.15f, 0.17f - i * 0.005f), i % 2 != 0 ? col : lite, Rot(0, 0, i % 2 != 0 ? 18 : -18), 9);
                g.Ball("cloth", new Vector3(s * 0.62f, -2.6f, 0.2f), Vector3.one * 0.1f, Catalogue.Col("ff8f4f"), null, 8);
            }
            return g;
        }

        static Forme Headwear(string id, Color col, Vector3 r)
        {
            var g = new Forme();
            var dark = Dark(col, 0.16f);
            switch (id)
            {
                case "head_foulard":
                    g.Shell("cloth", Head + new Vector3(0, 0, -0.02f), r * 1.12f, col, 50, 122, 150, 0.05f);
                    g.Ring("cloth", Head + new Vector3(0, -0.015f, 0.13f), 0.262f, 0.032f, dark, Rot(8), 0, 2 * Mathf.PI, 32, 1.03f);
                    g.Ball("cloth", new Vector3(0, 0.97f, 0.03f), new Vector3(0.2f, 0.12f, 0.17f), col, null, 20);
                    g.Ball("cloth", new Vector3(0.05f, 0.86f, 0.11f), new Vector3(0.12f, 0.12f, 0.05f), dark, Rot(0, 0, 18));
                    break;
                case "head_bonnet":
                    g.Shell("cloth", Head + new Vector3(0, 0.05f, -0.01f), r * 1.15f, col, 62, 76, 88);
                    g.Ring("cloth", Head + new Vector3(0, 0.125f, -0.01f), 0.325f, 0.045f, dark, Rot(82), 0, 2 * Mathf.PI, 32, 0.95f);
                    g.Ball("cloth", Head + new Vector3(0, 0.42f, -0.02f), Vector3.one * 0.075f, Catalogue.Col("fffaf0"));
                    break;
                case "street_casquette":
                    g.Shell("cloth", Head + new Vector3(0, 0.05f, -0.01f), r * 1.15f, col, 66, 78, 88);
                    g.Ball("cloth", Head + new Vector3(0, 0.155f, 0.36f), new Vector3(0.25f, 0.022f, 0.24f), dark, Rot(9), 28);
                    g.Ball("cloth", Head + new Vector3(0, 0.395f, -0.01f), new Vector3(0.035f, 0.018f, 0.035f), dark);
                    g.Box("gloss", Head + new Vector3(0, 0.255f, 0.31f), new Vector3(0.15f, 0.075f, 0.03f), Catalogue.Col("fffaf0"), 0.012f, Rot(-34));
                    g.Ball("gloss", Head + new Vector3(0, 0.258f, 0.326f), new Vector3(0.05f, 0.026f, 0.014f), Catalogue.Col("e07b45"), Rot(-34));
                    break;
                case "head_paille":
                    g.At = Matrix4x4.TRS(Head + new Vector3(0, 0.15f, -0.02f), Rot(-9), Vector3.one);
                    g.Drum("cloth", Vector3.zero, 0.53f, 0.03f, Catalogue.Col("efc878"), null, 36);
                    g.Shell("cloth", Vector3.zero, new Vector3(0.31f, 0.235f, 0.31f), Catalogue.Col("e7ba64"), 88, 88, 88);
                    g.Ring("cloth", new Vector3(0, 0.055f, 0), 0.303f, 0.03f, col, Rot(90));
                    break;
                case "head_casque":
                    g.Ring("plastic", Head, 0.365f, 0.03f, col, null, 0.02f, Mathf.PI - 0.02f, 28, 1.02f);
                    for (int s = -1; s < 2; s += 2)
                    {
                        g.Drum("cloth", Head + new Vector3(0.3f * s, -0.03f, 0), 0.105f, 0.05f, dark, Rot(0, 0, -90 * s));
                        g.Drum("gloss", Head + new Vector3(0.345f * s, -0.03f, 0), 0.085f, 0.035f, col, Rot(0, 0, -90 * s));
                    }
                    break;
                case "head_beret":
                    // Posé un peu de côté, avec sa petite queue.
                    g.Ring("cloth", Head + new Vector3(0, 0.13f, -0.01f), 0.318f, 0.03f, dark, Rot(84), 0, 2 * Mathf.PI, 32, 0.95f);
                    g.Shell("cloth", Head + new Vector3(0, 0.04f, -0.01f), r * 1.1f, col, 66, 72, 84);
                    g.Ball("cloth", Head + new Vector3(0.07f, 0.25f, -0.03f), new Vector3(0.385f, 0.085f, 0.37f), col, Rot(-6, 0, -11), 26);
                    g.Tube("cloth", new[] { Head + new Vector3(0.05f, 0.32f, -0.03f), Head + new Vector3(0.045f, 0.375f, -0.03f) }, new[] { 0.016f, 0.012f }, dark, 8);
                    break;
                case "head_fleurs":
                    var hues = new[] { col, Catalogue.Col("fffaf0"), Light(col, 0.35f) };
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI / 7;
                        var at = Head + new Vector3(Mathf.Cos(a) * 0.335f, 0.17f + 0.012f * Mathf.Sin(a * 3), Mathf.Sin(a) * 0.325f);
                        var q = Rot(0, 90 - a * Mathf.Rad2Deg);
                        if (i % 2 != 0) { g.Ball("leaf", at, new Vector3(0.06f, 0.035f, 0.016f), Catalogue.Col("6fae5a"), q * Rot(20, 0, 20), 9); continue; }
                        for (int k = 0; k < 5; k++) { float b = k * Mathf.PI * 0.4f; g.Ball("leaf", at + q * new Vector3(Mathf.Cos(b) * 0.04f, Mathf.Sin(b) * 0.04f, 0.012f), new Vector3(0.03f, 0.03f, 0.014f), hues[i / 2 % 3], q, 8); }
                        g.Ball("leaf", at + q * new Vector3(0, 0, 0.026f), Vector3.one * 0.02f, Catalogue.Col("ffd34f"), null, 8);
                    }
                    break;
                case "vip_couronne":
                case "fete_givre":
                    bool ice = id == "fete_givre";
                    string shine = ice ? "gloss" : "gold";
                    Color main = Catalogue.Col(ice ? "cfeaff" : "f0c95a"), gem = Catalogue.Col(ice ? "ffffff" : "fff2cc");
                    g.Ring(shine, Head + new Vector3(0, 0.17f, 0), 0.325f, 0.024f, main, Rot(90), 0, 2 * Mathf.PI, 36, 0.97f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = Mathf.PI * 0.5f + i * Mathf.PI / 5, tall = i == 0 ? 0.13f : i % 2 == 0 ? 0.095f : 0.065f;
                        var at = Head + new Vector3(Mathf.Cos(a) * 0.325f, 0.18f, Mathf.Sin(a) * 0.315f);
                        g.Tube(shine, new[] { at, at + new Vector3(Mathf.Cos(a) * 0.015f, tall, Mathf.Sin(a) * 0.015f) }, new[] { 0.03f, ice ? 0.004f : 0.01f }, main, ice ? 6 : 10);
                        if (!ice) g.Ball("gold", at + new Vector3(Mathf.Cos(a) * 0.016f, tall + 0.012f, Mathf.Sin(a) * 0.016f), Vector3.one * 0.02f, gem, null, 9);
                        else g.Ball("gloss", at + new Vector3(Mathf.Cos(a) * 0.025f, 0, Mathf.Sin(a) * 0.025f), Vector3.one * 0.014f, gem, null, 7);
                    }
                    break;
                case "fete_chapeau":
                    g.At = Matrix4x4.TRS(Head + new Vector3(0.04f, 0.27f, 0), Rot(-4, 0, -9), Vector3.one);
                    g.Drum("cloth", Vector3.zero, 0.17f, 0.36f, col, null, 28, 0.012f);
                    for (int i = 0; i < 3; i++) g.Ring("cloth", new Vector3(0, 0.05f + i * 0.095f, 0), 0.152f - i * 0.044f, 0.012f, Catalogue.Col("fffaf0"), Rot(90), 0, 2 * Mathf.PI, 24);
                    for (int i = 0; i < 9; i++) { float a = i * 2 * Mathf.PI / 9; g.Ball("cloth", new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * 0.04f + Vector3.up * 0.355f, Vector3.one * 0.028f, i % 2 == 0 ? Catalogue.Col("ffd34f") : Catalogue.Col("fffaf0"), null, 7); }
                    g.At = Matrix4x4.identity;
                    break;
                case "head_feuilles":
                    for (int i = 0; i < 18; i++)
                    {
                        float a = i * Mathf.PI / 9;
                        g.Ball("leaf", Head + new Vector3(Mathf.Cos(a) * 0.33f, 0.16f + 0.02f * Mathf.Sin(a * 3), Mathf.Sin(a) * 0.32f), new Vector3(0.05f, 0.085f, 0.02f), Catalogue.Col(i % 2 != 0 ? "6fae5a" : "4f8f45"), Rot(0, 90 - a * Mathf.Rad2Deg) * Rot(24, 0, i % 2 != 0 ? 26 : -26), 9);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Mathf.PI * 0.5f + (i - 2) * 0.5f;
                        g.Ball("gloss", Head + new Vector3(Mathf.Cos(a) * 0.36f, 0.165f, Mathf.Sin(a) * 0.35f), Vector3.one * 0.028f, Catalogue.Col("ff8f4f"), null, 8);
                    }
                    break;
            }
            return g;
        }

        static Forme Back(string id, Color col)
        {
            var g = new Forme();
            if (id == "vip_ailes") col = Catalogue.Col("f2cd66");
            var dark = Dark(col, 0.18f);
            if (id == "back_papillon" || id == "vip_ailes")
            {
                bool gold = id == "vip_ailes";
                string mat = gold ? "gold" : "leaf";
                g.Ball(gold ? "gold" : "cloth", new Vector3(0, 0.84f, -0.15f), new Vector3(0.028f, 0.15f, 0.03f), dark, null, 12);
                for (int s = -1; s < 2; s += 2)
                {
                    if (gold)
                    {
                        // Trois rangs de plumes, de la plus longue à la plus courte.
                        for (int i = 0; i < 7; i++)
                        {
                            float a = 62 - i * 17, k = 1 - i * 0.075f;
                            var q = Rot(0, 16 * s, a * s);
                            var root = new Vector3(0.05f * s, 0.9f - i * 0.028f, -0.16f);
                            g.Ball(mat, root + q * new Vector3(0.24f * k * s, 0, 0), new Vector3(0.25f * k, 0.052f, 0.012f), i % 2 == 0 ? col : Light(col, 0.3f), q, 12);
                        }
                        continue;
                    }
                    void Wing(Vector3 at, Vector3 r, float tilt, Color c)
                    {
                        var q = Rot(0, 18 * s, tilt * s);
                        g.Ball(mat, at, r, dark, q, 18);
                        g.Ball(mat, at + q * new Vector3(0.012f * s, 0, -0.008f), Vector3.Scale(r, new Vector3(0.84f, 0.82f, 1)), c, q, 18);
                        g.Ball(mat, at + q * new Vector3(r.x * 0.35f * s, r.y * 0.15f, -0.017f), Vector3.Scale(r, new Vector3(0.3f, 0.34f, 0.9f)), Light(c, 0.55f), q, 12);
                    }
                    Wing(new Vector3(0.27f * s, 1.02f, -0.2f), new Vector3(0.25f, 0.18f, 0.016f), 36, col);
                    Wing(new Vector3(0.21f * s, 0.7f, -0.19f), new Vector3(0.18f, 0.14f, 0.016f), -34, Light(col, 0.18f));
                }
                return g;
            }
            if (id == "back_sac")
            {
                g.Box("cloth", new Vector3(0, 0.74f, -0.19f), new Vector3(0.29f, 0.32f, 0.15f), col, 0.06f);
                g.Box("cloth", new Vector3(0, 0.68f, -0.275f), new Vector3(0.2f, 0.14f, 0.05f), dark, 0.024f);
                g.Ring("cloth", new Vector3(0, 0.91f, -0.17f), 0.04f, 0.012f, dark, null, 0, Mathf.PI);
            }
            for (int s = -1; s < 2; s += 2)
                if (id == "back_sac")
                    g.Tube("cloth", new[] { new Vector3(0.1f * s, 0.9f, -0.12f), new Vector3(0.115f * s, 0.935f, 0), new Vector3(0.11f * s, 0.86f, 0.125f), new Vector3(0.12f * s, 0.68f, 0.12f), new Vector3(0.14f * s, 0.6f, -0.08f) }, new[] { 0.02f, 0.02f, 0.02f, 0.018f, 0.016f }, dark, 8);
                else if (id == "back_ailes")
                {
                    g.Ball("leaf", new Vector3(0.3f * s, 0.98f, -0.2f), new Vector3(0.27f, 0.12f, 0.022f), col, Rot(0, 18 * s, 32 * s), 16);
                    g.Ball("leaf", new Vector3(0.23f * s, 0.7f, -0.19f), new Vector3(0.2f, 0.095f, 0.02f), dark, Rot(0, 18 * s, -28 * s), 16);
                    g.Tube("leaf", new[] { new Vector3(0.05f * s, 0.84f, -0.15f), new Vector3(0.46f * s, 1.09f, -0.26f) }, new[] { 0.014f, 0.005f }, Light(col, 0.25f), 6);
                    g.Tube("leaf", new[] { new Vector3(0.05f * s, 0.8f, -0.15f), new Vector3(0.38f * s, 0.61f, -0.23f) }, new[] { 0.012f, 0.004f }, Light(col, 0.2f), 6);
                }
            return g;
        }

        /// Cape taillée pour les épaules et le dos de l'avatar, vêtements compris.
        static Forme Cape(Tenue o, Color col)
        {
            var g = new Forme();
            float wide = Vector3.Distance(o.M.At["LeftUpperArm"], o.M.At["RightUpperArm"]), top = o.M.At["LeftUpperArm"].y + wide * 0.2f, tall = top - (o.M.At["Hips"].y - wide * 0.7f);
            var pts = new Vector3[8];
            var rad = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                float k = i / 7f;
                pts[i] = new Vector3(0, top - k * tall, o.Back - 0.022f - 0.09f * Mathf.Pow(k, 1.3f) + 0.05f * Mathf.Pow(1 - k, 6));
                rad[i] = new Vector2(wide * Mathf.Lerp(0.36f, 0.78f, Mathf.Pow(k, 0.7f)), 0.012f + 0.012f * k);
            }
            g.Tube("cloth", pts, rad, col, 26);
            // Deux pans passent sur les épaules et se rejoignent sur l'attache.
            for (int s = -1; s < 2; s += 2)
                g.Tube("cloth", new[] { new Vector3(wide * 0.3f * s, top - 0.01f, o.Back + 0.005f), new Vector3(wide * 0.34f * s, top + 0.012f, (o.Back + o.Front) * 0.5f), new Vector3(wide * 0.2f * s, top - 0.045f, o.Front + 0.004f), new Vector3(0, top - 0.085f, o.Front + 0.014f) }, new[] { 0.02f, 0.02f, 0.014f, 0.009f }, Dark(col, 0.12f), 10);
            g.Ball("gold", new Vector3(0, top - 0.085f, o.Front + 0.02f), new Vector3(0.016f, 0.016f, 0.008f), Catalogue.Col("ffc44d"), null, 12);
            return g;
        }

        /// Lunettes de fête : deux étoiles à cinq branches.
        static Forme StarGlasses(Tenue o, Color col)
        {
            var g = new Forme();
            var eye = o.M.Eye;
            float r = o.M.Head.Size.x * 0.175f, z = o.M.Brow + 0.012f, side = o.M.Head.Size.x * 0.5f;
            for (int s = -1; s < 2; s += 2)
            {
                g.At = Matrix4x4.TRS(new Vector3(eye.x * s * 1.04f, eye.y, z), Rot(4, 12 * s), Vector3.one);
                var pts = new Vector3[11];
                for (int i = 0; i < 11; i++) { float a = Mathf.PI * 0.5f + i * Mathf.PI / 5, k = r * (i % 2 == 0 ? 1.12f : 0.62f); pts[i] = new Vector3(Mathf.Cos(a) * k, Mathf.Sin(a) * k, 0); }
                for (int i = 0; i < 10; i++) g.Tube("gloss", new[] { pts[i], pts[i + 1] }, new[] { 0.0028f, 0.0028f }, col, 6);
                g.At = Matrix4x4.identity;
                g.Tube("gloss", new[] { new Vector3((eye.x * 1.04f + r * 0.95f) * s, eye.y + r * 0.35f, z - 0.004f), new Vector3(side * 1.02f * s, eye.y + r * 0.2f, z - 0.035f), new Vector3(side * 1.02f * s, eye.y + r * 0.12f, z - 0.1f) }, new[] { 0.002f, 0.002f, 0.0016f }, col, 6);
            }
            float x = eye.x * 1.04f - r * 0.95f;
            g.Tube("gloss", new[] { new Vector3(-x, eye.y + r * 0.3f, z + 0.002f), new Vector3(x, eye.y + r * 0.3f, z + 0.002f) }, new[] { 0.002f, 0.002f }, col, 6);
            return g;
        }

        static Forme Glasses(Tenue o, bool dark, Color col, string frame = "gloss")
        {
            var g = new Forme();
            var eye = o.M.Eye;
            float r = o.M.Head.Size.x * 0.155f, z = o.M.Brow + 0.012f, side = o.M.Head.Size.x * 0.5f;
            for (int s = -1; s < 2; s += 2)
            {
                g.At = Matrix4x4.TRS(new Vector3(eye.x * s * 1.04f, eye.y, z), Rot(4, 12 * s), Vector3.one);
                if (dark)
                {
                    g.Box("gloss", Vector3.zero, new Vector3(r * 2.05f, r * 1.6f, 0.004f), Dark(col, frame == "gold" ? 0.7f : 0.25f), 0.0018f);
                    g.Ring(frame, Vector3.zero, r * 0.98f, 0.0022f, col, null, 0, 2 * Mathf.PI, 28, 0.8f);
                }
                else g.Ring("gloss", Vector3.zero, r, 0.0021f, col, null, 0, 2 * Mathf.PI, 32);
                g.At = Matrix4x4.identity;
                g.Tube("gloss", new[] { new Vector3((eye.x * 1.04f + r * 0.97f) * s, eye.y + r * 0.2f, z - 0.004f), new Vector3(side * 1.02f * s, eye.y + r * 0.2f, z - 0.035f), new Vector3(side * 1.02f * s, eye.y + r * 0.12f, z - 0.1f) }, new[] { 0.002f, 0.002f, 0.0016f }, col, 6);
            }
            float x = eye.x * 1.04f - r * 0.97f;
            g.Tube("gloss", new[] { new Vector3(-x, eye.y + r * 0.1f, z + 0.002f), new Vector3(x, eye.y + r * 0.1f, z + 0.002f) }, new[] { 0.002f, 0.002f }, col, 6);
            return g;
        }
    }
}
