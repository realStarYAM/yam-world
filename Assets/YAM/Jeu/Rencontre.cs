using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Interactions à deux : on propose, l'autre personne accepte, et les deux se font face.
    public partial class MondeVue
    {
        public event Action<string, string, string> DuoOffered; // identifiant et nom de la personne qui invite, puis à quoi
        public event Action<Obj> HelpOffered; // quelqu'un propose ou demande de l'aide
        public event Action HelpChanged;
        public event Action<Obj> DriveOffered; // l'accompagnateur propose de conduire
        int _tries;

        void Link(string one, string two, bool helper, bool push, bool drive = false)
        {
            if (!People.TryGetValue(one, out var a) || !People.TryGetValue(two, out var b)) return; // l'autre arrive juste après
            Personne.Pair(helper ? a : b, helper ? b : a, push, drive);
            HelpChanged?.Invoke();
        }

        /// Propose son aide, en demande, ou accepte : la même demande.
        public async void Help(string pid)
        {
            if (Me == null || Aboard || !People.TryGetValue(pid, out var p)) return;
            var res = await Partie.Act("aide", new Obj { ["id"] = pid });
            if (res.B("ok") && Me != null && Me.Mate == null) Partie.Say($"Demande envoyée à {Langue.Brut(p.Name)}.");
        }
        string _kind = "main";

        /// Ouvre la fiche d'une personne, comme un clic sur elle.
        public void PersonOpen(string pid) => PersonClicked?.Invoke(pid);

        static Vector2Int Standing(Personne p) => Vector2Int.RoundToInt(p.Walking ? p.Goal : p.Pos);

        /// Salue une personne, tourné vers elle.
        public async void Greet(string pid)
        {
            if (!(await Partie.Act("emote", new Obj { ["id"] = "wave" })).B("ok") || Me == null || Me.Walking || !People.TryGetValue(pid, out var p)) return;
            Me.LookAt(p);
        }

        static Task<Obj> Ask(string pid, string kind, bool quiet = false) => Partie.Act("duo", new Obj { ["id"] = pid, ["kind"] = kind }, quiet);

        /// Propose une interaction, ou accepte celle qu'on vient de recevoir : pour le serveur, c'est la même demande.
        public async void Invite(string pid, string kind)
        {
            if (Me == null || Aboard || !People.TryGetValue(pid, out var p)) return;
            if (!(await Ask(pid, kind)).B("ok")) return;
            if (People.ContainsKey(pid) && Me != null && Me.Avatar.Emote == "") Partie.Say(kind == "main" ? $"Vous tendez la main à {Langue.Brut(p.Name)}." : $"Invitation envoyée à {Langue.Brut(p.Name)}");
            _kind = kind;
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
                await Ask(pid, _kind, true);
                return;
            }
            if (_tries-- <= 0) { Partie.Say(Langue.Brut(p.Name) + " s'est éloigné."); return; }
            var best = Pas.Dirs.Select(d => Grid.Path(from, at + d)).Where(l => l.Count > 0 && !People.Values.Any(o => !o.IsMe && Standing(o) == l[l.Count - 1])).OrderBy(Approche.Length).FirstOrDefault();
            if (best == null) { Partie.Say("Impossible d'aller là.", "error"); return; }
            _pending = ("duo", 0, pid);
            var goal = best[best.Count - 1];
            if (!(await Partie.Act("move", new Obj { ["x"] = goal.x, ["y"] = goal.y }, true)).B("ok")) _pending = null;
        }

        bool Shaking => Me != null && Me.Avatar.Together;

        void OnDuo(Obj d, string kind)
        {
            if (!People.TryGetValue(d.S("a"), out var a) || !People.TryGetValue(d.S("b"), out var b)) return;
            StartCoroutine(Meeting(a, b, kind));
        }

        /// Sur un appareil lent, l'image est un peu en retard sur les règles : on attend que les deux soient arrivés.
        static IEnumerator Meeting(Personne a, Personne b, string kind)
        {
            Vector2 ga = Standing(a), gb = Standing(b);
            for (float t = 0; t < 5 && a != null && b != null && (a.Walking || b.Walking); t += Time.deltaTime) yield return null;
            if (a == null || b == null || a.Walking || b.Walking || Standing(a) != ga || Standing(b) != gb) yield break;
            kind = kind == "main" ? "shake" : "duo_" + kind;
            a.Meet(b, kind + "_a");
            b.Meet(a, kind + "_b");
        }
    }
}
