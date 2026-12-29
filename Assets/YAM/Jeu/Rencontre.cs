using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Poignée de main : on la propose, l'autre personne accepte, et les deux se font face.
    public partial class MondeVue
    {
        public event Action<string, string> HandOffered; // identifiant et nom de la personne qui tend la main
        int _tries;

        /// Ouvre la fiche d'une personne, comme un clic sur elle.
        public void PersonOpen(string pid) => PersonClicked?.Invoke(pid);

        static Vector2Int Standing(Personne p) => Vector2Int.RoundToInt(p.Walking ? p.Goal : p.Pos);

        public async void ShakeHands(string pid)
        {
            if (Me == null || Aboard || !People.TryGetValue(pid, out var p)) return;
            if (!(await Partie.Act("shake", new Obj { ["id"] = pid })).B("ok")) return;
            if (People.ContainsKey(pid) && Me.Avatar.Emote == "") Partie.Say($"Vous tendez la main à {Langue.Brut(p.Name)}.");
            _tries = 3;
            Approach(pid);
        }

        /// Va se placer juste à côté de la personne.
        async void Approach(string pid)
        {
            if (Me == null || Shaking || !People.TryGetValue(pid, out var p)) return;
            var from = Vector2Int.RoundToInt(Me.Pos);
            var at = Standing(p);
            if (!Me.Walking && (from - at).sqrMagnitude == 1)
            {
                await Partie.Act("shake", new Obj { ["id"] = pid }, true);
                return;
            }
            if (_tries-- <= 0) { Partie.Say(Langue.Brut(p.Name) + " s'est éloigné."); return; }
            var best = Pas.Dirs.Select(d => Grid.Path(from, at + d)).Where(l => l.Count > 0 && !People.Values.Any(o => !o.IsMe && Standing(o) == l[l.Count - 1])).OrderBy(Approche.Length).FirstOrDefault();
            if (best == null) { Partie.Say("Impossible d'aller là.", "error"); return; }
            _pending = ("shake", 0, pid);
            var goal = best[best.Count - 1];
            if (!(await Partie.Act("move", new Obj { ["x"] = goal.x, ["y"] = goal.y }, true)).B("ok")) _pending = null;
        }

        bool Shaking => Me != null && Me.Avatar.Emote.StartsWith("shake");

        void OnShake(Obj d)
        {
            if (!People.TryGetValue(d.S("a"), out var a) || !People.TryGetValue(d.S("b"), out var b)) return;
            StartCoroutine(Meeting(a, b));
        }

        /// Sur un appareil lent, l'image est un peu en retard sur les règles : on attend que les deux soient arrivés.
        static IEnumerator Meeting(Personne a, Personne b)
        {
            Vector2 ga = Standing(a), gb = Standing(b);
            for (float t = 0; t < 5 && a != null && b != null && (a.Walking || b.Walking); t += Time.deltaTime) yield return null;
            if (a == null || b == null || a.Walking || b.Walking || Standing(a) != ga || Standing(b) != gb) yield break;
            a.Shake(b, "shake_a");
            b.Shake(a, "shake_b");
        }
    }
}
