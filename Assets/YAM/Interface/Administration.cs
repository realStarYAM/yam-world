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

        /// Bouton rouge, pour bannir.
        public static Button Danger(string text, Action action, bool sure = false)
        {
            var b = sure ? Sure(text, action) : Ui.Button(text, action);
            return b.Class("danger");
        }

        static int Number(TextField f) => int.TryParse(f.value.Replace(" ", "").Replace("\u00a0", ""), out int n) && n >= 0 ? n : 0;

        public void AdminWindow(string tab = "joueurs")
        {
            if (!Roles.Admin) { Toast(Catalogue.Texts.O("errors").S("admin_only"), "error"); return; }
            var w = ShowWindow("YAM Administration", 780);
            w.Body.Put(Ui.Segments(new[] { ("joueurs", "Joueurs"), ("dossiers", _files > 0 ? $"Signalements ({_files})" : "Signalements"), ("bannis", "Bannis"), ("historique", "Historique"), ("evenements", "Événements"), ("journal", "Journal") }, tab, t => AdminWindow(t), 42));
            var page = Ui.Col(8);
            page.name = "page admin";
            w.Body.Put(page);
            if (tab == "dossiers") Files(page);
            else if (tab == "bannis") Banned(page);
            else if (tab == "historique") Past(page, "sanctions");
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
            if (out_) w.Body.Put(Ui.Col(2, Ui.Label("Banni : " + Until(ban.I("fin")), 15, 700, "mal"), Ui.Para(Langue.Brut(ban.S("raison")), 15, "")));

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

            var age = new Naissance();
            var cause = Ui.Field("Raison de la correction", 200, null).Grow();
            w.Body.Put(Ui.Label("Âge déclaré", 17, 700), Ui.Para(Brackets[p.S("age")], 15, ""), Ui.Row(8, age, Ui.Col(6, cause, Sure("Corriger l'âge", async () =>
            {
                if (!(age.Value is DateTime at)) { Toast("Cette date de naissance n'existe pas.", "error"); return; }
                if (await Admin("age", ("id", id), ("naissance", Iso(at)), ("raison", cause.value.Trim())) == null) return;
                Toast("C'est fait, et inscrit au journal.");
                if (Window == w) PlayerWindow(id);
            })).Grow()));

            if (!chief)
            {
                var reason = Ui.Field("Raison, montrée à la personne", 300, null).Grow();
                async void Do(string kind, int time)
                {
                    if (await Admin("sanction", ("id", id), ("genre", kind), ("duree", time), ("raison", reason.value.Trim()), ("source", ""), ("preuve", 0)) == null) return;
                    Toast("C'est fait, et inscrit au journal.");
                    if (Window == w) PlayerWindow(id);
                }
                w.Body.Put(Ui.Label("Sanctions", 17, 700), reason, Ui.Flow(8, Ui.Button("Avertir", () => Do("avertir", 0)), Sure("Tchat coupé 10 min", () => Do("muet", 10)), Sure("Tchat coupé 1 h", () => Do("muet", 60)), Sure("Tchat coupé 24 h", () => Do("muet", 1440)),
                    p.B("present") ? Ui.Button("Renvoyer sur la place", () => Do("place", 0)) : null,
                    p.I("muet") > 0 ? Ui.Button("Lever les sanctions", async () => { if (await Admin("lever", ("id", id), ("raison", reason.value.Trim())) != null && Window == w) PlayerWindow(id); }, true) : null,
                    out_ ? Unban(id, () => PlayerWindow(id)) : Danger("Bannir", () => BanPlayerWindow(id, p.S("nom")))));
                w.Body.Put(Ui.Label($"Signalements et preuves ({d.L("pieces").Count})", 17, 700));
                if (d.L("pieces").Count == 0) w.Body.Put(Ui.Para("Aucun signalement ni aucune trace pour ce compte.", 14));
                foreach (Obj x in d.L("pieces"))
                {
                    var (source, piece) = (x.S("source"), x.I("id"));
                    var row = Ui.Col(6, Ui.Label($"{(source == "preuve" ? "Trace" : "Signalement")} {piece} · {(source == "preuve" ? Trace(x.S("detail")) : x.S("detail"))} · {When(x.I("t"))}", 14, 700), x.S("texte") != "" ? Ui.Para("« " + Langue.Brut(x.S("texte")) + " »", 14) : null,
                        Ui.Flow(8, source == "signalement" ? Ui.Button("Voir les preuves", () => CaseWindow(piece)) : null, out_ ? null : Danger("Bannir pour ce motif", () => BanPlayerWindow(id, p.S("nom"), source, piece))));
                    w.Body.Put(row.Class("fond"));
                }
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
            Pending(d.L("signalements").Count + d.L("appels").Count);
            string Who(Obj x) => x.S("nom") != "" ? Langue.Brut(x.S("nom")) : Langue.Brut(x.S("compte"));
            page.Put(Ui.Para("Aucun signalement ne bannit tout seul : la décision vous revient.", 14), Ui.Label($"Contestations ({d.L("appels").Count})", 17, 700));
            foreach (Obj x in d.L("appels"))
            {
                int id = x.I("id");
                var say = Ui.Field("Réponse", 300, null).Grow();
                async void Answer(bool yes) { if (await Admin("appel", ("id", id), ("accepter", yes), ("reponse", say.value.Trim())) != null) AdminWindow("dossiers"); }
                page.Put(Ui.Col(6, Ui.Label($"{Who(x)} · {When(x.I("t"))}", 15, 700), Ui.Para("« " + Langue.Brut(x.S("texte")) + " »", 14), Ui.Row(8, say, Sure("Débannir", () => Answer(true)), Sure("Refuser", () => Answer(false)))).Class("fond"));
            }
            page.Put(Ui.Label($"Signalements à lire ({d.L("signalements").Count})", 17, 700));
            foreach (Obj x in d.L("signalements"))
            {
                int id = x.I("id");
                page.Put(Ui.Row(8, Ui.Col(0, Ui.Label($"{Who(x)} : {x.S("detail")}", 15, 700), x.S("texte") != "" ? Ui.Para("« " + Langue.Brut(x.S("texte")) + " »", 14) : null, Ui.Para(When(x.I("t")), 13)).Grow(), Ui.Button("Examiner", () => CaseWindow(id), true)).Class("fond"));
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
                int hours = d.I("heures");
                if (hours > 0) bits.Add(hours % 24 == 0 ? Yvip.Many(hours / 24, "jour") : hours + " h");
                if (x.S("action") == "bannissement" && d.ContainsKey("heures") && d.I("heures") == 0) bits.Add("à vie");
                if (d.S("item") != "") bits.Add(Catalogue.Article(d.S("item"))?.S("name") ?? d.S("item"));
                if (d.S("evenement") != "") bits.Add(Catalogue.Events.Cast<Obj>().FirstOrDefault(e => e.S("id") == d.S("evenement"))?.S("name") ?? "");
                if (d.S("raison") + d.S("texte") != "") bits.Add(Langue.Brut(d.S("raison")) + Langue.Brut(d.S("texte")));
                var name = d.S("nom") != "" ? Langue.Brut(d.S("nom")) : Langue.Brut(x.S("cible"));
                body.Put(Ui.Col(0, Ui.Label($"{When(x.I("t"))} · {x.S("action")}{(name != "" ? " · " + name : "")}", 14, 700), bits.Count > 0 ? Ui.Para(string.Join(", ", bits), 13) : null).Class("fond"));
            }
        }

        // --- Modération ------------------------------------------------------------------------------------------

        int _files;
        Label _alarm;
        /// Dossiers qui attendent une décision : nombre affiché sur le bouton YAM Menu.
        void Pending(int n)
        {
            _files = Roles.Admin ? n : 0;
            if (_alarm == null) return;
            _alarm.Words(_files > 99 ? "99+" : _files.ToString());
            _alarm.Show(_files > 0);
        }
        async Task CountFiles()
        {
            if (!Roles.Admin) { Pending(0); return; }
            var r = await Partie.Act("admin_nombre", null, true);
            if (r.B("ok")) Pending(r.O("data").I("signalements") + r.O("data").I("recours"));
        }

        static string Until(int end) => end > 0 ? "jusqu'au " + When(end) : "à vie";

        Button Unban(string id, Action then) => Sure("Débannir", async () => { if (await Admin("debannir", ("id", id), ("raison", "")) == null) return; Toast("La personne peut revenir en ligne."); then(); });

        /// Bannir : motif et durée. Le serveur vérifie tout, puis déconnecte la personne.
        public void BanPlayerWindow(string id, string name, string source = "", int piece = 0, string motive = "")
        {
            var w = ShowWindow("Bannir " + Langue.Brut(name), 560);
            var why = Ui.Field("Motif, montré à la personne", 300, null);
            why.value = motive;
            var many = Ui.Field("Durée", 5, null).Size(110);
            many.textEdition.keyboardType = TouchScreenKeyboardType.NumberPad;
            many.value = "1";
            string unit = "j";
            var end = Ui.Para("", 15, "");
            int Hours() => unit == "v" ? 0 : Mathf.Min(Number(many), 87600) * (unit == "j" ? 24 : 1);
            void Tell()
            {
                many.Show(unit != "v");
                end.Words(unit == "v" ? "Ce bannissement est à vie." : Hours() < 1 ? "Choisissez une durée." : "Fin : " + When((int)Partie.Now + Hours() * 3600));
            }
            many.RegisterValueChangedCallback(_ => Tell());
            void Set(int n, string u) { many.value = n.ToString(); unit = u; BuildUnits(); Tell(); }
            var units = Ui.Row(0);
            void BuildUnits() { units.Clear(); units.Put(Ui.Segments(new[] { ("h", "Heures"), ("j", "Jours"), ("v", "À vie") }, unit, u => { unit = u; Tell(); }, 42)); }
            BuildUnits();
            Button go = null;
            go = Danger("Bannir", async () =>
            {
                if (why.value.Trim() == "") { Toast("Le motif est obligatoire.", "error"); why.Focus(); return; }
                if (unit != "v" && Hours() < 1) { Toast("Choisissez une durée.", "error"); return; }
                go.SetEnabled(false);
                var r = await Admin("bannir", ("id", id), ("heures", Hours()), ("raison", why.value.Trim()), ("source", source), ("preuve", piece));
                go.SetEnabled(true);
                if (r == null) return;
                Toast("La personne est bannie et déconnectée.");
                await CountFiles();
                if (Window == w) AdminWindow("bannis");
            }, true);
            w.Body.Put(Ui.Label("Motif du bannissement", 15, 700), why, Ui.Label("Durée", 15, 700), Ui.Flow(8, many, units),
                Ui.Flow(8, Ui.Button("1 heure", () => Set(1, "h")), Ui.Button("24 heures", () => Set(24, "h")), Ui.Button("7 jours", () => Set(7, "j")), Ui.Button("30 jours", () => Set(30, "j"))), end,
                Ui.Para(piece > 0 ? "La preuve est jointe à la décision." : "Aucune preuve n'est jointe à la décision.", 14),
                Ui.Para("La personne est déconnectée tout de suite, dans toutes les villes et sur tous ses appareils. Elle lit le motif et peut contester.", 14),
                Ui.Row(10, go, Ui.Button("Annuler", () => PlayerWindow(id))));
            Tell();
        }

        /// Un signalement : motif, preuves, puis la décision.
        async void CaseWindow(int id)
        {
            var d = await Admin("signalement", ("id", id));
            if (d == null) return;
            var (who, name) = (d.S("compte"), d.S("nom"));
            string Named(string n, string other) => n != "" ? Langue.Brut(n) : other;
            var w = ShowWindow($"Signalement {id}", 640);
            var place = d.S("lieu") == "" ? "" : Catalogue.Rooms.O(d.S("lieu"))?.S("name") ?? "dans une maison";
            var kind = d.S("genre") switch { "tchat" => "Tchat", "profil" => "Profil YAMIN", "publication" => "Publication", "commentaire" => "Commentaire", _ => "Message privé" };
            w.Body.Put(Ui.Col(4, Ui.Label(Named(name, who), 18, 700), Ui.Label(d.S("motif"), 16, 700, "mal"), Ui.Para(kind + " · " + (place != "" ? place + " · " : "") + When(d.I("t")), 14),
                Ui.Para("Signalé par " + Named(d.S("auteur"), d.S("par")), 14), Ui.Para($"Signalements reçus par ce compte : {d.I("total")}. Personnes différentes : {d.I("personnes")}.", 14)).Class("fond"));
            w.Body.Put(Ui.Label("Preuves", 17, 700));
            if (d.S("texte") != "") w.Body.Put(Ui.Para("« " + Langue.Brut(d.S("texte")) + " »", 16, "").Class("fond"));
            if (d.S("photo") != "") w.Body.Put(new Photo(d.S("photo"), Fenetre.Low ? 240 : 400, Fenetre.Low ? 135 : 225) { name = "photo signalée" });
            var talk = Ui.Col(4);
            foreach (Obj m in d.L("contexte"))
            {
                var line = Ui.Label($"{Langue.Brut(m.S("nom"))} : {Langue.Brut(m.S("texte"))}", 15, m.B("vise") ? 700 : 500, m.B("vise") ? "mal" : m.B("lui") ? "" : "doux");
                if (m.B("vise")) line.name = "message signalé";
                talk.Put(line);
            }
            if (talk.childCount > 0) w.Body.Put(talk.Class("fond"));
            if (talk.childCount == 0 && d.S("texte") == "" && d.S("photo") == "") w.Body.Put(Ui.Para("Aucun message n'accompagne ce signalement.", 14));
            if (d.B("vu")) w.Body.Put(Ui.Label("Décision : " + Outcome(d), 15, 700, "prune"));
            var motive = d.S("motif");
            w.Body.Put(Ui.Flow(8, d.B("banni") ? Unban(who, () => CaseWindow(id)) : Danger("Bannir", () => BanPlayerWindow(who, name, "signalement", id, Langue.T(motive))),
                Ui.Button("Avertir", async () => { if (await Admin("sanction", ("id", who), ("genre", "avertir"), ("duree", 0), ("raison", Langue.T(motive)), ("source", "signalement"), ("preuve", id)) == null) return; Toast("C'est fait, et inscrit au journal."); AdminWindow("dossiers"); }),
                Ui.Button("Fiche du joueur", () => PlayerWindow(who)),
                d.B("vu") ? null : Ui.Button("Classer sans suite", async () => { if (await Admin("vu", ("id", id)) != null) AdminWindow("dossiers"); })),
                Ui.Button("Retour aux signalements", () => AdminWindow("dossiers")));
        }

        static string Outcome(Obj x) => !x.B("vu") ? "à lire" : x.S("suite") switch { "banni" => "banni", "averti" => "averti", _ => "sans suite" };

        async void Banned(Pile page)
        {
            var d = await Admin("bannis");
            if (d == null) return;
            page.Put(Ui.Label($"Personnes bannies ({d.L("bannis").Count})", 17, 700));
            foreach (Obj x in d.L("bannis"))
            {
                var id = x.S("compte");
                page.Put(Ui.Row(8, Ui.Col(2, Ui.Label(x.S("nom") != "" ? Langue.Brut(x.S("nom")) : Langue.Brut(id), 16, 700), Ui.Para(Langue.Brut(x.S("raison")), 15, ""), Ui.Para($"Depuis le {When(x.I("debut"))}, {Until(x.I("fin"))}", 13),
                    x.I("recours") > 0 ? Ui.Label("Contestation à lire", 13, 700, "prune") : null).Grow(), Ui.Button("Ouvrir", () => PlayerWindow(id)), Unban(id, () => AdminWindow("bannis"))).Class("fond"));
            }
            if (d.L("bannis").Count == 0) page.Put(Ui.Para("Personne n'est banni.", 14));
        }

        void Past(Pile page, string kind)
        {
            page.Clear();
            var list = Ui.Col(6);
            page.Put(Ui.Segments(new[] { ("sanctions", "Sanctions"), ("signalements", "Signalements") }, kind, k => Past(page, k), 40), list);
            More(0);
            async void More(int before)
            {
                var d = await Admin("historique", ("genre", kind), ("avant", before));
                if (d == null) return;
                var l = d.L("lignes");
                if (kind == "sanctions") { if (l.Count > 0 || before == 0) Lines(list, l); }
                else
                {
                    foreach (Obj x in l)
                    {
                        int id = x.I("id");
                        list.Put(Ui.Row(8, Ui.Col(0, Ui.Label($"{(x.S("nom") != "" ? Langue.Brut(x.S("nom")) : Langue.Brut(x.S("compte")))} : {x.S("detail")}", 15, 700), Ui.Para(When(x.I("t")) + " · " + Outcome(x), 13)).Grow(), Ui.Button("Voir", () => CaseWindow(id))).Class("fond"));
                    }
                    if (l.Count == 0 && before == 0) list.Put(Ui.Para("Rien pour l'instant.", 14));
                }
                if (l.Count < 30) return;
                Button more = null;
                more = Ui.Button("Plus ancien", () => { more.RemoveFromHierarchy(); More(((Obj)l[l.Count - 1]).I("id")); });
                list.Put(more);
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
            else if (ev == "signalement" || ev == "recours")
            {
                Pending(d.I("signalements") + d.I("recours"));
                Toast(ev == "recours" ? "Nouvelle contestation dans YAM Administration" : d.S("nom") != "" ? $"Nouveau signalement : {Langue.Brut(d.S("nom"))}" : "Nouveau signalement dans YAM Administration");
                Sons.Play("tap");
            }
            else if (ev == "annonce")
            {
                Toast("Annonce YAM World : " + Langue.Brut(d.S("texte").Length > 90 ? d.S("texte").Substring(0, 90) + "…" : d.S("texte")));
            }
        }
    }
}
