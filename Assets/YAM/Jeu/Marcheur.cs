using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Marche continue. Suit un trajet, contourne les personnes, reste hors des meubles.
    /// Aucune position n'est jamais imposée d'un coup : en retard, on accélère un peu.
    public class Marcheur
    {
        const float Gap = 0.58f, Clear = 0.2f;
        public const float SlowFrame = 0.035f;

        public Vector2 Pos, Goal, Heading;
        public bool Walking;
        public float Stuck;
        List<Vector2> _route = new List<Vector2>();
        public IReadOnlyList<Vector2> Route => _route;
        float _speed = Pas.Walk, _left;

        public static List<Rect> Solids(List<object> items) =>
            items.Cast<Obj>().Where(it => !Catalogue.Flat(it.S("item"))).Select(it => { var a = Catalogue.Area(it); return new Rect(a.x - 0.5f, a.y - 0.5f, a.width, a.height); }).ToList();

        public void Start(List<Vector2> route, float seconds, float speed)
        {
            _route = route;
            _left = seconds;
            _speed = speed;
            Goal = route[route.Count - 1];
            Stuck = 0;
            Walking = true;
        }

        /// Le temps passe sans avancer : le fauteuil pivote avant de repartir.
        public void Wait(float delta) => _left -= delta;

        public void Reroute(List<Vector2> route) { _route = route; Stuck = 0; }
        public void Stop() { Walking = false; _route = new List<Vector2>(); }

        /// Avance d'une image. Renvoie vrai à l'arrivée.
        public bool Step(float delta, List<(Vector2 at, bool moving)> crowd, List<Rect> walls)
        {
            if (!Walking) return false;
            _left -= delta;
            float dt = Mathf.Min(delta, SlowFrame), length = Vector2.Distance(Pos, _route[0]);
            for (int i = 1; i < _route.Count; i++) length += Vector2.Distance(_route[i], _route[i - 1]);
            float pace = Mathf.Clamp(length / Mathf.Max(_left, 0.05f), _speed * 0.3f, _speed * 1.5f), budget = pace * dt;
            Vector2 from = Pos, next = Pos;
            while (budget > 0 && _route.Count > 0)
            {
                float d = Vector2.Distance(next, _route[0]);
                // Point de passage occupé par quelqu'un : passer à côté suffit.
                bool taken = _route.Count > 1 && d < Gap * 1.3f && crowd.Any(o => Vector2.Distance(_route[0], o.at) < Gap);
                if (d > budget && !taken) { next = Vector2.MoveTowards(next, _route[0], budget); break; }
                if (!taken) { next = _route[0]; budget -= d; }
                _route.RemoveAt(0);
            }
            if (_route.Count == 0) _route.Add(Goal);
            next = Outside(Around(from, next, crowd), from, walls);
            // Jamais plus près de quelqu'un que cela : on attend une image, puis on cherche un autre passage.
            float least = Stuck < 3 ? 0.5f : 0.43f;
            if (crowd.Any(o => Vector2.Distance(next, o.at) < Mathf.Min(least, Vector2.Distance(from, o.at)))) next = from;
            next = from + Vector2.ClampMagnitude(next - from, Mathf.Max(pace * dt * 1.05f, 0.0001f));
            Pos = next;
            var moved = Pos - from;
            if (moved.magnitude > pace * dt * 0.25f)
            {
                Heading = moved.normalized;
                Stuck = Mathf.Max(0, Stuck - dt * 2);
            }
            else Stuck += dt;
            if (Vector2.Distance(Pos, Goal) >= 0.004f) return false;
            Pos = Goal;
            Stop();
            return true;
        }

        /// Écarte la trajectoire des personnes proches, toujours du même côté pour que deux marcheurs se croisent bien.
        Vector2 Around(Vector2 from, Vector2 next, List<(Vector2 at, bool moving)> crowd)
        {
            var move = next - from;
            float gap = Stuck < 1.5f ? Gap : Mathf.Lerp(Gap, 0.48f, (Stuck - 1.5f) * 0.5f);
            foreach (var o in crowd)
            {
                var to = o.at - from;
                float d = to.magnitude;
                if (d > 1.25f || d < 0.001f || Vector2.Dot(move, to) <= 0 || move.magnitude <= 0.0001f) continue;
                var side = new Vector2(-to.y, to.x) / d;
                if (!o.moving && Vector2.Dot(side, move) < 0) side = -side;
                next += side * move.magnitude * 1.1f * Mathf.Clamp01((1.25f - d) / (1.25f - Gap));
            }
            next = from + Vector2.ClampMagnitude(next - from, move.magnitude);
            foreach (var o in crowd)
            {
                var away = next - o.at;
                float d = away.magnitude;
                if (d < gap && d < Vector2.Distance(from, o.at) + 0.02f) next = o.at + (d < 0.001f ? Vector2.right : away / d) * gap;
            }
            return next;
        }

        /// Garde le corps hors des meubles. Celui que l'on quitte (un siège) ne compte pas.
        static Vector2 Outside(Vector2 next, Vector2 from, List<Rect> walls)
        {
            foreach (var r in walls)
            {
                if (r.Contains(from)) continue;
                Vector2 Near(Vector2 p) => new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));
                var away = next - Near(next);
                if (r.Contains(next)) next = Near(from) + (from - Near(from)).normalized * Clear;
                else if (away.magnitude < Clear && away.magnitude > 0.0001f) next = Near(next) + away.normalized * Clear;
            }
            return next;
        }

        /// Trajet lissé depuis la position affichée : cases de la grille, puis lignes droites là où rien ne gêne.
        public static List<Vector2> ByTiles(Grille grid, Vector2 from, List<Vector2Int> path, List<Rect> walls)
        {
            var start = Vector2Int.RoundToInt(from);
            start = new Vector2Int(Mathf.Clamp(start.x, 0, grid.Size.x - 1), Mathf.Clamp(start.y, 0, grid.Size.y - 1));
            // On se lève : l'autorité indique la sortie, côté assise.
            if (grid.Solid(start)) return (path.Count > 1 ? path.Skip(1) : path).Select(t => (Vector2)t).ToList();
            var tiles = grid.Path(start, path[path.Count - 1]).Select(t => (Vector2)t).ToList();
            if (tiles.Count == 0) return new List<Vector2> { path[path.Count - 1] };
            var route = new List<Vector2>();
            var at = from;
            int i = Vector2.Distance(from, tiles[0]) < 0.3f ? 1 : 0;
            while (i < tiles.Count)
            {
                int far = i;
                while (far + 1 < tiles.Count && far - i < 10 && Open(at, tiles[far + 1], walls)) far++;
                route.Add(at = tiles[far]);
                i = far + 1;
            }
            if (route.Count == 0) route.Add(tiles[tiles.Count - 1]);
            return route;
        }

        static bool Open(Vector2 a, Vector2 b, List<Rect> walls)
        {
            int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.15f);
            for (int i = 1; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                foreach (var r in walls)
                    if (p.x > r.xMin - 0.3f && p.x < r.xMax + 0.3f && p.y > r.yMin - 0.3f && p.y < r.yMax + 0.3f) return false;
            }
            return true;
        }
    }

    /// Trajet le plus court vers une case libre voisine d'un objet.
    public static class Approche
    {
        public static List<Vector2Int> Best(Grille grid, Vector2Int from, RectInt rect, Vector2Int front)
        {
            var found = new List<Vector2Int>();
            bool faced = false, solid = grid.Solid(rect.position), was = grid.Has(from) && grid.Solid(from);
            var r = solid ? new RectInt(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2) : rect;
            if (was) grid.Block(from, false);
            foreach (var t in r.allPositionsWithin)
            {
                if (grid.Solid(t) || solid && rect.Contains(t)) continue;
                var path = grid.Path(from, t);
                if (path.Count == 0) continue;
                // Un siège se rejoint par l'avant s'il est accessible, jamais par-dessus le dossier.
                bool ahead = front != Vector2Int.zero && rect.Contains(t - front);
                if (faced && !ahead) continue;
                if (ahead && !faced || found.Count == 0 || Length(path) < Length(found)) found = path;
                faced |= ahead;
            }
            if (was) grid.Block(from, true);
            return found;
        }

        public static float Length(List<Vector2Int> p)
        {
            float l = 0;
            for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude;
            return l;
        }

        /// Direction vers laquelle un siège est tourné, ou zéro pour les autres objets.
        public static Vector2Int FrontOf(string item, int rot) => Catalogue.Thing(item).B("seat") ? Pas.Dirs[(rot + 1) % 4] : Vector2Int.zero;
    }
}
