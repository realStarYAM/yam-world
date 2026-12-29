using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Aide en cours : l'autre personne, fauteuil poussé ou accompagné, et si l'on est celle qui aide.
    public class Lien
    {
        public string Id;
        public bool Push, Helper;
        public bool Drive; // fauteuil électrique : la personne debout conduit, avec l'accord de l'autre
        public bool Ask; // elle l'a proposé et attend la réponse
        public double Not; // refusé jusqu'à cette heure
        public Obj View => new Obj { ["id"] = Id, ["push"] = Push, ["a"] = Helper, ["drive"] = Drive };
    }

    /// « Aider » : une personne debout pousse un fauteuil manuel ou hybride, ou marche à côté d'un fauteuil électrique. Mêmes règles que aide.js.
    public partial class Monde
    {
        const int HelpFar = 12; // cases au plus entre les deux quand l'aide commence
        /// Propulsion d'un fauteuil : "manual", "electric" ou "hybrid" (manuel avec assistance électrique).
        public static string Power(string chair) => Catalogue.Wear.O(chair)?.S("power") ?? "";
        public static bool Manual(string chair) => Power(chair) == "manual";
        /// Un manuel ou un hybride se pousse ; on marche à côté d'un électrique.
        public static bool Pushable(string chair) => Power(chair) is "manual" or "hybrid";
        static bool InChair(Seance s) => s.Look.S("chair") != "";

        Obj Help(Seance s, string id)
        {
            if (id == s.Pid || !Sessions.TryGetValue(id, out var o) || o.Room != s.Room || Blocked(s.Pid, id)) return Err("bad_request");
            if (s.Profile.I("duos", 2) < 1) return Err("duo_off");
            if (InChair(s) == InChair(o)) return Err("aide_who");
            if (s.Aide?.Id == id) return Ok(); // un double appui sur « Accepter »
            if (s.Aide != null || o.Aide != null) return Err("aide_busy");
            bool Ready(Seance q) => q.State == "" || q.State == "dance";
            if (!Ready(s) || !Ready(o)) return Err("busy");
            bool again = s.Hand == id && s.HandKind == "aide" && Offering(s), both = o.Hand == s.Pid && o.HandKind == "aide" && Offering(o);
            (s.Hand, s.HandKind, s.HandAt) = (id, "aide", Now());
            Seance b = InChair(s) ? s : o, a = b == s ? o : s;
            bool push = Pushable(b.Look.S("chair"));
            if (!both)
            {
                if (!again) Emit(id, "aide_ask", new Obj { ["id"] = s.Pid, ["name"] = s.Name, ["push"] = push, ["helper"] = a == s });
                return Ok();
            }
            s.Hand = o.Hand = "";
            // Le fauteuil attend sur place ; l'autre personne vient se placer derrière lui, ou au plus près.
            Halt(b);
            var grid = Room(s.Room).Grid;
            var from = TileOf(a);
            var taken = Others(a, b);
            var path = Pas.Dirs.Select(d => b.Tile + d).Where(t => grid.Free(t) && !taken.Contains(t)).OrderBy(t => Pas.DirOf(b.Tile - t, -1) == b.Dir ? 0 : 1)
                .Select(t => t == from ? new List<Vector2Int> { from } : grid.Path(from, t)).FirstOrDefault(l => l.Count > 0 && l.Count <= HelpFar);
            if (path == null) return Err("no_path");
            March(a, path);
            a.Aide = new Lien { Id = b.Pid, Push = push, Helper = true };
            b.Aide = new Lien { Id = a.Pid, Push = push };
            Cast(s.Room, "aide", new Obj { ["a"] = a.Pid, ["b"] = b.Pid, ["push"] = push, ["on"] = true }, b.Pid);
            return Ok();
        }

        /// Conduite assistée d'un fauteuil électrique. Seule la personne assise peut l'accorder ; les deux peuvent y mettre fin.
        Obj HelpMode(Seance s, int on)
        {
            if (s.Aide == null || s.Aide.Push || on < 0 || on > 1) return Err("bad_request");
            var o = Sessions[s.Aide.Id];
            Seance a = s.Aide.Helper ? s : o, b = a == s ? o : s;
            if (on == 0)
            {
                if (a.Aide.Drive) Steer(a, b, false);
                else if (s == b && a.Aide.Ask)
                {
                    (a.Aide.Ask, a.Aide.Not) = (false, Now() + 60);
                    Emit(a.Pid, "duo_no", new Obj { ["id"] = b.Pid, ["name"] = b.Name });
                }
                return Ok();
            }
            if (a.Aide.Drive) return Ok();
            if (s == b) { Steer(a, b, true); return Ok(); }
            if (Now() < a.Aide.Not) return Err("duo_closed");
            if (!a.Aide.Ask) { a.Aide.Ask = true; Emit(b.Pid, "aide_mode_ask", new Obj { ["id"] = a.Pid, ["name"] = a.Name }); }
            return Ok();
        }

        /// Le fauteuil s'arrête à la case suivante, puis l'autre personne conduit.
        void Steer(Seance a, Seance b, bool drive)
        {
            a.Aide.Drive = b.Aide.Drive = drive;
            a.Aide.Ask = false;
            int i = b.Path.IndexOf(TileOf(b));
            if (i >= 0 && i < b.Path.Count - 1) Both(a, b, b.Path[i + 1]);
            Cast(a.Room, "aide_mode", new Obj { ["a"] = a.Pid, ["b"] = b.Pid, ["drive"] = drive }, a.Pid);
        }

        /// Cases occupées par les autres, sans compter les deux personnes.
        HashSet<Vector2Int> Others(Seance a, Seance b) { var t = Taken(a); t.IntersectWith(Taken(b)); return t; }

        void Halt(Seance s, bool tell = false)
        {
            bool walking = s.Path.Count > 0 && TileOf(s) != s.Tile;
            Walked(s);
            if (walking) s.Tile = SpareTile(s, TileOf(s));
            s.Path.Clear();
            if (!walking && !tell && s.State == "") return;
            s.State = "";
            Cast(s.Room, "state", Pose(s), s.Pid);
        }

        void March(Seance s, List<Vector2Int> path)
        {
            Walked(s);
            (s.Path, s.Counted, s.T0, s.Speed, s.State, s.Tile) = (path, 0, Now(), Pas.Walk, "", path[path.Count - 1]);
            if (path.Count < 2) return;
            s.Dir = Pas.DirOf(path[path.Count - 1] - path[path.Count - 2], s.Dir);
            Cast(s.Room, "move", new Obj { ["id"] = s.Pid, ["path"] = Tiles(path), ["speed"] = (double)Pas.Walk }, s.Pid);
        }

        /// Les deux avancent ensemble, au pas : l'accompagnateur suit exactement le trajet du fauteuil, une case derrière.
        Obj GoTogether(Seance s, Obj p)
        {
            var o = Sessions[s.Aide.Id];
            Seance a = s.Aide.Helper ? s : o, b = a == s ? o : s;
            if (!s.Aide.Push)
            {
                if (s == a && !s.Aide.Drive) return Err("aide_drive");
                if (s == b && s.Aide.Drive) Steer(a, b, false); // se déplacer soi-même, c'est reprendre le contrôle
            }
            return Both(a, b, new Vector2Int(p.I("x"), p.I("y")));
        }

        Obj Both(Seance a, Seance b, Vector2Int goal)
        {
            var grid = Room(a.Room).Grid;
            if (grid.Solid(goal)) return Err("no_path");
            Vector2Int start = TileOf(b), from = TileOf(a);
            if (goal == start) return Ok();
            var taken = Others(a, b);
            var path = grid.Path(start, goal);
            while (path.Count > 1 && (taken.Contains(path[path.Count - 1]) || path.Count > 2 && taken.Contains(path[path.Count - 2]))) path.RemoveAt(path.Count - 1);
            var lead = from == start ? new List<Vector2Int> { from } : grid.Path(from, start);
            if (path.Count < 2 || lead.Count == 0) return Err("no_path");
            March(b, path);
            March(a, lead.Concat(path.Skip(1).Take(path.Count - 2)).ToList());
            return Ok();
        }

        /// Fin de l'aide : chacun s'arrête sur sa propre case.
        void EndHelp(Seance s)
        {
            if (s.Aide == null) return;
            var o = Sessions[s.Aide.Id];
            Seance a = s.Aide.Helper ? s : o, b = a == s ? o : s;
            a.Aide = b.Aide = null;
            Cast(s.Room, "aide", new Obj { ["a"] = a.Pid, ["b"] = b.Pid, ["push"] = false, ["on"] = false }, s.Pid);
            Halt(b, true);
            Halt(a, true);
        }
    }
}
