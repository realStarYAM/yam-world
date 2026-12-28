using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Véhicules : garage et géométrie au sol. Position en cases, cap en radians, 0 vers +y.
    public static class Voitures
    {
        public const float Reach = 2.4f, DoorAt = 2.35f, Workshop = 9f;
        static readonly Vector2 Half0 = new Vector2(1.08f, 2.1f);

        public static Obj All => Catalogue.Cars.O("CARS");
        public static int Count(string table) => Catalogue.Cars.L(table).Count;
        public static double[] Spot(string key) => Catalogue.Cars.L(key).Select(v => Obj.Num(v)).ToArray();
        public static string Kind(string id) => All.O(id)?.S("kind", "car") ?? "car";
        public static bool Dents(string id) => Kind(id) != "chair"; // une aide à la mobilité ne s'abîme jamais
        public static double[] HomeSpot(string id) => Spot(Kind(id) == "bus" ? "BUS_SPOT" : "GARAGE_SPOT");
        public static double Break(int zone) => Obj.Num(Catalogue.Cars.L("BREAK")[zone]);
        public static List<object> NoHurt() => new List<object> { 0.0, 0.0, 0.0, 0.0 };

        public static Obj DefaultGarage() => new Obj
        {
            ["cars"] = new Obj { ["yamini"] = 6, ["fauteuil_rouge"] = 1, ["epilot"] = 3, ["royal_comfort"] = 8, ["cloud_comfort"] = 2, ["ichair_pro"] = 6, ["q4_etron"] = 0, ["bus_cl1m02"] = 7 },
            ["active"] = "yamini", ["styles"] = new Obj(),
        };

        public static Obj DefaultStyle(string id) => new Obj { ["light"] = Kind(id) != "car" ? 1 : 0, ["glow"] = 0, ["cloth"] = All.O(id)?.I("cloth") ?? 0, ["hurt"] = NoHurt(), ["lost"] = 0 };
        public static Obj StyleOf(Obj garage, string id) => (garage.O("styles")?.O(id) ?? DefaultStyle(id)).Copy();

        /// Lumière du véhicule, en couleur linéaire : fixe, respiration lente ou arc-en-ciel très lent. Jamais de clignotement.
        public static Color Glow(int light, int mode, double t)
        {
            if (light <= 0 || light >= Count("LIGHTS")) return Color.black;
            if (mode == 2) return Color.HSVToRGB(Mathf.Repeat((float)(t / Catalogue.Cars.F("RAINBOW")), 1), 0.8f, 1).linear;
            var c = Catalogue.Col(((Obj)Catalogue.Cars.L("LIGHTS")[light])["c"]).linear;
            return mode == 1 ? c * (0.68f + 0.32f * Mathf.Cos((float)(t / Catalogue.Cars.F("BREATH") % 1 * 2 * Math.PI))) : c;
        }

        static int Whole(Obj r, string k, int most, int by = 0) => r.TryGetValue(k, out var v) && Obj.IsNum(v) ? Mathf.Clamp(Obj.Int(v), 0, most) : by;

        public static Obj CleanGarage(Obj raw)
        {
            var g = DefaultGarage();
            if (raw?.O("cars") == null) return g;
            foreach (var e in raw.O("cars"))
                if (All.ContainsKey(e.Key) && Obj.IsNum(e.Value)) g.O("cars")[e.Key] = Mathf.Clamp(Obj.Int(e.Value), 0, Count("PAINTS") - 1);
            if (g.O("cars").ContainsKey(raw.S("active"))) g["active"] = raw.S("active");
            foreach (var e in raw.O("styles") ?? new Obj())
            {
                if (!g.O("cars").ContainsKey(e.Key) || !(e.Value is Obj r)) continue;
                var st = DefaultStyle(e.Key);
                st["light"] = Whole(r, "light", Count("LIGHTS") - 1, st.I("light"));
                st["glow"] = Whole(r, "glow", Count("GLOWS") - 1);
                st["cloth"] = Whole(r, "cloth", Count("CLOTHS") - 1, st.I("cloth"));
                if (Dents(e.Key) && r.L("hurt")?.Count == 4)
                {
                    st["hurt"] = r.L("hurt").Select(v => (object)Math.Max(0, Math.Min(1, Obj.Num(v)))).ToList();
                    st["lost"] = Whole(r, "lost", 15);
                }
                g.O("styles")[e.Key] = st;
            }
            return g;
        }

        public static Vector2 Forward(double a) => new Vector2((float)Math.Sin(a), (float)Math.Cos(a));
        public static Vector2 Left(double a) => new Vector2((float)Math.Cos(a), -(float)Math.Sin(a));
        public static string Id(Obj car) => car.S("car", car.S("id"));
        public static Vector2 At(Obj car) => new Vector2((float)car.F("x"), (float)car.F("y"));

        public static Vector2 Half(string id)
        {
            var h = All.O(id)?.L("half");
            return h == null ? Half0 : new Vector2((float)Obj.Num(h[0]), (float)Obj.Num(h[1]));
        }

        /// Où l'on monte : la portière du conducteur, ou la porte du bus, côté trottoir.
        public static Vector2 Door(Obj car)
        {
            double a = car.F("a");
            float w = Half(Id(car)).x;
            return Kind(Id(car)) == "bus" ? At(car) - Left(a) * (w + 1.3f) + Forward(a) * DoorAt : At(car) + Left(a) * (w + 0.6f) + Forward(a) * 0.2f;
        }

        /// Distance d'un point à la carrosserie, zéro à l'intérieur.
        public static float Gap(Obj car, Vector2 p)
        {
            var d = p - At(car);
            var h = Half(Id(car));
            return new Vector2(Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, Left(car.F("a")))) - h.x), Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, Forward(car.F("a")))) - h.y)).magnitude;
        }

        public static IEnumerable<Vector2Int> Tiles(Obj car)
        {
            var c = Vector2Int.FloorToInt(At(car));
            int n = Mathf.CeilToInt(Half(Id(car)).magnitude);
            for (int x = c.x - n; x <= c.x + n; x++)
                for (int y = c.y - n; y <= c.y + n; y++)
                    if (Gap(car, new Vector2(x + 0.5f, y + 0.5f)) < 0.15f) yield return new Vector2Int(x, y);
        }

        /// Case libre la plus proche de la portière, atteignable depuis `from`, ou null.
        public static Vector2Int? Beside(Grille grid, Obj car, Vector2Int from, HashSet<Vector2Int> taken = null)
        {
            var gate = Door(car);
            var c = Vector2Int.FloorToInt(gate);
            var found = new List<(float d, Vector2Int t)>();
            for (int x = c.x - 6; x <= c.x + 6; x++)
                for (int y = c.y - 6; y <= c.y + 6; y++)
                {
                    var t = new Vector2Int(x, y);
                    var at = new Vector2(x + 0.5f, y + 0.5f);
                    if (grid.Free(t) && !(taken?.Contains(t) ?? false) && Gap(car, at) > 0.3f) found.Add(((at - gate).magnitude, t));
                }
            bool was = grid.Has(from) && grid.Solid(from);
            if (was) grid.Block(from, false);
            Vector2Int? best = null;
            foreach (var e in found.OrderBy(f => f.d).Take(24))
                if (grid.Path(from, e.t).Count > 0) { best = e.t; break; }
            if (was) grid.Block(from, true);
            return best;
        }
    }
}
