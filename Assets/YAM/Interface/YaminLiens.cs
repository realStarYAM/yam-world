using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Links et compléments de YAM Friends. Un lien n'existe qu'avec l'accord des deux personnes, et chacune peut le défaire seule.
    public partial class Yamin
    {
        static Obj Kind(string id) => Modules.M.O("LINKS").O(id) ?? new Obj();

        /// Nom, avec le badge du rôle donné par le serveur.
        static VisualElement Named(Obj who, float size)
        {
            var l = Ui.Label(Langue.Brut(who.S("nom")), size, 700).Class("une-ligne");
            var role = who.S("role");
            if (role != "admin" && role != "yvip") return l;
            var badge = new Icone(role, size * 1.2f) { name = role == "admin" ? "badge ADMIN" : "badge YVIP" };
            return Ui.Row(6, l, badge).Ghost();
        }

        /// Carte de profil aux couleurs choisies par un membre YVIP.
        static VisualElement Painted(VisualElement body, Obj paint)
        {
            var c = new Carte(paint) { name = "carte YVIP" };
            c.pickingMode = PickingMode.Position;
            c.style.paddingLeft = c.style.paddingRight = 14;
            c.style.paddingTop = c.style.paddingBottom = 10;
            c.Add(body);
            body.RemoveFromClassList("fond");
            var ink = Catalogue.Col(paint.S("ink"));
            body.Query<Label>().ForEach(l => { if (l.GetFirstAncestorOfType<Button>() == null) l.style.color = ink; });
            return c;
        }

        /// Liens visibles sur un profil.
        void Ties_(List<object> l)
        {
            if (l == null || l.Count == 0) return;
            var row = Ui.Flow(8);
            row.name = "liens du profil";
            foreach (Obj x in l)
            {
                var id = x.S("id");
                var b = Ui.Button("", () => Go("profil", id));
                b.style.justifyContent = Justify.Center;
                b.Add(Ui.Row(6, new Icone(Kind(x.S("genre")).S("icon"), 18, "prune"), Ui.Label($"{Kind(x.S("genre")).S("name")} : {Langue.Brut(x.S("nom"))}", 14, 600)).Ghost());
                row.Put(b);
            }
            _page.Put(row);
        }

        async void Links()
        {
            var d = await Open("liens");
            if (d == null) return;
            Ties = d.L("recues").Count;
            Nav();
            _hud.ShowNews();
            void Again() => Go("liens");
            if (Ties > 0) _page.Put(Ui.Label($"Propositions reçues ({Ties})", 18, 700));
            foreach (Obj g in d.L("recues"))
            {
                var id = g.S("id");
                var yes = Ui.Button("Accepter", async () => { if (await Ask("lien_repondre", ("id", id), ("oui", true)) != null) { Sons.Play("win"); Again(); } }, true);
                yes.name = "Accepter le lien";
                var no = Ui.Button("Refuser", async () => { if (await Ask("lien_repondre", ("id", id), ("oui", false)) != null) Again(); });
                _page.Put(Ui.Row(8, Who(g, Kind(g.S("genre")).S("name")), Ui.Spacer(), new Icone(Kind(g.S("genre")).S("icon"), 24, "prune"), yes, no).Class("fond"));
            }
            var mine = d.L("liens").Cast<Obj>().ToList();
            _page.Put(Ui.Row(8, Ui.Label($"Mes liens ({mine.Count})", 18, 700), Ui.Spacer(), Ui.Button("Proposer un lien", Pick, true)));
            if (mine.Count == 0) _page.Put(Card(Ui.Para("Un lien se propose à un ami YAMIN. Il n'apparaît qu'après son accord, et chacun peut le retirer à tout moment.")));
            foreach (var group in mine.GroupBy(g => g.S("genre")))
            {
                _page.Put(Ui.Row(6, new Icone(Kind(group.Key).S("icon"), 22, "prune"), Ui.Label($"{Kind(group.Key).S("name")} ({group.Count()} sur {Kind(group.Key).I("max")})", 16, 700)));
                foreach (var g in group) _page.Put(Ui.Row(8, Who(g), Ui.Spacer(), Twice("Retirer ce lien", async () => { if (await Ask("delier", ("id", g.S("id"))) != null) Again(); })).Class("fond"));
            }
            if (d.L("envoyees").Count > 0) _page.Put(Ui.Label("Propositions envoyées", 17, 700));
            foreach (Obj g in d.L("envoyees")) _page.Put(Ui.Row(8, Who(g, Kind(g.S("genre")).S("name") + ", en attente"), Ui.Spacer(), Ui.Button("Annuler", async () => { if (await Ask("delier", ("id", g.S("id"))) != null) Again(); })).Class("fond"));
            _page.Put(Ui.Label("Qui voit mes liens", 16, 700), Ui.Segments(new[] { ("tous", "Tout le monde"), ("amis", "Mes amis"), ("personne", "Personne") }, d.S("voir"), async v => { if (await Ask("liens_voir", ("qui", v)) != null) Partie.Say("Confidentialité enregistrée"); }, 40),
                Ui.Para("« Personne » vous cache aussi des liens affichés sur le profil des autres.", 14));
        }

        /// Choix de l'ami à qui proposer un lien.
        async void Pick()
        {
            _turn++;
            _page.Clear();
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Retour à mes liens", () => Go("liens")), Ui.Label("À qui proposer un lien ?", 20, 700)));
            var d = await Open("amis");
            if (d == null) return;
            foreach (Obj g in d.L("amis")) _page.Put(Ui.Row(8, Who(g), Ui.Spacer(), Ui.Button("Choisir", () => Go("liens", g.S("id")), true)).Class("fond"));
            if (d.L("amis").Count == 0) _page.Put(Card(Ui.Para("Ajoutez d'abord un ami dans YAMIN."), Ui.Button("Voir mes amis", () => Go("amis"), true)));
        }

        /// Les deux avatars en relief, côte à côte, puis le type de lien.
        async void LinkAsk(string id)
        {
            var d = await Open("profil", ("id", id));
            if (d == null) return;
            float w = Fenetre.Low ? 128 : 190, h = Fenetre.Low ? 150 : 240;
            Pile Side(Obj look, string who, bool me)
            {
                var s = new Scene(w, h) { name = "avatar de " + who };
                s.Avatar.SetLook(look);
                if (me && Reglages.S("model") is string path && path != "" && Modele.Exists(path)) { s.Avatar.SetStyle(Penderie.LoadStyle(path)); _ = s.Avatar.Use(path); }
                var col = Ui.Col(4, s, Ui.Label(who, 16, 700, "centre"));
                col.style.alignItems = Align.Center;
                return col;
            }
            string kind = "vie";
            var icon = new Icone(Kind(kind).S("icon"), 46, "prune");
            var pair = Ui.Row(18, Side(Partie.Profile.O("look"), Partie.Profile.S("name"), true), icon, Side(d.O("visage"), Langue.Brut(d.S("nom")), false));
            pair.style.justifyContent = Justify.Center;
            pair.style.alignItems = Align.Center;
            var send = Ui.Button("Envoyer la proposition", async () => { if (await Ask("lier", ("id", id), ("genre", kind)) != null) { Partie.Say("Proposition envoyée à " + Langue.Brut(d.S("nom"))); Go("liens"); } }, true);
            send.style.minHeight = 48;
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Retour à mes liens", () => Go("liens")), Ui.Label("Proposer un lien à " + Langue.Brut(d.S("nom")), 20, 700)), pair.Class("fond"),
                Ui.Segments(Modules.M.O("LINKS").Select(e => (e.Key, ((Obj)e.Value).S("name"))), kind, k => { kind = k; icon.Kind = Kind(k).S("icon"); }, 42, k => !Kind(k).B("adult")), send,
                Ui.Para(Langue.Brut(d.S("nom")) + " devra accepter. Vous pourrez tous les deux retirer ce lien à tout moment.", 14),
                Ui.Para("« Couple virtuel » est réservé aux adultes. Il reste fermé, car le jeu ne peut pas encore vérifier l'âge.", 14));
        }

        // --- YAM Friends ---------------------------------------------------------------------------------

        async void Blocked_()
        {
            _page.Put(Ui.Row(8, Ui.IconButton("left", "Retour à mes amis", () => Go("amis")), Ui.Label("Personnes bloquées", 20, 700)), Ui.Para("Une personne bloquée ne vous voit plus, ne vous écrit plus et ne peut pas entrer chez vous. Elle n'est pas prévenue."));
            var d = await Open("bloques");
            if (d == null) return;
            foreach (Obj g in d.L("gens"))
                _page.Put(Ui.Row(10, Face(g, 44), Ui.Label(g.S("nom"), 16, 700), Ui.Spacer(), Twice("Débloquer", async () => { if ((await Partie.Act("unblock", new Obj { ["id"] = g.S("id") })).B("ok")) Go("bloques"); })).Class("fond"));
            if (d.L("gens").Count == 0) _page.Put(Card(Ui.Para("Personne n'est bloqué.")));
        }

        async void Invite(Obj g)
        {
            if (await Ask("inviter", ("id", g.S("id"))) != null) Partie.Say("Invitation envoyée à " + Langue.Brut(g.S("nom")));
        }
    }

    public partial class Hud
    {
        /// Un ami invite : on accepte, ou on laisse passer. Personne n'est déplacé sans le vouloir.
        void InviteWindow(Obj d)
        {
            Sons.Play("pop");
            if (Window != null) { Toast($"{Langue.Brut(d.S("nom"))} vous invite : {Hud.Place(d.S("ou"))}"); return; }
            var w = ShowWindow(Langue.Brut(d.S("nom")) + " vous invite", 440);
            w.Body.Put(Ui.Row(10, new Icone("map", 30, "prune"), Ui.Label(d.S("ou"), 18, 700)), Ui.Row(10, Ui.Button("Rejoindre", () => Travel(d.S("lieu")), true), Ui.Button("Non merci", CloseWindow)));
        }
    }
}
