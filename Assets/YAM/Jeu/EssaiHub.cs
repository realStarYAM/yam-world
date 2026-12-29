using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace Yam
{
    /// VRoid Hub par le serveur, de bout en bout, contre un serveur local et un faux VRoid Hub : --ui=hubligne --serveur=http://localhost:8787
    public partial class EssaiInterface
    {
        IEnumerator HubOnline()
        {
#if YAM_VROID
            yield break;
#else
            var hub = (HubServeur)VroidHub.Source;
            string Worn() => W?.Me?.Avatar?.OwnFile ?? "";
            Button CardOf(string id) => H.Window?.Query<Button>().Where(b => b.userData as string == id).First();
            H.StudioWindow();
            yield return new Pause(0.8f);
            yield return Click("VRoid Hub", H.Window.Q<StudioAvatar>());
            _check(!hub.Configured && hub.Missing != "" && Find("Importer le fichier VRM") != null, "hors ligne : explication et importation manuelle");
            _check(H.Window.Query<Button>().Where(b => b.text == "Importer le fichier VRM").ToList().Count == 1, "page affichée une seule fois");
            yield return _shot("hors-ligne");
            H.CloseWindow();

            var made = Compte.Create();
            yield return Done(made, "compte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Zouk", ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            yield return Until(() => W.Me != null && W.Me.Avatar != null && W.Me.Avatar.Ready, "avatar en ligne", 40);
            yield return Until(() => hub.Configured, "VRoid Hub ouvert par le serveur", 10);

            // Le navigateur : pixiv renvoie vers la page de retour, qui rouvre l'application. Sur le Web, le vrai chemin est suivi.
            string opened = "";
            if (!Fond.Web) Navigateur.Opening = url => opened = url;
            IEnumerator Browser()
            {
                if (Fond.Web) yield break;
                yield return Until(() => opened != "", "page de connexion ouverte", 10);
                _check(opened.Contains("code_challenge_method=S256") && opened.Contains("state=m") && !opened.Contains("secret"), "adresse de connexion : PKCE, état, aucun secret");
                using var web = UnityWebRequest.Get(opened);
                web.redirectLimit = 0;
                yield return web.SendWebRequest();
                var back = web.GetResponseHeader("Location") ?? "";
                _check(back.StartsWith(Compte.Server + "/api/vroid/callback?"), "retour vers notre page");
                hub.Link("yamworld://vroidhub?code=faux1234&state=mfaux"); // un autre site essaie d'abord
                yield return new Pause(1);
                _check(!VroidHub.Connected, "réponse forgée refusée");
                opened = "";
                yield return Click("Se connecter avec pixiv");
                yield return Until(() => opened != "", "nouvelle page de connexion", 10);
                using var again = UnityWebRequest.Get(opened);
                again.redirectLimit = 0;
                yield return again.SendWebRequest();
                hub.Link("yamworld://vroidhub?" + new Uri(again.GetResponseHeader("Location")).Query.TrimStart('?'));
            }
            H.StudioWindow();
            yield return new Pause(0.8f);
            var a = H.Window.Q<StudioAvatar>();
            yield return Click("VRoid Hub", a);
            yield return _shot("connexion");
            yield return Click("Se connecter avec pixiv");
            yield return Browser();
            yield return Until(() => VroidHub.Connected && VroidHub.Account == "Zouk", "connecté", 20);
            yield return Until(() => CardOf("100") != null, "bibliothèque affichée", 10);
            _check(CardOf("119") != null && CardOf("120") == null, "vingt avatars à la fois");
            var thumb = VroidHub.Thumb(VroidHub.Get("vroidhub:100").Thumb);
            yield return Done(thumb, "vignette");
            _check(thumb.Result != null, "vignette affichée");
            yield return new Pause(0.6f);
            yield return _shot("liste");
            yield return Click("Voir plus");
            yield return Until(() => CardOf("123") != null, "suite de la liste", 10);
            yield return Click("Avatars aimés");
            yield return Until(() => CardOf("200") != null, "avatars aimés affichés", 10);
            foreach (var id in new[] { "202", "204", "206", "208" }) _check(CardOf(id) == null, "avatar non permis masqué : " + id);
            yield return Click("Mes avatars");
            yield return Until(() => CardOf("100") != null, "retour à mes avatars", 10);

            // VRM 1.0, puis VRM 0.x.
            foreach (var (id, format) in new[] { ("100", "VRM 1.0"), ("101", "VRM 0.x") })
            {
                yield return Click(CardOf(id), id);
                _check(a.Query<Label>().Where(l => l.text == VroidHub.Terms).First() != null && a.Query<Label>().Where(l => l.text.StartsWith(format)).First() != null, "conditions affichées : " + format);
                if (id == "100") yield return _shot("conditions");
                float t0 = Time.realtimeSinceStartup;
                yield return Click("J'accepte, charger l'avatar");
                yield return Until(() => !a.Busy && a.Chosen.File_ == "vroidhub:" + id, "avatar chargé : " + format, 40);
                Debug.Log($"YAM mesure : avatar VRoid Hub {format} chargé en {Time.realtimeSinceStartup - t0:0.0} s");
                if (id == "100") yield return new Pause(0.8f);
                if (id == "100") yield return _shot("apercu");
                if (id == "100") { yield return Click("VRoid Hub", a); yield return Until(() => CardOf("101") != null, "liste gardée", 10); }
            }
            // Les quatre thèmes demandés, sur la bibliothèque et les conditions.
            yield return Click("VRoid Hub", a);
            yield return Until(() => CardOf("100") != null, "liste encore là", 10);
            foreach (var t in new[] { "verre", "or_verre", "rgb", "rgb_or" })
            {
                Yvip.Try(Theme.GetVip(t) != null ? t : "");
                if (Theme.GetVip(t) == null) Reglages.Put("skin", t);
                yield return Until(() => Ui.T.Id == t, "thème : " + t);
                yield return new Pause(0.4f);
                yield return _shot("theme-" + t);
            }
            Yvip.Try("");
            Reglages.Put("skin", "classic");
            yield return new Pause(0.3f);
            yield return Click(CardOf("100"), "Naya du Hub");
            yield return Click("J'accepte, charger l'avatar");
            yield return Until(() => !a.Busy && a.Chosen.File_ == "vroidhub:100", "avatar rechargé", 40);
            yield return Click("Porter cet avatar");
            yield return Until(() => Worn() == "vroidhub:100", "avatar du Hub porté", 20);
            var state = Compte.Ask("vroid/etat");
            yield return Done(state, "état");
            _check(state.Result.S("choix") == "100", "choix retenu par le serveur");
            foreach (var g in new[] { "wave", "dance_swing" }) { W.Me.Avatar.Play(g); yield return new Pause(1.2f); }
            yield return _shot("danse");
            _ = Partie.Act("set_look", new Obj { ["look"] = P.O("look").With("chair", "chair_ville") });
            yield return Until(() => W.Me.Avatar.Rolling && Worn() == "vroidhub:100", "fauteuil roulant avec un avatar du Hub", 10);
            yield return new Pause(1.2f);
            yield return _shot("fauteuil");
            _check(!Json.Write(Partie.Profile).Contains("vroidhub") && !Json.Write(Partie.Room).Contains("vroidhub"), "les autres joueurs ne reçoivent rien de VRoid Hub");

            // Un autre appareil choisit un autre avatar : retrouvé à la prochaine liaison.
            yield return Done(Compte.Ask("vroid/choisir", new Obj { ["id"] = "101" }), "choix fait ailleurs");
            yield return Done(Partie.GoLocal(), "hors ligne");
            _check(!VroidHub.Connected && !hub.Configured, "hors ligne : compte VRoid Hub en attente");
            yield return Done(Partie.GoOnline(), "de nouveau en ligne");
            yield return Until(() => Reglages.S("model") == "vroidhub:101" && Worn() == "vroidhub:101" && VroidHub.Connected, "avatar de l'autre appareil retrouvé", 40);
            yield return new Pause(1);
            yield return _shot("autre-appareil");

            // Importation manuelle, puis déconnexion.
            H.StudioWindow();
            yield return new Pause(0.8f);
            a = H.Window.Q<StudioAvatar>();
            yield return Until(() => !a.Busy, "studio prêt", 40);
            if (!Fond.Web)
            {
                a.ImportFile(System.IO.Path.Combine(Catalogue.Root, "avatars", "sol.vrm"));
                yield return Until(() => !a.Busy && a.Chosen.File_.StartsWith(Bibliotheque.Root), "importation manuelle d'un VRM", 20);
            }
            yield return Click("VRoid Hub", a);
            yield return Click("Se déconnecter");
            yield return Until(() => !VroidHub.Connected && Reglages.S("model") == "" && Worn() == "", "déconnexion : avatar YAM remis", 10);
            yield return new Pause(0.8f);
            state = Compte.Ask("vroid/etat");
            yield return Done(state, "état après déconnexion");
            _check(!state.Result.B("lie") && state.Result.S("choix") == "", "liaison effacée du serveur");
            yield return _shot("deconnecte");
            Navigateur.Opening = null;
            yield return Done(Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" }), "compte supprimé");
            Compte.Forget();
            yield return Done(Partie.GoLocal(), "retour hors ligne");
            H.CloseWindow();
#endif
        }
    }
}
