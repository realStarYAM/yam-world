using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace Yam
{
    /// Essais des véhicules : conduite à la souris, chocs, garage, concession et bus.
    public partial class EssaiInterface
    {
        static Vehicule Car => W.Driven;

        IEnumerator ToCity()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "city" }, true);
            yield return Until(() => Partie.Room.S("id") == "city" && W.Me != null, "arrivée en ville", 12);
            yield return new Pause(1.5f);
        }

        void Hold(bool gas, bool brake)
        {
            var s = new MouseState { position = _at };
            if (gas) s = s.WithButton(MouseButton.Left);
            if (brake) s = s.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(_mouse, s);
        }

        /// Conduit au pointeur vers une case, comme un joueur. Rend la main près du but ou au bout du temps.
        IEnumerator DriveTo(Vector2 goal, float most, float near = 2, float top = 9, bool brake = true)
        {
            for (float t = 0; t < most && Car != null && Vector2.Distance(Car.At, goal) > near; t += Time.deltaTime)
            {
                yield return Front();
                if (Car == null) yield break;
                var d = goal - Car.At;
                float want = Mathf.DeltaAngle((float)Car.Angle * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg); // positif à gauche
                float aim = Mathf.Clamp(-want / 28, -1, 1), px = Mathf.Abs(aim) < 0.02f ? 0 : Mathf.Sign(aim) * (Mathf.Abs(aim) * 0.94f + 0.06f) * 0.36f;
                _at = new Vector2(Screen.width * (0.5f + px), Screen.height * 0.62f);
                float limit = Mathf.Lerp(top, 3.5f, Mathf.Clamp01(Mathf.Abs(want) / 60));
                Hold(Car.Speed < limit, Car.Speed > limit + 2);
                yield return null;
            }
            Hold(false, brake);
            for (float t = 0; brake && t < 4 && Car != null && Mathf.Abs(Car.Speed) > 0.2f; t += Time.deltaTime) yield return null;
            Hold(false, false);
            yield return null;
        }

        IEnumerator Driving()
        {
            yield return ToCity();
            yield return Until(() => W.MyCar != null, "ma voiture attend au garage");
            yield return Until(() => W.MyCar.Look.Ready, "carrosserie affichée", 10);
            yield return _shot("ville");
            yield return Click("Ma voiture");
            yield return Until(() => Car != null, "au volant", 25);
            if (Car == null) yield break;
            _check(H.Drive.Shown() && !W.MyCar.Data.B("test"), "poste de conduite affiché");
            _check(W.Me.State == "drive" && P.O("garage") != null, "état : au volant");
            yield return new Pause(1.5f);
            yield return _shot("volant");
            var start = Car.At;
            float worst = 0, seen = 0;
            // Tout droit, hors du garage.
            yield return DriveTo(start + Voitures.Forward(Car.Angle) * 9, 8, 1.5f, 5);
            _check(Vector2.Distance(Car.At, start) > 6, $"la voiture avance : {Vector2.Distance(Car.At, start):0.0} cases");
            _check(Mathf.Abs(Car.Speed) < 0.3f, "elle s'arrête au frein");
            yield return _shot("sortie");
            Debug.Log($"YAM voiture en {Car.At}, cap {Car.Angle * Mathf.Rad2Deg:0}");
            // Un tour de rues.
            foreach (var g in new[] { new Vector2(42, 31), new Vector2(34, 31), new Vector2(33, 20), new Vector2(32, 9) })
            {
                float before = Time.time;
                int frames = Time.frameCount;
                yield return DriveTo(g, 14, 2.5f, 12, false);
                if (Car == null) break;
                seen = Mathf.Max(seen, Car.Speed);
                worst = Mathf.Max(worst, Vector2.Distance(Car.At, g));
                Debug.Log($"YAM voiture : but {g}, en {Car.At} à {Car.Speed:0.0}, {Time.time - before:0.0} s, {(Time.frameCount - frames) / Mathf.Max(0.01f, Time.time - before):0} i/s, dégâts {Json.Write(Car.Data.L("hurt"))}");
                if (g.x == 33) yield return _shot("route");
            }
            _check(worst < 4, $"suit la route au pointeur (écart {worst:0.0})");
            _check(seen > 5, $"prend de la vitesse : {seen:0.0}");
            var real = Session();
            _check(Vector2.Distance(new Vector2((float)real.F("x"), (float)real.F("y")), Car.At) < 3, "position connue des règles du jeu");
            yield return DriveTo(Car.At + Voitures.Forward(Car.Angle), 0.1f);
            // Vues.
            foreach (var view in new[] { "eloignee", "rapprochee", "conducteur", "normale" })
            {
                yield return Click("Caméra");
                yield return new Pause(0.9f);
                yield return _shot("vue_" + view);
            }
            // De profil : les mains doivent être sur le volant.
            W.Rig.Rotate(95);
            yield return new Pause(0.8f);
            yield return _shot("profil");
            W.Rig.Rotate(-95);
            // Choc contre un mur.
            int crashes = Jeu.Contacts.Sounds.Count(s => s.Id == "CollisionVoiture"), booms = Jeu.Contacts.Sounds.Count(s => s.Id != "CollisionVoiture");
            for (float t = 0; t < 7 && Jeu.Contacts.Sounds.Count(s => s.Id == "CollisionVoiture") <= crashes; t += Time.deltaTime)
            {
                _at = new Vector2(Screen.width * 0.5f, Screen.height * 0.62f);
                Hold(true, false);
                yield return null;
            }
            yield return _shot("choc");
            Hold(false, false);
            yield return new Pause(1);
            Debug.Log($"YAM voiture en {Car.At}, dégâts {Json.Write(Car.Data.L("hurt"))}, perdu {Car.Data.I("lost")}");
            _check(Jeu.Contacts.Sounds.Count(s => s.Id == "CollisionVoiture") > crashes, "son de collision de voiture");
            _check(Jeu.Contacts.Sounds.Count(s => s.Id != "CollisionVoiture") == booms, "pas de BOOM pour une voiture");
            _check(Car.Data.L("hurt").Any(v => Obj.Num(v) > 0.02), "tôle froissée");
            // Marche arrière : bouton Reculer.
            yield return Click("Reculer");
            var at = Car.At;
            for (float t = 0; t < 2.5f; t += Time.deltaTime) { _at = new Vector2(Screen.width * 0.5f, Screen.height * 0.62f); Hold(true, false); yield return null; }
            yield return _shot("recul");
            Hold(false, false);
            _check(Vector2.Dot(Car.At - at, Voitures.Forward(Car.Angle)) < -1, "marche arrière");
            yield return Click("Reculer");
            // Descendre.
            yield return Click("Sortir");
            yield return Until(() => Car == null && W.Me.State == "", "descendu de la voiture", 8);
            yield return new Pause(1);
            yield return _shot("descendu");
            _check(Voitures.Gap(W.MyCar.Here, W.Me.Pos + Vector2.one * 0.5f) < 2.5f, "à côté de la portière");
            // Réparation depuis le garage.
            yield return Click("Garage");
            yield return new Pause(1.5f);
            yield return _shot("garage_abime");
            yield return Click("Réparer gratuitement");
            yield return Until(() => Voitures.StyleOf(P.O("garage"), P.O("garage").S("active")).L("hurt").All(v => Obj.Num(v) == 0), "réparée");
            yield return Click("Fermer");
            yield return Click("Garage");
            yield return Click("Rappeler au garage");
            yield return new Pause(1);
            _check(Vector2.Distance(W.MyCar.At, start) < 1, "ramenée au garage");
        }

        static Obj Session() => ((LienLocal)Partie.Link).Core.Sessions[Partie.Me].Car;

        IEnumerator Each()
        {
            yield return ToCity();
            // Véhicules du garage : chacun se choisit, se conduit et s'affiche.
            foreach (var id in P.O("garage").O("cars").Keys.ToList())
            {
                yield return Partie.Act("car_pick", new Obj { ["car"] = id, ["paint"] = P.O("garage").O("cars")[id] }, true);
                yield return Until(() => W.MyCar != null && W.MyCar.Id == id && W.MyCar.Look.Ready, "affiché : " + id, 10);
                W.GoCar();
                yield return Until(() => Car != null, "monte dans " + id, 25);
                if (Car == null) continue;
                yield return new Pause(1.2f);
                _check(W.Me.Riding && W.Me.Body.gameObject.activeSelf, "conducteur visible : " + id);
                yield return _shot("v_" + id);
                var at = Car.At;
                yield return DriveTo(at + Voitures.Forward(Car.Angle) * 6, 6, 1.2f, 5);
                _check(Vector2.Distance(at, Car.At) > 3, $"{id} roule : {Vector2.Distance(at, Car.At):0.0} cases");
                if (id == "bus_cl1m02")
                {
                    yield return Until(() => Car.DoorsOpen, "portes ouvertes à l'arrêt", 4);
                    yield return _shot("bus_portes");
                }
                H.Drive.Leave();
                yield return Until(() => Car == null, "descend de " + id, 8);
            }
        }

        static Monde Core => ((LienLocal)Partie.Link).Core;

        void Press(Keyboard k, params Key[] keys) => InputSystem.QueueStateEvent(k, new KeyboardState(keys));

        IEnumerator Comfort()
        {
            yield return ToCity();
            // Fauteuil importé porté par l'avatar, puis la rampe de la Yamini.
            yield return Partie.Act("set_look", new Obj { ["look"] = P.O("look").Copy().With("chair", "chair_epilot") }, true);
            yield return Until(() => W.Me.Avatar.Rolling && W.Me.Avatar.Chair.Seat.Hold != null, "fauteuil importé porté");
            yield return new Pause(2);
            yield return _shot("fauteuil_porte");
            W.GoCar();
            yield return Until(() => Car != null, "monte avec son fauteuil", 25);
            yield return new Pause(1.2f);
            _check(!W.Me.Avatar.Stowed && W.Me.Riding, "conduit depuis son fauteuil");
            float head = Car.transform.InverseTransformPoint(W.Me.Avatar.transform.position).y + (W.Me.Avatar.Chair.Seat.Top + W.Me.Avatar.FullHeight * 0.57f) * W.Me.Body.localScale.x;
            _check(head <= Car.M.Seat.Roof, $"tête sous le toit : {head:0.00} pour {Car.M.Seat.Roof:0.00}");
            // Allure automatique, sans rien maintenir.
            Reglages.Put("drive_pointer", false);
            _at = new Vector2(Screen.width * 0.4f, Screen.height * 0.6f);
            Hold(false, false);
            yield return Click(H.Drive.Query<Button>().Where(b => b.Query<Label>().Where(l => l.text == "30 km/h").First() != null).First(), "allure automatique");
            yield return new Pause(2.2f);
            _check(Mathf.Abs(Car.Speed * 4.18f - 30) < 6, $"allure tenue : {Car.Speed * 4.18f:0} km/h");
            yield return Click("Freiner");
            yield return Until(() => Mathf.Abs(Car.Speed) < 0.1f, "un clic sur le frein arrête la voiture", 3);
            W.Rig.Rotate(100);
            yield return new Pause(0.6f);
            yield return _shot("fauteuil_volant");
            W.Rig.Rotate(-100);
            // Sans maintenir.
            yield return Click("Un clic");
            var at = Car.At;
            yield return Click("Accélérer");
            yield return new Pause(0.8f);
            _check(Vector2.Distance(at, Car.At) > 1, "un clic accélère");
            yield return Click("Freiner");
            yield return Until(() => Mathf.Abs(Car.Speed) < 0.1f, "un clic freine", 3);
            yield return Click("Freiner");
            yield return Click("Un clic");
            // Clavier.
            var keys = InputSystem.AddDevice<Keyboard>("Clavier d'essai");
            at = Car.At;
            double a = Car.Angle;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { Press(keys, Key.UpArrow, Key.LeftArrow); yield return null; }
            Press(keys);
            _check(Vector2.Distance(at, Car.At) > 1 && Mathf.DeltaAngle((float)a * Mathf.Rad2Deg, (float)Car.Angle * Mathf.Rad2Deg) > 5, "clavier : avance et tourne à gauche");
            for (float t = 0; t < 1; t += Time.deltaTime) { Press(keys, Key.Space); yield return null; if (Mathf.Abs(Car.Speed) < 0.1f) break; }
            Press(keys);
            InputSystem.RemoveDevice(keys);
            // Nuit : phares et clignotants.
            Reglages.Put("daytime", "nuit");
            yield return Click(H.Drive.Query<Button>().Where(b => b.userData is int n && n == 3).First(), "feux de détresse");
            _check(Car.Data.I("blink") == 3 && Vehicule.Lit(Car.Data), "détresse et phares automatiques");
            yield return new Pause(0.8f);
            yield return _shot("nuit");
            float last = Vehicule.Pulse(), fast = 0;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { yield return null; float p = Vehicule.Pulse(); fast = Mathf.Max(fast, Mathf.Abs(p - last) / Mathf.Max(Time.deltaTime, 0.002f)); last = p; }
            _check(fast < 3.2f, $"clignotant doux : {fast:0.0} par seconde au plus");
            Reglages.Put("daytime", "jour");
            Reglages.Put("drive_pointer", true);
            // Un passant sur la trajectoire : la voiture s'arrête avant.
            yield return Click("Ranger");
            yield return Until(() => Car == null, "voiture rangée", 8);
            W.GoCar();
            yield return Until(() => Car != null, "remonte à bord", 25);
            yield return DriveTo(new Vector2(42, 31), 9, 2.5f, 9, false);
            yield return DriveTo(new Vector2(34, 31), 9, 2.5f, 9, false);
            yield return DriveTo(new Vector2(33, 25), 9, 2, 7);
            var who = W.People.Values.First(p => !p.IsMe);
            var spot = Vector2Int.FloorToInt(Car.At + Voitures.Forward(Car.Angle) * 11);
            Core.Sessions[who.Pid].Path.Clear();
            who.Settle(new Obj { ["x"] = spot.x, ["y"] = spot.y, ["dir"] = 0, ["state"] = "", ["jump"] = true }, null);
            bool guard = false;
            float near = 99, quick = 0;
            int hits = Jeu.Contacts.Sounds.Count(x => x.Id == "CollisionVoiture");
            for (float t = 0; t < 3; t += Time.deltaTime)
            {
                _at = new Vector2(Screen.width * 0.5f, Screen.height * 0.62f);
                Hold(true, false);
                // Cette personne reste là où elle est.
                Core.Sessions[who.Pid].Path.Clear();
                Core.Sessions[who.Pid].Tile = spot;
                if (Vector2.Distance(who.Pos, spot) > 0.3f) who.Settle(new Obj { ["x"] = spot.x, ["y"] = spot.y, ["dir"] = 0, ["state"] = "", ["jump"] = true }, null);
                yield return null;
                guard |= Car.Guarding;
                quick = Mathf.Max(quick, Car.Speed);
                near = Mathf.Min(near, Voitures.Gap(Car.Here, who.Pos + Vector2.one * 0.5f));
            }
            yield return _shot("passant");
            Hold(false, false);
            yield return null;
            _check(guard && near > 0.05f && near < 4 && quick > 4 && Jeu.Contacts.Sounds.Count(x => x.Id == "CollisionVoiture") == hits, $"freinage automatique devant un passant : lancé à {quick:0.0}, arrêté à {near:0.0} case");
            H.Drive.Leave();
            yield return Until(() => Car == null, "descend avec son fauteuil", 8);
            // Passager du bus d'une autre personne.
            var bus = Core.Connect("chauffeur");
            Core.Execute("chauffeur", "create_profile", new Obj { ["name"] = "Chauffeur", ["look"] = Catalogue.DefaultLook() });
            Core.Execute("chauffeur", "travel", new Obj { ["room"] = "city" });
            var picked = Core.Execute("chauffeur", "car_pick", new Obj { ["car"] = "bus_cl1m02", ["paint"] = 7 });
            var side = Voitures.Beside(W.Grid, bus.Car, bus.Tile);
            if (side != null) bus.Tile = side.Value;
            _check(Core.Execute("chauffeur", "car_enter", new Obj()).B("ok"), "un autre joueur conduit le bus " + Json.Write(picked));
            Core.Execute("chauffeur", "bus_door", new Obj { ["open"] = true });
            yield return Until(() => W.Cars.TryGetValue("chauffeur", out var b) && b.Look.Ready && b.DoorsOpen, "bus vu, portes ouvertes", 10);
            yield return _shot("bus_rampe");
            W.Board("chauffeur");
            yield return Until(() => W.Aboard, "monte dans le bus", 25);
            yield return new Pause(1);
            _check(W.Me.Riding && W.Me.Avatar.Rolling, "place réservée, dans son fauteuil");
            yield return _shot("passager");
            yield return Click("Descendre");
            yield return Until(() => !W.Aboard, "descend du bus");
        }

        /// Le poste de conduite tient dans toutes les tailles de fenêtre.
        IEnumerator DriveSizes()
        {
            yield return ToCity();
            W.GoCar();
            yield return Until(() => Car != null, "au volant", 25);
            foreach (var (w, h, scale) in new[] { (960, 600, 1.0), (1280, 720, 1.3), (1920, 1080, 1.0), (2300, 960, 1.0), (900, 1100, 1.0) })
            {
                Screen.SetResolution(w, h, false);
                Reglages.Put("scale", scale);
                yield return new Pause(1);
                var all = H.Drive.Panels.Concat(H.Bars.Where(Visible)).ToList();
                Fits($"conduite {w}x{h} x{scale}", all);
                Apart($"conduite {w}x{h} x{scale}", all);
                yield return _shot($"c{w}x{h}");
            }
        }

        IEnumerator PhoneDrive()
        {
            _screen = Touchscreen.current ?? InputSystem.AddDevice<Touchscreen>("Écran d'essai");
            yield return ToCity();
            Fits("ville", H.Bars);
            yield return TapOn("Ma voiture");
            yield return Until(() => Car != null, "au volant, au doigt", 25);
            if (Car == null)
            {
                Debug.Log($"YAM bloqué : voiture {W.MyCar != null}, moi {W.Me.Pos}, marche {W.Me.Walking}, focus {Application.isFocused}, état {W.Me.State}");
                yield return _shot("bloque");
                yield break;
            }
            yield return new Pause(0.8f);
            var all = H.Drive.Panels.Concat(H.Bars.Where(Visible)).ToList();
            Fits("conduite", all);
            Apart("conduite", all);
            _check(Find("Pointeur") == null, "pas de pointeur au doigt");
            yield return _shot("m_conduite");
            // Un doigt accélère pendant que l'autre tourne le volant.
            Vector2 go = Screen_(H.Drive.Go.B.worldBound.center), wheel = Screen_(H.Drive.Wheel.worldBound.center), at = Car.At;
            float r = H.Drive.Wheel.worldBound.width * 0.4f * Screen.width / Hud.Full.x;
            yield return Front();
            Finger(1, go, UnityEngine.InputSystem.TouchPhase.Began);
            yield return new Pause(1);
            _check(H.Drive.Go.Down, "pédale tenue au doigt");
            Finger(2, wheel + Vector2.up * r, UnityEngine.InputSystem.TouchPhase.Began);
            for (int i = 1; i < 15; i++) { yield return null; Finger(2, wheel + (Vector2)(Quaternion.Euler(0, 0, -i * 5) * Vector2.up) * r, UnityEngine.InputSystem.TouchPhase.Moved); }
            yield return new Pause(0.4f);
            _check(H.Drive.Wheel.Turn > 0.3f && H.Drive.Go.Down, $"volant tourné à droite en accélérant : {H.Drive.Wheel.Turn:0.00}");
            _check(Vector2.Distance(at, Car.At) > 2, "la voiture avance au doigt");
            yield return _shot("m_virage");
            Finger(2, wheel + Vector2.right * r, UnityEngine.InputSystem.TouchPhase.Ended);
            Finger(1, go, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return new Pause(0.3f);
            _check(!H.Drive.Go.Down, "pédale relâchée");
            yield return TapOn("Sortir");
            yield return Until(() => Car == null, "descend au doigt", 8);
            yield return TapOn("Garage");
            yield return new Pause(0.8f);
            Fits("garage", new VisualElement[] { H.Window.Q<Verre>() });
            yield return _shot("m_garage");
            H.CloseWindow();
            H.Open("dealer");
            yield return new Pause(1.5f);
            yield return _shot("m_concession");
        }

        /// La concession s'utilise de près.
        IEnumerator ToDealer()
        {
            _ = Partie.Act("run", new Obj { ["x"] = 20, ["y"] = 19 }, true);
            yield return Until(() => Vector2.Distance(W.Me.Pos, new Vector2(20, 19)) < 0.05f, "devant la concession", 14);
        }

        IEnumerator Tries()
        {
            yield return ToCity();
            foreach (var id in Voitures.All.Keys.Where(k => !P.O("garage").O("cars").ContainsKey(k)).ToList())
            {
                yield return ToDealer();
                H.Open("dealer");
                yield return Click("Essayer " + id);
                yield return Until(() => Car != null && Car.Id == id && Car.Look.Ready, "à l'essai : " + id, 10);
                if (Car == null) continue;
                yield return new Pause(0.8f);
                var at = Car.At;
                yield return DriveTo(at + Voitures.Forward(Car.Angle) * 5, 5, 1.2f, 5);
                _check(Vector2.Distance(at, Car.At) > 2, $"{id} roule : {Vector2.Distance(at, Car.At):0.0} cases");
                yield return _shot("e_" + id);
                H.Drive.Leave();
                yield return Until(() => Car == null, "essai rendu : " + id, 8);
            }
        }

        IEnumerator Garage_()
        {
            yield return ToCity();
            yield return ToDealer();
            H.Open("dealer");
            yield return new Pause(0.5f);
            yield return Until(() => !Apercu.Working, "vignettes de la concession", 30);
            yield return _shot("concession");
            _check(Find("Essayer bmw_m8") != null, "essai proposé");
            yield return Click("Essayer bmw_m8");
            yield return Until(() => Car != null && Car.Id == "bmw_m8" && Car.Look.Ready, "essai de la BMW M8", 10);
            if (Car == null) yield break;
            yield return new Pause(1);
            yield return _shot("essai_m8");
            var at = Car.At;
            yield return DriveTo(at + Voitures.Forward(Car.Angle) * 6, 5, 1, 6);
            _check(Vector2.Distance(at, Car.At) > 3, "la voiture d'essai roule");
            yield return Click("Ranger");
            yield return Until(() => Car == null, "essai rendu");
            yield return Partie.Act("car_home", null, true);
            H.Open("garage");
            yield return new Pause(1.2f);
            yield return _shot("garage");
            yield return Click("Fermer");
            // Véhicule GLB personnel : fichier donné par --auto.
            if (Options.Has("auto"))
            {
                yield return Partie.Act("car_pick", new Obj { ["car"] = "yamini", ["paint"] = 6 }, true);
                float since = Time.realtimeSinceStartup;
                H.AddVehicle(Options.Get("auto"));
                yield return Until(() => Reglages.S("car_model") != "", "véhicule GLB ajouté", 40);
                yield return Until(() => W.MyCar.Id == "yamini" && W.MyCar.Look.Ready, "véhicule GLB affiché", 30);
                Debug.Log($"YAM véhicule ajouté : {W.MyCar.M.Notes}, {W.MyCar.M.Size}, {Time.realtimeSinceStartup - since:0.0} s");
                yield return new Pause(1);
                yield return _shot("ajoute_garage");
                yield return Click("Fermer");
                W.GoCar();
                yield return Until(() => Car != null, "monte dans le véhicule ajouté", 25);
                yield return new Pause(1.2f);
                yield return _shot("ajoute");
                yield return DriveTo(Car.At + Voitures.Forward(Car.Angle) * 6, 6, 1.2f, 5);
                yield return _shot("ajoute_roule");
            }
        }
    }
}
