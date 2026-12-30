using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// « Aider » : la personne debout pousse le fauteuil manuel, ou marche à côté du fauteuil électrique.
    /// Le fauteuil suit le trajet donné par l'autorité et place l'accompagnateur : ils ne peuvent ni se séparer ni se chevaucher.
    public partial class Personne
    {
        const float Beside = 0.95f, After = 1.2f; // à côté, ou derrière quand le passage est étroit

        public Personne Mate { get; private set; }
        public bool Helper { get; private set; } // debout, qui accompagne
        public bool Pushes { get; private set; } // fauteuil manuel poussé
        public bool Drives { get; private set; } // fauteuil électrique conduit par l'accompagnateur
        bool _rear; // l'accompagnateur tient les poignées arrière
        public bool Joined { get; private set; } // l'accompagnateur est arrivé près du fauteuil
        Vector2 _spot; // case où l'autorité attend l'accompagnateur
        float _angle, _far; // place de l'accompagnateur autour du fauteuil : direction, en degrés, et distance
        float _pace;

        public static void Pair(Personne helper, Personne seated, bool push, bool drive = false)
        {
            helper.Part();
            seated.Part();
            (helper.Mate, helper.Helper, helper.Pushes) = (seated, true, push);
            (seated.Mate, seated.Helper, seated.Pushes) = (helper, false, push);
            helper.Steer(drive);
            helper._spot = helper._walker.Walking ? helper._walker.Goal : helper.Pos;
        }

        /// Qui conduit le fauteuil électrique : la personne assise, ou l'autre avec son accord.
        public void Steer(bool drive)
        {
            if (Mate == null) return;
            Drives = Mate.Drives = drive;
            var seated = Helper ? Mate : this;
            seated.Avatar.Guided = drive;
        }

        /// Fin de l'aide : chacun reprend sa marche.
        public void Part()
        {
            if (Mate == null) return;
            var other = Mate;
            Free();
            if (other != null) other.Free();
        }

        void Free()
        {
            Mate = null;
            Joined = Pushes = Helper = Drives = _rear = false;
            if (Avatar == null) return;
            Avatar.ClearHandles();
            Avatar.Travel = null;
            Avatar.Towed = Avatar.Guided = false;
            if (Avatar.Chair != null) Avatar.Chair.Towed = false;
            if (!_walker.Walking) Avatar.Speed = 0;
        }

        /// Trajet reçu pendant l'aide. Une fois rejoint, l'accompagnateur n'a plus de trajet à lui.
        bool Follows(List<Vector2Int> path)
        {
            if (Mate == null || !Helper) return false;
            _spot = path[path.Count - 1];
            if (!Joined && !Mate._walker.Walking) return false;
            if (!Joined) Join();
            return true;
        }

        /// Appelé sur la personne qui aide.
        void Join()
        {
            _walker.Stop();
            _glide = null;
            _leaving = false;
            _then = null;
            Avatar.Seat = null;
            State = Avatar.Pose = "";
            Joined = Mate.Joined = true;
            var d = Pos - Mate.Pos;
            if (d.sqrMagnitude < 0.01f) d = -Bearing(Mate.Avatar.Yaw);
            (Mate._angle, Mate._far) = (Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, d.magnitude);
            // Accompagné : l'angle est compté depuis l'avant du fauteuil, entre 0 et 360.
            Mate._head = Mate.Avatar.Yaw;
            Mate._last = Mate.Pos;
            if (!Pushes) Mate._angle = Mathf.Repeat(Mate._angle - Mate.Avatar.Yaw, 360);
        }

        static Vector2 Bearing(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

        /// Le fauteuil poussé pivote sur place avant un demi-tour, pour que l'accompagnateur reste derrière.
        bool Turning()
        {
            if (!Joined || Helper || !Pushes && !_rear || _walker.Route.Count == 0) return false;
            var d = _walker.Route[0] - Pos;
            return d.magnitude > 0.05f && Mathf.Abs(Mathf.DeltaAngle(_angle + 180, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg)) > 55;
        }

        bool Blocked(Vector2 at)
        {
            foreach (var r in View.Walls) if (at.x > r.xMin - 0.14f && at.x < r.xMax + 0.14f && at.y > r.yMin - 0.14f && at.y < r.yMax + 0.14f) return true;
            var n = View.Grid.Size;
            if (at.x < -0.4f || at.y < -0.4f || at.x > n.x - 0.6f || at.y > n.y - 0.6f) return true;
            foreach (var o in View.People.Values) if (o != this && o != Mate && o.State != "drive" && o.State != "bus" && Vector2.Distance(o.Shown, at) < 0.42f) return true;
            return false;
        }

        /// À chaque image, côté fauteuil : cap des deux, place et allure de l'accompagnateur.
        void Tow()
        {
            float delta = Mathf.Min(Time.deltaTime, 0.05f);
            if (!Joined)
            {
                if (Mate._walker.Walking || Mate._glide != null) return;
                Mate.Join();
            }
            bool going = _walker.Walking, rear = Drives && Avatar.Chair.Rear;
            float gap = Mate.Avatar.PushGap(Avatar.Chair);
            if (!Pushes && !_rear && rear && Mathf.Abs(_angle - 180) < 4 && Mathf.Abs(_far - gap) < 0.04f) (_rear, _angle) = (true, _head + _angle);
            else if (_rear && !rear)
            {
                (_rear, _head) = (false, Avatar.Yaw);
                _angle = Mathf.Repeat(_angle - _head, 360);
                Mate.Avatar.ClearHandles();
            }
            var route = _walker.Route;
            float want = Pushes || _rear ? Avatar.Yaw : _head;
            if (going && route.Count > 0)
            {
                var d = Vector2.Distance(route[0], Pos) > 0.05f ? route[0] - Pos : _walker.Heading;
                want = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            }
            Vector2 was = Mate.Pos, at;
            if (Pushes || _rear)
            {
                _far = Mathf.MoveTowards(_far, gap, delta * (going ? 4 : 1.5f));
                float next = going ? Mathf.MoveTowardsAngle(_angle, want + 180, delta * 210) : _angle;
                // Coincés au moment de pivoter : après un court instant, on passe quand même plutôt que de rester bloqués.
                bool pivot = Turning();
                if (!pivot) _wedged = 0;
                else if (_wedged >= 0.4f || Mathf.Abs(Mathf.DeltaAngle(_angle, _lastAngle)) < 0.05f) _wedged += delta;
                _lastAngle = _angle;
                if (_wedged < 0.4f && Blocked(Pos + Bearing(next) * _far))
                {
                    // Passage étroit : l'accompagnateur reste dans l'axe du trajet déjà parcouru.
                    var d = was - Pos;
                    next = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                    if (Blocked(Pos + Bearing(next) * _far) && going) next = Mathf.MoveTowardsAngle(_angle, want + 180, delta * 210);
                }
                _angle = next;
                at = Pos + Bearing(_angle) * _far;
                Avatar.Face(Mathf.MoveTowardsAngle(Avatar.Yaw, _angle + 180, delta * 280), true);
                Mate.Avatar.Face(_angle + 180, true);
                bool ready = Mathf.Abs(Mathf.DeltaAngle(Avatar.Yaw, _angle + 180)) < 14 && Mathf.Abs(_far - gap) < 0.08f;
                var h = Avatar.Chair.Handles;
                Mate.Avatar.Flat = Avatar.Chair.Flat;
                if (ready) Mate.Avatar.SetHandles(Avatar.Chair.Root.transform, h);
                else Mate.Avatar.ClearHandles();
            }
            else
            {
                _head = Mathf.MoveTowardsAngle(_head, want, delta * 170);
                Avatar.Face(_head, true);
                // Du côté où l'on est déjà ; de l'autre, puis derrière, si la place manque.
                float side = _angle < 180 ? 90 : 270, goal = 180;
                foreach (float a in new[] { side, 360 - side }) if (!Blocked(Pos + Bearing(_head + a) * Beside)) { goal = a; break; }
                // Pour conduire, on passe derrière le fauteuil, sans le frôler, puis on prend les poignées.
                if (rear && !Blocked(Pos + Bearing(_head + 180) * After)) goal = 180;
                if (_far > 0.85f) _angle = Mathf.MoveTowards(_angle, goal, delta * 110);
                _far = Mathf.MoveTowards(_far, rear && Mathf.Abs(_angle - 180) < 4 ? gap : Mathf.Abs(_angle - 180) < 45 ? After : Beside, delta * (going ? 3 : 1.2f));
                at = Pos + Bearing(_head + _angle) * _far;
                Mate.Avatar.Face(_head);
            }
            var c = Avatar.Chair;
            if (c != null) c.Towed = Pushes;
            Avatar.Towed = Pushes;
            Avatar.Travel = Vector2.Distance(Pos, _last);
            _last = Pos;
            Mate.Carried(at, delta);
        }

        float _wedged, _lastAngle;
        public string Stuck => $"pivot {Turning()} {_wedged:0.0}, angle {_angle:0}, route {_walker.Route.Count} vers {(_walker.Route.Count > 0 ? _walker.Route[0] : Pos)}, marche {_walker.Walking}, joint {Joined}, allure {_pace:0.0}, retenu {Avatar.Held}";
        Vector2 _last;
        float _head; // cap du fauteuil accompagné

        void Carried(Vector2 at, float delta)
        {
            float v = Vector2.Distance(at, Pos) / Mathf.Max(delta, 0.001f);
            _pace = Mathf.Lerp(_pace, v, 1 - Mathf.Exp(-delta * 14));
            Avatar.Speed = _pace > 0.35f ? 1 : 0;
            Avatar.Held = false;
            _walker.Pos = Pos = at;
            transform.localPosition = Rep.Tile(at);
        }
    }
}
