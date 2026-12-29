using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Aperçu d'un véhicule sur un plateau qui tourne lentement.
    public class Vitrine : VisualElement
    {
        readonly Apercu.Coin _c;
        readonly Carrosserie _look;
        readonly Material _halo;
        readonly Obj _style;
        float _turn = 0.6f, _last;
        bool _gone;

        public Vitrine(ModeleAuto m, int paint, Obj style, float w, float h)
        {
            this.Size(w, h).Ghost();
            style ??= new Obj();
            _style = style;
            base.style.flexShrink = 0;
            _c = new Apercu.Coin("Vitrine", (int)(w * 2), (int)(h * 2), new Vector3(-48, 32), 1.2f, 0.75f);
            base.style.backgroundImage = Background.FromRenderTexture(_c.Image);
            (_look, _halo) = Dress(_c, m, paint, style, w / h);
            _c.Cam.enabled = true;
            _last = Time.unscaledTime;
            RegisterCallback<DetachFromPanelEvent>(_ => Free());
            schedule.Execute(Step).Every(0);
            Step();
        }

        public static (Carrosserie, Material) Dress(Apercu.Coin c, ModeleAuto m, int paint, Obj style, float ratio)
        {
            var look = Carrosserie.Make(c.Root, m, 0);
            look.Paint(paint);
            look.Cloth(style.I("cloth"));
            if (style.L("hurt") is List<object> l && l.Count == 4) look.Hurt(new Vector4((float)Obj.Num(l[0]), (float)Obj.Num(l[1]), (float)Obj.Num(l[2]), (float)Obj.Num(l[3])), style.I("lost"));
            Material halo = null;
            if (style.I("light") > 0) Neon.Floor(look.transform, halo = Neon.Pool(), new Vector2(m.Size.x + 0.9f, m.Size.z + 0.9f));
            c.Cam.orthographic = true;
            c.Cam.orthographicSize = Mathf.Max(m.Size.z * 1.07f / ratio, m.Size.y * 1.25f) * 0.5f;
            c.Look(new Vector3(0, m.Size.y * 0.5f + 2.9f, 9), new Vector3(0, m.Size.y * 0.46f, 0));
            look.transform.localRotation = Rep.Yaw(0.6);
            return (look, halo);
        }

        void Step()
        {
            if (_gone) return;
            float dt = Mathf.Min(Time.unscaledTime - _last, 0.1f);
            _last = Time.unscaledTime;
            if (!Reglages.Calm) _turn += dt * 0.35f;
            _look.transform.localRotation = Rep.Yaw(_turn);
            var neon = Voitures.Glow(_style.I("light"), Reglages.Calm ? 0 : _style.I("glow"), Time.timeAsDouble);
            _look.Shine(Vector4.zero, Vector2.zero, neon);
            if (_halo != null) _halo.SetColor("_Neon", neon);
        }

        void Free()
        {
            if (_gone) return;
            _gone = true;
            _c.Free();
            if (_halo != null) UnityEngine.Object.Destroy(_halo);
        }
    }

    /// Conduite, concession et garage personnel.
    public partial class Hud
    {
        PosteConduite _drive;
        Verre _carBar, _busBar;
        readonly List<(Etoile mark, Vehicule car, int zone)> _stars = new List<(Etoile, Vehicule, int)>();
        bool _starsOn;

        public PosteConduite Drive => _drive;

        void BuildDrive()
        {
            _drive = new PosteConduite(this);
            _hud.Add(_drive);
            _carBar = Pin(new Verre(Ui.Row(6, Ui.IconButton("car", "Aller à ma voiture et monter", World.GoCar, "Ma voiture"), Ui.IconButton("garage", "Mon garage : voitures, peinture et véhicules GLB", () => Open("garage"), "Garage")), 28, 8), right: 16);
            _busBar = Pin(new Verre(Ui.IconButton("exit", "Descendre du bus à l'arrêt", () => _ = Partie.Act("bus_leave"), "Descendre"), 28, 8), right: 16);
            _carBar.name = "voiture";
            World.DriveChanged += OnDrive;
            World.Crashed += (car, zone, force) =>
            {
                var e = new Etoile(force);
                _names.Add(e);
                _stars.Add((e, car, zone));
            };
        }

        void OnDrive(Vehicule c)
        {
            if (c != null)
            {
                CloseWindow();
                Toggle("");
                _drive.Begin(c);
            }
            else _drive.Finish();
            ShowBars();
        }

        /// La barre de la voiture se place au-dessus des commandes de vue, à côté de la barre latérale.
        void LayDrive()
        {
            if (_drive == null) return;
            float side = Appareil.Mobile ? 8 : 16;
            float dock = _dock.Shown() ? _dockScroll.style.width.value.value + 20 + side + 10 : side;
            foreach (var b in new[] { _carBar, _busBar }) { b.End(dock); b.style.bottom = 88; }
            if (!_drive.Shown()) return;
            _input.style.width = View.x < 1240 ? 90 : 240;
            float chat = (View.x < 1240 ? 90 : 240) + 3 * (Appareil.Mobile ? 48 : 52) + 18;
            _drive.Lay(side + chat);
        }

        void StepDrive()
        {
            if (_drive == null) return;
            if (_drive.Shown()) { LayDrive(); _drive.Step(Time.deltaTime, Typing); }
            for (int i = _stars.Count - 1; i >= 0; i--)
            {
                var (mark, car, zone) = _stars[i];
                Vector2? at = null;
                if (car != null)
                {
                    var p = World.Rig.Cam.WorldToScreenPoint(car.transform.TransformPoint(car.Nose(zone) + Vector3.up * 0.5f));
                    if (p.z > 0) at = ToPanel(p);
                }
                if (!mark.Step(Time.deltaTime, at)) _stars.RemoveAt(i);
            }
        }

        // --- Concession ----------------------------------------------------------------------------------------

        void DealerWindow()
        {
            var w = ShowWindow("Concession YAM Motors", 720);
            int coins = Roles.Have("");
            var mine = Partie.Profile.O("garage").O("cars");
            w.Body.Put(Ui.Para((Roles.Admin ? "Vos YAMS sont illimités." : $"Vous avez {coins} YAMS.") + $" L'essai est gratuit et sans limite de temps."));
            bool thin = View.x < 700;
            foreach (var e in Voitures.All)
            {
                var id = e.Key;
                var def = (Obj)e.Value;
                bool owned = mine.ContainsKey(id);
                int price = def.I("price");
                var stage = new VisualElement().Class("fond");
                stage.style.flexShrink = 0;
                stage.Add(Apercu.Car(id, owned ? mine.I(id) : def.I("paint"), thin ? 190 : 256, thin ? 116 : 146));
                var tryIt = Ui.Button("Essayer", async () =>
                {
                    if (!(await Partie.Act("car_try", new Obj { ["car"] = id })).B("ok")) return;
                    CloseWindow();
                    World.StartDriving();
                }, true);
                tryIt.name = "Essayer " + id;
                Button buy;
                if (owned) buy = Ui.Button("Dans votre garage", () => GarageWindow(id));
                else
                {
                    buy = Ui.Button("Acheter", () => BuyWindow(id));
                    buy.SetEnabled(price <= coins);
                }
                buy.name = "Acheter " + id;
                VisualElement cost = null;
                if (!owned) { cost = Ui.Price(price); cost.style.justifyContent = Justify.FlexStart; }
                var texts = Ui.Col(6, Ui.Label(def.S("name"), 22, 700), Ui.Para(def.S("about")), Ui.Para(def.S("access"), 14), Ui.Label($"Vitesse maximale : {(int)(def.F("top") * Catalogue.Cars.F("KMH"))} km/h", 15, 600), cost,
                    !owned && price > coins ? Ui.Para($"Il vous manque {price - coins} YAMS. Ils se gagnent à la fontaine et dans les événements.", 14) : null, Ui.Flow(8, tryIt, buy)).Grow();
                var row = Ui.Row(18, stage, texts);
                row.style.alignItems = Align.FlexStart;
                w.Body.Put(row);
            }
        }

        void BuyWindow(string id)
        {
            var def = Voitures.All.O(id);
            int left = Partie.Profile.I("coins") - def.I("price");
            var w = ShowWindow($"Acheter {def.S("name")} ?", 460);
            w.Body.Put(Ui.Row(8, Ui.Label("Prix :"), Ui.Price(def.I("price"))), Ui.Para((Roles.Admin ? "Vos YAMS sont illimités." : $"Il vous restera {left} YAMS.") + " Le véhicule vous attendra dans votre garage."),
                Ui.Row(10, Ui.Button("Acheter", async () =>
                {
                    if (!(await Partie.Act("car_buy", new Obj { ["car"] = id })).B("ok")) return;
                    Sons.Play("coin");
                    Toast(def.S("name") + " : dans votre garage");
                    GarageWindow(id);
                }, true), Ui.Button("Annuler", DealerWindow)));
        }

        // --- Garage ----------------------------------------------------------------------------------------------

        static IEnumerable<Color> Tones(string table) => Catalogue.Cars.L(table).Cast<Obj>().Select(o => Catalogue.Col(o.S("c")));
        static Func<int, string> Named(string what, string table) => i => $"{what} : {((Obj)Catalogue.Cars.L(table)[i]).S("name")}";

        void GarageWindow(string shown = "", float scroll = 0)
        {
            var g = Partie.Profile.O("garage");
            var cars = g.O("cars");
            var active = g.S("active");
            var id = cars.ContainsKey(shown) ? shown : active;
            var kind = Voitures.Kind(id);
            var custom = kind == "car" ? Reglages.S("car_model") : "";
            var skin = custom != "" && id == active ? ModeleAuto.Own(custom) : null;
            var st = Voitures.StyleOf(g, id);
            var model = skin ?? ModeleAuto.Get(id);
            var w = ShowWindow("Mon garage", 760);
            bool thin = View.x < 740;
            async void Again(string action, Obj d) { await Partie.Act(action, d); float y = Window?.Q<ScrollView>("véhicules")?.scrollOffset.y ?? 0; GarageWindow(d.S("car"), y); }
            void Style(string key, int v) => Again("car_style", new Obj { ["car"] = id, ["light"] = st.I("light"), ["glow"] = st.I("glow"), ["cloth"] = st.I("cloth"), [key] = v });

            var stage = new VisualElement().Class("fond");
            stage.style.flexShrink = 0;
            stage.Add(new Vitrine(model, cars.I(id), st, thin ? 260 : 330, thin ? 160 : 210));
            var side = Ui.Col(10, stage, State(id, st));
            side.style.width = thin ? 280 : 350;
            side.style.flexShrink = 0;

            var names = Ui.Col(6);
            foreach (var c in cars)
            {
                var b = Ui.Button(Voitures.All.O(c.Key).S("name") + (c.Key == active ? " (choisie)" : ""), () => Again("car_pick", new Obj { ["car"] = c.Key, ["paint"] = c.Value })).Pressed(c.Key == id);
                b.style.minHeight = 38;
                names.Put(b);
            }
            var pick = Ui.Scroll(names, 172);
            pick.name = "véhicules";
            pick.schedule.Execute(() => pick.scrollOffset = new Vector2(0, scroll)).StartingIn(30);
            var paints = Ui.Swatches(Tones("PAINTS"), cars.I(id), i => Again("car_pick", new Obj { ["car"] = id, ["paint"] = i }), Named("Peinture", "PAINTS"));
            paints.SetEnabled(skin == null && model.Paintable);
            var list = Ui.Col(8, Ui.Label("Mes véhicules", 16, 700), pick, Ui.Label(model.Paintable ? "Peinture" : "Peinture : livrée d'origine", 16, 700), paints,
                kind == "chair" || kind == "bike" ? Ui.Label("Tissu", 16, 700) : null,
                kind == "chair" || kind == "bike" ? Ui.Swatches(Tones("CLOTHS"), st.I("cloth"), i => Style("cloth", i), Named("Tissu", "CLOTHS")) : null,
                Ui.Label("Lumières", 16, 700), Ui.Swatches(Tones("LIGHTS"), st.I("light"), i => Style("light", i), Named("Lumières", "LIGHTS")),
                st.I("light") > 0 ? Ui.Segments(Catalogue.Cars.L("GLOWS").Select((n, i) => (i, (string)n)), st.I("glow"), i => Style("glow", i), 38) : null).Grow();
            var both = Ui.Row(18, side, list);
            both.style.alignItems = Align.FlexStart;
            w.Body.Put(both, Ui.Para(Voitures.All.O(id).S("access"), 14));
            w.Body.Put(World.Place.City
                ? Ui.Row(10, Ui.Button("Monter à bord", () => { CloseWindow(); World.GoCar(); }, true), Ui.Button("Rappeler au garage", async () =>
                {
                    if (!await World.CarHome()) return;
                    CloseWindow();
                    Toast("Votre voiture est au garage");
                }))
                : Ui.Row(10, Ui.Button("Aller à " + Catalogue.Rooms.O(Catalogue.Local(Partie.World, "city")).S("name"), () => Travel(Catalogue.Local(Partie.World, "city")), true)));
            if (kind == "car") MyVehicles(w, custom);
        }

        /// État de la carrosserie et réparation gratuite. Une voiture sortie est d'abord rappelée.
        VisualElement State(string id, Obj st)
        {
            if (!Voitures.Dents(id)) return Ui.Para("Ce fauteuil ne s'abîme jamais.", 14);
            var parts = Enumerable.Range(0, 4).Where(i => Obj.Num(st.L("hurt")[i]) > 0.02).Select(i => (string)Catalogue.Cars.L("ZONES")[i]).ToList();
            if (parts.Count == 0 && st.I("lost") == 0) return Ui.Para("Carrosserie en parfait état.", 14);
            return Ui.Col(8, Ui.Para($"Tôle froissée : {string.Join(", ", parts)}.", 14), Ui.Button("Réparer gratuitement", async () =>
            {
                var res = await Partie.Act("car_repair", new Obj { ["car"] = id }, true);
                if (!res.B("ok") && res.S("error") == "repair_far")
                {
                    await World.CarHome();
                    res = await Partie.Act("car_repair", new Obj { ["car"] = id });
                }
                if (!res.B("ok")) return;
                Sons.Play("repair");
                Toast("Réparé ! Votre véhicule est comme neuf.");
                GarageWindow(id);
            }, true));
        }
    }
}

namespace Yam
{
    public partial class Hud
    {
        /// Véhicules GLB de l'appareil.
        void MyVehicles(Fenetre w, string custom)
        {
            w.Body.Put(Ui.Label("Mes véhicules GLB", 16, 700), Ui.Para("Un véhicule ajouté remplace l'apparence de la voiture choisie, sur cet appareil seulement. Les autres joueurs voient la voiture d'origine.", 14));
            foreach (var e in Remise.Entries())
            {
                bool worn = e.File == custom;
                w.Body.Put(Line(new Icone("car", 30), Langue.Brut(e.Name), $"Prêt : {e.Notes}.", Ui.Row(6, Ui.Button(worn ? "Retirer" : "Utiliser", () => UseVehicle(worn ? "" : e.File), !worn),
                    Ui.Button("Avant / arrière", async () =>
                    {
                        Toast("Préparation du véhicule…");
                        var res = await Remise.TurnRound(e);
                        if (res.Error != "") { Toast(res.Error, "error"); return; }
                        UseVehicle(res.File);
                    }), Ui.IconButton("close", "Supprimer ce véhicule de la liste", () => DeleteVehicle(e), "", 18))));
            }
            w.Body.Put(Ui.Button("Ajouter un véhicule GLB…", () => Choix.Ask("Ajouter un véhicule", Remise.Extensions, AddVehicle)));
        }

        public async void AddVehicle(string path)
        {
            Toast("Préparation du véhicule…");
            var res = await Remise.Add(path);
            if (res.Error != "") { Toast(res.Error, "error"); return; }
            Toast(Langue.Brut(res.Name) + " : prêt à rouler");
            UseVehicle(res.File);
        }

        void DeleteVehicle(Remise.Fiche e)
        {
            var w = ShowWindow($"Supprimer {Langue.Brut(e.Name)} ?", 440);
            w.Body.Put(Ui.Para("La copie rangée dans le jeu est supprimée. Votre fichier d'origine n'est pas touché."), Ui.Row(10, Ui.Button("Supprimer", () =>
            {
                Remise.Remove(e);
                UseVehicle(Reglages.S("car_model") == e.File ? "" : Reglages.S("car_model"));
            }), Ui.Button("Annuler", () => GarageWindow(), true)));
        }

        void UseVehicle(string file)
        {
            if (Reglages.S("car_model") != file) Reglages.Put("car_model", file);
            else World.RefreshMyCar(); // remis dans l'autre sens : même fiche, autre dessin
            GarageWindow();
        }
    }
}
