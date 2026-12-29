using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Panneau du compte ADMIN. Il ne fait que demander : le serveur revérifie l'identifiant du compte, puis inscrit chaque action au journal.
    public partial class Hud
    {
        static async Task<Obj> Admin(string action, params (string k, object v)[] fields)
        {
            var o = new Obj();
            foreach (var (k, v) in fields) o[k] = v;
            var r = await Partie.Act("admin_" + action, o);
            return r.B("ok") ? r.O("data") ?? new Obj() : null;
        }

        static string When(int t) => DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().DateTime.Day(true);

        /// Bouton d'une action lourde : un deuxième appui la confirme.
        static Button Sure(string text, Action action)
        {
            bool sure = false;
            Button b = null;
            b = Ui.Button(text, () =>
            {
                if (sure) { sure = false; b.Words(text); action(); return; }
                sure = true;
                b.Words("Confirmer ?");
                b.schedule.Execute(() => { sure = false; b.Words(text); }).StartingIn(4000);
            });
            b.name = text;
            return b;
        }

        static int Number(TextField f) => int.TryParse(f.value.Replace(" ", "").Replace("\u00a0", ""), out int n) && n >= 0 ? n : 0;

        public void AdminWindow(string tab = "joueurs")
        {
            if (!Roles.Admin) { Toast(Catalogue.Texts.O("errors").S("admin_only"), "error"); return; }
            var w = ShowWindow("Administration", 780);
            w.Body.Put(Ui.Segments(new[] { ("joueurs", "Joueurs"), ("dossiers", "Dossiers"), ("evenements", "Événements"), ("journal", "Journal") }, tab, t => AdminWindow(t), 42));
            var page = Ui.Col(8);
            page.name = "page admin";
            w.Body.Put(page);
            if (tab == "dossiers") Files(page);
            else if (tab == "evenements") Stage(page);
            else if (tab == "journal") Journal(page);
            else Players(page);
        }

        void Players(Pile page)
        {
            var list = Ui.Col(6);
            TextField find = null;
            async void Seek()
            {
                var d = await Admin("joueurs", ("nom", find.value.Trim()));
                if (d == null) return;
                list.Clear();
                list.Put(Ui.Para(Yvip.Many(d.I("presents"), "personne") + " en ligne.", 14));
                foreach (Obj x in d.L("joueurs"))
                {
                    var id = x.S("id");
                    var open = Ui.Button("Ouvrir", () => PlayerWindow(id));
                    open.name = "Ouvrir " + x.S("nom");
                    var room = x.S("lieu");
                    var badge = x.S("role") != "normal" ? new Icone(x.S("role"), 24) : null;
                    list.Put(Ui.Row(10, badge, Ui.Col(0, Ui.Label(Langue.Brut(x.S("nom")), 16, 700), Ui.Para((x.B("present") ? "En ligne" + (room != "" ? ", " + (Catalogue.Rooms.O(room)?.S("name") ?? "dans une maison") : "") : "Hors ligne") + " · " + id, 13)).Grow(), open).Class("fond"));
                }
                if (d.L("joueurs").Count == 0) list.Put(Ui.Para("Personne ne correspond."));
            }
            find = Ui.Field("Nom ou identifiant", 40, Seek).Grow();
            page.Put(Ui.Row(8, find, Ui.Button("Chercher", Seek, true)), list);
            Seek();
        }

        public async void PlayerWindow(string id)
        {
            var d = await Admin("joueur", ("id", id));
            if (d == null) return;
            var p = d.O("joueur");
            var ban = d.O("suspension");
            var w = ShowWindow(Langue.Brut(p.S("nom")), 780);
            bool chief = p.S("role") == "admin", out_ = ban.S("raison") != "";
            w.Body.Put(Ui.Row(12, p.S("role") != "normal" ? new Icone(p.S("role"), 40) : null, Ui.Col(2,
                Ui.Label(chief ? "ADMIN" : p.S("role") == "yvip" ? $"Membre YVIP, encore {Yvip.Many(p.I("jours"), "jour")}" : "Joueur standard", 17, 700),
                Ui.Para((p.B("present") ? "En ligne" : "Hors ligne") + " · " + id, 13)).Grow(),
                chief ? Ui.Row(12, Roles.Purse("", 16, " YAMS"), Roles.Purse("iams", 16, " IAMS")) : Ui.Row(8, Ui.Price(p.I("coins")), Ui.Price(p.I("iams"), "iams"))).Class("fond"));
            if (p.I("muet") > 0) w.Body.Put(Ui.Label("Tchat coupé encore " + Yvip.Wait(p.I("muet")), 15, 700, "mal"));
            if (out_) w.Body.Put(Ui.Label($"Compte suspendu : {Langue.Brut(ban.S("raison"))}. " + (ban.I("fin") > 0 ? "Jusqu'au " + When(ban.I("fin")) + "." : "Sans date de fin."), 15, 700, "mal"));

            // Récompenses : une même demande n'est jamais payée deux fois.
            var order = Guid.NewGuid().ToString("N");
            TextField yams = Ui.Field("YAMS", 6, null).Size(110), iams = Ui.Field("IAMS", 7, null).Size(110), days = Ui.Field("Jours YVIP", 3, null).Size(120), thing = Ui.Field("Objet, par son nom", 40, null).Size(220), why = Ui.Field("Raison de la récompense", 60, null).Grow();
            foreach (var f in new[] { yams, iams, days }) f.textEdition.keyboardType = TouchScreenKeyboardType.NumberPad;
            string item = "";
            var found = Ui.Label("", 14, 600, "prune");
            thing.RegisterValueChangedCallback(e =>
            {
                var words = Plain(e.newValue.Trim());
                var all = Catalogue.Wear.Concat(Catalogue.Furniture).Concat(Catalogue.Moves);
                item = words.Length < 2 ? "" : all.Where(a => Plain(((Obj)a.Value).S("name")).Contains(words)).OrderBy(a => ((Obj)a.Value).S("name").Length).Select(a => a.Key).FirstOrDefault() ?? "";
                found.Words(item != "" ? Catalogue.Article(item).S("name") : words == "" ? "" : "Aucun objet de ce nom");
            });
            Button give = null;
            give = Ui.Button("Donner", async () =>
            {
                give.SetEnabled(false);
                var r = await Admin("don", ("id", id), ("coins", Number(yams)), ("iams", Number(iams)), ("item", item), ("vip", Number(days)), ("raison", why.value.Trim()), ("order", order));
                give.SetEnabled(true);
                if (r == null || Window != w) return;
                Toast("Récompense donnée : " + Yvip.Got(r.O("got")));
                PlayerWindow(id);
            }, true);
            w.Body.Put(Ui.Label("Récompense", 17, 700), Ui.Flow(8, yams, iams, days, thing), found, Ui.Row(8, why, give));

            if (!chief)
            {
                var reason = Ui.Field("Raison, montrée à la personne", 300, null).Grow();
                async void Do(string kind, int time, string source = "", int piece = 0)
                {
                    if (await Admin("sanction", ("id", id), ("genre", kind), ("duree", time), ("raison", reason.value.Trim()), ("source", source), ("preuve", piece)) == null) return;
                    Toast("C'est fait, et inscrit au journal.");
                    if (Window == w) PlayerWindow(id);
                }
                w.Body.Put(Ui.Label("Sanctions", 17, 700), reason, Ui.Flow(8, Ui.Button("Avertir", () => Do("avertir", 0)), Sure("Tchat coupé 10 min", () => Do("muet", 10)), Sure("Tchat coupé 1 h", () => Do("muet", 60)), Sure("Tchat coupé 24 h", () => Do("muet", 1440)),
                    p.B("present") ? Ui.Button("Renvoyer sur la place", () => Do("place", 0)) : null,
                    p.I("muet") > 0 || out_ ? Ui.Button("Lever les sanctions", async () => { if (await Admin("lever", ("id", id), ("raison", reason.value.Trim())) != null && Window == w) PlayerWindow(id); }, true) : null));
                w.Body.Put(Ui.Label("Suspendre, avec une preuve", 17, 700));
                if (d.L("pieces").Count == 0) w.Body.Put(Ui.Para("Aucun signalement ni aucune trace pour ce compte : une suspension n'est pas possible."));
                foreach (Obj x in d.L("pieces"))
                {
                    var (source, piece) = (x.S("source"), x.I("id"));
                    var row = Ui.Col(6, Ui.Label($"{(source == "preuve" ? "Trace" : "Signalement")} {piece} · {(source == "preuve" ? Trace(x.S("detail")) : x.S("detail"))} · {When(x.I("t"))}", 14, 700), x.S("texte") != "" ? Ui.Para("« " + Langue.Brut(x.S("texte")) + " »", 14) : null,
                        Ui.Flow(8, Sure("1 jour", () => Do("suspendre", 1, source, piece)), Sure("7 jours", () => Do("suspendre", 7, source, piece)), Sure("30 jours", () => Do("suspendre", 30, source, piece)), Sure("Définitif", () => Do("suspendre", 0, source, piece))));
                    w.Body.Put(row.Class("fond"));
                }
                w.Body.Put(Ui.Para("La personne lit la raison et peut toujours contester.", 14));
            }
            w.Body.Put(Ui.Label("Journal de ce compte", 17, 700));
            Lines(w.Body, d.L("journal"));
            w.Body.Put(Ui.Button("Retour aux joueurs", () => AdminWindow()));
        }

        static string Trace(string kind) => kind switch { "solde" => "solde modifié", "partie" => "score impossible", "vitesse" => "vitesse impossible", "import" => "partie importée au-dessus du plafond", "usurpation" => "essai d'action ADMIN", _ => kind };

        async void Files(Pile page)
        {
            var d = await Admin("dossiers");
            if (d == null) return;
            string Who(Obj x) => x.S("nom") != "" ? Langue.Brut(x.S("nom")) : x.S("compte");
            page.Put(Ui.Label($"Recours ({d.L("appels").Count})", 17, 700));
            foreach (Obj x in d.L("appels"))
            {
                int id = x.I("id");
                var say = Ui.Field("Réponse", 300, null).Grow();
                async void Answer(bool yes) { if (await Admin("appel", ("id", id), ("accepter", yes), ("reponse", say.value.Trim())) != null) AdminWindow("dossiers"); }
                page.Put(Ui.Col(6, Ui.Label($"{Who(x)} · {When(x.I("t"))}", 15, 700), Ui.Para("« " + Langue.Brut(x.S("texte")) + " »", 14), Ui.Row(8, say, Sure("Accepter", () => Answer(true)), Sure("Refuser", () => Answer(false)))).Class("fond"));
            }
            page.Put(Ui.Label($"Signalements à lire ({d.L("signalements").Count})", 17, 700));
            foreach (Obj x in d.L("signalements"))
            {
                int id = x.I("id");
                var who = x.S("compte");
                page.Put(Ui.Row(8, Ui.Col(0, Ui.Label($"{Who(x)} : {x.S("detail")}", 15, 700), Ui.Para(When(x.I("t")), 13)).Grow(), Ui.Button("Ouvrir", () => PlayerWindow(who)), Ui.Button("Lu", async () => { if (await Admin("vu", ("id", id)) != null) AdminWindow("dossiers"); })).Class("fond"));
            }
            page.Put(Ui.Label($"Traces techniques ({d.L("preuves").Count})", 17, 700));
            foreach (Obj x in d.L("preuves"))
            {
                var who = x.S("compte");
                page.Put(Ui.Row(8, Ui.Col(0, Ui.Label($"{Who(x)} : {Trace(x.S("genre"))}", 15, 700), Ui.Para(When(x.I("t")), 13)).Grow(), Ui.Button("Ouvrir", () => PlayerWindow(who))).Class("fond"));
            }
        }

        void Stage(Pile page)
        {
            page.Put(Ui.Para($"En cours : {Partie.WorldEvent.S("name")}, jusqu'au {When((int)Partie.WorldEvent.F("ends_at"))}."));
            int minutes = 60;
            async void Launch(string id) { if (await Admin("evenement", ("id", id), ("minutes", id == "" ? 0 : minutes)) != null) AdminWindow("evenements"); }
            page.Put(Ui.Segments(new[] { ("30", "30 min"), ("60", "1 heure"), ("120", "2 heures"), ("1440", "24 heures") }, "60", v => minutes = int.Parse(v), 40));
            foreach (Obj e in Catalogue.Events)
            {
                var id = e.S("id");
                var go = Ui.Button("Lancer", () => Launch(id), true);
                go.name = "Lancer " + id;
                page.Put(Line(new Icone("star", 28, "prune"), e.S("name"), e.S("about"), go));
            }
            page.Put(Ui.Button("Revenir au programme habituel", () => Launch("")));
            TextField text = null;
            async void Tell()
            {
                if (text.value.Trim() == "" || await Admin("annonce", ("texte", text.value.Trim())) == null) return;
                text.value = "";
                Toast("Annonce envoyée à tout le monde.");
            }
            text = Ui.Field("Annonce officielle", 500, null).Grow();
            page.Put(Ui.Label("Annonce", 17, 700), Ui.Row(8, text, Sure("Annoncer", Tell)), Ui.Para("Elle s'affiche chez les personnes en ligne et reste dans les Actualités de YAMIN.", 14));
        }

        async void Journal(Pile page, int before = 0)
        {
            var d = await Admin("journal", ("avant", before));
            if (d == null) return;
            var l = d.L("lignes");
            if (before == 0) page.Put(Ui.Para("Chaque action est inscrite ici par le serveur. Personne ne peut l'effacer depuis le jeu.", 14));
            Lines(page, l);
            if (l.Count < 30) return;
            Button more = null;
            more = Ui.Button("Plus ancien", () => { more.RemoveFromHierarchy(); Journal(page, ((Obj)l[l.Count - 1]).I("id")); });
            page.Put(more);
        }

        static void Lines(Pile body, List<object> l)
        {
            if (l.Count == 0) body.Put(Ui.Para("Rien pour l'instant.", 14));
            foreach (Obj x in l)
            {
                var d = x.O("detail") ?? new Obj();
                var bits = new List<string>();
                foreach (var (k, unit) in new[] { ("coins", "YAMS"), ("iams", "IAMS"), ("vip", "jours YVIP"), ("minutes", "min"), ("jours", "jours") }) if (d.I(k) > 0) bits.Add(Ui.Count(d.I(k)) + " " + unit);
                if (d.S("item") != "") bits.Add(Catalogue.Article(d.S("item"))?.S("name") ?? d.S("item"));
                if (d.S("evenement") != "") bits.Add(Catalogue.Events.Cast<Obj>().FirstOrDefault(e => e.S("id") == d.S("evenement"))?.S("name") ?? "");
                if (d.S("raison") + d.S("texte") != "") bits.Add(Langue.Brut(d.S("raison")) + Langue.Brut(d.S("texte")));
                var name = d.S("nom") != "" ? Langue.Brut(d.S("nom")) : x.S("cible");
                body.Put(Ui.Col(0, Ui.Label($"{When(x.I("t"))} · {x.S("action")}{(name != "" ? " · " + name : "")}", 14, 700), bits.Count > 0 ? Ui.Para(string.Join(", ", bits), 13) : null).Class("fond"));
            }
        }

        /// Nouvelles venues de l'administration : récompense, avertissement ou annonce.
        void OnAdmin(string ev, Obj d)
        {
            if (ev == "don")
            {
                var w = ShowWindow("Une récompense pour vous !", 460);
                w.Body.Put(Ui.Label(Yvip.Got(d), 19, 700, "centre"), Ui.Para(Langue.Brut(d.S("raison"))), Ui.Button("Merci !", CloseWindow, true));
                Sons.Play("win");
            }
            else if (ev == "avertissement")
            {
                var w = ShowWindow("Message de l'administration", 480);
                w.Body.Put(Ui.Para(Langue.Brut(d.S("raison")), 16, ""), d.I("minutes") > 0 ? Ui.Para($"Votre tchat est coupé pendant {Yvip.Wait(d.I("minutes") * 60)}.") : null, Ui.Button("J'ai compris", CloseWindow, true));
            }
            else if (ev == "annonce")
            {
                Toast("Annonce YAM World : " + Langue.Brut(d.S("texte").Length > 90 ? d.S("texte").Substring(0, 90) + "…" : d.S("texte")));
            }
        }
    }
}
