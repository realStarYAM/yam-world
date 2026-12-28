using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Calendar, YAM Wheel et YAM Missions. L'autorité décide des cadeaux, des tirages et de la progression ; ici, on montre et on demande.
    public partial class Hud
    {
        /// Temps qui reste, tenu à jour chaque seconde tant que la fenêtre est ouverte.
        static Label Countdown(Func<string> text, float size = 15)
        {
            var l = Ui.Label(text(), size, 600);
            l.schedule.Execute(() => { var t = text(); if (l.text != t) l.text = t; }).Every(500);
            return l;
        }

        static double Tomorrow => (Modules.Today(Partie.Now) + 1.0) * Modules.Day - Partie.Now;

        static VisualElement Progress(float k, float wide = 0)
        {
            var back = new VisualElement().Class("piste").Ghost();
            if (wide > 0) back.style.width = wide;
            var fill = new VisualElement().Class("piste-lue").Ghost();
            fill.style.width = Length.Percent(Mathf.Clamp01(k) * 100);
            back.Add(fill);
            return back;
        }

        // --- YAM Calendar --------------------------------------------------------------------------

        string _cal = "";

        public void CalendarWindow(string key = "", bool vip = false)
        {
            var w = ShowWindow("YAM Calendar", 760);
            var open = Modules.Calendars(Partie.Now);
            var cal = open.FirstOrDefault(c => c.Key == (key != "" ? key : _cal)) ?? open[0];
            _cal = cal.Key;
            string Name(Modules.Cal c) => c.Season?.S("name") ?? Modules.Calendar.S("month");
            var book = Partie.Profile.O("calendars")?.O(cal.Key);
            var path = book?.S("path") ?? Modules.FirstPath;
            HashSet<int> Had(string k) => new HashSet<int>((book?.L(k) ?? new List<object>()).Select(x => Obj.Int(x)));
            var had = Had(vip ? "vip" : "open");
            int today = Modules.Today(Partie.Now) - cal.Start;
            bool may = !vip || Yvip.On;
            w.Body.Put(Ui.Segments(open.Select(c => (c.Key, Name(c))), cal.Key, k => CalendarWindow(k, vip), 40));
            var about = Ui.Col(2, Ui.Label(Name(cal), 19, 700), Ui.Para(cal.Season?.S("about") ?? "Un cadeau à ouvrir chaque jour. Une case oubliée s'ouvre encore jusqu'à la fin du calendrier.")).Grow();
            var left = Countdown(() => today + 1 < cal.Days ? "Prochaine case dans " + Yvip.Wait(Tomorrow) : "Dernier jour, encore " + Yvip.Wait(Tomorrow), 14);
            left.name = "compte à rebours";
            w.Body.Put(Ui.Row(12, about, left), Ui.Segments(new[] { (false, "Cases standards"), (true, "Cases YVIP") }, vip, v => CalendarWindow(cal.Key, v), 40));
            if (vip && !Yvip.On) w.Body.Put(Ui.Row(10, new Icone("yvip", 26), Ui.Para("Ces cases sont réservées aux membres YVIP actifs.").Grow(), Ui.Button("Découvrir YVIP", () => VipWindow())));
            if (!vip)
            {
                bool fixed_ = had.Count > 0;
                var paths = Modules.Calendar.L("paths").Cast<Obj>().ToList();
                w.Body.Put(Ui.Label("Parcours de récompenses", 16, 700), Ui.Segments(paths.Select(x => (x.S("id"), x.S("name"))), path, async id => { if ((await Partie.Act("calendar_path", new Obj { ["cal"] = cal.Key, ["path"] = id })).B("ok") && Window == w) CalendarWindow(cal.Key); }, 40, id => !fixed_ || id == path),
                    Ui.Para(Modules.Listed(Modules.Calendar.L("paths"), path).S("about") + (fixed_ ? " Le parcours est choisi pour ce calendrier." : " Vous pouvez en changer avant d'ouvrir la première case."), 14));
            }
            var grid = Ui.Flow(7);
            float side = Fenetre.Low ? 76 : 86;
            for (int i = 0; i < cal.Days; i++)
            {
                int box = i;
                var gift = Modules.BoxGift(cal, path, box, vip);
                bool done = had.Contains(box), locked = box > today;
                Button b = null;
                b = Ui.Button("", async () =>
                {
                    b.SetEnabled(false);
                    var r = await Partie.Act("calendar_open", new Obj { ["cal"] = cal.Key, ["box"] = box, ["vip"] = vip });
                    if (!r.B("ok")) { b.SetEnabled(true); return; }
                    Sons.Play("win");
                    Toast("Reçu : " + Yvip.Got(r.O("data").O("got")), "coin");
                    if (Window == w) CalendarWindow(cal.Key, vip);
                }, !done && !locked && may).Class("carte").Size(side, side + 6);
                b.name = $"Case {box + 1}" + (done ? ", ouverte" : locked ? ", verrouillée" : "");
                b.style.justifyContent = Justify.SpaceBetween;
                var row = Ui.Row(2, Ui.Label((box + 1).ToString(), 15, 700), Ui.Spacer(), done ? new Icone("check", 16, "bon") : locked ? new Icone("lock", 15) : null);
                var pic = Yvip.Gift(gift, side * 0.4f);
                pic.style.alignSelf = Align.Center;
                pic.style.opacity = done || locked ? 0.55f : 1;
                b.Add(Ui.Col(2, row, pic, Ui.Label(Short(gift), 11, 600, "centre").Class("une-ligne")).Ghost());
                b.SetEnabled(!done && !locked && may);
                grid.Put(b);
            }
            w.Body.Put(grid);
            // Prochaines saisons.
            var next = Modules.Calendar.L("seasons").Cast<Obj>().Select(s => (s, at: Modules.NextStart(s, Partie.Now))).Where(x => x.at > 0).OrderBy(x => x.at).ToList();
            var soon = Ui.Flow(8);
            foreach (var (s, at) in next)
                soon.Put(Ui.Row(8, new Icone("lock", 18), Ui.Col(0, Ui.Label(s.S("name"), 14, 700), Ui.Label($"dès le {DateTime.UnixEpoch.AddDays(at):dd/MM/yyyy}, dans {Yvip.Many(at - Modules.Today(Partie.Now), "jour")}", 12, 500, "doux"))).Class("fond"));
            w.Body.Put(Ui.Label("Bientôt", 17, 700), soon, Ui.Para("Les jours changent à minuit, heure universelle. Les dates du Ramadan et de l'Aïd sont prévues à l'avance et peuvent varier d'un jour.", 13));
        }

        static string Short(Obj g) => g.S("item") != "" ? Catalogue.Article(g.S("item")).S("name") : g.I("vip") > 0 ? Yvip.Many(g.I("vip"), "jour") + " YVIP" : g.I("coins") > 0 ? Ui.Count(g.I("coins")) + " YAMS" : Ui.Count(g.I("iams")) + " IAMS";

        // --- YAM Wheel -----------------------------------------------------------------------------

        static bool WheelReady => Partie.Profile.L("spins")?.Any(d => Obj.Int(d) == Modules.Today(Partie.Now)) != true;

        public void WheelWindow()
        {
            var w = ShowWindow(Modules.Wheel.S("name"), 760);
            var prizes = Modules.Wheel.L("prizes").Cast<Obj>().ToList();
            var bonus = Modules.Wheel.O("bonus");
            bool gold = bonus.L("days").Any(d => Obj.Int(d) == Modules.WeekDay(Partie.Now));
            float px = Fenetre.Low ? Mathf.Max(170, View.y - 150) : 330;
            var wheel = new Roue(px);
            var say = Ui.Label("", 17, 700, "centre");
            say.name = "résultat";
            var left = Countdown(() => WheelReady ? "Votre tour gratuit est prêt." : "Prochain tour dans " + Yvip.Wait(Tomorrow));
            left.name = "compte à rebours";
            Button go = null;
            void State() { go.SetEnabled(WheelReady && !wheel.Turning); go.text = WheelReady ? "Tourner gratuitement" : "Tour du jour déjà fait"; }
            go = Ui.Button("Tourner gratuitement", async () =>
            {
                go.SetEnabled(false);
                var r = await Partie.Act("wheel_spin");
                if (!r.B("ok")) { State(); return; }
                var d = r.O("data");
                wheel.Stop(d.I("prize"), () =>
                {
                    Sons.Play("win");
                    var got = Yvip.Got(d.O("got"));
                    say.text = "Gagné : " + got + (d.B("bonus") ? ", bonus compris" : "");
                    if (Window == w) State(); else Toast("YAM Wheel : " + got, "coin");
                });
            }, true);
            go.name = "tourner";
            go.style.minHeight = 50;
            State();
            go.schedule.Execute(State).Every(1000);
            var odds = Ui.Col(3);
            odds.name = "chances";
            int sum = prizes.Sum(p => p.I("weight"));
            for (int i = 0; i < prizes.Count; i++)
            {
                var dot = new VisualElement().Size(14, 14);
                dot.style.backgroundColor = Roue.Tone(i);
                dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 7;
                odds.Put(Ui.Row(8, dot, Ui.Label(Short(prizes[i]), 14, 600), Ui.Spacer(), Ui.Label($"{100f * prizes[i].I("weight") / sum:0.#} %", 14, 700)));
            }
            var side = Ui.Col(10, left, go, say, Ui.Col(1, Ui.Label(bonus.S("name") + (gold ? " : en ce moment" : ""), 16, 700, gold ? "prune" : ""), Ui.Para(bonus.S("about"), 14)).Class("fond"), Ui.Label("Chances de chaque lot", 16, 700), odds).Grow();
            var row = Ui.Row(18, wheel, side);
            row.style.alignItems = Align.FlexStart;
            w.Body.Put(row, Ui.Para("Un tour gratuit par jour. Aucun tour ne s'achète, aucune mise, aucun argent réel. Le serveur tire le lot avant que la roue ne tourne. Un accessoire déjà obtenu devient des YAMS.", 14));
        }

        /// Roue dessinée par le jeu : la largeur de chaque part est la vraie chance du lot.
        class Roue : VisualElement
        {
            static readonly string[] Hues = { "ff9a5c", "7d4a9c", "f3c13f", "3fae9a", "e8927c", "4f7fb8", "9dcc7e", "d98ab8", "ffd98a", "f3cf6b" };
            public static Color Tone(int i) => Catalogue.Col(Hues[i % Hues.Length]);
            readonly VisualElement _disc = new VisualElement();
            readonly List<Obj> _prizes = Modules.Wheel.L("prizes").Cast<Obj>().ToList();
            float _at;
            public bool Turning { get; private set; }

            public Roue(float px)
            {
                this.Size(px, px).Ghost();
                style.flexShrink = 0;
                name = "roue";
                _disc.Stretch().Ghost();
                _disc.generateVisualContent += Draw;
                Add(_disc);
                float sum = _prizes.Sum(p => p.I("weight")), k = 0;
                for (int i = 0; i < _prizes.Count; i++)
                {
                    float part = _prizes[i].I("weight") / sum, a = (k + part * 0.5f) * 2 * Mathf.PI - Mathf.PI * 0.5f;
                    k += part;
                    if (part < 0.045f) continue;
                    float s = px * (part > 0.12f ? 0.13f : 0.095f), r = px * 0.345f;
                    var pic = Yvip.Gift(_prizes[i], s);
                    pic.style.position = Position.Absolute;
                    pic.style.left = px * 0.5f + Mathf.Cos(a) * r - s * 0.6f;
                    pic.style.top = px * 0.5f + Mathf.Sin(a) * r - s * 0.5f;
                    pic.style.rotate = new Rotate(Angle.Radians(a + Mathf.PI * 0.5f));
                    _disc.Add(pic.Ghost());
                }
                var needle = new VisualElement().Stretch().Ghost();
                needle.generateVisualContent += c =>
                {
                    var p = c.painter2D;
                    p.fillColor = Ui.DarkInk;
                    p.BeginPath();
                    p.MoveTo(new Vector2(px * 0.5f, px * 0.115f));
                    p.LineTo(new Vector2(px * 0.46f, 0));
                    p.LineTo(new Vector2(px * 0.54f, 0));
                    p.ClosePath();
                    p.Fill();
                    p.fillColor = Catalogue.Col("fff4e4");
                    p.BeginPath();
                    p.Arc(new Vector2(px, px) * 0.5f, px * 0.1f, 0, 360);
                    p.Fill();
                    Icone.Yam(p, new Vector2(px * 0.495f, px * 0.51f), px * 0.052f, Catalogue.Col("e07b45"));
                };
                Add(needle);
            }

            void Draw(MeshGenerationContext c)
            {
                var p = c.painter2D;
                float px = _disc.contentRect.width, sum = _prizes.Sum(x => x.I("weight")), a = -90;
                if (float.IsNaN(px) || px < 10) return;
                var mid = new Vector2(px, px) * 0.5f;
                p.fillColor = Catalogue.Col("8a5a12");
                p.BeginPath();
                p.Arc(mid, px * 0.497f, 0, 360);
                p.Fill();
                p.lineWidth = 2;
                p.strokeColor = Catalogue.Col("fff4e4");
                for (int i = 0; i < _prizes.Count; i++)
                {
                    float to = a + 360 * _prizes[i].I("weight") / sum;
                    p.fillColor = Tone(i);
                    p.BeginPath();
                    p.MoveTo(mid);
                    p.Arc(mid, px * 0.47f, a, to);
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    a = to;
                }
            }

            /// Tourne jusqu'au lot déjà tiré par l'autorité, en ralentissant. Sans animations, la roue s'y place d'un coup.
            public void Stop(int prize, Action done)
            {
                float sum = _prizes.Sum(x => x.I("weight")), before = _prizes.Take(prize).Sum(x => x.I("weight")), mid = (before + _prizes[prize].I("weight") * 0.5f) / sum * 360;
                float from = _at, to = 360 * (Reglages.Calm ? 0 : 5) - mid;
                void Turn(float at) { _at = at; _disc.style.rotate = new Rotate(Angle.Degrees(at)); }
                if (Reglages.Calm) { Turn(to); done(); return; }
                Turning = true;
                float start = Time.unscaledTime;
                IVisualElementScheduledItem job = null;
                bool over = false;
                void End() { if (over) return; over = true; Turning = false; job?.Pause(); Turn(Mathf.Repeat(to, 360)); done(); }
                RegisterCallback<DetachFromPanelEvent>(_ => End()); // fenêtre fermée pendant le tour : le lot est annoncé quand même
                job = schedule.Execute(() =>
                {
                    float k = Mathf.Clamp01((Time.unscaledTime - start) / 4.2f), e = 1 - Mathf.Pow(1 - k, 3);
                    Turn(Mathf.LerpUnclamped(from, to, e));
                    if (k >= 1) End();
                }).Every(0);
            }
        }

        // --- YAM Missions ----------------------------------------------------------------------------

        readonly HashSet<string> _told = new HashSet<string>();

        /// Une mission vient d'avancer : on prévient une fois, quand ses conditions sont remplies.
        void OnMissions(Obj d)
        {
            foreach (Obj a in d.L("active"))
            {
                var def = Modules.Missions.O(a.S("id"));
                if (def == null || a.I("n") < def.I("need") || !_told.Add(a.S("id") + a.I("t0"))) continue;
                double wait = a.F("t0") + def.I("time") - Partie.Now;
                Toast(wait > 0 ? $"{def.S("name")} : conditions remplies, récompense dans {Yvip.Wait(wait)}." : $"{def.S("name")} : récompense prête !");
            }
            if (Window?.Title == "YAM Missions") _missions?.Invoke();
        }

        Action _missions;

        static VisualElement Pay(Obj def)
        {
            var l = Ui.Row(8);
            if (def.I("coins") > 0) l.Put(Ui.Price(def.I("coins")));
            if (def.I("iams") > 0) l.Put(Ui.Price(def.I("iams"), "iams"));
            return l.Ghost();
        }

        static string Unit(string kind, int n) => kind switch
        {
            "walk" => $"{n} cases", "photo" => $"{n} photo", "game" => $"{n} parties", "harvest" => $"{n} ignames", "party" => $"{n / 60} min de fête", "dance" => $"{n / 60} min de danse", "look" => $"{n} éléments", "greet" => $"{n} saluts", _ => $"{n} lieux",
        };

        public void MissionsWindow()
        {
            var w = ShowWindow("YAM Missions", 760);
            var body = Ui.Col(10);
            w.Body.Put(body);
            bool busy = false;
            async void Do(string action, string id, Action<Obj> then = null)
            {
                if (busy) return;
                busy = true;
                var r = await Partie.Act(action, new Obj { ["id"] = id });
                busy = false;
                if (r.B("ok")) then?.Invoke(r.O("data"));
                if (Window == w) Fill();
            }
            void Fill()
            {
                body.Clear();
                var m = Partie.Profile.O("missions");
                var act = m.L("active").Cast<Obj>().ToList();
                int today = Modules.Today(Partie.Now), most = Modules.M.I("MISSIONS_AT_ONCE");
                body.Put(Ui.Row(8, Ui.Label($"En cours ({act.Count} sur {most})", 18, 700), Ui.Spacer(), Ui.Para($"{Yvip.Many(m.I("total"), "mission")} réussie{(m.I("total") > 1 ? "s" : "")}", 14)));
                if (act.Count == 0) body.Put(Ui.Para("Choisissez une mission ci-dessous. Vous pouvez en mener trois à la fois, et quitter le jeu : la progression est gardée."));
                foreach (var a in act)
                {
                    var id = a.S("id");
                    var def = Modules.Missions.O(id);
                    double end = a.F("t0") + def.I("time");
                    bool full = a.I("n") >= def.I("need");
                    int unit = def.S("kind") == "party" || def.S("kind") == "dance" ? 60 : 1;
                    var take = Ui.Button("Recevoir", () => Do("mission_claim", id, d => { Sons.Play("win"); Toast("Reçu : " + Yvip.Got(d.O("got")), "coin"); }), true);
                    take.name = "Recevoir : " + def.S("name");
                    void Ready() => take.SetEnabled(full && Partie.Now >= end);
                    Ready();
                    take.schedule.Execute(Ready).Every(500);
                    var drop = Ui.IconButton("close", "Abandonner : " + def.S("name"), () => Do("mission_drop", id), "", 16);
                    body.Put(Ui.Row(12, new Icone(def.S("icon"), 32, "prune"), Ui.Col(4, Ui.Label(def.S("name"), 17, 700), Ui.Para(def.S("about"), 14), Progress(a.I("n") / (float)def.I("need")),
                        Ui.Flow(10, Ui.Label(unit == 60 ? $"{a.I("n") / 60} min {a.I("n") % 60:00} sur {def.I("need") / 60} min" : $"{a.I("n")} sur {Unit(def.S("kind"), def.I("need"))}", 13, 700), Countdown(() => Partie.Now >= end ? "Durée écoulée" : "Encore " + Yvip.Wait(end - Partie.Now), 13), Pay(def))).Grow(), Ui.Col(6, take, drop)).Class("fond"));
                }
                var free = Modules.Missions.Where(e => act.All(a => a.S("id") != e.Key)).ToList();
                foreach (bool vip in new[] { false, true })
                {
                    body.Put(Ui.Label(vip ? "Missions spéciales YVIP" : "Missions du jour", 18, 700));
                    foreach (var e in free.Where(e => ((Obj)e.Value).B("vip") == vip))
                    {
                        var def = (Obj)e.Value;
                        bool done = m.O("done").I(e.Key, -1) == today;
                        VisualElement go;
                        if (done) go = Ui.Label("Faite aujourd'hui", 14, 700, "bon");
                        else if (vip && !Yvip.On) go = Ui.Button("Découvrir YVIP", () => VipWindow());
                        else { var b = Ui.Button("Commencer", () => Do("mission_start", e.Key, _ => Sons.Play("pop")), true); b.name = "Commencer : " + def.S("name"); b.SetEnabled(act.Count < most); go = b; }
                        body.Put(Ui.Row(12, new Icone(vip ? "yvip" : def.S("icon"), 30, "prune"), Ui.Col(2, Ui.Label(def.S("name"), 16, 700), Ui.Para(def.S("about"), 14), Ui.Flow(10, Ui.Row(4, new Icone("clock", 16), Ui.Label(Yvip.Wait(def.I("time")) + " au moins", 13, 600)), Pay(def))).Grow(), go).Class("fond"));
                    }
                }
                body.Put(Ui.Para("Chaque mission se refait une fois par jour. Les conditions et les récompenses sont vérifiées par le serveur.", 13));
            }
            _missions = Fill;
            Fill();
        }
    }
}
