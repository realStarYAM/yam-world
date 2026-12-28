using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Vue isométrique (rotation 360°, zoom, déplacement) ou troisième personne, avec passage fluide.
    /// Les calculs suivent le repère de la v0.5 ; seule la pose finale passe dans celui d'Unity.
    public class CameraYam : MonoBehaviour
    {
        struct Vue { public float Fov, Dist, Pitch; }
        static readonly Vue Iso = new Vue { Fov = 24, Dist = 27, Pitch = 34 }, Near = new Vue { Fov = 52, Dist = 4.6f, Pitch = 16 };
        const float Roomy = 1.2f; // recul en dessous duquel la caméra préfère monter

        public Camera Cam;
        public bool Third { get; private set; }
        public float Yaw = 45;
        public readonly HashSet<Collider> Ignored = new HashSet<Collider>();
        float _yaw = 45, _pitch = 34, _pitchOff, _zoom = 1, _mix, _zoomed = 1, _reach = 99, _lift;
        Vector3 _focus, _pan;
        readonly RaycastHit[] _hits = new RaycastHit[24];

        void Awake()
        {
            Cam = gameObject.AddComponent<Camera>();
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 160;
            Cam.clearFlags = CameraClearFlags.Skybox;
            gameObject.AddComponent<AudioListener>();
            gameObject.tag = "MainCamera";
        }

        public float Distance => Vector3.Distance(Rep.V(transform.position), _focus);

        public void SetThird(bool on)
        {
            Third = on;
            _pan = Vector3.zero;
            _pitchOff = 0;
            _zoom = 1;
        }

        public void Rotate(float deg)
        {
            if (_car != null) _swing = Mathf.Repeat(_swing + deg + 180, 360) - 180;
            else Yaw += deg;
        }

        public void Tilt(float deg) => _pitchOff = Mathf.Clamp(_pitchOff + deg, Third ? -12 : -18, 38);
        public void Zoom(float f) => _zoom = Mathf.Clamp(_zoom / f, 0.38f, Third ? 2 : 1.7f);

        /// Déplace la vue le long du sol, d'après un glissement à l'écran (y vers le bas).
        public void Pan(Vector2 px, float viewHeight)
        {
            float unit = 2 * Distance * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / viewHeight, y = Yaw * Mathf.Deg2Rad;
            float a = -px.x * unit, b = -px.y * unit / Mathf.Sin(_pitch * Mathf.Deg2Rad);
            _pan = Vector3.ClampMagnitude(_pan + new Vector3(Mathf.Cos(y) * a + Mathf.Sin(y) * b, 0, -Mathf.Sin(y) * a + Mathf.Cos(y) * b), 9);
        }

        public void ReleasePan() => _pan = Vector3.zero;

        public void Recenter()
        {
            _pan = Vector3.zero;
            _pitchOff = 0;
            _zoom = 1;
            Yaw = Mathf.Round((Yaw - 45) / 360) * 360 + 45;
        }

        public void Snap(Vector3 target)
        {
            _focus = target;
            _yaw = Yaw;
            _mix = Third ? 1 : 0;
            _zoomed = _zoom;
            Follow(target, 1);
        }

        static float Ease(float speed, float delta) => 1 - Mathf.Exp(-delta * speed);

        public void Follow(Vector3 target, float delta)
        {
            if (_car != null) { Chase(delta); return; }
            float k = Reglages.Calm ? 1 : Ease(7, delta);
            _focus = Vector3.Lerp(_focus, target + _pan + new Vector3(0, 0.55f * _mix, 0), k);
            _yaw = Mathf.Lerp(_yaw, Yaw, k);
            _mix = Mathf.Lerp(_mix, Third ? 1 : 0, Reglages.Calm ? 1 : Ease(5, delta));
            _zoomed = Mathf.Lerp(_zoomed, _zoom, k);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp((Third ? Near.Pitch : Iso.Pitch) + _pitchOff, 5, 80), k);
            Cam.fieldOfView = Mathf.Lerp(Iso.Fov, Near.Fov, _mix);
            // La distance se mélange en logarithme : le passage garde une taille apparente régulière.
            float dist = Mathf.Exp(Mathf.Lerp(Mathf.Log(Iso.Dist), Mathf.Log(Near.Dist), _mix)) * _zoomed;
            _lift = Mathf.Lerp(_lift, Climb(dist), k);
            var dir = Dir(_pitch + _lift);
            var at = _focus + dir * Free(dir, dist, delta);
            at.y = Mathf.Max(at.y, 0.3f);
            // Vue de dessus : le regard part un peu devant le personnage, pour garder la salle visible.
            var look = _focus - Dir(0) * 0.55f * Mathf.SmoothStep(0, 1, _lift / 50);
            transform.SetPositionAndRotation(Rep.V(at), Quaternion.LookRotation(Rep.V(look - at)));
        }

        Vector3 Dir(float pitch)
        {
            float p = Mathf.Min(pitch, 84) * Mathf.Deg2Rad, y = _yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }

        // --- Poursuite d'un véhicule -----------------------------------------------------------------

        const float CarFov = 58, CarPitch = 13;
        static readonly float[] CarViews = { 6.6f, 9, 4.9f, 0 }; // zéro : place du conducteur
        Vehicule _car;
        int _carView;
        float _swing, _rush, _astern; // orbite choisie à la main, élan, marche arrière

        public bool FromSeat => _car != null && CarViews[_carView] <= 0 && _car.M.Seat != null;

        /// Vue suivante. Renvoie son nom.
        public string NextCarView()
        {
            _carView = (_carView + 1) % CarViews.Length;
            if (CarViews[_carView] <= 0 && (_car == null || _car.M.Seat == null)) _carView = 0;
            _reach = 99;
            _pitchOff = _swing = 0;
            return new[] { "Vue normale", "Vue éloignée", "Vue rapprochée", "Vue du conducteur" }[_carView];
        }

        /// Suit un véhicule, ou revient à la vue normale avec null.
        public void FollowCar(Vehicule c)
        {
            _car = c;
            _swing = _pitchOff = _lift = 0;
            _zoom = 1;
            _pan = Vector3.zero;
            _reach = 99;
            if (c == null) Yaw = Third ? _yaw : Mathf.Round((_yaw - 45) / 90) * 90 + 45;
        }

        /// Derrière la voiture. Le retard en virage diminue avec la vitesse, le regard part vers la sortie du virage,
        /// et en marche arrière la caméra se lève et recule pour montrer ce qu'il y a derrière.
        void Chase(float delta)
        {
            bool calm = Reglages.Calm;
            float v = Mathf.Abs(_car.Speed), ahead = (float)_car.Angle * Mathf.Rad2Deg;
            var forward = Rep.V(_car.transform.forward);
            if (v > 2 && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed != true) _swing = Mathf.Lerp(_swing, 0, Ease(1.2f, delta));
            _astern = Mathf.MoveTowards(_astern, _car.Speed < -0.4f || _car.Back && v < 0.4f ? 1 : 0, delta * 1.4f);
            _mix = 1;
            if (FromSeat) { Seat(ahead, delta); return; }
            float k = calm ? 1 : Ease(Mathf.Lerp(4, 7.5f, v / 14), delta);
            float bend = calm ? 0 : _car.Steering * Mathf.Rad2Deg * 0.35f * Mathf.Clamp01(v / 5) * (1 - _astern);
            _yaw += Mathf.DeltaAngle(_yaw, ahead + 180 + _swing + bend) * k;
            Yaw = _yaw;
            _zoomed = Mathf.Lerp(_zoomed, _zoom, Ease(8, delta));
            float back = Mathf.SmoothStep(0, 1, _astern);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(CarPitch + _pitchOff + 15 * back, 4, 60), Ease(5, delta));
            _rush = Mathf.Lerp(_rush, calm ? 0 : Mathf.Clamp01(v / 21), Ease(1.6f, delta));
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, CarFov + 6 * _rush, calm ? 1 : Ease(4, delta));
            // Un bus se suit de plus loin et de plus haut, un fauteuil de plus près.
            float big = Mathf.Clamp(_car.M.Size.z / 4.2f, 0.55f, 2);
            var goal = Rep.V(_car.transform.position) + new Vector3(0, big <= 1 ? 1.15f : 1.9f, 0);
            if (Vector3.Distance(_focus, goal) > 6) _focus = goal;
            float y = Mathf.Lerp(_focus.y, goal.y, Ease(5, delta));
            _focus = Vector3.Lerp(_focus, goal, Ease(22, delta));
            _focus.y = y;
            var dir = Dir(_pitch);
            float far = Mathf.Max(CarViews[_carView], 4.9f) * Mathf.Lerp(1, big, 0.8f);
            var at = _focus + dir * Free(dir, far * _zoomed * (1 + 0.2f * back), delta);
            at.y = Mathf.Max(at.y, 0.35f);
            var look = _focus + forward * (Mathf.Lerp(1.2f + 1.3f * _rush, -1.6f, back) * Mathf.Cos(_swing * Mathf.Deg2Rad));
            transform.SetPositionAndRotation(Rep.V(at), Quaternion.LookRotation(Rep.V(look - at)));
        }

        /// Vue du conducteur, à travers le pare-brise.
        void Seat(float ahead, float delta)
        {
            var c = _car.M.Seat;
            _yaw = Yaw = ahead + 180 + _swing;
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(4 + _pitchOff, -14, 24), Ease(8, delta));
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, 68 / Mathf.Clamp(1 / _zoom, 1, 1.6f), Ease(6, delta));
            _focus = Rep.V(_car.Frame.TransformPoint(Rep.V(c.At.x, Mathf.Min(c.Roof - 0.17f, c.Cushion + 0.78f), c.At.y + 0.12f)));
            transform.SetPositionAndRotation(Rep.V(_focus), Quaternion.LookRotation(Rep.V(-Dir(_pitch))));
        }

        /// Une sphère avance vers la caméra jusqu'au premier obstacle.
        float Cast(Vector3 dir, float dist)
        {
            int n = Physics.SphereCastNonAlloc(Rep.V(_focus), 0.15f, Rep.V(dir), _hits, dist, Couche.Mask(Couche.Solid, Couche.Item, Couche.Ground, Couche.Car));
            float free = dist;
            for (int i = 0; i < n; i++)
                if (!Ignored.Contains(_hits[i].collider) && _hits[i].distance > 0) free = Mathf.Min(free, _hits[i].distance);
            return free;
        }

        /// Dos à un mur, la caméra passe au-dessus de l'épaule au lieu d'entrer dans le mur ou dans le personnage.
        float Climb(float dist)
        {
            if (_mix < 0.5f) return 0;
            float best = 0, room = 0, want = Mathf.Min(dist, Roomy);
            for (float extra = 0; _pitch + extra <= 84; extra += 6)
            {
                float free = Cast(Dir(_pitch + extra), want);
                if (free > room + 0.05f) { room = free; best = extra; }
                if (free >= want - 0.01f) break;
            }
            return best;
        }

        /// Le rapprochement est immédiat, l'éloignement progressif, pour éviter tout à-coup.
        float Free(Vector3 dir, float dist, float delta)
        {
            if (_mix < 0.02f) { _reach = 99; return dist; }
            float free = Mathf.Max(Cast(dir, dist), 0.05f);
            _reach = free < _reach || _reach > 90 ? free : Mathf.Min(Mathf.Lerp(_reach, free, Reglages.Calm ? 1 : Ease(3.5f, delta)), free);
            return Mathf.Lerp(dist, _reach, Mathf.SmoothStep(0, 1, _mix));
        }
    }
}
