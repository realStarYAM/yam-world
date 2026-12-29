using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Compte en ligne : le créer, le retrouver sur un autre appareil, et dire clairement quand la liaison s'arrête.
    public partial class Hud
    {
        bool _busy;

        /// Occupe la fenêtre pendant une demande au serveur.
        async Task<Obj> Wait(Fenetre w, Label say, Func<Task<Obj>> job)
        {
            if (_busy) return null;
            _busy = true;
            say.Words("Un instant…");
            w.Body.SetEnabled(false);
            Obj r;
            try { r = await job(); }
            finally { _busy = false; w.Body.SetEnabled(true); }
            say.Words(r.B("ok") ? "" : r.S("erreur", "Réessayez."));
            return r.B("ok") ? r : null;
        }

        /// Premier choix : en ligne avec un compte, ou hors ligne sur cet appareil.
        public void OnlineWindow(bool first = false)
        {
            if (first) World.Decor();
            var w = ShowWindow("Jouer en ligne", 560, !first);
            var say = Ui.Para("", 15, "mal");
            if (first) w.Body.Put(Languages(() => Jeu.Ecran.OnlineWindow(true)));
            w.Body.Put(Ui.Para("Votre maison, vos YAMS, vos IAMS et votre inventaire vous suivent sur ordinateur, téléphone et tablette. Ni e-mail, ni mot de passe.", 16, ""));
            w.Body.Put(Ui.Button("Créer mon compte", async () =>
            {
                if (await Wait(w, say, Compte.Create) is Obj r) KeyWindow(r.S("cle"), Import);
            }, true));
            w.Body.Put(Ui.Button("J'ai déjà un compte", () => LinkWindow(first)),
                Ui.Button(first ? "Jouer hors ligne" : "Rester hors ligne", () => { Compte.Away = true; CloseWindow(); if (Partie.Profile.S("name") == "") CreatorWindow(); }), say);
        }

        void LinkWindow(bool first)
        {
            var w = ShowWindow("Retrouver mon compte", 520, !first);
            var say = Ui.Para("", 15, "mal");
            TextField code = null;
            async void Send()
            {
                if (code.value.Trim() == "") return;
                if (await Wait(w, say, () => Compte.Link(code.value)) != null) Online();
            }
            code = Ui.Field("Code ou clé de secours", 60, Send).Grow();
            w.Body.Put(Ui.Para("Sur l'autre appareil, ouvrez Réglages, Compte, puis « Relier un appareil ». Recopiez ici le code affiché, ou votre clé de secours.", 16, ""),
                Ui.Row(6, code, Ui.Button("Valider", Send, true)), say, Ui.Button("Retour", () => OnlineWindow(first)));
        }

        /// La clé n'est montrée qu'ici : le serveur n'en connaît que l'empreinte.
        void KeyWindow(string key, Action next)
        {
            var w = ShowWindow("Votre clé de secours", 520, false);
            w.Body.Put(Ui.Para("Elle rend votre compte si vous perdez cet appareil. Gardez-la dans un endroit sûr et ne la donnez à personne.", 16, ""),
                Ui.Label(key, 20, 700, "centre"),
                Ui.Row(8, Ui.Button("Copier", () => { Navigateur.Copy(key); Toast("Clé copiée"); }), Ui.Button("Je l'ai gardée", next, true)));
        }

        /// Compte neuf : propose de reprendre la partie de cet appareil.
        void Import()
        {
            if (!(Partie.Link is LienLocal local) || Partie.Profile.S("name") == "") { Online(); return; }
            var w = ShowWindow("Reprendre votre partie ?", 520, false);
            var say = Ui.Para("", 15, "mal");
            w.Body.Put(Ui.Para($"Votre partie de cet appareil : {Langue.Brut(Partie.Profile.S("name"))}, {Ui.Count(Partie.Profile.I("coins"))} YAMS et {Ui.Count(Partie.Profile.I("iams"))} IAMS. Elle peut devenir votre partie en ligne, une seule fois.", 16, ""),
                Ui.Para("Personne n'a pu vérifier une partie hors ligne : au-delà de 1 000 YAMS ou 10 000 IAMS, le reste n'est pas repris. Le YVIP et les objets YVIP ou de saison ne le sont pas non plus.", 14),
                Ui.Button("Reprendre ma partie", async () =>
                {
                    var r = await Wait(w, say, () => Compte.Ask("importer", new Obj { ["profil"] = local.Core.Sessions["local"].Profile.Copy() }));
                    if (r != null) Online();
                }, true),
                Ui.Button("Commencer une nouvelle partie", Online), say);
        }

        /// Passe sur le compte en ligne de cet appareil.
        public async void Online()
        {
            var w = ShowWindow("Connexion", 420, false);
            w.Body.Put(Ui.Para("Connexion au serveur…", 16, ""));
            if (await Partie.GoOnline()) { CloseWindow(); if (Partie.Profile.S("name") == "") CreatorWindow(); }
        }

        /// La liaison a changé d'état.
        public void OnLink(string state)
        {
            switch (state)
            {
                case "coupé": Toast("Connexion perdue. Nouvel essai en cours…", "error"); break;
                case "ailleurs":
                    var a = ShowWindow("Ouvert sur un autre appareil", 460, false);
                    a.Body.Put(Ui.Para("Votre compte vient d'être ouvert ailleurs. Votre partie y continue, rien n'est perdu.", 16, ""), Ui.Button("Reprendre ici", Online, true), Offline());
                    break;
                case "inconnu":
                    Compte.Forget();
                    var i = ShowWindow("Appareil à relier", 460, false);
                    i.Body.Put(Ui.Para("Cet appareil n'est plus relié à votre compte.", 16, ""), Ui.Button("Retrouver mon compte", () => LinkWindow(true), true), Offline());
                    break;
                case "banni": BanWindow((Partie.Link as LienEnLigne)?.Ban ?? new Obj()); break;
            }
        }

        Button Offline() => Ui.Button("Jouer hors ligne", async () => { await Partie.GoLocal(); CloseWindow(); if (Partie.Profile.S("name") == "") CreatorWindow(); });

        void BanWindow(Obj ban)
        {
            var w = ShowWindow("Désolé, tu es banni de YAM World", 680, false);
            var say = Ui.Para("", 15, "mal");
            TextField text = null;
            async void Send() { if (await Wait(w, say, () => Compte.Ask("appel", new Obj { ["texte"] = text.value })) == null || Window != w) return; ban["appel"] = "attente"; BanWindow(ban); }
            text = Ui.Field("Expliquez votre situation", 1000, Send).Grow();
            w.Body.Put(Ui.Col(6, Ui.Label("Motif du bannissement", 14, 700), Ui.Para(Langue.Brut(ban.S("raison")), 17, ""), Ui.Label("Fin du bannissement", 14, 700), Ui.Para(ban.I("fin") > 0 ? When(ban.I("fin")) : "Aucune : ce bannissement est à vie.", 17, "")).Class("fond"),
                Ui.Para("Il vaut pour toutes les villes et tous vos appareils. Cette décision a été prise par une personne."));
            if (ban.S("appel") == "attente") w.Body.Put(Ui.Label("Votre contestation est envoyée. Une personne va la lire.", 15, 700, "prune"));
            else
            {
                if (ban.S("appel") == "refus") w.Body.Put(Ui.Label("Contestation refusée", 15, 700, "mal"), ban.S("reponse") != "refusé" ? Ui.Para(Langue.Brut(ban.S("reponse")), 15, "") : null);
                w.Body.Put(Ui.Label("Contester cette décision", 15, 700), Ui.Row(6, text, Ui.Button("Envoyer", Send, true)), say);
            }
            w.Body.Put(Offline());
        }

        void AccountTab(Pile body)
        {
            if (Partie.Offline)
            {
                body.Put(Ui.Para("Vous jouez hors ligne. Votre partie est enregistrée sur cet appareil.", 16, ""));
                if (Compte.Has) body.Put(Ui.Button("Se connecter à mon compte", Online, true));
                else if (Compte.Server != "") body.Put(Ui.Button("Jouer en ligne", () => OnlineWindow(), true));
                else body.Put(Ui.Para("Le jeu en ligne n'est pas encore ouvert dans cette version."));
                return;
            }
            var say = Ui.Para("", 15, "mal");
            body.Put(Ui.Para($"Connecté : {Langue.Brut(Partie.Profile.S("name"))}. Tout est enregistré sur le serveur.", 16, ""),
                Ui.Row(8, Ui.Col(0, Ui.Label("Identifiant de compte", 14, 700), Ui.Label(Partie.Me, 16, 600)).Grow(), Ui.Button("Copier l'identifiant", () => { Navigateur.Copy(Partie.Me); Toast("Identifiant copié"); })),
                Ui.Button("Relier un appareil", async () =>
                {
                    if (!(await Wait(Window, say, () => Compte.Ask("code")) is Obj r)) return;
                    var w = ShowWindow("Relier un appareil", 460);
                    w.Body.Put(Ui.Para("Sur l'autre appareil, choisissez « J'ai déjà un compte », puis recopiez ce code. Il sert une fois, pendant 10 minutes.", 16, ""), Ui.Label(r.S("code"), 34, 700, "centre"));
                }, true),
                Ui.Button("Nouvelle clé de secours", async () => { if (await Wait(Window, say, () => Compte.Ask("cle")) is Obj r) KeyWindow(r.S("cle"), () => SettingsWindow(5)); }),
                Ui.Button("Déconnecter mes autres appareils", async () => { if (await Wait(Window, say, () => Compte.Ask("deconnecter")) != null) say.Words("Les autres appareils sont déconnectés."); }),
                Ui.Button("Jouer hors ligne", async () => { await Partie.GoLocal(); CloseWindow(); if (Partie.Profile.S("name") == "") CreatorWindow(); }),
                Ui.Button("Supprimer mon compte…", DeleteWindow), say);
        }

        void DeleteWindow()
        {
            var w = ShowWindow("Supprimer mon compte", 480);
            var say = Ui.Para("", 15, "mal");
            w.Body.Put(Ui.Para("Votre maison, vos YAMS, vos IAMS et votre inventaire en ligne seront effacés pour toujours. La partie hors ligne de cet appareil reste.", 16, ""),
                Ui.Button("Supprimer pour toujours", async () =>
                {
                    if (await Wait(w, say, () => Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" })) == null) return;
                    Compte.Forget();
                    await Partie.GoLocal();
                    CloseWindow();
                    Toast("Compte supprimé");
                    if (Partie.Profile.S("name") == "") CreatorWindow();
                }), Ui.Button("Garder mon compte", CloseWindow, true), say);
        }
    }
}
