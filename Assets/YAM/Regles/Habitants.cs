using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Habitants automatiques du mode hors ligne. Ils passent par Monde.Execute() comme n'importe quel joueur.
    public class Habitants
    {
        public static readonly string[] Names = { "Moussa", "Lila", "Taro", "Inès", "Kofi", "Jade", "Noé", "Safia", "Awa", "Milo" };
        static readonly string[] Homes = { "plaza", "plaza", "plaza", "cafe", "cafe", "cafe", "garden", "garden", "city", "city" };
        const double TalkPause = 20;

        class Vie { public string Pid; public double Wait, Quiet; public int Last = -1, Stops; public string Hand = "", Kind = ""; }

        readonly Monde _m;
        readonly System.Random _rng = new System.Random(20);
        readonly List<Vie> _all = new List<Vie>();

        public Habitants(Monde monde)
        {
            _m = monde;
            for (int i = 0; i < Names.Length; i++)
            {
                var pid = "bot_" + i;
                var p = Profil.Create(pid);
                p["name"] = Names[i];
                var look = Catalogue.RandomLook(_rng, true);
                p["look"] = look;
                if (Names[i] == "Kofi") look.With("chair", "chair_sport").With("chair_color", 1).With("chair_wheels", 1);
                if (Names[i] == "Lila") look.With("chair", "chair_ville").With("chair_color", 8).With("chair_wheels", 3);
                if (Names[i] == "Milo") look.With("chair", "chair_rouge").With("chair_color", 2).With("chair_seat", 11).With("chair_light", 3).With("chair_glow", 0);
                var home = p.O("home");
                home["wall"] = i % Catalogue.Walls.Count;
                home["floor"] = i % Catalogue.Floors.Count;
                foreach (var (item, x, y, rot) in new[] { ("canape", 3, 0, 0), ("table", 4, 2, 0), ("etagere", 6, 0, 0), ("plante", 0, 8, 0), ("fauteuil", 0, 5, 3) })
                    if (Maison.CanPlace(home, item, x, y, rot))
                    {
                        home.L("items").Add(Maison.Item(home.I("next_uid"), item, x, y, rot));
                        home["next_uid"] = home.I("next_uid") + 1;
                    }
                _m.Connect(pid, p);
                _m.Execute(pid, "hello", new Obj());
                if (Homes[i] != "plaza") _m.Execute(pid, "travel", new Obj { ["room"] = Homes[i] });
                _all.Add(new Vie { Pid = pid, Wait = 0.5 + _rng.NextDouble() * 4.5 });
            }
        }

        bool Do(Vie v, string action, Obj p) => _m.Execute(v.Pid, action, p).B("ok");
        bool GoTo(Vie v, string how, Vector2Int t) => Do(v, how, new Obj { ["x"] = t.x, ["y"] = t.y });

        string _world = "fr";

        /// Hors ligne, les habitants suivent la personne d'un monde à l'autre : aucune ville n'est vide.
        void Follow()
        {
            var me = _m.Sessions.Values.FirstOrDefault(s => !s.Bot && s.Name != "");
            var w = me == null ? "" : Catalogue.World(me.Room);
            if (w == "" || w == _world) return;
            _world = w;
            for (int i = 0; i < _all.Count; i++) _m.Move(_all[i].Pid, Catalogue.Local(w, Homes[i]));
        }

        public void Tick(double delta)
        {
            Follow();
            foreach (var v in _all)
            {
                v.Quiet -= delta;
                v.Wait -= delta;
                if (v.Wait > 0) continue;
                v.Wait = 4 + _rng.NextDouble() * 6;
                Act(v);
            }
        }

        /// Un habitant proche répond à un salut : celui qui n'a pas parlé depuis le plus longtemps.
        public void React(string room, string emote)
        {
            if (emote != "wave" && emote != "hello" && emote != "bigwave") return;
            var best = _all.Where(v => _m.Sessions[v.Pid].Room == room).OrderBy(v => v.Quiet).FirstOrDefault();
            if (best == null) return;
            best.Wait = 5;
            Do(best, "emote", new Obj { ["id"] = "wave" });
            Talk(best, 0);
        }

        /// Une phrase au plus toutes les 20 secondes, jamais deux fois la même de suite, ni celle qui vient d'être dite dans la salle.
        void Talk(Vie v, int index)
        {
            if (v.Quiet > 0 || v.Last == index) return;
            var log = _m.Room(_m.Sessions[v.Pid].Room).Log;
            if (log.Count > 0 && log[log.Count - 1].S("text") == Catalogue.Quick[index]) return;
            if (!Do(v, "quick", new Obj { ["index"] = index })) return;
            v.Last = index;
            v.Quiet = TalkPause;
        }

        /// Destination à l'écart des autres. En ville, des promenades de quartier plutôt que des traversées complètes.
        Vector2Int RoomyTile(Seance s)
        {
            bool city = Catalogue.Base(s.Room) == "city";
            var t = _m.RandomFreeTile(s.Room);
            for (int i = 0; i < (city ? 24 : 8); i++)
            {
                bool near = _m.Room(s.Room).Members.Any(o => o != s.Pid && (_m.Sessions[o].Tile - t).magnitude < 1.6f);
                if (!near && (!city || (t - s.Tile).magnitude < 14)) break;
                t = _m.RandomFreeTile(s.Room);
            }
            return t;
        }

        /// Un habitant de la ville prend le bus quand il s'arrête près de lui, puis descend quelques arrêts plus loin.
        bool ByBus(Vie v, Seance s)
        {
            if (s.State == "bus")
            {
                v.Stops++;
                v.Wait = 4;
                if (v.Stops > 5 && _m.Sessions[s.Bus].Car.B("door"))
                {
                    Do(v, "bus_leave", new Obj());
                    v.Stops = -6; // il laisse passer quelques bus
                }
                return true;
            }
            v.Stops = Math.Min(v.Stops + 1, 0);
            if (Catalogue.Base(s.Room) != "city" || v.Stops < 0) return false;
            foreach (var other in _m.Room(s.Room).Members.ToList())
            {
                var o = _m.Sessions[other];
                if (Voitures.Kind(o.CarId) != "bus" || !o.Car.B("door") || (Voitures.Door(o.Car) - s.Tile).magnitude > 16) continue;
                if (Do(v, "bus_board", new Obj { ["id"] = other })) { v.Wait = 5; return true; }
                var t = Voitures.Beside(_m.Room(s.Room).Grid, o.Car, s.Tile);
                if (t != null && GoTo(v, "run", t.Value)) { v.Wait = 1; return true; }
            }
            return false;
        }

        void Act(Vie v)
        {
            var s = _m.Sessions[v.Pid];
            if (s.State == "bus") { ByBus(v, s); return; }
            if (s.Aide != null)
            {
                // Un habitant accepte qu'on conduise son fauteuil électrique ; quand c'est à lui de conduire, il se promène.
                v.Wait = 2;
                if (s.Aide.Push) return;
                if (!s.Aide.Helper && _m.Sessions[s.Aide.Id].Aide?.Ask == true) Do(v, "aide_mode", new Obj { ["on"] = 1 });
                else if (s.Aide.Helper == s.Aide.Drive && _m.TileOf(s) == s.Tile && _rng.NextDouble() < 0.4) GoTo(v, "move", RoomyTile(s));
                return;
            }
            if (v.Kind == "aide" && v.Hand != "")
            {
                if (_m.TileOf(s) == s.Tile && (Do(v, "aide", new Obj { ["id"] = v.Hand }) || ++v.Stops > 20)) (v.Hand, v.Stops) = ("", 0);
                v.Wait = 0.7;
                return;
            }
            if (v.Hand != "")
            {
                // On attend la personne qui tend la main, puis on la lui serre.
                if (_m.Sessions.TryGetValue(v.Hand, out var h) && h.Room == s.Room && _m.TileOf(s) == s.Tile && _m.TileOf(h) == h.Tile && Do(v, "duo", new Obj { ["id"] = v.Hand, ["kind"] = v.Kind }) && !_m.Offering(s)) { v.Hand = ""; v.Wait = 7; return; }
                if (++v.Stops > 20) (v.Hand, v.Stops) = ("", 0);
                v.Wait = 0.7;
                return;
            }
            // On finit sa marche avant de faire autre chose.
            if (_m.TileOf(s) != s.Tile) { v.Wait = 0.6; return; }
            if (ByBus(v, s)) return;
            double roll = _rng.NextDouble();
            if (roll < 0.5) GoTo(v, _rng.NextDouble() < 0.25 ? "run" : "move", RoomyTile(s));
            else if (roll < 0.68) Talk(v, _rng.Next(Catalogue.Quick.Count));
            else if (roll < 0.85 || Catalogue.Base(s.Room) != "cafe") Do(v, "emote", new Obj { ["id"] = Any(k => !k.StartsWith("dance_")) });
            else Do(v, "emote", new Obj { ["id"] = Any(k => k.StartsWith("dance")) });
        }

        string Any(Func<string, bool> ok)
        {
            var l = Catalogue.Emotes.Keys.Where(ok).ToList();
            return l[_rng.Next(l.Count)];
        }

        /// Un habitant reste sur place pendant quelques secondes.
        public void Hold(string pid, double seconds) { foreach (var v in _all) if (v.Pid == pid) v.Wait = Math.Max(v.Wait, seconds); }

        /// Un joueur tend la main à un habitant : il s'arrête et l'attend.
        public void Offered(string pid, string from, string kind = "main")
        {
            var v = _all.FirstOrDefault(o => o.Pid == pid);
            if (v == null || v.Hand == from && v.Kind == kind) return;
            (v.Hand, v.Kind, v.Stops, v.Wait) = (from, kind, 0, 0.7);
        }
    }
}
