using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Meubles dessinés sur place, sans fichier : créations de YAM World pour les terrains, les fêtes et le YVIP.
    /// Repère du meuble : centre au sol, y vers le haut, l'avant vers +z.
    public static class MeublesYam
    {
        static readonly Dictionary<string, Action<Forme>> Shapes = new Dictionary<string, Action<Forme>>
        {
            ["barriere"] = Fence, ["palmier"] = Palm, ["tapis_rond"] = g => Rug(g, "e8927c", "fff4e4", "7d4a9c"), ["paravent"] = Screen_, ["table_fete"] = g => { Table(g, "fff4e4", "ff9a5c"); Drinks(g); },
            ["coque"] = Shell, ["banquette"] = Bench, ["bassin"] = Pool, ["cuisine"] = Kitchen, ["piano"] = Piano,
            ["vip_tapis"] = g => Rug(g, "e2b95a", "fff2cc", "b8862d"), ["vip_lampe"] = Lamp, ["vip_statue"] = Statue, ["vip_trone"] = Throne,
            ["fete_lanterne"] = Lantern, ["fete_arche"] = Arch, ["fete_parasol"] = Parasol, ["fete_courge"] = Pumpkin, ["fete_etoiles"] = Stars, ["fete_douceurs"] = g => { Table(g, "d8f0ea", "3fae9a"); Sweets(g); }, ["fete_gateau"] = Cake,
        };

        /// Hauteur et teinte de la lumière des meubles qui éclairent.
        public static readonly Dictionary<string, (float y, string col)> Lights = new Dictionary<string, (float, string)> { ["vip_lampe"] = (1.4f, "ffdf9a"), ["fete_lanterne"] = (0.55f, "cfeaff"), ["fete_courge"] = (0.4f, "ffb35c"), ["fete_etoiles"] = (1.1f, "ffdf9a") };

        public static IEnumerable<string> All => Shapes.Keys;
        public static bool Has(string item) => Shapes.ContainsKey(item);

        public static List<Formes.Modele> Make(string item)
        {
            var g = new Forme();
            Shapes[item](g);
            var (mesh, mats) = g.Build();
            mesh.name = item;
            mesh.UploadMeshData(true);
            var ids = mats.Select(m => m.name).ToArray();
            return new List<Formes.Modele> { new Formes.Modele { Name = item, Mesh = mesh, Ids = ids, Solid = mats, See = ids.Select(i => Materiaux.Get(i, true)).ToArray() } };
        }

        static Color C(string hex) => Catalogue.Col(hex);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion R(float x = 0, float y = 0, float z = 0) => Quaternion.Euler(x, y, z);

        static void Flower(Forme g, Vector3 at, float r, string col, float yaw = 0)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f;
                g.Ball("leaf", at + R(0, yaw) * V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0), Vector3.one * r * 0.72f, C(col), null, 7);
            }
            g.Ball("leaf", at + R(0, yaw) * V(0, 0, r * 0.6f), Vector3.one * r * 0.6f, C("ffd34f"), null, 7);
        }

        /// Petite igname souriante, la mascotte du potager.
        static void Yam_(Forme g, string mat, string col, Vector3 at, float k)
        {
            g.Ball(mat, at, V(0.2f, 0.28f, 0.18f) * k, C(col), R(0, 0, -10), 18);
            g.Ball(mat, at + V(0.05f, 0.2f, 0) * k, V(0.13f, 0.14f, 0.12f) * k, C(col), null, 14);
            for (int s = -1; s < 2; s += 2) g.Ball("leaf", at + V(0.06f + 0.07f * s, 0.37f, 0) * k, V(0.09f, 0.03f, 0.05f) * k, C("6fae5a"), R(0, 0, 28 * s), 9);
            for (int s = -1; s < 2; s += 2) g.Ball("gloss", at + V(0.03f + 0.065f * s, 0.12f, 0.155f) * k, V(0.018f, 0.026f, 0.014f) * k, C("2b1633"), null, 8);
            g.Ring("gloss", at + V(0.03f, 0.06f, 0.165f) * k, 0.045f * k, 0.008f * k, C("2b1633"), null, Mathf.PI * 1.15f, Mathf.PI * 1.85f, 10);
        }

        static void Fence(Forme g)
        {
            for (int i = 0; i < 4; i++) g.Box("wood", V(-0.375f + i * 0.25f, 0.3f, 0), V(0.13f, 0.6f, 0.05f), C(i % 2 == 0 ? "f6e2c4" : "efd6b2"), 0.025f);
            foreach (float y in new[] { 0.17f, 0.43f }) g.Box("wood", V(0, y, -0.04f), V(1, 0.07f, 0.04f), C("d9b98f"), 0.015f);
            Flower(g, V(-0.25f, 0.45f, 0.05f), 0.05f, "f28ab0");
            Flower(g, V(0.27f, 0.3f, 0.05f), 0.045f, "ffb35c");
            Flower(g, V(0.02f, 0.52f, 0.05f), 0.04f, "b99be0");
        }

        static void Palm(Forme g)
        {
            g.Drum("stone", V(0, 0, 0), 0.24f, 0.32f, C("e8927c"), null, 24, 0.3f);
            g.Drum("rubber", V(0, 0.3f, 0), 0.26f, 0.03f, C("6b4633"), null, 24);
            var pts = new[] { V(0, 0.3f, 0), V(0.04f, 0.75f, 0), V(0.02f, 1.2f, 0.02f), V(-0.03f, 1.6f, 0) };
            g.Tube("wood", pts, new[] { 0.075f, 0.065f, 0.055f, 0.05f }, C("b98a5c"), 10);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2 * Mathf.PI / 9, up = i % 3 * 0.1f;
                var d = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                var top = V(-0.03f, 1.62f, 0);
                g.Tube("leaf", new[] { top, top + d * 0.2f + Vector3.up * (0.14f + up), top + d * 0.4f + Vector3.up * (0.1f + up), top + d * 0.54f + Vector3.up * (up - 0.12f) }, new[] { new Vector2(0.03f, 0.02f), new Vector2(0.075f, 0.016f), new Vector2(0.06f, 0.014f), new Vector2(0.008f, 0.006f) }, C(i % 2 == 0 ? "6fae5a" : "5a9a4c"), 8);
            }
            for (int i = 0; i < 3; i++) g.Ball("gloss", V(-0.03f + 0.07f * Mathf.Cos(i * 2.1f), 1.55f, 0.07f * Mathf.Sin(i * 2.1f)), Vector3.one * 0.05f, C("ff9a5c"), null, 9);
        }

        static void Rug(Forme g, string a, string b, string c)
        {
            float y = 0;
            foreach (var (r, col) in new[] { (0.97f, a), (0.82f, b), (0.72f, a), (0.4f, b), (0.33f, c) }) { g.Drum("sofa", V(0, 0, 0), r, 0.018f + y, C(col), null, 44); y += 0.003f; }
            for (int i = 0; i < 12; i++) { float t = i * Mathf.PI / 6; g.Ball("sofa", V(Mathf.Cos(t) * 0.56f, 0.026f, Mathf.Sin(t) * 0.56f), V(0.075f, 0.006f, 0.045f), C(b), R(0, -t * Mathf.Rad2Deg), 8); }
        }

        static void Screen_(Forme g)
        {
            var cols = new[] { "9ed8c6", "fff4e4", "f6c3a0", "bfa2d2" };
            for (int i = 0; i < 4; i++)
            {
                float yaw = i % 2 == 0 ? 20 : -20, x = -0.69f + i * 0.46f;
                g.Box("wood", V(x, 0.8f, 0), V(0.47f, 1.5f, 0.045f), C("b98a5c"), 0.02f, R(0, yaw));
                g.Box("cloth", V(x, 0.82f, 0), V(0.38f, 1.32f, 0.06f), C(cols[i]), 0.02f, R(0, yaw));
                var q = R(0, yaw);
                foreach (float s in new[] { -1f, 1f }) g.Ball("leaf", V(x, 0.55f, 0) + q * V(0.05f * s, 0.18f, 0.034f), V(0.05f, 0.15f, 0.006f), C("6fae5a"), q * R(0, 0, -26 * s), 9);
                g.Ball("leaf", V(x, 0.9f, 0) + q * V(0, 0.06f, 0.034f), V(0.07f, 0.07f, 0.008f), C("ff9a5c"), q, 10);
            }
        }

        static void Table(Forme g, string cloth, string edge)
        {
            g.Box("cloth", V(0, 0.36f, 0), V(1.72f, 0.7f, 0.72f), C(cloth), 0.05f);
            g.Box("wood", V(0, 0.72f, 0), V(1.8f, 0.05f, 0.8f), C("d9a066"), 0.02f);
            g.Box("cloth", V(0, 0.752f, 0), V(1.5f, 0.012f, 0.46f), C(edge), 0.005f);
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 9; i++) g.Ball("cloth", V(-0.76f + i * 0.19f, 0.66f, 0.37f * s), V(0.095f, 0.06f, 0.012f), C(edge), null, 9);
        }

        static void Drinks(Forme g)
        {
            g.Drum("glass", V(-0.45f, 0.76f, 0), 0.12f, 0.24f, new Color(1, 0.72f, 0.4f, 0.75f), null, 20, 0.14f);
            g.Ball("gloss", V(-0.45f, 1, 0.02f), V(0.07f, 0.012f, 0.07f), C("ffd34f"), null, 10);
            for (int i = 0; i < 4; i++) g.Drum("glass", V(-0.12f + i % 2 * 0.14f, 0.76f, -0.1f + i / 2 * 0.2f), 0.035f, 0.1f, new Color(1, 0.8f, 0.5f, 0.75f), null, 12, 0.045f);
            g.Drum("gloss", V(0.45f, 0.76f, 0), 0.17f, 0.02f, C("ffffff"));
            for (int i = 0; i < 7; i++) { float a = i * Mathf.PI / 3; g.Ball("cloth", V(0.45f, 0.81f + (i == 6 ? 0.05f : 0), 0) + (i == 6 ? Vector3.zero : V(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.09f), Vector3.one * 0.045f, C(i % 2 == 0 ? "e8927c" : "bfa2d2"), null, 9); }
        }

        static void Sweets(Forme g)
        {
            for (int p = 0; p < 3; p++)
            {
                var at = V(-0.5f + p * 0.5f, 0.76f, 0);
                g.Drum("gold", at, 0.05f, 0.09f, C("e6c067"), null, 14);
                g.Drum("gloss", at + V(0, 0.09f, 0), 0.19f, 0.02f, C("fff8ea"), null, 28);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    var d = at + V(Mathf.Cos(a) * 0.12f, 0.135f, Mathf.Sin(a) * 0.12f);
                    if (p == 1) g.Ball("cloth", d, V(0.04f, 0.035f, 0.04f), C(i % 2 == 0 ? "c98f4e" : "e9b872"), null, 8);
                    else g.Box("cloth", d, V(0.065f, 0.045f, 0.045f), C(p == 0 ? "f0cf8a" : "b7d99a"), 0.012f, R(0, -a * Mathf.Rad2Deg + 45));
                }
                g.Ball("leaf", at + V(0, 0.16f, 0), V(0.05f, 0.04f, 0.05f), C(p == 1 ? "b7d99a" : "e8927c"), null, 9);
            }
        }

        static void Shell(Forme g)
        {
            g.Drum("metal", V(0, 0, 0), 0.24f, 0.03f, C("d7d9e0"), null, 28);
            g.Drum("metal", V(0, 0.02f, 0), 0.035f, 0.18f, C("d7d9e0"), null, 14);
            g.Ball("plastic", V(0, 0.28f, 0.02f), V(0.4f, 0.12f, 0.37f), C("3d8f88"), null, 22);
            for (int i = -3; i < 4; i++) g.Ball("plastic", V(i * 0.105f, 0.62f - Mathf.Abs(i) * 0.05f, -0.26f + Mathf.Abs(i) * 0.03f), V(0.075f, 0.36f - Mathf.Abs(i) * 0.03f, 0.05f), C(i % 2 == 0 ? "3d8f88" : "4fa79f"), R(-9, 0, -i * 8), 14);
            g.Ball("sofa", V(0, 0.32f, 0.04f), V(0.31f, 0.065f, 0.28f), C("fff4e4"), null, 18);
        }

        static void Bench(Forme g)
        {
            g.Box("wood", V(0, 0.09f, -0.03f), V(2.8f, 0.1f, 0.72f), C("9a6b45"), 0.03f);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.92f + i * 0.92f;
                g.Box("sofa", V(x, 0.25f, 0.03f), V(0.9f, 0.23f, 0.72f), C("bfa2d2"), 0.08f);
                g.Box("sofa", V(x, 0.58f, -0.29f), V(0.88f, 0.52f, 0.2f), C("b094c6"), 0.09f, R(-7));
            }
            foreach (float s in new[] { -1f, 1f }) g.Box("cloth", V(1.12f * s, 0.5f, -0.12f), V(0.3f, 0.3f, 0.12f), C(s > 0 ? "ffb35c" : "9ed8c6"), 0.055f, R(-18, 0, 8 * s));
        }

        static void Pool(Forme g)
        {
            g.Drum("stone", V(0, 0, 0), 0.47f, 0.2f, C("dcd8cf"), null, 32, 0.45f);
            g.Drum("water", V(0, 0.14f, 0), 0.39f, 0.075f, C("7fd0e6"), null, 32);
            g.Ring("stone", V(0, 0.21f, 0), 0.42f, 0.045f, C("efebe2"), R(90));
            for (int i = 0; i < 3; i++)
            {
                float a = 0.6f + i * 2.1f;
                g.Ball("leaf", V(Mathf.Cos(a) * 0.23f, 0.225f, Mathf.Sin(a) * 0.23f), V(0.085f, 0.008f, 0.085f), C("6fae5a"), null, 12);
                if (i != 1) Flower(g, V(Mathf.Cos(a) * 0.23f, 0.26f, Mathf.Sin(a) * 0.23f), 0.028f, "f28ab0");
            }
            g.Ball("stone", V(0.02f, 0.25f, 0), V(0.09f, 0.07f, 0.08f), C("b9b3a6"), null, 10);
        }

        static void Kitchen(Forme g)
        {
            g.Box("plastic", V(0, 0.42f, -0.1f), V(2.86f, 0.84f, 0.62f), C("9ed8c6"), 0.03f);
            g.Box("stone", V(0, 0.87f, -0.08f), V(2.94f, 0.07f, 0.7f), C("fff8ea"), 0.02f);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.07f + i * 0.71f;
                if (i == 2) continue;
                g.Box("plastic", V(x, 0.42f, 0.215f), V(0.63f, 0.68f, 0.03f), C("b9e6d8"), 0.012f);
                g.Box("metal", V(x, 0.7f, 0.24f), V(0.2f, 0.025f, 0.025f), C("d7d9e0"), 0.01f);
            }
            g.Box("gloss", V(0.35f, 0.42f, 0.215f), V(0.63f, 0.68f, 0.035f), C("3b3550"), 0.015f);
            g.Box("glass", V(0.35f, 0.38f, 0.24f), V(0.48f, 0.34f, 0.01f), new Color(1, 0.75f, 0.45f, 0.7f), 0.004f);
            for (int i = 0; i < 4; i++) g.Drum("rubber", V(0.35f + (i % 2 - 0.5f) * 0.3f, 0.9f, -0.08f + (i / 2 - 0.5f) * 0.28f), 0.1f, 0.015f, C("3b3550"), null, 20);
            g.Drum("gloss", V(0.2f, 0.915f, -0.22f), 0.1f, 0.13f, C("ff9a5c"), null, 20);
            g.Ball("gloss", V(0.2f, 1.06f, -0.22f), V(0.1f, 0.03f, 0.1f), C("ffb98a"), null, 14);
            g.Box("metal", V(-0.6f, 0.9f, -0.06f), V(0.5f, 0.02f, 0.38f), C("c3c7d0"), 0.008f);
            g.Tube("metal", new[] { V(-0.6f, 0.9f, -0.3f), V(-0.6f, 1.15f, -0.3f), V(-0.6f, 1.2f, -0.22f), V(-0.6f, 1.12f, -0.12f) }, new[] { 0.02f, 0.02f, 0.02f, 0.018f }, C("d7d9e0"), 10);
            g.Drum("wood", V(1.12f, 0.9f, -0.08f), 0.18f, 0.025f, C("c98f4e"));
            Yam_(g, "cloth", "d98a5c", V(1.12f, 1.02f, -0.08f), 0.45f);
        }

        static void Piano(Forme g)
        {
            g.Box("wood", V(0, 0.62f, -0.2f), V(1.72f, 1.2f, 0.42f), C("8a5a3c"), 0.05f);
            g.Box("wood", V(0, 0.58f, 0.12f), V(1.72f, 0.1f, 0.4f), C("9a6b45"), 0.03f);
            foreach (float s in new[] { -1f, 1f }) g.Box("wood", V(0.8f * s, 0.29f, 0.24f), V(0.09f, 0.56f, 0.09f), C("8a5a3c"), 0.03f);
            g.Box("gloss", V(0, 0.64f, 0.17f), V(1.5f, 0.03f, 0.26f), C("fffaf0"), 0.008f);
            for (int i = 0; i < 20; i++) if (i % 7 != 2 && i % 7 != 6) g.Box("gloss", V(-0.68f + i * 0.072f, 0.665f, 0.11f), V(0.036f, 0.03f, 0.14f), C("2b1633"), 0.008f);
            g.Box("cloth", V(0, 0.95f, 0.025f), V(0.5f, 0.32f, 0.02f), C("fff4e4"), 0.008f, R(-12));
            for (int i = 0; i < 3; i++) g.Ball("gloss", V(-0.13f + i * 0.13f, 0.93f + i % 2 * 0.06f, 0.045f), V(0.022f, 0.016f, 0.008f), C("7d4a9c"), null, 7);
            g.Box("cloth", V(0, 1.225f, -0.2f), V(0.8f, 0.015f, 0.34f), C("ff9a5c"), 0.006f);
            Yam_(g, "cloth", "d98a5c", V(-0.6f, 1.36f, -0.2f), 0.5f);
            for (int i = 0; i < 3; i++) Flower(g, V(0.5f + i * 0.12f, 1.36f + i % 2 * 0.05f, -0.18f), 0.045f, new[] { "f28ab0", "ffb35c", "b99be0" }[i]);
        }

        static void Lamp(Forme g)
        {
            g.Drum("gold", V(0, 0, 0), 0.22f, 0.05f, C("e6c067"));
            g.Tube("gold", new[] { V(0, 0.04f, 0), V(0.05f, 0.45f, 0), V(-0.04f, 0.85f, 0), V(0, 1.2f, 0) }, new[] { 0.035f, 0.026f, 0.026f, 0.03f }, C("f0cf7a"), 12);
            for (int i = 0; i < 4; i++) g.Ball("gold", V((i % 2 * 2 - 1) * 0.08f, 0.35f + i * 0.2f, 0), V(0.08f, 0.018f, 0.04f), C("f6dc96"), R(0, 0, (i % 2 * 2 - 1) * 32), 10);
            g.Drum("glow:ffe3a6", V(0, 1.22f, 0), 0.25f, 0.3f, C("ffe9bd"), null, 28, 0.15f);
            g.Ring("gold", V(0, 1.225f, 0), 0.25f, 0.016f, C("e6c067"), R(90));
            g.Ring("gold", V(0, 1.515f, 0), 0.15f, 0.014f, C("e6c067"), R(90));
        }

        static void Statue(Forme g)
        {
            g.Drum("stone", V(0, 0, 0), 0.4f, 0.12f, C("fbf3df"));
            g.Drum("stone", V(0, 0.11f, 0), 0.28f, 0.4f, C("f4e6c4"), null, 28, 0.25f);
            g.Drum("gold", V(0, 0.5f, 0), 0.31f, 0.05f, C("e6c067"));
            Yam_(g, "gold", "f6cf6a", V(0, 0.88f, 0), 1.25f);
            g.Ball("gold", V(0, 0.31f, 0.255f), V(0.09f, 0.06f, 0.02f), C("e6c067"), null, 14);
        }

        static void Throne(Forme g)
        {
            g.Box("gold", V(0, 0.17f, 0), V(0.82f, 0.26f, 0.76f), C("e2b95a"), 0.06f);
            g.Box("sofa", V(0, 0.36f, 0.04f), V(0.66f, 0.13f, 0.62f), C("fff2cc"), 0.055f);
            g.Box("gold", V(0, 0.82f, -0.31f), V(0.8f, 1.1f, 0.13f), C("e2b95a"), 0.06f, R(-5));
            g.Box("sofa", V(0, 0.8f, -0.235f), V(0.58f, 0.78f, 0.08f), C("fff2cc"), 0.038f, R(-5));
            for (int i = -2; i < 3; i++) g.Ball("gold", V(i * 0.17f, 1.4f - Mathf.Abs(i) * 0.05f, -0.36f), V(0.055f, 0.12f - Mathf.Abs(i) * 0.015f, 0.05f), C("f6dc96"), null, 12);
            foreach (float s in new[] { -1f, 1f })
            {
                g.Tube("gold", new[] { V(0.38f * s, 0.32f, 0.3f), V(0.39f * s, 0.6f, 0.28f), V(0.39f * s, 0.62f, -0.25f) }, new[] { 0.045f, 0.05f, 0.045f }, C("f0cf7a"), 12);
                g.Ball("gold", V(0.39f * s, 0.62f, 0.31f), Vector3.one * 0.07f, C("f6dc96"), null, 14);
                foreach (float z in new[] { -0.3f, 0.3f }) g.Ball("gold", V(0.33f * s, 0.035f, z), V(0.06f, 0.035f, 0.06f), C("c98f2a"), null, 10);
            }
        }

        static void Lantern(Forme g)
        {
            g.Drum("cloth", V(0, 0, 0), 0.42f, 0.05f, C("f4faff"), null, 24, 0.36f);
            g.Box("metal", V(0, 0.12f, 0), V(0.46f, 0.1f, 0.46f), C("8fb8d6"), 0.03f);
            g.Box("glass", V(0, 0.5f, 0), V(0.36f, 0.66f, 0.36f), new Color(0.86f, 0.95f, 1, 0.45f), 0.02f);
            foreach (float x in new[] { -0.19f, 0.19f }) foreach (float z in new[] { -0.19f, 0.19f }) g.Tube("metal", new[] { V(x, 0.15f, z), V(x, 0.85f, z) }, new[] { 0.02f, 0.02f }, C("8fb8d6"), 8);
            g.Drum("metal", V(0, 0.84f, 0), 0.32f, 0.2f, C("8fb8d6"), R(0, 45), 4, 0.08f);
            g.Ring("metal", V(0, 1.12f, 0), 0.08f, 0.018f, C("8fb8d6"));
            g.Drum("cloth", V(0, 0.17f, 0), 0.075f, 0.26f, C("fff8ea"), null, 16);
            g.Ball("glow:fff0c0", V(0, 0.5f, 0), V(0.03f, 0.065f, 0.03f), C("fff0c0"), null, 10);
            for (int i = 0; i < 6; i++) { float a = i * 1.05f; g.Ball("cloth", V(Mathf.Cos(a) * 0.3f, 0.06f, Mathf.Sin(a) * 0.3f), Vector3.one * (0.05f + i % 3 * 0.012f), C("ffffff"), null, 9); }
        }

        static void Arch(Forme g)
        {
            var pts = new Vector3[15];
            var rad = new float[15];
            for (int i = 0; i < 15; i++) { float a = Mathf.PI * i / 14; pts[i] = V(Mathf.Cos(a) * 0.85f, 0.95f + Mathf.Sin(a) * 0.95f, 0); rad[i] = 0.045f; }
            foreach (float z in new[] { -0.16f, 0.16f })
            {
                var q = pts.Select(p => p + Vector3.forward * z).ToList();
                q.Insert(0, V(0.85f, 0, z));
                q.Add(V(-0.85f, 0, z));
                g.Tube("wood", q.ToArray(), Enumerable.Repeat(0.035f, 17).ToArray(), C("f6e2c4"), 8);
            }
            var hues = new[] { "f28ab0", "ffb35c", "fff4e4", "b99be0" };
            for (int i = 0; i < 27; i++)
            {
                float t = i / 26f, a = Mathf.PI * t;
                var at = i < 4 ? V(0.85f, 0.25f + i * 0.2f, 0) : i > 22 ? V(-0.85f, 0.25f + (26 - i) * 0.2f, 0) : V(Mathf.Cos(Mathf.PI * (i - 4) / 18f) * 0.85f, 0.95f + Mathf.Sin(Mathf.PI * (i - 4) / 18f) * 0.95f, 0);
                g.Ball("leaf", at, V(0.14f, 0.12f, 0.2f), C(i % 2 == 0 ? "7dbb63" : "6fae5a"), R(0, i * 40), 9);
                Flower(g, at + V(0, 0, 0.19f), 0.052f, hues[i % 4]);
            }
        }

        static void Parasol(Forme g)
        {
            g.Drum("stone", V(0, 0, 0), 0.26f, 0.09f, C("dcd8cf"));
            g.Tube("wood", new[] { V(0, 0.08f, 0), V(0, 1.95f, 0) }, new[] { 0.032f, 0.026f }, C("d9a066"), 10);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6 + Mathf.PI / 12;
                var d = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                g.Tube("cloth", new[] { V(0, 1.98f, 0) + d * 0.02f, V(0, 1.9f, 0) + d * 0.3f, V(0, 1.68f, 0) + d * 0.6f }, new[] { new Vector2(0.03f, 0.015f), new Vector2(0.095f, 0.018f), new Vector2(0.17f, 0.014f) }, C(i % 2 == 0 ? "ff9a5c" : "fff4e4"), 8);
            }
            g.Ball("gloss", V(0, 2.02f, 0), Vector3.one * 0.05f, C("3d8f88"), null, 12);
        }

        static void Pumpkin(Forme g)
        {
            for (int i = 0; i < 9; i++) { float a = i * 2 * Mathf.PI / 9; g.Ball("plastic", V(Mathf.Cos(a) * 0.2f, 0.33f, Mathf.Sin(a) * 0.2f), V(0.19f, 0.31f, 0.19f), C(i % 2 == 0 ? "f0913f" : "e88433"), null, 14); }
            g.Tube("leaf", new[] { V(0, 0.6f, 0), V(0.02f, 0.72f, 0), V(0.09f, 0.79f, 0.02f) }, new[] { 0.05f, 0.04f, 0.028f }, C("6fae5a"), 9);
            g.Ball("leaf", V(-0.12f, 0.66f, 0.02f), V(0.13f, 0.02f, 0.08f), C("7dbb63"), R(0, 0, 18), 10);
            foreach (float s in new[] { -1f, 1f }) g.Ball("glow:ffd98a", V(0.12f * s, 0.41f, 0.372f), V(0.045f, 0.06f, 0.02f), C("ffe3a6"), null, 12);
            g.Ring("glow:ffd98a", V(0, 0.31f, 0.385f), 0.11f, 0.02f, C("ffe3a6"), null, Mathf.PI * 1.1f, Mathf.PI * 1.9f, 14);
            foreach (float s in new[] { -1f, 1f }) g.Ball("plastic", V(0.22f * s, 0.32f, 0.35f), V(0.04f, 0.028f, 0.015f), C("f7b08a"), null, 9);
        }

        static void Star(Forme g, Vector3 at, float r, string col)
        {
            for (int i = 0; i < 5; i++) { float a = Mathf.PI * 0.5f + i * Mathf.PI * 0.4f; g.Ball("glow:" + col, at + V(Mathf.Cos(a), Mathf.Sin(a), 0) * r * 0.5f, V(r * 0.6f, r * 0.24f, r * 0.2f), C(col), R(0, 0, a * Mathf.Rad2Deg), 9); }
        }

        static void Stars(Forme g)
        {
            g.Drum("wood", V(0, 0, 0), 0.26f, 0.05f, C("8a5a3c"));
            g.Tube("wood", new[] { V(0, 0.04f, 0), V(0, 1.6f, 0), V(0.06f, 1.76f, 0), V(0.28f, 1.78f, 0) }, new[] { 0.03f, 0.028f, 0.026f, 0.022f }, C("9a6b45"), 9);
            g.Tube("wood", new[] { V(0, 1.38f, 0), V(-0.3f, 1.44f, 0) }, new[] { 0.024f, 0.02f }, C("9a6b45"), 9);
            foreach (var (x, y, col, k) in new[] { (0.28f, 1.36f, "4f7fb8", 1f), (-0.3f, 1.06f, "3fae9a", 0.85f) })
            {
                g.Tube("metal", new[] { V(x, y + 0.2f * k, 0), V(x, y + 0.4f, 0) }, new[] { 0.007f, 0.007f }, C("e6c067"), 6);
                g.Drum("gold", V(x, y + 0.14f * k, 0), 0.13f * k, 0.06f, C("e6c067"), null, 8, 0.05f);
                g.Ball("glass", V(x, y, 0), V(0.15f, 0.17f, 0.15f) * k, new Color(C(col).r, C(col).g, C(col).b, 0.6f), null, 14);
                g.Ball("glow:ffe3a6", V(x, y, 0), Vector3.one * 0.07f * k, C("ffe3a6"), null, 10);
                g.Drum("gold", V(x, y - 0.21f * k, 0), 0.05f, 0.05f, C("e6c067"), null, 8, 0.11f * k);
            }
            Star(g, V(0, 1.95f, 0), 0.13f, "ffe3a6");
        }

        static void Cake(Forme g)
        {
            g.Drum("gloss", V(0, 0, 0), 0.47f, 0.05f, C("fff8ea"), null, 36);
            float y = 0.05f;
            int n = 0;
            foreach (var (r, h, col, cream) in new[] { (0.41f, 0.3f, "e9a36a", "fff4e4"), (0.3f, 0.26f, "d98ab8", "fff4e4"), (0.19f, 0.22f, "bfa2d2", "fff4e4") })
            {
                g.Drum("cloth", V(0, y, 0), r, h, C(col), null, 36);
                y += h;
                int k = 14 - n * 3;
                for (int i = 0; i < k; i++) { float a = i * 2 * Mathf.PI / k; g.Ball("cloth", V(Mathf.Cos(a) * r * 0.95f, y - 0.01f, Mathf.Sin(a) * r * 0.95f), V(0.055f, 0.05f + i % 2 * 0.025f, 0.055f), C(cream), null, 9); }
                n++;
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + 0.5f;
                var at = V(Mathf.Cos(a) * 0.1f, y, Mathf.Sin(a) * 0.1f);
                g.Drum("plastic", at, 0.013f, 0.13f, C(i == 0 ? "ff9a5c" : i == 1 ? "9ed8c6" : "ffd34f"), null, 8);
                g.Ball("glow:ffe3a6", at + V(0, 0.16f, 0), V(0.014f, 0.028f, 0.014f), C("ffe3a6"), null, 7);
            }
            Yam_(g, "cloth", "d98a5c", V(0, y + 0.1f, 0), 0.36f);
        }
    }
}
