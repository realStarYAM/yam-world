using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Une personne dans le monde. L'autorité décide du but ; Marcheur parcourt le trajet en continu.
    public class Personne : MonoBehaviour
    {
        const float Glide = 0.45f; // durée pour s'asseoir

        public event Action Arrived;
        public string Pid, Name, State = "";
        public bool IsMe, Bot;
        public Obj Look;
        public Vector2 Pos; // en cases
        public Transform Body { get; private set; }
        public IReadOnlyList<Vector2> Route => _walker.Route;
        public float Tall { get; private set; } = 1.62f;
        public Avatar3D Avatar { get; private set; }
        /// Place d'un os du corps, dans les axes de la v0.5 et le repère du monde.
        public Vector3 HeadAt => Avatar.Body?.Bone("Head") is Transform t ? Rep.V(t.position) : Rep.V(transform.position) + Vector3.up * Tall * 0.85f;
        public MondeVue View;
        /// Membre YVIP, couleur de ses bulles, et Yamou qui l'accompagne pendant une promenade.
        public bool Vip => Role != "normal";
        public string Role { get; private set; } = "normal";
        public string Bubble { get; private set; } = "";
        public Yamou Pet { get; private set; }

        public void Mark(string role, string bubble, bool pet)
        {
            (Role, Bubble) = (role == "admin" || role == "yvip" ? role : "normal", bubble);
            Lead(pet);
        }

        public void Lead(bool pet)
        {
            if (pet == (Pet != null)) return;
            if (pet) Pet = Yamou.With(this);
            else { Destroy(Pet.gameObject); Pet = null; }
        }

        void OnDestroy() { if (Pet != null) Destroy(Pet.gameObject); }

        readonly Marcheur _walker = new Marcheur();
        bool _leaving; // quitte un siège
        Obj _then; // pose à prendre une fois arrivé
        Meuble _thenSeat;
        (Vector3 from, Vector3 to, float t, string pose)? _glide;
        CapsuleCollider _shell;
        string _own = "";

        public void Setup(Obj view, bool me, Meuble seat)
        {
            Pid = view.S("id");
            Name = view.S("name");
            IsMe = me;
            Bot = view.B("bot");
            Look = view.O("look");
            gameObject.name = Name;
            Body = new GameObject("Corps").transform;
            Body.SetParent(transform, false);
            _shell = gameObject.AddComponent<CapsuleCollider>();
            _shell.radius = 0.27f;
            gameObject.layer = Body.gameObject.layer = Couche.Person;
            Avatar = Body.gameObject.AddComponent<Avatar3D>();
            Avatar.Thrifty = !me;
            Avatar.Refused += t => Partie.Say(t, "error");
            if (me) { Mine(); Mark(Roles.Mine, Yvip.Bubble, Yvip.Pet); }
            else Mark(view.S("role"), view.S("bubble"), view.B("pet"));
            Avatar.SetLook(Look);
            Apply(view, seat);
            var path = Tiles(view.L("path"));
            if (path.Count > 1) Walk(path, (float)view.F("speed", Pas.Walk));
        }

        /// Notre avatar : celui du jeu avec ses retouches, ou un modèle importé qui ne quitte pas l'appareil.
        public async void Mine()
        {
            var path = Reglages.S("model");
            if (path != "" && !Modele.Exists(path)) path = "";
            Avatar.SetStyle(Penderie.LoadStyle(path));
            if (path == _own) return;
            _own = path;
            var bad = await Avatar.Use(path);
            if (bad == "")
            {
                if (VroidHub.Is(path)) Jeu.Ecran?.ShowPortrait();
                return;
            }
            Partie.Say(bad, "error");
            // VRoid Hub peut être injoignable un moment : le choix est gardé, l'avatar YAM prend le relais.
            if (VroidHub.Is(path)) { if (_own == path) { _own = ""; await Avatar.Use(""); } }
            else Reglages.Put("model", "");
        }

        public void Dress(Obj look)
        {
            Look = look;
            Avatar.SetLook(look);
        }

        public void Emote(string id)
        {
            if (State == "dance") State = Avatar.Pose = "";
            Avatar.Play(id);
        }

        Personne _friend;
        float _near;
        Vector3 _toward;

        /// Se tourne vers l'autre personne et lui serre la main.
        public void Shake(Personne other, string id)
        {
            State = Avatar.Pose = "";
            _friend = other;
            var d = other.Pos - Pos;
            // En fauteuil, un peu de biais : les repose-pieds passent côte à côte.
            Avatar.Face(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + (Avatar.Rolling || other.Avatar.Rolling ? 38 : 0));
            Avatar.Play(id);
        }

        /// Point entre les deux personnes, à hauteur de main.
        Vector3? Between()
        {
            if (_friend == null || !Avatar.Emote.StartsWith("shake") || !_friend.Avatar.Emote.StartsWith("shake")) return null;
            Vector3 a = transform.position, b = _friend.transform.position;
            if ((a - b).magnitude > 1.35f) return null;
            return (a + b) * 0.5f + Vector3.up * (Avatar.BodyHeight + _friend.Avatar.BodyHeight) * 0.295f;
        }

        /// Paroles : les lèvres bougent le temps de les lire.
        public void Say(string text) => Avatar.Talk(0.6f + text.Length * 0.06f);

        public static List<Vector2Int> Tiles(List<object> l) => (l ?? new List<object>()).Cast<List<object>>().Select(Catalogue.V2).ToList();
        public bool Walking => _walker.Walking;
        public Vector2 Heading => _walker.Heading;
        public Vector2 Goal => _walker.Goal;
        public bool Settling => _glide != null || _leaving;
        /// Où l'on est vraiment à l'écran, glissement vers un siège compris.
        public Vector2 Shown => _glide == null ? Pos : Rep.Grid(transform.localPosition);

        // --- À bord d'un véhicule -------------------------------------------------------------------

        const float Native = 0.38f; // hauteur d'assise de la pose « assis »
        public bool Riding { get; private set; }

        /// Le corps suit la voiture, même quand il n'est pas montré.
        public void Follow(Vector2 at)
        {
            Pos = _walker.Pos = at - Vector2.one * 0.5f;
            if (!Riding) transform.localPosition = Rep.Tile(Pos);
        }

        void Seat(Transform frame, Vector3 root, float k, Assise seat, string pose)
        {
            Riding = true;
            Body.gameObject.SetActive(true);
            Body.localScale = Vector3.one * k;
            Body.localPosition = Vector3.zero;
            _near = 0;
            Avatar.Seat = seat;
            if (Avatar.Pose != pose) Avatar.Pose = pose;
            Avatar.Face(0, true);
            transform.SetPositionAndRotation(frame.TransformPoint(Rep.V(root)), frame.rotation);
        }

        /// Au volant, à chaque image : sur le siège, ou dans son fauteuil si la voiture a un plancher pour cela.
        public void Ride(ModeleAuto m, Transform frame, float turn)
        {
            var c = m.Seat;
            if (c == null) return; // véhicule ajouté, habitacle inconnu
            bool rolling = Look.S("chair") != "" && c.Chair;
            // La personne est réduite juste ce qu'il faut pour garder la tête sous le toit.
            if (Avatar.Stowed == rolling) Avatar.Stowed = !rolling;
            float top = Height(rolling);
            float k = Mathf.Clamp(rolling ? (c.Roof - 0.03f - c.Floor) / (top + 0.03f) : (c.Roof - 0.03f - c.Cushion) / (top - Native), 0.5f, 1);
            var root = new Vector3(c.At.x, rolling ? c.Floor : c.Cushion - Native * k, c.At.y);
            var s = new Assise { Top = Native, Front = c.Front / k, Back = (m.Kind == "bike" || m.Kind == "chair" ? c.Back : -0.2f) / k, Floor = (c.Floor - root.y) / k, Ride = c.Ride };
            if (c.Helm is Vector3 h) (s.Hold, s.HoldR, s.Turn, s.Bar) = ((h - root) / k, c.HelmR / k, turn, m.Kind == "bike" || m.Kind == "chair");
            if (c.Stick is Vector3 q) s.Stick = (q - root) / k;
            if (c.Foot is Vector3 f) s.Foot = new Vector3(f.x, f.y - root.y, f.z - root.z) / k;
            Seat(frame, root, k, s, "drive");
        }

        /// Sommet de la tête, assis. Certains fauteuils ont une assise plus haute que les sièges.
        float Height(bool rolling) => (rolling && Avatar.Rolling ? Avatar.Chair.Seat.Top : Native) + Avatar.FullHeight * 0.57f;

        /// Passager du bus : sur un siège, ou dans son propre fauteuil sur une place réservée.
        public void TakePlace((Vector3 at, bool chair) p, Transform frame)
        {
            bool rolling = Look.S("chair") != "" && p.chair;
            if (Avatar.Stowed == rolling) Avatar.Stowed = !rolling;
            float top = Height(rolling);
            float k = Mathf.Clamp(rolling ? (2.02f - p.at.y) / top : (2 - p.at.y) / (top - Native), 0.5f, 1);
            Seat(frame, rolling ? p.at : p.at - Vector3.up * Native * k, k, rolling ? null : new Assise { Top = Native, Front = 0.2f, Back = -0.2f, Floor = Native - 0.42f / k }, rolling ? "" : "sit");
        }

        void Release()
        {
            if (!Riding) return;
            Riding = false;
            Avatar.Stowed = false;
            Body.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }

        float _safe, _bubble;
        MeshRenderer _dome;

        /// Bulle de protection, quand un véhicule s'arrête devant cette personne.
        public void Shield() => _safe = 1.4f;

        void ShowShield()
        {
            _safe -= Time.deltaTime;
            if (_safe <= 0 && _dome == null) return;
            if (_dome == null)
            {
                _dome = Formes.Ball(transform, new Vector3(0.85f, 1.05f, 0.85f), "cloth", Color.white);
                _dome.name = "Bulle";
                _dome.sharedMaterial = Materiaux.Veil(Color.clear);
                _dome.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _dome.transform.localPosition = Vector3.up * 0.95f;
            }
            _bubble = Mathf.MoveTowards(_bubble, _safe > 0 ? 0.26f : 0, Time.deltaTime * 0.8f);
            _dome.sharedMaterial.SetColor("_Color", new Color(0.45f, 0.85f, 1, _bubble));
            if (_safe > 0 || _bubble > 0) return;
            Destroy(_dome.sharedMaterial);
            Destroy(_dome.gameObject);
            _dome = null;
        }

        /// Pose reçue pendant la partie : on s'y rend en marchant ou en glissant, sans saut.
        public void Settle(Obj p, Meuble seat)
        {
            bool Ride(string s) => s == "drive" || s == "bus";
            var to = new Vector2(p.I("x"), p.I("y"));
            var state = p.S("state");
            if (Ride(state) || Ride(State) || p.B("jump") || Vector2.Distance(Pos, to) < 0.02f && _glide == null && transform.localPosition.y < 0.01f && state != "sit")
            {
                Apply(p, seat);
                return;
            }
            if (state == "sit" && seat != null && Vector2.Distance(Pos, to) < 1.7f)
            {
                var from = transform.localPosition;
                Apply(p, seat);
                Avatar.Pose = "";
                _glide = (from, transform.localPosition, 0, State);
                transform.localPosition = from;
                return;
            }
            Go(new List<Vector2Int> { Vector2Int.RoundToInt(Pos), Vector2Int.RoundToInt(to) }, Pas.Walk);
            _then = p;
            _thenSeat = seat;
        }

        void Apply(Obj p, Meuble seat)
        {
            _walker.Stop();
            _then = null;
            _glide = null;
            _leaving = false;
            Release();
            Avatar.Speed = 0;
            Avatar.Held = false;
            Avatar.Seat = null;
            State = p.S("state");
            Avatar.Dance = p.S("dance");
            Avatar.Pose = State == "drive" || State == "bus" ? "" : State;
            Body.gameObject.SetActive(State != "drive" && State != "bus");
            GetComponent<Collider>().enabled = Body.gameObject.activeSelf;
            _walker.Pos = Pos = new Vector2(p.I("x"), p.I("y"));
            var d = Pas.Dirs[Mathf.Clamp(p.I("dir"), 0, 3)];
            Face(d);
            var at = Rep.Tile(Pos);
            if (State == "sit" && seat != null)
            {
                // Le bassin se pose sur l'assise, un peu en avant du dossier.
                var s = Meuble.Seat(seat.Item);
                float ahead = Mathf.Clamp(s.front - 0.2f, 0.02f, 0.2f);
                at += Rep.V(d.x, 0, d.y) * ahead;
                at.y = s.top - 0.38f;
                // L'avatar reçoit l'assise dans son propre repère et y adapte bassin, jambes et bras.
                Avatar.Seat = new Assise { Front = s.front - ahead, Back = s.back - ahead, Floor = -at.y };
            }
            transform.localPosition = at;
        }

        void Face(Vector2 d) => Avatar.Face(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);

        public void Walk(List<Vector2Int> path, float speed)
        {
            _then = null;
            Go(path, speed);
        }

        void Go(List<Vector2Int> path, float speed)
        {
            if (Avatar.Emote.StartsWith("shake")) Avatar.StopEmote();
            _leaving = State == "sit" || _glide != null;
            _glide = null;
            State = Avatar.Pose = "";
            Avatar.Seat = null;
            Avatar.Speed = speed > Pas.Walk + 0.5f ? 2 : 1;
            _walker.Pos = Pos = Rep.Grid(transform.localPosition);
            _walker.Start(Marcheur.ByTiles(View.Grid, Pos, path, View.Walls), Mathf.Max(Approche.Length(path) / speed, 0.05f), speed);
        }

        void Update()
        {
            ShowShield();
            Avatar.Meet = Between();
            // Un petit pas l'un vers l'autre, pour que les mains se touchent quelle que soit la taille des bras.
            float step = Avatar.Meet != null ? 0.11f : 0;
            if (_near > 0 || step > 0)
            {
                _near = Mathf.MoveTowards(_near, step, Time.deltaTime * 0.16f);
                if (_friend != null) _toward = (_friend.transform.position - transform.position).normalized;
                Body.localPosition = transform.InverseTransformVector(new Vector3(_toward.x, 0, _toward.z)) * _near;
            }
            if (_glide != null) Slide();
            else if (_walker.Walking) Step();
            float h = Mathf.Max(Avatar.BodyHeight, 0.7f);
            if (Mathf.Approximately(h, Tall) && _shell.height > 0.1f) return;
            Tall = h;
            _shell.height = Mathf.Max(h, 0.56f);
            _shell.center = Vector3.up * (_shell.height * 0.5f - transform.localPosition.y);
        }

        void Step()
        {
            bool done = _walker.Step(Time.deltaTime, View.Crowd(this), View.Walls);
            Pos = _walker.Pos;
            transform.localPosition = Rep.Tile(Pos, Mathf.MoveTowards(transform.localPosition.y, 0, Time.deltaTime * 1.5f));
            if (_leaving && !View.Walls.Any(r => r.Contains(Pos))) _leaving = false;
            if (_walker.Heading != Vector2.zero) Face(_walker.Heading);
            Avatar.Held = _walker.Stuck > 0.25f;
            if (_walker.Stuck > 0.8f && !_leaving && !done)
                _walker.Reroute(Marcheur.ByTiles(View.Grid, Pos, new List<Vector2Int> { Vector2Int.RoundToInt(_walker.Goal) }, View.Walls));
            if (!done) return;
            transform.localPosition = Rep.Tile(Pos);
            Avatar.Speed = 0;
            Avatar.Held = false;
            Avatar.Pose = State;
            if (_then != null) Settle(_then, _thenSeat);
            Arrived?.Invoke();
        }

        void Slide()
        {
            var g = _glide.Value;
            g.t = Mathf.Min(g.t + Mathf.Min(Time.deltaTime, Marcheur.SlowFrame) / Glide, 1);
            transform.localPosition = Vector3.Lerp(g.from, g.to, Mathf.SmoothStep(0, 1, g.t));
            if (g.t > 0.35f) Avatar.Pose = g.pose;
            _glide = g.t >= 1 ? null : ((Vector3, Vector3, float, string)?)g;
        }
    }
}
