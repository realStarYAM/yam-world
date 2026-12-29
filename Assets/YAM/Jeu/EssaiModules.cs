using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Essais des modules YVIP, Calendar, Wheel, Missions, Explorer et Links, à la souris, sur grand et petit écran.
    public partial class EssaiInterface
    {
        /// Profil tenu par l'autorité hors ligne : l'essai y change l'heure d'une mission ou le solde, ce que le client ne peut pas faire.
        static Obj Truth => ((LienLocal)Partie.Link).Core.Sessions["local"].Profile;

        IEnumerator Rich(int yams, int iams)
        {
            Truth["coins"] = (double)yams;
            Truth["iams"] = (double)iams;
            Profil.OpenBooks(Truth); // sans ses livres de comptes, l'autorité annule aussitôt ce solde
            yield return Partie.Act("set_guided", new Obj { ["on"] = true }, true);
            yield return Until(() => P.I("coins") == yams, "solde d'essai");
        }

        IEnumerator Page(string label, string shot)
        {
            yield return Until(() => !Apercu.Working, "images : " + label, 30);
            yield return new Pause(0.3f);
            // Chaque bouton doit tenir en largeur ; la hauteur se fait défiler.
            foreach (var b in H.Window.Query<Button>().ToList().Where(Visible))
            {
                var r = b.worldBound;
                if (r.xMin < Hud.Marge.x - 1 || r.xMax > Hud.Full.x - Hud.Marge.y + 1) _check(false, $"largeur ({label}) : {b.name} {b.text} {r}");
                foreach (var l in b.Query<Label>().ToList().Where(Visible)) if (l.worldBound.xMax > r.xMax + 2 || l.worldBound.yMax > r.yMax + 3) _check(false, $"texte hors du bouton ({label}) : {l.text} {l.worldBound} dans {r}");
            }
            foreach (var l in H.Window.Query<Label>().ToList().Where(Visible)) if (l.worldBound.xMax > Hud.Full.x - Hud.Marge.y + 1) _check(false, $"texte coupé ({label}) : {l.text}");
            yield return _shot(shot);
        }

        // --- YVIP et thèmes dorés -------------------------------------------------------------------------

        IEnumerator Member()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            Reglages.Put("skin", "verre");
            _check(!Yvip.On && !Visible(H.Root.Q("badge YVIP")), "pas de badge avant l'achat");

            // L'aperçu est ouvert à tous, l'utilisation non.
            H.SettingsWindow();
            yield return new Pause(0.3f);
            yield return Click("Interface");
            yield return new Pause(0.3f);
            yield return Click("Thèmes YVIP");
            yield return new Pause(0.3f);
            _check(Find("Utiliser Liquid Glass Or")?.enabledSelf == false && Find("Utiliser RGB Or")?.enabledSelf == false, "thèmes verrouillés sans YVIP");
            yield return Page("thèmes YVIP", "or_verrouille");
            foreach (var t in Theme.Vips)
            {
                yield return Click("Essayer " + t.Name);
                yield return Until(() => Ui.T.Id == t.Id, "aperçu : " + t.Name);
                yield return new Pause(0.4f);
                yield return _shot("apercu_" + t.Id);
                yield return Click("Essayer " + t.Name);
                yield return Until(() => Ui.T.Id == "verre", "aperçu arrêté");
                yield return new Pause(0.5f); // la page se redessine
            }
            var refused = Partie.Act("vip_style", new Obj { ["theme"] = "rgb_or", ["bubble"] = "", ["card"] = "" }, true);
            yield return Done(refused, "demande forcée envoyée");
            _check(refused.Result.S("error") == "vip_only", "thème refusé par l'autorité : " + refused.Result.S("error"));
            Reglages.Put("skin", "or_verre");
            yield return null;
            _check(!Ui.T.Vip, "un réglage forcé sur l'appareil ne donne pas le thème");
            Reglages.Put("skin", "verre");
            _check(Truth.O("vip").I("until") == 0, "aucun droit donné par l'aperçu");

            // Achat, confirmation, annulation.
            yield return Rich(1000, 5000);
            H.VipWindow();
            yield return Page("YVIP", "yvip");
            yield return Click("Avantages");
            yield return Page("avantages", "yvip_avantages");
            yield return Click("Formules");
            yield return Click("YVIP 365 jours");
            _check(Find("Confirmer")?.enabledSelf == false, "solde insuffisant : achat impossible");
            yield return Click("Annuler");
            yield return Click("YVIP 7 jours");
            yield return _shot("yvip_confirmer");
            yield return Click("Annuler");
            _check(P.I("coins") == 1000, "annuler ne dépense rien");
            yield return Click("YVIP 7 jours");
            yield return Click("Confirmer");
            yield return Until(() => Yvip.On, "YVIP actif");
            _check(P.I("coins") == 800 && Yvip.Days == 7, $"200 YAMS payés, {Yvip.Days} jours restants");
            yield return new Pause(0.4f);
            _check(Visible(H.Root.Q("badge YVIP")) && Reads("Encore 7 jours"), "badge et durée affichés");
            _check(W.Me.Vip, "badge au-dessus de la tête");
            yield return Page("YVIP actif", "yvip_actif");
            yield return Click("Mon style");
            yield return Page("style", "yvip_style");
            yield return Click("Bulles de chat : " + ((Obj)Modules.Yvip.L("bubbles")[0]).S("name"));
            yield return Until(() => Yvip.Bubble == ((Obj)Modules.Yvip.L("bubbles")[0]).S("id"), "bulle choisie");
            yield return Click("Carte de profil YAMIN : " + ((Obj)Modules.Yvip.L("cards")[1]).S("name"));
            yield return Until(() => P.O("vip").S("card") == ((Obj)Modules.Yvip.L("cards")[1]).S("id"), "carte choisie");
            H.CloseWindow();
            yield return Partie.Act("quick", new Obj { ["index"] = 0 }, true);
            yield return new Pause(0.5f);
            yield return _shot("yvip_bulle");

            // Les deux thèmes, dans tout le jeu.
            foreach (var t in Theme.Vips)
            {
                H.SettingsWindow(4, true);
                yield return new Pause(0.3f);
                yield return Click("Utiliser " + t.Name);
                yield return Until(() => Ui.T.Id == t.Id && Yvip.Get("theme") == t.Id, "thème utilisé : " + t.Name);
                _check(Reglages.S("skin") == "verre", "le thème habituel est gardé");
                yield return new Pause(0.4f);
                yield return Page("réglages " + t.Name, t.Id + "_reglages");
                H.CloseWindow();
                yield return new Pause(0.3f);
                yield return _shot(t.Id + "_monde");
                H.ShopWindow("yvip");
                yield return Page("rayon YVIP " + t.Name, t.Id + "_boutique");
                H.MenuWindow();
                yield return Page("menu " + t.Name, t.Id + "_menu");
                H.CloseWindow();
            }
            // RGB Or : mouvement lent, coupé à la demande ; le verre doré est immobile.
            float at = Decor.Clock;
            yield return new Pause(0.8f);
            _check(Decor.Clock > at + 0.3f, "bordures animées");
            H.SettingsWindow(4, true);
            yield return new Pause(0.3f);
            yield return Click("Bordures animées");
            _check(!Reglages.B("anime"), "effets animés désactivés");
            yield return null;
            at = Decor.Clock;
            yield return new Pause(0.6f);
            _check(Decor.Clock == at, "bordures fixes");
            H.Window.Q<Slider>("Intensité lumineuse").value = 0.3f;
            yield return new Pause(0.3f);
            _check(Mathf.Abs(Theme.Shine - 0.3f) < 0.02f, $"intensité réglée : {Theme.Shine:0.00}");
            yield return _shot("rgb_or_doux");
            Reglages.Put("eclat", 1.0);
            Reglages.Put("anime", true);
            yield return Yvip.Style("theme", "or_verre");
            yield return null;
            at = Decor.Clock;
            yield return new Pause(0.6f);
            _check(Decor.Clock == at, "Liquid Glass Or immobile");

            // Fin du YVIP : tout revient seul.
            Truth.O("vip")["until"] = (double)Partie.Now + 2;
            yield return Partie.Act("set_guided", new Obj { ["on"] = true }, true);
            yield return Until(() => !Yvip.On && Ui.T.Id == "verre", "expiration : retour au thème habituel", 8);
            yield return Until(() => Reads("thème habituel est de retour", H.Root), "fin du YVIP annoncée", 2);
            yield return new Pause(0.4f);
            _check(!Visible(H.Root.Q("badge YVIP")), "badge retiré");
            H.CloseWindow();
        }

        // --- Calendar et Wheel ------------------------------------------------------------------------------

        IEnumerator Gifts()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            H.CalendarWindow();
            yield return Page("calendrier", "calendrier");
            foreach (var c in Modules.Calendars(Partie.Now))
            {
                int today = Modules.Today(Partie.Now) - c.Start;
                H.CalendarWindow(c.Key);
                yield return new Pause(0.4f);
                _check(Find($"Case {today + 1}")?.enabledSelf == true, "case du jour prête : " + c.Key);
                if (today + 1 < c.Days) _check(Find($"Case {today + 2}, verrouillée")?.enabledSelf == false, "case de demain verrouillée : " + c.Key);
                if (today + 1 < c.Days)
                {
                    var soon = Partie.Act("calendar_open", new Obj { ["cal"] = c.Key, ["box"] = today + 1, ["vip"] = false }, true);
                    yield return Done(soon, "demande en avance envoyée");
                    _check(!soon.Result.B("ok"), "l'autorité refuse la case de demain");
                }
                var path = (Obj)Modules.Calendar.L("paths")[1];
                yield return Click(path.S("name"));
                yield return Until(() => P.O("calendars").O(c.Key)?.S("path") == path.S("id"), "parcours choisi");
                yield return new Pause(0.4f);
                yield return Page(c.Key, "calendrier_" + c.Key.Split('-')[0]);
                long before = P.I("coins") + P.I("iams");
                yield return Click($"Case {today + 1}");
                yield return Until(() => P.O("calendars").O(c.Key).L("open").Count == 1, "case ouverte");
                yield return new Pause(0.4f);
                _check(Find($"Case {today + 1}, ouverte")?.enabledSelf == false && Reads("Reçu : ", H.Root), "case ouverte une seule fois");
                yield return Click("Cases YVIP");
                yield return new Pause(0.3f);
                _check(Find($"Case {today + 1}")?.enabledSelf == false && Find("Découvrir YVIP") != null, "cases YVIP réservées");
            }
            yield return Page("cases YVIP", "calendrier_yvip");

            // Roue : le lot affiché est celui de l'autorité.
            H.WheelWindow();
            yield return Page("roue", "roue");
            _check(H.Window.Q("chances").childCount == Modules.Wheel.L("prizes").Count, "chance de chaque lot affichée");
            yield return Click("tourner");
            yield return new Pause(1);
            yield return _shot("roue_tourne");
            yield return Until(() => H.Window.Q<Label>("résultat").text.StartsWith("Gagné"), "lot annoncé", 8);
            _check(P.L("spins").Count == 1 && Find("tourner").enabledSelf == false, "un seul tour par jour");
            _check(H.Window.Q<Label>("compte à rebours").text.StartsWith("Prochain tour dans"), "compte à rebours");
            yield return _shot("roue_gagne");
            var again = Partie.Act("wheel_spin", null, true);
            yield return Done(again, "deuxième demande envoyée");
            _check(!again.Result.B("ok"), "deuxième tour refusé par l'autorité");
            // Sans animations : résultat immédiat.
            Reglages.Put("calm", true);
            Truth.L("spins").Clear();
            yield return Partie.Act("set_guided", new Obj { ["on"] = true }, true);
            H.WheelWindow();
            yield return new Pause(0.4f);
            yield return Click("tourner");
            _check(H.Window.Q<Label>("résultat").text.StartsWith("Gagné"), "roue sans animation : résultat immédiat");
            Reglages.Put("calm", false);
            H.CloseWindow();
        }

        // --- Missions -----------------------------------------------------------------------------------------

        IEnumerator Quests()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            H.MissionsWindow();
            yield return Page("missions", "missions");
            yield return Click("Commencer : Promenade de Yamou");
            yield return Until(() => P.O("missions").L("active").Count == 1, "mission commencée");
            yield return new Pause(0.4f);
            _check(Find("Recevoir : Promenade de Yamou")?.enabledSelf == false, "récompense verrouillée");
            var early = Partie.Act("mission_claim", new Obj { ["id"] = "promenade" }, true);
            yield return Done(early, "demande en avance envoyée");
            _check(!early.Result.B("ok"), "l'autorité refuse une récompense en avance");
            _check(W.Me.Pet != null, "Yamou accompagne l'avatar");
            yield return Click("Commencer : Reporter du potager");
            yield return Until(() => P.O("missions").L("active").Count == 2, "deux missions");
            yield return new Pause(0.3f);
            yield return Page("missions en cours", "missions_encours");
            H.CloseWindow();
            // Marche réelle : la progression vient de l'autorité.
            var from = Vector2Int.RoundToInt(W.Me.Pos);
            var goal = from;
            foreach (var d in new[] { new Vector2Int(4, 0), new Vector2Int(-4, 0), new Vector2Int(0, 4), new Vector2Int(0, -4), new Vector2Int(3, 0), new Vector2Int(0, 3) }) if (W.Grid.Free(from + d)) { goal = from + d; break; }
            yield return Floor(goal.x, goal.y);
            yield return Until(() => ((Obj)P.O("missions").L("active")[0]).I("n") >= 2, "pas comptés par l'autorité", 8);
            yield return new Pause(0.8f);
            _check(Vector3.Distance(W.Me.Pet.transform.position, W.Me.transform.position) < 2.2f, "Yamou suit");
            W.Rig.SetThird(true);
            yield return new Pause(1.5f);
            yield return _shot("yamou");
            // Conditions remplies et durée passée : la récompense s'ouvre.
            var a = Truth.O("missions").L("active").Cast<Obj>().First(x => x.S("id") == "promenade");
            a["n"] = 60.0;
            a["t0"] = (double)Partie.Now - 400;
            yield return Partie.Act("set_guided", new Obj { ["on"] = true }, true);
            H.MissionsWindow();
            yield return new Pause(0.4f);
            int y = P.I("coins"), i = P.I("iams");
            yield return Click("Recevoir : Promenade de Yamou");
            yield return Until(() => P.I("coins") == y + 8 && P.I("iams") == i + 60, $"récompense : {P.I("coins") - y} YAMS et {P.I("iams") - i} IAMS");
            yield return new Pause(0.4f);
            _check(Reads("Faite aujourd'hui") && Find("Commencer : Promenade de Yamou") == null, "une fois par jour");
            _check(W.Me.Pet == null, "Yamou rentre au potager");
            yield return Click("Abandonner : Reporter du potager");
            yield return Until(() => P.O("missions").L("active").Count == 0, "mission abandonnée");
            H.CloseWindow();
        }

        // --- Explorer, terrains et maisons -----------------------------------------------------------------------

        IEnumerator Atlas_()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            yield return Rich(3000, 5000);
            H.ExplorerWindow();
            foreach (var tab in new[] { "Officiels", "Populaires", "Nouveautés", "Événements", "Concours", "Favoris", "Historique", "Mes maisons" })
            {
                yield return Click(tab);
                yield return new Pause(0.3f);
                yield return Page(tab, "explorer_" + tab.ToLower().Split(' ')[0]);
            }
            _check(H.Window.Q("lieux").Query<Button>().ToList().Count >= 1, "ma maison est dans la liste");
            // Achat d'un terrain depuis Explorer.
            yield return Click("Créer un nouveau lieu");
            yield return Until(() => H.Window?.Title == "YAM Shop", "vers les terrains");
            yield return Page("terrains", "terrains");
            var def = Modules.Lands.O("terrain_jardin");
            yield return Click("Voir : " + def.S("name"));
            yield return Page("fiche terrain", "terrain_fiche");
            yield return Click("Payer en YAMS");
            yield return Click("Confirmer");
            yield return Until(() => P.L("lots").Count == 1 && P.I("coins") == 3000 - def.I("price"), "terrain acheté");
            yield return Click("Y aller");
            string lot = Modules.PlaceId(Partie.Me, ((Obj)P.L("lots")[0]).I("id"));
            yield return Until(() => Partie.Room.S("id") == lot && W.Me != null, "arrivée sur le terrain", 15);
            yield return new Pause(1.2f);
            H.CloseWindow();
            if (!W.Editing) yield return Click("Maison");
            yield return Until(() => W.Editing, "aménagement du terrain");
            yield return new Pause(0.4f);
            yield return _shot("terrain_amenager");
            Obj Lot() => (Obj)P.L("lots")[0];
            int w = Lot().I("w"), h = Lot().I("h");
            yield return Click($"Dimensions : {w} x {h}");
            yield return Click("Agrandir : Largeur");
            yield return Click("Agrandir : Largeur");
            yield return Click("Agrandir : Longueur");
            yield return Page("dimensions", "terrain_dimensions");
            yield return Click("Appliquer");
            yield return Until(() => Lot().I("w") == w + 2 && Lot().I("h") == h + 1, "nouvelles dimensions enregistrées");
            yield return Until(() => W.Place != null && W.Me != null && Partie.Room.O("home")?.I("w") == w + 2, "terrain redessiné", 10);
            _check(P.O("home").I("w") != w + 2 || P.O("home").I("h") != h + 1, "la maison principale ne change pas");
            yield return new Pause(1);
            yield return Click("Nom et catégorie");
            yield return new Pause(0.3f);
            var name = (string)Modules.M.L("PLACE_NAMES")[0];
            yield return Click(name);
            yield return Until(() => Lot().S("name") == name, "nom choisi");
            yield return new Pause(0.3f);
            yield return Click((string)Modules.M.O("PLACE_KINDS")["jardin"]);
            yield return Until(() => Lot().S("kind") == "jardin", "catégorie choisie");
            yield return new Pause(0.3f);
            yield return Page("nom du lieu", "terrain_nom");
            H.CloseWindow();
            // Des meubles posés sur le terrain, pas dans la maison.
            int mine = P.O("home").L("items").Count, n = 0;
            for (int x = 1; x < Lot().I("w") - 1 && n < 8; x += 2)
                for (int y = 1; y < Lot().I("h") - 1 && n < 8; y += 2)
                {
                    var id = P.O("furniture").FirstOrDefault(f => Obj.Int(f.Value) > 0 && !Catalogue.Flat(f.Key) && Catalogue.Footprint(f.Key, 0) == Vector2Int.one).Key ?? "";
                    if (id == "") { Truth.O("furniture")["pouf"] = 8.0; id = "pouf"; }
                    var t = Partie.Act("home_place", new Obj { ["item"] = id, ["x"] = x, ["y"] = y, ["rot"] = 0 }, true);
                    yield return Done(t, "meuble demandé");
                    if (t.Result.B("ok")) n++;
                }
            yield return new Pause(0.6f);
            _check(Lot().L("items").Count == n && n >= 6 && P.O("home").L("items").Count == mine, $"{n} meubles sur le terrain, aucun dans la maison");
            if (W.Editing && Find("Terminer") != null) yield return Click("Terminer");
            yield return new Pause(0.6f);
            yield return _shot("terrain_monde");
            // Aperçu, favori, recherche.
            H.ExplorerWindow("miens");
            yield return new Pause(0.4f);
            yield return Click("Voir : " + name);
            yield return Until(() => H.Window?.Title == name && !Apercu.Working, "aperçu du lieu", 20);
            yield return new Pause(0.4f);
            yield return Page("aperçu du lieu", "lieu_apercu");
            yield return Click("Ajouter aux favoris");
            yield return Until(() => P.L("favs").Contains(lot), "favori ajouté");
            yield return new Pause(0.4f);
            yield return Click("Retour");
            yield return Click("Favoris");
            yield return new Pause(0.4f);
            _check(Find("Voir : " + name) != null, "favori retrouvé");
            H.Window.Q<TextField>("Chercher un lieu ou une personne").value = "café";
            yield return Click("Chercher");
            yield return new Pause(0.4f);
            _check(H.Window.Q("lieux").Query<Button>().ToList().Any(b => b.name.ToLower().Contains("café")), "recherche par nom");
            yield return Page("recherche", "explorer_recherche");
            var card = H.Window.Q("lieux").Query<Button>().ToList().First();
            yield return Click(card, "lieu trouvé");
            yield return new Pause(0.4f);
            yield return Page("lieu officiel", "lieu_officiel");
            yield return Click("Y aller");
            yield return Until(() => Partie.Room.S("id") == "cafe", "voyage depuis Explorer", 15);
            yield return new Pause(0.8f);
            H.ExplorerWindow("historique");
            yield return new Pause(0.4f);
            _check(Find("Voir : " + name) != null, "historique des lieux");
            H.OpenCollections();
            yield return Page("collections", "collections");
            H.CloseWindow();
        }

        // --- YAM Links et YAM Friends, avec un serveur ------------------------------------------------------------------

        IEnumerator Ties_()
        {
            yield return Done(Compte.Create(), "compte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            string me = "Lila " + UnityEngine.Random.Range(100, 999), other = "Noa " + UnityEngine.Random.Range(100, 999);
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = me, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            var b = new Autre();
            yield return Done(b.Start(other), "deuxième personne");
            yield return Done(Partie.Act("yamin_nombre", null, true), "YAMIN prêt");
            yield return Done(b.Do("yamin_demander", new Obj { ["id"] = Partie.Me }), "demande d'ami");
            yield return Done(Partie.Act("yamin_repondre", new Obj { ["id"] = b.Id, ["oui"] = true }), "amis");
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            H.YaminWindow("liens");
            yield return Until(() => Reads("Mes liens (0)"), "aucun lien au départ");
            yield return Page("liens", "liens");
            yield return Click("Proposer un lien");
            yield return Until(() => Find("Choisir") != null, "choix de l'ami");
            yield return Click("Choisir");
            yield return Until(() => H.Window.Query<Scene>().ToList().Count == 2 && H.Window.Query<Scene>().ToList().All(s => s.Avatar.Ready), "les deux avatars en relief", 25);
            _check(Find("Couple virtuel")?.enabledSelf == true, "couple virtuel ouvert entre adultes");
            yield return Click("Jumeau ou jumelle");
            yield return new Pause(0.6f);
            yield return Page("proposer un lien", "liens_proposer");
            yield return Click("Envoyer la proposition");
            yield return Until(() => Reads("Propositions envoyées"), "proposition envoyée");
            _check(Reads("Mes liens (0)"), "aucun lien sans accord");
            yield return Done(b.Do("yamin_lien_repondre", new Obj { ["id"] = Partie.Me, ["oui"] = true }), "l'autre accepte");
            H.YaminWindow("liens");
            yield return Until(() => Reads("Mes liens (1)"), "lien créé avec l'accord des deux");
            yield return new Pause(0.4f);
            yield return Page("liens en place", "liens_accepte");
            H.YaminWindow("profil", b.Id);
            yield return Until(() => H.Window.Q("liens du profil") != null, "lien visible sur le profil");
            yield return new Pause(0.8f);
            yield return Page("profil avec lien", "liens_profil");
            H.YaminWindow("liens");
            yield return Until(() => Find("Retirer ce lien") != null, "bouton retirer");
            yield return Click("Retirer ce lien");
            yield return Click("Retirer ce lien");
            yield return Until(() => Reads("Mes liens (0)"), "lien retiré par une seule personne");
            // Proposition reçue, puis refusée.
            yield return Done(b.Do("yamin_lier", new Obj { ["id"] = Partie.Me, ["genre"] = "famille" }), "proposition reçue");
            yield return Until(() => Yamin.Ties == 1, "proposition signalée");
            H.YaminWindow("liens");
            yield return Until(() => Find("Refuser") != null, "réponse possible");
            yield return Page("proposition reçue", "liens_recu");
            yield return Click("Refuser");
            yield return Until(() => Reads("Mes liens (0)") && Find("Refuser") == null, "refus respecté");

            // Friends : en ligne, invitation, blocage et liste des personnes bloquées.
            yield return Click("Amis");
            yield return Until(() => Reads("Amis en ligne (1)"), "ami en ligne");
            yield return Page("amis", "amis");
            if (Find("Inviter ici") != null)
            {
                yield return Click("Inviter ici");
                yield return Until(() => b.News.Any(x => x.S("genre") == "invitation") || Pump(b), "invitation reçue par l'ami");
            }
            H.CloseWindow();
            yield return Done(b.Do("travel", new Obj { ["room"] = "garden" }), "l'ami part au jardin");
            yield return Done(b.Do("yamin_inviter", new Obj { ["id"] = Partie.Me }), "l'ami invite");
            yield return Until(() => H.Window?.Title.EndsWith("vous invite") == true, "invitation affichée");
            _check(Partie.Room.S("id") != "garden", "aucun déplacement sans accord");
            yield return _shot("invitation");
            yield return Click("Rejoindre");
            yield return Until(() => Partie.Room.S("id") == "garden", "invitation acceptée", 15);
            yield return Done(Partie.Act("block", new Obj { ["id"] = b.Id }), "blocage");
            H.YaminWindow("bloques");
            yield return Until(() => Find("Débloquer") != null, "liste des personnes bloquées");
            yield return Page("bloqués", "bloques");
            yield return Click("Débloquer");
            yield return Click("Débloquer");
            yield return Until(() => Reads("Personne n'est bloqué"), "personne débloquée");
            H.CloseWindow();
            b.Link.Stop();
            yield return Done(Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" }), "compte d'essai supprimé");
            yield return Done(Partie.GoLocal(), "retour hors ligne");
        }
    }
}
