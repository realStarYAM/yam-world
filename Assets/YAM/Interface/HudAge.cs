using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Inscription : pseudo, genre et date de naissance. Le serveur calcule l'âge et décide de tout ; rien n'est gardé sur l'appareil.
    public partial class Hud
    {
        /// Pseudo choisi à l'inscription, repris par la création du personnage.
        public static string Wish = "";
        public const string NoChat = "Le tchat et les messages privés s'ouvrent à 16 ans.";
        public static readonly (string, string)[] Kinds = { ("garcon", "Garçon"), ("fille", "Fille"), ("autre", "Autre") };
        public static readonly Dictionary<string, string> Brackets = new Dictionary<string, string> { [""] = "Âge non indiqué", ["petit"] = "Moins de 10 ans", ["enfant"] = "10 à 15 ans", ["ado"] = "16 à 17 ans", ["adulte"] = "18 ans et plus" };

        /// Trois cases à remplir au clavier : plus simple qu'un calendrier à remonter année par année.
        class Naissance : Pile
        {
            readonly TextField _d, _m, _y;

            public Naissance(Action done = null) : base(false, 6)
            {
                TextField Box(string hint, int max, float wide)
                {
                    var f = Ui.Field(hint, max, done).Size(wide);
                    f.textEdition.keyboardType = TouchScreenKeyboardType.NumberPad;
                    return f;
                }
                (_d, _m, _y) = (Box("Le jour", 2, 96), Box("Le mois", 2, 96), Box("L'année", 4, 120));
                this.Put(Ui.Label("Date de naissance", 16, 700), Ui.Row(8, _d, _m, _y));
            }

            /// Date saisie, ou null si elle n'existe pas.
            public DateTime? Value
            {
                get
                {
                    int N(TextField f) => int.TryParse(Digits(f.value), out int n) ? n : 0;
                    int d = N(_d), m = N(_m), y = N(_y);
                    if (y < 1900 || y > 9998 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m)) return null;
                    var at = new DateTime(y, m, d);
                    return at > DateTime.UtcNow.AddDays(1) ? (DateTime?)null : at;
                }
            }

            /// Les chiffres arabes ou pleine largeur valent les nôtres.
            static string Digits(string s) => string.Concat(s.Where(char.IsDigit).Select(c => (int)char.GetNumericValue(c)));
        }

        static string Iso(DateTime d) => d.ToString("yyyy'-'MM'-'dd", System.Globalization.CultureInfo.InvariantCulture);

        void SignWindow(bool first)
        {
            if (Compte.Young) { YoungWindow(false); return; }
            var w = ShowWindow("Créer mon compte", 560, !first);
            var say = Ui.Para("", 15, "mal");
            string kind = "";
            TextField name = null;
            Naissance born = null;
            void Next()
            {
                var nick = name.value.Trim();
                if (nick == "") { say.Words("Choisissez un pseudo."); return; }
                if (kind == "") { say.Words("Choisissez garçon, fille ou autre."); return; }
                if (!(born.Value is DateTime at)) { say.Words("Cette date de naissance n'existe pas."); return; }
                SureWindow(at, () => SignWindow(first), async (sure, no) =>
                {
                    var r = await Wait(sure, no, () => Compte.Create(nick, kind, Iso(at)));
                    if (r == null) { if (Compte.Young) YoungWindow(false); return; }
                    Wish = nick;
                    KeyWindow(r.S("cle"), Import);
                });
            }
            name = Ui.Field("Votre pseudo", 16, null);
            name.value = Wish;
            born = new Naissance();
            w.Body.Put(name, Ui.Para("N'utilisez pas votre vrai nom.", 14), Ui.Label("Vous êtes", 16, 700), Ui.Segments(Kinds, kind, k => kind = k, 44), born,
                Ui.Para("Votre date de naissance et votre genre restent privés : les autres joueurs ne les voient jamais. La date sert seulement à protéger les plus jeunes.", 14),
                say, Ui.Row(8, Ui.Button("Continuer", Next, true), Ui.Button("Retour", () => OnlineWindow(first))));
        }

        /// La date est relue une fois : elle ne se change plus ensuite.
        void SureWindow(DateTime at, Action back, Action<Fenetre, Label> go)
        {
            var w = ShowWindow("Vérifiez votre date de naissance", 520, false);
            var say = Ui.Para("", 15, "mal");
            w.Body.Put(Ui.Label(at.Day(), 34, 700, "centre"), Ui.Para("Vous ne pourrez plus la changer vous-même.", 16, ""), say,
                Ui.Row(8, Ui.Button("Cette date est juste", () => go(w, say), true), Ui.Button("Corriger", back)));
        }

        /// Compte créé avant cette protection : une seule question, avant de continuer.
        public void AgeWindow()
        {
            var w = ShowWindow("Votre date de naissance", 560, false);
            var say = Ui.Para("", 15, "mal");
            string kind = "";
            var born = new Naissance();
            w.Body.Put(Ui.Para("YAM World protège mieux les plus jeunes. Répondez une fois : votre compte, votre maison et vos monnaies ne changent pas.", 16, ""),
                Ui.Label("Vous êtes", 16, 700), Ui.Segments(Kinds, kind, k => kind = k, 44), born,
                Ui.Para("Votre date de naissance et votre genre restent privés : les autres joueurs ne les voient jamais. La date sert seulement à protéger les plus jeunes.", 14), say,
                Ui.Row(8, Ui.Button("Continuer", () =>
                {
                    if (kind == "") { say.Words("Choisissez garçon, fille ou autre."); return; }
                    if (!(born.Value is DateTime at)) { say.Words("Cette date de naissance n'existe pas."); return; }
                    SureWindow(at, AgeWindow, async (sure, no) =>
                    {
                        if (await Wait(sure, no, () => Compte.Declare(kind, Iso(at))) == null) return;
                        await Partie.Act("hello", new Obj { ["lang"] = Langue.Id }, true);
                        Arrived();
                    });
                }, true), Offline()));
        }

        /// En ligne : l'âge d'abord, puis le personnage.
        void Arrived()
        {
            CloseWindow();
            if (Partie.Age == "") AgeWindow();
            else if (Partie.Profile.S("name") == "") CreatorWindow();
        }

        /// Moins de 10 ans : pas de compte. `had` : un compte existait déjà.
        void YoungWindow(bool had)
        {
            var w = ShowWindow("À bientôt sur YAM World", 520, false);
            w.Body.Put(Ui.Para("Le jeu en ligne est ouvert à partir de 10 ans.", 18, ""),
                had ? Ui.Para("Si cette date est une erreur, demandez à un adulte d'écrire à l'équipe de YAM World. Vous pouvez aussi supprimer ce compte.", 16, "") : null,
                Offline(), had ? Ui.Button("Supprimer mon compte…", DeleteWindow) : null);
        }

        // --- Interactions à deux --------------------------------------------------------------------------------------

        public static readonly (string id, string name, string icon)[] Duos = { ("main", "Serrer la main", "shake"), ("calin", "Faire un câlin", "hug"), ("danse", "Danser ensemble", "duo"),
            ("bisou", "Faire un bisou", "kiss"), ("embrasser", "Embrasser", "lips"), ("amour", "Déclarer son amour", "heart") };

        static string Asked(string kind) => kind switch
        {
            "calin" => " vous propose un câlin", "danse" => " vous invite à danser", "bisou" => " aimerait vous faire un bisou", "embrasser" => " aimerait vous embrasser", "amour" => " veut vous déclarer son amour", _ => " vous tend la main",
        };

        static Button Picture(string icon, string name, Action go, bool main = false)
        {
            var b = Ui.Button("", go, main);
            b.Add(Ui.Row(8, new Icone(icon, 24), Ui.Label(name, 16, 600)).Ghost());
            b.style.justifyContent = Justify.Center;
            b.style.alignItems = Align.Center;
            b.name = name;
            return b;
        }

        /// Boutons de la fiche d'une personne. Les interactions romantiques n'existent que pour les adultes.
        IEnumerable<Button> DuoButtons(string pid, bool bot)
        {
            foreach (var (id, name, icon) in Duos)
                if (Monde.Friendly.Contains(id) || Partie.Tender && !bot) yield return Picture(icon, name, () => { CloseWindow(); World.Invite(pid, id); });
        }

        /// Une invitation : on accepte, on refuse, ou on n'en reçoit plus. Rien ne se passe sans un oui.
        void DuoWindow(string pid, string who, string kind)
        {
            var name = who;
            who = Langue.Brut(who);
            if (Window != null) { Toast(who + Asked(kind) + "."); return; }
            var w = ShowWindow(who + Asked(kind), 480);
            var (_, act, icon) = Duos.First(d => d.id == kind);
            void No() { CloseWindow(); _ = Partie.Act("duo_no", new Obj { ["id"] = pid }, true); }
            w.Body.Put(Ui.Row(10, Picture(icon, act, () => { CloseWindow(); World.Invite(pid, kind); }, true), Ui.Button("Non merci", No)),
                Partie.Offline ? null : Ui.Para("Si vous refusez, cette personne ne pourra plus vous inviter pendant 5 minutes.", 14),
                Partie.Offline ? null : Ui.Flow(8, Ui.Button("Ne plus recevoir d'invitations", async () => { No(); if ((await Partie.Act("set_duos", new Obj { ["mode"] = 0 })).B("ok")) Toast("Invitations coupées. Réglages, Sécurité pour les rouvrir."); }),
                    Ui.Button("Bloquer", () => BlockPerson(pid, who)), Ui.Button("Signaler", () => ReportWindow(pid, who))));
        }

        async void BlockPerson(string pid, string who)
        {
            if (!(await Partie.Act("block", new Obj { ["id"] = pid })).B("ok")) return;
            CloseWindow();
            Toast(who + " est bloqué. Vous ne vous voyez plus.");
        }

        /// Réglage de sécurité : qui peut m'inviter à une interaction.
        VisualElement DuoChoice()
        {
            var some = new List<(int, string)> { (0, "Aucune"), (1, "Amicales") };
            if (Partie.Age == "adulte") some.Add((2, "Toutes"));
            int now = Mathf.Min(Partie.Profile.I("duos", 2), some.Count - 1);
            return Ui.Col(4, Ui.Label("Invitations des autres joueurs", 16, 700), Ui.Segments(some, now, m => _ = Partie.Act("set_duos", new Obj { ["mode"] = m == 1 && some.Count == 2 ? 2 : m }), 40),
                Ui.Para(Partie.Age == "adulte" ? "Poignée de main, câlin et danse sont amicales. Les interactions romantiques demandent l'accord de deux adultes." : "Poignée de main, câlin et danse. Rien ne se passe sans votre accord.", 14));
        }
    }
}
