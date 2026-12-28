using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Grille de marche avec recherche de chemin A*. On ne coupe jamais l'angle d'un obstacle.
    public class Grille
    {
        public readonly Vector2Int Size;
        readonly bool[] _solid;
        readonly float[] _cost;

        public Grille(Vector2Int size)
        {
            Size = size;
            _solid = new bool[size.x * size.y];
            _cost = new float[size.x * size.y];
            for (int i = 0; i < _cost.Length; i++) _cost[i] = 1;
        }

        public static Grille Build(Vector2Int size, List<object> items, bool city = false)
        {
            var g = new Grille(size);
            foreach (Obj it in items)
                if (!Catalogue.Flat(it.S("item")))
                    foreach (var t in Catalogue.Area(it).allPositionsWithin)
                        g.Block(t, true);
            if (city) // les habitants préfèrent les trottoirs
                for (int x = 0; x < size.x; x++)
                    for (int y = 0; y < size.y; y++)
                        if (Catalogue.CityKind(x, y) == 'r') g._cost[y * size.x + x] = 1.6f;
            return g;
        }

        public bool Has(Vector2Int t) => t.x >= 0 && t.y >= 0 && t.x < Size.x && t.y < Size.y;
        public bool Solid(Vector2Int t) => !Has(t) || _solid[t.y * Size.x + t.x];
        public bool Free(Vector2Int t) => !Solid(t);
        public void Block(Vector2Int t, bool on) { if (Has(t)) _solid[t.y * Size.x + t.x] = on; }

        static readonly Vector2Int[] Steps = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1), new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1) };

        /// Cases de `from` à `to` comprises, ou une liste vide.
        public List<Vector2Int> Path(Vector2Int from, Vector2Int to)
        {
            var path = new List<Vector2Int>();
            if (Solid(from) || Solid(to)) return path;
            int n = _solid.Length, w = Size.x, start = from.y * w + from.x, goal = to.y * w + to.x;
            var g = new float[n];
            var up = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) g[i] = float.MaxValue;
            var open = new SortedSet<(float f, int i)>();
            float Guess(int i) { int dx = Math.Abs(i % w - to.x), dy = Math.Abs(i / w - to.y); return Math.Max(dx, dy) + 0.41421f * Math.Min(dx, dy); }
            g[start] = 0;
            up[start] = -1;
            open.Add((Guess(start), start));
            while (open.Count > 0)
            {
                var best = open.Min;
                open.Remove(best);
                int i = best.i;
                if (i == goal) break;
                done[i] = true;
                var at = new Vector2Int(i % w, i / w);
                foreach (var d in Steps)
                {
                    var t = at + d;
                    if (Solid(t)) continue;
                    bool slant = d.x != 0 && d.y != 0;
                    if (slant && (Solid(at + new Vector2Int(d.x, 0)) || Solid(at + new Vector2Int(0, d.y)))) continue;
                    int j = t.y * w + t.x;
                    float c = g[i] + (slant ? 1.41421f : 1f) * _cost[j];
                    if (done[j] || c >= g[j]) continue;
                    if (g[j] < float.MaxValue) open.Remove((g[j] + Guess(j), j));
                    g[j] = c;
                    up[j] = i;
                    open.Add((c + Guess(j), j));
                }
            }
            if (g[goal] == float.MaxValue) return path;
            for (int i = goal; i >= 0; i = up[i]) path.Add(new Vector2Int(i % w, i / w));
            path.Reverse();
            return path;
        }
    }

    public static class Pas
    {
        public const float Walk = 3.4f, Run = 5.6f; // cases par seconde
        public static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

        public static int DirOf(Vector2 d, int by = 0)
        {
            if (d.sqrMagnitude < 0.0001f) return by;
            return Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x > 0 ? 0 : 2) : (d.y > 0 ? 1 : 3);
        }

        /// Case occupée après `elapsed` secondes de marche.
        public static Vector2Int Along(List<Vector2Int> path, double elapsed, float speed)
        {
            double left = elapsed * speed;
            for (int i = 1; i < path.Count; i++)
            {
                float step = (path[i] - path[i - 1]).magnitude;
                if (left < step * 0.5) return path[i - 1];
                if (left < step) return path[i];
                left -= step;
            }
            return path[path.Count - 1];
        }
    }
}
