using System;
using System.Collections;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Yam
{
    /// Joueur automatique, pour les essais seulement : cherche quelques coups à l'avance.
    public static class JoueurFusion
    {
        static readonly int[] Snake = { 15, 14, 13, 12, 8, 9, 10, 11, 7, 6, 5, 4, 0, 1, 2, 3 };

        static float Worth(Fusion f)
        {
            float w = 0;
            int free = 0;
            for (int i = 0; i < 16; i++) { w += Snake[i] * (f.Cells[i] == 0 ? 0 : 1 << f.Cells[i]); if (f.Cells[i] == 0) free++; }
            return w + free * 60;
        }

        static float Look(Fusion f, int depth)
        {
            if (depth == 0) return Worth(f);
            float best = -1e9f;
            foreach (char c in Fusion.Ways) { var g = new Fusion(f); if (g.Push(c) != null) best = Mathf.Max(best, Look(g, depth - 1)); }
            return best;
        }

        public static char Next(Fusion f)
        {
            char way = ' ';
            float best = float.NegativeInfinity;
            foreach (char c in Fusion.Ways)
            {
                var g = new Fusion(f);
                if (g.Push(c) == null) continue;
                float w = Look(g, 4);
                if (w > best) (best, way) = (w, c);
            }
            return way;
        }

        public static string Solve(string token)
        {
            var f = new Fusion(token);
            var moves = new StringBuilder();
            while (!f.Won && !f.Stuck)
            {
                char way = Next(f);
                f.Push(way);
                moves.Append(way);
            }
            return moves.ToString();
        }
    }

    public partial class EssaiInterface
    {
        /// Fusion 2048 : flèches à l'écran, clavier, glissement, victoire payée une seule fois.
        IEnumerator Merge()
        {
            yield return Click("Jeux");
            yield return Until(() => H.Window?.Title == "Mini-jeux", "mini-jeux ouverts");
            yield return _shot("mini_jeux");
            yield return Click(H.Window.Query<Button>().Where(b => b.text == "Jouer").ToList()[Catalogue.Games.Keys.ToList().IndexOf("fusion")], "Jouer, fusion");
            yield return Until(() => H.Window?.Q<Fusions>() != null, "fusion ouverte");
            yield return new Pause(0.4f);
            var g = H.Window.Q<Fusions>();
            _check(g.Rules.Cells.Count(c => c > 0) == 2, "deux tuiles au départ");
            foreach (var b in new[] { "Vers le haut", "Vers la gauche", "Vers le bas", "Vers la droite" }) yield return Click(b);
            _check(g.Moves.Length > 0, "flèches à l'écran : " + g.Moves);

            int n = g.Moves.Length;
            foreach (var key in new[] { Key.LeftArrow, Key.UpArrow, Key.RightArrow, Key.DownArrow })
            {
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                yield return new Pause(0.15f);
            }
            _check(g.Moves.Length > n, $"flèches du clavier : {g.Moves.Length - n} coup(s)");

            n = g.Moves.Length;
            var box = g.Q("Grille").worldBound;
            foreach (var d in new[] { Vector2.left, Vector2.down, Vector2.right, Vector2.up })
            {
                _at = Screen_(box.center);
                Send(true);
                yield return null;
                yield return null;
                for (int i = 1; i < 5; i++) { _at = Screen_(box.center + d * i * 18); Send(true); yield return null; }
                Send(false);
                yield return new Pause(0.15f);
            }
            _check(g.Moves.Length > n, $"glissements : {g.Moves.Length - n} coup(s)");

            // Suite de la partie jouée vite, puis dernière ligne droite.
            int coins = P.I("coins"), iams = P.I("iams");
            float t0 = Time.realtimeSinceStartup;
            while (!g.Rules.Won && !g.Rules.Stuck && Time.realtimeSinceStartup - t0 < 100)
            {
                var job = Fond.Run(() => JoueurFusion.Next(g.Rules));
                while (!job.IsCompleted) yield return null;
                g.Go(job.Result);
                if (g.Moves.Length == 420) yield return _shot("fusion_milieu");
                float due = t0 + (g.Moves.Length - n) / 18f; // sous la vitesse admise
                while (Time.realtimeSinceStartup < due) yield return null;
            }
            _check(g.Rules.Won, $"2048 atteint en {g.Moves.Length} coups");
            yield return Until(() => P.I("coins") == coins + 5, "5 YAMS reçus");
            _check(P.I("iams") == iams, "aucun IAMS donné par Fusion");
            yield return new Pause(0.3f);
            yield return _shot("fusion_2048");
            t0 = Time.realtimeSinceStartup;
            for (int i = 0; !g.Rules.Stuck && Time.realtimeSinceStartup - t0 < 20; i++) { g.Go(Fusion.Ways[i % 4]); if (i % 40 == 0) yield return null; }
            yield return Until(() => H.Window?.Title == "Partie terminée", "partie terminée", 5);
            _check(P.I("coins") == coins + 5, "2048 payé une seule fois");
            yield return _shot("fusion_fin");
        }
    }
}
