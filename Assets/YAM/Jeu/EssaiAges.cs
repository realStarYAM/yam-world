using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Inscription avec l'âge, écrans protégés, puis interactions à deux, avec le serveur d'essai.
    public partial class EssaiInterface
    {
        IEnumerator Ages()
        {
            string T(string s) => Langue.T(s);
            bool Has(string s) => Reads(T(s));
            TextField Box(string hint) => H.Window?.Query<TextField>().ToList().FirstOrDefault(f => f.textEdition.placeholder == T(hint));
            IEnumerator Tap(string name) { yield return Click(Find(name, H.Window) != null ? name : T(name), H.Window); }
            IEnumerator Sign(string nick, string kind, DateTime at)
            {
                H.OnlineWindow();
                yield return Tap("Créer mon compte");
                yield return Until(() => Box("Le jour") != null, "formulaire d'inscription");
                Box("Votre pseudo").value = nick;
                yield return Tap(kind);
                (Box("Le jour").value, Box("Le mois").value, Box("L'année").value) = (at.Day.ToString(), at.Month.ToString(), at.Year.ToString());
                yield return new Pause(0.2f);
            }
            var now = DateTime.UtcNow;
            string tail = " " + UnityEngine.Random.Range(100, 999);

            // Douze ans : le formulaire, puis un monde sans texte ni interaction romantique.
            H.OnlineWindow();
            yield return Tap("Créer mon compte");
            yield return Tap("Continuer");
            _check(Has("Choisissez un pseudo."), "pseudo demandé");
            Box("Votre pseudo").value = "Lina" + tail;
            yield return Tap("Continuer");
            _check(Has("Choisissez garçon, fille ou autre."), "genre demandé");
            yield return Tap("Fille");
            (Box("Le jour").value, Box("Le mois").value, Box("L'année").value) = ("31", "2", "2014");
            yield return Tap("Continuer");
            _check(Has("Cette date de naissance n'existe pas."), "date impossible refusée");
            yield return _shot("inscription");
            yield return Sign("Lina" + tail, "Fille", now.AddYears(-12));
            yield return Tap("Continuer");
            yield return Until(() => Has("Vérifiez votre date de naissance") || Has("Vous ne pourrez plus la changer vous-même."), "date relue");
            yield return _shot("verification");
            yield return Tap("Cette date est juste");
            yield return Until(() => Find(T("Je l'ai gardée"), H.Window) != null, "clé de secours", 10);
            yield return Tap("Je l'ai gardée");
            yield return new Pause(0.5f);
            if (Find(T("Commencer une nouvelle partie"), H.Window) != null) yield return Tap("Commencer une nouvelle partie");
            yield return Until(() => Partie.Age == "enfant" && Box("Votre pseudo") != null, "tranche d'âge reçue, création du personnage", 20);
            _check(Box("Votre pseudo").value == "Lina" + tail, "pseudo de l'inscription repris");
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Lina" + tail, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            yield return Done(Partie.Act("set_guided", new Obj { ["on"] = false }), "chat guidé coupé");
            var a = new Autre();
            yield return Done(a.Start("Marc" + tail), "adulte arrivé");
            if (Partie.Room.S("id") != "plaza") yield return Done(a.Do("travel", new Obj { ["room"] = Partie.Room.S("id") }), "même ville");
            yield return Until(() => W.Me?.Avatar?.Ready == true && W.People.ContainsKey(a.Id), "avatars prêts", 40);
            _check(!H.Root.Query<TextField>().ToList().First(f => f.textEdition.placeholder == T("Tchat dès 16 ans")).enabledSelf, "tchat fermé avant 16 ans");
            _check(Find(T("Phrases rapides")) == null, "phrases rapides cachées");
            var said = 0;
            void Heard(string ev, Obj d) { if (ev == "chat") said++; }
            Partie.Event += Heard;
            yield return Done(a.Do("chat", new Obj { ["text"] = "Bonjour" }), "un adulte parle");
            yield return new Pause(0.6f);
            Partie.Event -= Heard;
            _check(said == 0, "rien n'est reçu avant 16 ans");
            W.PersonOpen(a.Id);
            yield return new Pause(0.6f);
            _check(Find(T("Faire un câlin"), H.Window) != null && Find(T("Embrasser"), H.Window) == null && Find(T("Faire un bisou"), H.Window) == null && Find(T("Déclarer son amour"), H.Window) == null, "interactions romantiques cachées");
            yield return _shot("fiche_enfant");
            yield return Tap("Faire un câlin");
            yield return new Pause(0.8f);
            _check(W.Me.Avatar.Emote == "", "câlin avec un adulte refusé");
            H.YaminWindow("messages");
            yield return Until(() => Has(Hud.NoChat), "messages privés fermés");
            yield return _shot("messages_enfant");
            H.SettingsWindow();
            yield return new Pause(0.4f);
            _check(Has("Invitations des autres joueurs") && Find(T("Toutes"), H.Window) == null, "réglage des invitations");
            yield return _shot("securite_enfant");
            H.CloseWindow();

            // Moins de dix ans : refusé, et l'appareil s'en souvient.
            a.Link.Stop();
            yield return Done(Partie.GoLocal(), "hors ligne");
            Compte.Forget();
            yield return Sign("Petit" + tail, "Garçon", now.AddYears(-9));
            yield return Tap("Continuer");
            yield return Tap("Cette date est juste");
            yield return Until(() => Has("Le jeu en ligne est ouvert à partir de 10 ans."), "inscription refusée avant 10 ans", 10);
            yield return _shot("refus");
            _check(!Compte.Has && Compte.Young, "aucun compte créé");
            H.OnlineWindow();
            yield return Tap("Créer mon compte");
            _check(Has("Le jeu en ligne est ouvert à partir de 10 ans."), "second essai refusé sur cet appareil");
        }

        /// Interactions entre deux adultes : fiche, sept gestes, refus, fauteuils.
        IEnumerator Pairs()
        {
            string T(string s) => Langue.T(s);
            IEnumerator Tap(string name) { yield return Click(Find(name, H.Window) != null ? name : T(name), H.Window); }
            string tail = " " + UnityEngine.Random.Range(100, 999);
            yield return Done(Compte.Create(), "compte adulte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Alba" + tail, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            _check(Partie.Tender, "interactions romantiques ouvertes à un adulte");
            var b = new Autre();
            yield return Done(b.Start("Bruno" + tail), "autre adulte");
            if (Partie.Room.S("id") != "plaza") yield return Done(b.Do("travel", new Obj { ["room"] = Partie.Room.S("id") }), "même ville");
            yield return Until(() => W.Me?.Avatar?.Ready == true && W.People.TryGetValue(b.Id, out var p) && p.Avatar.Ready, "avatars prêts", 40);
            H.AgeWindow();
            yield return new Pause(0.4f);
            yield return _shot("declaration");
            H.CloseWindow();
            W.PersonOpen(b.Id);
            yield return new Pause(0.8f);
            _check(Hud.Duos.All(d => Find(T(d.name), H.Window) != null), "les interactions sont proposées");
            yield return _shot("fiche_adulte");
            H.CloseWindow();
            foreach (var (id, _, _) in Hud.Duos) yield return Together(b, id, "");

            // Invitation reçue : la fenêtre, le refus, puis l'attente avant une nouvelle invitation.
            yield return Done(b.Do("duo", new Obj { ["id"] = Partie.Me, ["kind"] = "bisou" }), "invitation envoyée");
            yield return Until(() => H.Window != null && Find(T("Non merci"), H.Window) != null, "invitation affichée");
            yield return _shot("invitation");
            yield return Tap("Non merci");
            yield return new Pause(0.5f);
            var again = b.Do("duo", new Obj { ["id"] = Partie.Me, ["kind"] = "bisou" });
            yield return Done(again, "nouvelle demande");
            _check(again.Result.S("error") == "duo_closed", "refus respecté");

            // En fauteuil : une personne, puis les deux.
            yield return Partie.Act("set_look", new Obj { ["look"] = P.O("look").Copy().With("chair", "chair_epilot") }, true);
            yield return Until(() => W.Me.Avatar.Rolling && W.Me.Avatar.Body != null, "en fauteuil");
            foreach (var id in new[] { "calin", "bisou", "danse" }) yield return Together(b, id, "_fauteuil");
            yield return Done(b.Do("set_look", new Obj { ["look"] = Catalogue.DefaultLook().With("chair", "chair_epilot") }), "l'autre aussi");
            yield return Until(() => W.People[b.Id].Avatar.Rolling && W.People[b.Id].Avatar.Body != null, "deux fauteuils");
            foreach (var id in new[] { "calin", "embrasser", "danse" }) yield return Together(b, id, "_fauteuils");
        }

        /// Une interaction complète : on invite, l'autre accepte, les corps se rejoignent.
        IEnumerator Together(Autre b, string kind, string mark)
        {
            var o = W.People[b.Id];
            W.Rig.Zoom(1.5f);
            W.Invite(b.Id, kind);
            yield return new Pause(0.3f);
            yield return Done(b.Do("duo", new Obj { ["id"] = Partie.Me, ["kind"] = kind }), "accepté : " + kind);
            string id = kind == "main" ? "shake" : "duo_" + kind;
            yield return Until(() => W.Me.Avatar.Emote.StartsWith(id) && o.Avatar.Emote.StartsWith(id), "geste à deux : " + kind + mark, 25);
            yield return new Pause(1.9f);
            Vector3 x = W.Me.Body.position, y = o.Body.position;
            float far = Vector3.Distance(x, y);
            _check(kind == "main" || kind == "amour" || kind == "danse" ? far > 0.5f && far < 1.05f : far > 0.22f && far < 1.15f, $"{kind}{mark} : {far:0.00} m entre les deux");
            yield return _shot(kind + mark);
            if (kind == "danse") { yield return new Pause(1.6f); yield return _shot(kind + mark + "_2"); }
            yield return Until(() => W.Me.Avatar.Emote == "" && o.Avatar.Emote == "", "geste terminé : " + kind, 12);
            yield return new Pause(0.9f);
            _check(W.Me.Body.localPosition.magnitude < 0.02f, "retour à sa place : " + kind + mark);
        }
    }
}
