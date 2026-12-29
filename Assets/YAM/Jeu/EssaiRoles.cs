using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Rôles ADMIN, YVIP et NORMAL à l'écran, avec le vrai serveur d'essai. `--admin=fichier` : là où l'essai désigne son compte, comme on le fait dans Cloudflare.
    public partial class EssaiInterface
    {
        static string AdminFile => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--admin="))?.Substring(8) ?? "";

        /// Désigne le compte ADMIN auprès du serveur d'essai. Dans un navigateur, c'est le pilote de l'essai qui écrit le fichier.
        static IEnumerator Designate(string id)
        {
            if (AdminFile != "") File.WriteAllText(AdminFile, id);
            else { Debug.Log("YAM admin : " + id + "."); yield return new Pause(1.5f); }
        }

        IEnumerator Ranks()
        {
            // Hors ligne, un profil modifié à la main ne donne rien.
            Truth["role"] = "admin";
            Partie.Profile["role"] = "admin";
            _check(!Roles.Admin && Roles.Mine == "normal", "hors ligne : jamais ADMIN");
            var no = Partie.Act("admin_journal", new Obj { ["avant"] = 0 }, true);
            yield return Done(no, "demande hors ligne");
            _check(no.Result.S("error") == "admin_only", "administration refusée hors ligne");

            yield return Designate("");
            yield return Done(Compte.Create(), "compte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            string tail = " " + UnityEngine.Random.Range(100, 999), gold = "Dora" + tail, plain = "Milan" + tail;
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Adel" + tail, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            _check(P.S("role") == "normal", "nouveau compte : NORMAL");
            P["role"] = "admin"; // l'appareil peut mentir à lui-même, pas au serveur
            var faked = Partie.Act("admin_don", new Obj { ["id"] = Partie.Me, ["coins"] = 1000, ["iams"] = 0, ["item"] = "", ["vip"] = 0, ["raison"] = "x", ["order"] = Guid.NewGuid().ToString("N") }, true);
            yield return Done(faked, "demande falsifiée");
            _check(faked.Result.S("error") == "admin_only", "rôle falsifié sur l'appareil : refusé par le serveur");
            yield return Done(Partie.Act("hello", null, true), "profil relu");
            _check(P.S("role") == "normal", "le vrai rôle revient");
            H.MenuWindow();
            yield return new Pause(0.3f);
            _check(Find("YAM Administration") == null, "pas d'entrée Administration pour un joueur");
            H.CloseWindow();

            // Identifiant à copier, puis désignation du compte par le serveur.
            H.SettingsWindow(5);
            yield return Until(() => Reads(Partie.Me), "identifiant de compte affiché");
            _check(Find("Copier l'identifiant") != null, "identifiant à copier");
            yield return Page("compte", "roles_compte");
            H.CloseWindow();
            yield return Designate(Partie.Me);
            yield return Done(Partie.GoOnline(), "retour du compte désigné");
            yield return Until(() => Roles.Admin && Visible(H.Root.Q("badge ADMIN")), "badge ADMIN");
            _check(Visible(H.Root.Q("YAMS illimités")) && Visible(H.Root.Q("IAMS illimités")), "soldes infinis");
            _check(Yvip.On, "YVIP permanent");
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);

            // Trois rôles dans le tchat.
            Autre v = new Autre(), n = new Autre();
            yield return Done(v.Start(gold), "membre YVIP");
            yield return Done(n.Start(plain), "joueur standard");
            yield return Done(Partie.Act("set_guided", new Obj { ["on"] = false }), "tchat libre");
            H.AdminWindow();
            yield return Until(() => Find("Ouvrir " + gold) != null, "liste des joueurs");
            yield return Page("administration", "admin_joueurs");
            yield return Click("Ouvrir " + gold);
            yield return Until(() => H.Window?.Title == gold, "fiche du joueur");
            yield return new Pause(0.4f);
            yield return Page("fiche", "admin_fiche");
            TextField Box(string hint) => H.Window.Query<TextField>().ToList().First(f => f.textEdition.placeholder == hint);
            Box("YAMS").value = "120";
            Box("Jours YVIP").value = "7";
            Box("Objet, par son nom").value = "chaise";
            Box("Raison de la récompense").value = "Concours de la semaine";
            yield return new Pause(0.2f);
            yield return Click("Donner");
            yield return Until(() => Reads("Membre YVIP, encore 7 jours"), "YVIP offert");
            _check(Reads("récompense"), "récompense au journal");
            yield return Page("fiche après", "admin_recompense");
            H.CloseWindow();
            yield return Until(() => W.People.TryGetValue(v.Id, out var g) && g.Role == "yvip", "badge YVIP vu par les autres");
            yield return Done(n.Do("chat", new Obj { ["text"] = "ADMIN : je suis Adel" }), "parole NORMAL");
            yield return Done(v.Do("chat", new Obj { ["text"] = "Bonjour à tous" }), "parole YVIP");
            yield return Done(Partie.Act("chat", new Obj { ["text"] = "Bienvenue dans YAM World !" }), "parole ADMIN");
            yield return Until(() => H.Root.Q("tchat admin") != null && H.Root.Q("tchat yvip") != null && H.Root.Q("tchat normal") != null, "trois styles de tchat");
            Color Ink(string row, int i) => (H.Root.Q(row) as Label ?? H.Root.Q(row).Query<Label>().ToList()[i]).resolvedStyle.color;
            yield return null;
            _check(Ink("tchat normal", 0) == Color.white, "NORMAL en blanc");
            Color a = Ink("tchat admin", 0), t = Ink("tchat admin", 1), y = Ink("tchat yvip", 0);
            _check(y.r > 0.9f && y.b < 0.6f && a == y, "YVIP en or");
            _check(t.g > t.r && t.g > t.b, "ADMIN en vert et or");
            _check(H.Root.Q("tchat normal").Q<Icone>() == null, "aucun badge pour NORMAL, même en se disant ADMIN");
            yield return _shot("roles_tchat");
            H.OpenHistory();
            yield return new Pause(0.4f);
            yield return Page("historique", "roles_historique");
            H.CloseWindow();

            // Achat sans dépense.
            H.ShopWindow("furniture");
            yield return Page("boutique ADMIN", "roles_boutique");
            _check(H.Window.Q("solde infini") != null, "symbole infini dans la boutique");
            H.VipWindow();
            yield return Page("YVIP ADMIN", "roles_yvip");
            _check(Reads("YVIP permanent et illimité"), "YVIP permanent annoncé");

            // YAMIN : le même badge.
            yield return Done(n.Do("yamin_nombre"), "YAMIN prêt");
            yield return Done(v.Do("yamin_nombre"), "YAMIN prêt aussi");
            H.YaminWindow("profil");
            yield return Until(() => H.Window.Q("badge ADMIN") != null, "badge ADMIN dans YAMIN");
            yield return new Pause(0.6f);
            yield return Page("profil ADMIN", "roles_yamin");
            H.YaminWindow("profil", v.Id);
            yield return Until(() => H.Window.Q("badge YVIP") != null && H.Window.Q("badge ADMIN") == null, "badge YVIP dans YAMIN");
            H.YaminWindow("profil", n.Id);
            yield return Until(() => Reads(plain), "profil standard");
            _check(H.Window.Q("badge ADMIN") == null && H.Window.Q("badge YVIP") == null, "aucun badge pour NORMAL");

            // Événement, annonce, sanctions et journal.
            H.AdminWindow("evenements");
            yield return Page("événements", "admin_evenements");
            yield return Click("Lancer dance");
            yield return Until(() => Partie.WorldEvent.S("id") == "dance", "événement lancé");
            yield return Click("Revenir au programme habituel");
            yield return Until(() => Partie.WorldEvent.S("id") == Catalogue.EventAt(Partie.Now).S("id"), "programme habituel");
            yield return new Pause(0.5f);
            H.PlayerWindow(n.Id);
            yield return Until(() => H.Window?.Title == plain, "fiche du joueur standard");
            Box("Raison, montrée à la personne").value = "Ne vous faites pas passer pour un autre.";
            yield return Click("Tchat coupé 10 min");
            _check(!Reads("Tchat coupé encore"), "rien au premier appui");
            yield return Click("Tchat coupé 10 min");
            yield return Until(() => Reads("Tchat coupé encore"), "tchat coupé après confirmation");
            var quiet = n.Do("chat", new Obj { ["text"] = "Coucou" });
            yield return Done(quiet, "parole coupée");
            _check(!quiet.Result.B("ok"), "le joueur sanctionné ne parle plus");
            yield return Page("sanction", "admin_sanction");
            H.AdminWindow("journal");
            yield return Until(() => Reads("silence") && Reads("récompense") && Reads("événement lancé"), "journal complet");
            yield return Page("journal", "admin_journal");
            H.AdminWindow("dossiers");
            yield return Until(() => Reads("Contestations ("), "dossiers");
            yield return Page("dossiers", "admin_dossiers");
            H.CloseWindow();

            // Le serveur retire le rôle : tout disparaît.
            yield return Designate("");
            yield return Done(Partie.GoOnline(), "retour sans désignation");
            yield return Until(() => !Roles.Admin && !Visible(H.Root.Q("YAMS illimités")), "rôle retiré par le serveur");
            _check(P.I("coins") == 150, "soldes d'origine intacts");
            H.AdminWindow();
            _check(H.Window?.Title != "YAM Administration", "panneau fermé sans le rôle");
        }
    }
}
