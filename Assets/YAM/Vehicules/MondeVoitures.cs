using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Yam
{
    /// Véhicules du monde affiché : monter, conduire, se garer, prendre le bus.
    public partial class MondeVue
    {
        static readonly Rect GarageArea = new Rect(37, 11, 10, 13.5f);

        public readonly Dictionary<string, Vehicule> Cars = new Dictionary<string, Vehicule>();
        public event Action<Vehicule> DriveChanged; // null en descendant
        public event Action<Vehicule, int, float> Crashed;
        readonly List<Vector2Int> _carTiles = new List<Vector2Int>();
        List<Rect> _fixedWalls = new List<Rect>();
        float _carsT;

        public Vehicule Driven { get; private set; }
        public Vehicule MyCar => Cars.TryGetValue(Partie.Me, out var c) ? c : null;
        public bool Aboard => Me != null && Me.State == "bus";

        void ShowCar(Obj d)
        {
            var id = d.S("id");
            if (Cars.TryGetValue(id, out var c) && c.Id == d.S("car") && c.Data.B("test") == d.B("test")) c.Receive(d);
            else
            {
                RemoveCar(id);
                Cars[id] = Vehicule.Make(d, id == Partie.Me, this);
            }
            MarkCars();
        }

        void RemoveCar(string id)
        {
            if (!Cars.TryGetValue(id, out var c)) return;
            if (Driven == c) StopDriving();
            Cars.Remove(id);
            Remove(c);
            MarkCars();
        }

        void ClearCars()
        {
            if (Driven != null) StopDriving();
            foreach (var c in Cars.Values) Remove(c);
            Cars.Clear();
            _carTiles.Clear();
        }

        /// Les cases des voitures arrêtées sont prises ; toutes les voitures arrêtent les piétons.
        void MarkCars()
        {
            if (Grid == null) return;
            foreach (var t in _carTiles) Grid.Block(t, false);
            _carTiles.Clear();
            Walls = new List<Rect>(_fixedWalls);
            foreach (var c in Cars.Values)
                foreach (var t in Voitures.Tiles(c.Here))
                {
                    Walls.Add(new Rect(t.x - 0.5f, t.y - 0.5f, 1, 1));
                    // Une voiture occupée se contourne aussi, sauf celle que je conduis.
                    if (c.Driving || !Grid.Free(t)) continue;
                    Grid.Block(t, true);
                    _carTiles.Add(t);
                }
        }

        /// Apparence changée dans le garage : la voiture est reconstruite au même endroit.
        public void RefreshMyCar()
        {
            var c = MyCar;
            if (c == null || c.Driving) return;
            var d = c.Data;
            RemoveCar(d.S("id"));
            ShowCar(d);
        }

        /// Étoile, son et ballon du choc, tout de suite.
        public void CrashAt(Vehicule c, int zone, float force)
        {
            Crashed?.Invoke(c, zone, force);
            Jeu.Contacts?.Crash(c.Data.S("id"), c.transform.TransformPoint(c.Nose(zone)));
            if (force > 0.55f) c.Airbag();
        }

        // --- Monter et descendre ------------------------------------------------------------------------

        /// Marche jusqu'à la portière, puis monte.
        public async void GoCar()
        {
            if (Me == null || Driven != null || Aboard) return;
            var c = MyCar;
            if (c == null) { Partie.Say(Catalogue.Texts.O("errors").S("no_car"), "error"); return; }
            if (Voitures.Gap(c.Here, Me.Pos + Vector2.one * 0.5f) < Voitures.Reach - 0.6f && !Me.Walking) { EnterCar(); return; }
            var from = Vector2Int.RoundToInt(Me.Pos);
            if (!(Voitures.Beside(Grid, c.Here, from) is Vector2Int t)) { Partie.Say("Impossible d'aller là.", "error"); return; }
            _pending = ("car_enter", 0, "");
            if (t == from && !Me.Walking) { OnArrived(); return; }
            var res = await Partie.Act(Reglages.B("run") || Vector2.Distance(Me.Pos, t) > 9 ? "run" : "move", new Obj { ["x"] = t.x, ["y"] = t.y }, true);
            if (!res.B("ok")) _pending = null;
        }

        async void EnterCar()
        {
            // En fauteuil, on attend que la rampe soit posée.
            var c = MyCar;
            float end = Time.time + 1.5f;
            while (c != null && c.RampPending && Time.time < end) await Awaitable.NextFrameAsync();
            if (this == null || Driven != null) return;
            if ((await Partie.Act("car_enter")).B("ok")) StartDriving();
        }

        public void StartDriving()
        {
            var c = MyCar;
            if (c == null || Driven != null || Me == null) return;
            _pending = null;
            Me.Settle(new Obj { ["x"] = Mathf.FloorToInt(c.At.x), ["y"] = Mathf.FloorToInt(c.At.y), ["dir"] = 0, ["state"] = "drive" }, null);
            Driven = c;
            c.Begin();
            Rig.FollowCar(c);
            MarkCars();
            _marker.gameObject.SetActive(false);
            if (_hover != null) { _hover.Highlight(null); _hover = null; }
            DriveChanged?.Invoke(c);
            Sons.Play("pop");
        }

        public void StopDriving()
        {
            var c = Driven;
            if (c == null) return;
            Driven = null;
            Rig.FollowCar(null);
            c.End();
            MarkCars();
            DriveChanged?.Invoke(null);
        }

        /// S'arrête d'abord si besoin, puis ouvre la portière. `halt` serre le frein.
        public async Task LeaveCar(Action halt)
        {
            var c = Driven;
            while (c != null && Driven == c && Mathf.Abs(c.Speed) > 0.6f) { halt(); await Awaitable.NextFrameAsync(); }
            if (c == null || Driven != c) return;
            await c.Last();
            if (c == null || Driven != c) return;
            if ((await Partie.Act("car_exit")).B("ok")) StopDriving();
        }

        /// Rappelle la voiture au garage.
        public async Task<bool> CarHome()
        {
            StopDriving();
            return (await Partie.Act("car_home")).B("ok");
        }

        /// Monte comme passager dans le bus d'une autre personne.
        public async void Board(string pid)
        {
            if (Me == null || Me.State == "bus" || !Cars.TryGetValue(pid, out var c)) return;
            if (c.On && Mathf.Abs(c.Speed) > 0.6f) { Partie.Say(Catalogue.Texts.O("errors").S("bus_moving")); return; }
            var here = c.Here;
            if (Vector2.Distance(Voitures.Door(here), Me.Pos + Vector2.one * 0.5f) < 2.4f && !Me.Walking) { _ = Partie.Act("bus_board", new Obj { ["id"] = pid }); return; }
            bool ok = false;
            if (Voitures.Beside(Grid, here, Vector2Int.RoundToInt(Me.Pos)) is Vector2Int t)
            {
                _pending = ("bus_board", 0, pid);
                ok = (await Partie.Act("run", new Obj { ["x"] = t.x, ["y"] = t.y }, true)).B("ok");
            }
            if (ok) return;
            _pending = null;
            Partie.Say("Impossible d'aller là.", "error");
        }

        void ClickCar(Vehicule c)
        {
            if (c.Mine) GoCar();
            else if (c.M.Kind == "bus") Board(c.Data.S("id"));
            else Partie.Say($"C'est la voiture de {c.Data.S("name")}.");
        }

        // --- Chaque image -----------------------------------------------------------------------------------

        void StepCars()
        {
            if (Driven != null) Me.Follow(Driven.At);
            if ((_carsT -= Time.deltaTime) > 0 || !Cars.Values.Any(c => c.On)) return;
            _carsT = 0.12f;
            MarkCars();
        }

        IEnumerable<Meuble> GarageNear() => Driven != null && GarageArea.Contains(Driven.At) ? Place.Furniture.Values.Where(f => f.Item.StartsWith("garage")) : Enumerable.Empty<Meuble>();

        /// Ce que la caméra traverse : la voiture conduite et le garage quand on y est, ou le bus dont on est passager.
        void IgnoreCars()
        {
            void Skip(Component c) { foreach (var k in c.GetComponentsInChildren<Collider>()) Rig.Ignored.Add(k); }
            if (Driven != null) Skip(Driven);
            foreach (var f in GarageNear()) Skip(f);
            if (Aboard) foreach (var c in Cars.Values) if (c.M.Kind == "bus") Skip(c);
        }
    }
}
