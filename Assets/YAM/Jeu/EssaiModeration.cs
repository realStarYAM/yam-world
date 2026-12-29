using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Modération à l'écran, avec le serveur d'essai : signaler, être prévenu, lire les preuves, bannir, débannir, puis être banni et contester.
    public partial class EssaiInterface
    {
        IEnumerator Moderation()
        {
            string T(string s) => Langue.T(s);
            bool Has(string s) => Reads(T(s));
            TextField Box(string hint) => H.Window?.Query<TextField>().ToList().FirstOrDefault(f => f.textEdition.placeholder == T(hint));
            IEnumerator Tap(string name) { yield return Click(Find(name, H.Window) != null ? name : T(name), H.Window); }

            yield return Designate("");
            yield return Done(Compte.Create(), "compte créé");
            yield return Designate(Compte.Id);
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            string tail = " " + Random.Range(100, 999), rude = "Milan" + tail, seen = "Dora" + tail;
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Lou" + tail, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            yield return Done(Partie.Act("set_guided", new Obj { ["on"] = false }), "tchat libre");
            H.CloseWindow();
            yield return Until(() => Roles.Admin, "rôle ADMIN");
            Autre b = new Autre(), c = new Autre();
            yield return Done(b.Start(rude), "personne signalée");
            yield return Done(c.Start(seen), "témoin");

            // Chaque langue a sa ville : les deux personnes nous y rejoignent.
            if (Partie.Room.S("id") != "plaza")
                foreach (var o in new[] { b, c }) yield return Done(o.Do("travel", new Obj { ["room"] = Partie.Room.S("id") }), "même ville");

            // Un message du tchat porte son bouton Signaler.
            foreach (var said in new[] { "Salut", "Il fait beau", "Quelle jolie place", "On joue ?" })
            {
                yield return Done(b.Do("chat", new Obj { ["text"] = said }), "tchat : " + said);
                yield return new Pause(1);
            }
            yield return Done(b.Do("chat", new Obj { ["text"] = "Tu joues trop mal" }), "message déplacé");
            var flag = "Signaler le message de " + rude;
            yield return Until(() => Visible(H.Root.Q(flag)), "bouton Signaler sur le message");
            yield return new Pause(0.4f);
            yield return _shot("moderation_tchat");
            _check(!H.Over(new Vector2(Screen.width, Screen.height) * 0.5f), "le tchat ne couvre pas le milieu de l'écran");
            H.OpenHistory();
            yield return Until(() => Find(flag, H.Window) != null, "bouton Signaler dans l'historique du tchat");
            yield return Page("journal du tchat", "moderation_journal");
            H.CloseWindow();
            yield return Click(flag);
            yield return Until(() => Reads("Tu joues trop mal"), "message rappelé");
            yield return Page("signaler", "moderation_signaler");
            yield return Tap("Insultes ou harcèlement");
            yield return Until(() => H.Window?.Title == "Signalement enregistré", "signalement reçu");
            yield return Until(() => Visible(H.Root.Q("dossiers à lire")), "nombre de dossiers sur YAM Menu");
            _check(Reads(T("Nouveau signalement : " + Langue.Brut(rude)), H.Root), "notification de l'administrateur");
            _check(b.Link.State == "ouvert", "un signalement ne bannit pas");
            H.CloseWindow();

            // Preuves, puis bannissement avec un motif obligatoire.
            H.AdminWindow("dossiers");
            yield return Until(() => Find(T("Examiner")) != null, "signalement dans YAM Administration");
            yield return Page("signalements", "moderation_dossiers");
            yield return Tap("Examiner");
            yield return Until(() => H.Window?.Q("message signalé") != null, "message signalé dans les preuves");
            yield return Page("preuves", "moderation_preuves");
            yield return Tap("Bannir");
            yield return Until(() => Box("Motif, montré à la personne") != null, "fenêtre de bannissement");
            _check(Box("Motif, montré à la personne").value == T("Insultes ou harcèlement"), "motif repris du signalement");
            Box("Motif, montré à la personne").value = "  ";
            yield return Click("Bannir");
            yield return Click("Bannir");
            yield return new Pause(0.4f);
            _check(b.Link.State == "ouvert" && Box("Motif, montré à la personne") != null, "sans motif : refusé");
            Box("Motif, montré à la personne").value = "Insultes répétées";
            yield return Tap("7 jours");
            yield return new Pause(0.3f);
            _check(Box("Durée").value == "7", "sept jours");
            yield return Page("bannir", "moderation_bannir");
            yield return Click("Bannir");
            _check(b.Link.State == "ouvert", "un seul appui ne bannit pas");
            yield return Click("Bannir");
            yield return Until(() => { b.Link.Tick(0); return b.Link.State == "banni"; }, "déconnexion immédiate");
            _check(b.Link.Ban.S("raison") == "Insultes répétées" && Mathf.Abs(b.Link.Ban.I("fin") - (float)Partie.Now - 7 * 86400) < 60, "motif et date de fin reçus");
            yield return Until(() => !W.People.ContainsKey(b.Id), "la personne quitte la place");
            yield return Until(() => Reads(rude) && Reads("Insultes répétées") && Find("Débannir") != null, "liste des bannis");
            yield return Page("bannis", "moderation_bannis");
            _check(!Visible(H.Root.Q("dossiers à lire")), "plus rien à lire");
            yield return Click("Débannir");
            yield return Click("Débannir");
            yield return Until(() => Has("Personne n'est banni."), "personne débannie");
            H.AdminWindow("historique");
            yield return Until(() => Has("débannissement") || H.Window.Query<Label>().ToList().Any(l => l.text.Contains(T("débannissement"))), "historique des sanctions");
            yield return Page("historique", "moderation_sanctions");
            yield return Tap("Signalements");
            yield return Until(() => Find(T("Voir")) != null, "historique des signalements");
            yield return Page("historique 2", "moderation_historique");
            H.CloseWindow();

            // L'autre côté : ce compte est banni par un autre administrateur d'essai.
            yield return Designate(c.Id);
            var ban = new Obj { ["id"] = Partie.Me, ["heures"] = 48, ["raison"] = "Essai du bannissement", ["source"] = "", ["preuve"] = 0 };
            yield return Done(c.Do("admin_bannir", ban), "bannissement reçu");
            const string title = "Désolé, tu es banni de YAM World";
            yield return Until(() => H.Window?.Title == title, "écran du bannissement");
            _check(Reads("Essai du bannissement"), "motif affiché");
            _check(H.Window.Query<Label>().ToList().Any(l => l.text.Contains(System.DateTime.Now.AddHours(48).Day())), "date de fin affichée");
            yield return Page("banni", "moderation_banni");
            Box("Expliquez votre situation").value = "C'était un malentendu";
            yield return Tap("Envoyer");
            yield return Until(() => Has("Votre contestation est envoyée. Une personne va la lire."), "contestation envoyée");
            var back = Partie.GoOnline();
            yield return Until(() => back.IsCompleted, "nouvel essai de connexion", 20);
            yield return Until(() => H.Window?.Title == title && Has("Votre contestation est envoyée. Une personne va la lire."), "reconnexion refusée");
            var files = c.Do("admin_dossiers");
            yield return Done(files, "dossiers");
            var asked = files.Result.O("data").L("appels").Cast<Obj>().FirstOrDefault(x => x.S("texte") == "C'était un malentendu");
            _check(asked != null, "contestation dans YAM Administration");
            yield return Done(c.Do("admin_appel", new Obj { ["id"] = asked.I("id"), ["accepter"] = false, ["reponse"] = "Décision gardée" }), "refus");
            back = Partie.GoOnline();
            yield return Until(() => back.IsCompleted && Reads("Décision gardée"), "réponse affichée", 20);
            yield return Page("refus", "moderation_refus");
            yield return Done(c.Do("admin_debannir", new Obj { ["id"] = Partie.Me, ["raison"] = "" }), "débannissement");
            back = Partie.GoOnline();
            yield return Until(() => back.IsCompleted, "retour", 20);
            _check(back.Result && !Partie.Offline, "la personne débannie revient");
            yield return Designate("");
            foreach (var a in new[] { b, c }) a.Link.Stop();
            // Chaque action que le serveur peut écrire dans le journal.
            foreach (var act in new[] { "avertissement", "silence", "renvoi sur la place", "bannissement", "débannissement", "sanctions levées", "récompense", "événement lancé", "événement arrêté", "annonce", "signalement lu", "recours accepté", "recours refusé", "bannir", "lever", "refuser", "vu", "contenu" }) T($"29/12/2026 15:43 · {act} · {Langue.Brut("Milan")}");
            if (Langue.Id != "fr") Debug.Log("YAM modération, sans traduction : " + string.Join(" / ", Langue.Missing));
            _check(Langue.Missing.Count == 0, "modération entièrement traduite");
            yield return Done(Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" }), "compte d'essai supprimé");
            yield return Done(Partie.GoLocal(), "retour hors ligne");
        }
    }
}
