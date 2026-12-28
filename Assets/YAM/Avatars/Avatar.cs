using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Personnage 3D : avatar VRM habillé, animations, expressions et fauteuil roulant.
    public class Avatar3D : MonoBehaviour
    {
        const float Usual = 3; // durée d'une expression
        float Seconds => Gestes.Length(Emote) is float l && l > 0 ? l : Usual;

        public event Action Dressed;
        public event Action<string> Refused; // une retouche ne convient pas à cet avatar

        public Obj Look { get; private set; }
        public Obj Style { get; private set; } // retouches de cet appareil, null pour les autres joueurs
        public Corps Body { get; private set; }
        public Fauteuil Chair { get; private set; }
        public string Emote { get; private set; } = "";
        public string OwnFile { get; private set; } = ""; // avatar importé, "" pour l'avatar du jeu
        public string Preview = ""; // expression imposée par le Studio
        public string Pose = "", Dance = "";
        public Vector3? Meet; // point du monde où se rejoignent deux mains
        public float Speed; // 0 arrêt, 1 marche, 2 course
        public bool Held; // attend que le passage se libère
        public float Yaw; // cap voulu, en degrés, dans nos axes
        public Assise Seat; // siège du monde ou du véhicule
        public Vector3? GazeAt; // point regardé, dans nos axes

        readonly Mouvement _move = new Mouvement();
        readonly List<Transform> _icons = new List<Transform>();
        Transform _rig;
        string _built = "", _fit = "", _asked = "";
        float _emoteT, _yaw, _spin, _t;
        bool _stowed, _gone;

        void Awake()
        {
            _rig = new GameObject("Repère").transform;
            _rig.SetParent(transform, false);
            _t = UnityEngine.Random.value * 5;
        }

        void OnDestroy()
        {
            _gone = true;
            Body?.Free();
        }

        // --- Apparence -----------------------------------------------------------------------------

        public void SetLook(Obj look)
        {
            var id = Json.Write(look);
            if (id == _built) return;
            _built = id;
            Look = look.Copy();
            if (OwnFile == "") Dress();
            Chair?.Free();
            Chair = look.S("chair") == "" ? null : new Fauteuil(look, _rig);
            if (Chair != null) Chair.Root.SetActive(!_stowed);
        }

        /// Fauteuil rangé dans la voiture, quand on conduit depuis le siège.
        public bool Stowed
        {
            get => _stowed;
            set { _stowed = value; if (Chair != null) Chair.Root.SetActive(!value); }
        }

        /// Applique les retouches de cet appareil.
        public void SetStyle(Obj style)
        {
            Style = style?.Copy();
            if (Look == null) return;
            if (OwnFile == "") Dress();
            else TouchUp();
        }

        /// L'avatar est-il habillé comme demandé ?
        public bool Ready => Body != null && _fit == _asked;

        /// Demande la tenue au tailleur. L'apparence précédente reste affichée en attendant.
        async void Dress()
        {
            var shown = Penderie.Mix(Look, Style, false);
            var path = Tenues.BaseFile(shown);
            var wanted = Tenues.Pieces(shown);
            var k = _asked = Tailleur.Key(path, wanted);
            if (k == _fit && Body != null)
            {
                Tenues.Paint(Body, shown, Style);
                Dressed?.Invoke();
                return;
            }
            var outfit = await Tailleur.Make(path, wanted);
            var m = await Modele.Load(path);
            if (_gone || k != _asked || OwnFile != "" || k == _fit && Body != null) return;
            if (outfit.Error != "") { Debug.LogWarning(outfit.Error); return; }
            await Corps.Prepare(m, outfit, Tenues.Replaced);
            if (_gone || k != _asked || OwnFile != "" || k == _fit && Body != null) return;
            var b = new Corps(m, _rig, outfit, Tenues.Replaced);
            Tenues.Paint(b, Penderie.Mix(Look, Style, false), Style);
            Swap(b, k);
        }

        void Swap(Corps b, string key)
        {
            if (Body != null)
            {
                b.Follow(Body);
                Body.Free();
            }
            Body = b;
            _fit = key;
            foreach (var r in b.Root.GetComponentsInChildren<Renderer>()) r.gameObject.layer = gameObject.layer;
            Dressed?.Invoke();
        }

        string _wanted = "";

        /// Porte un avatar importé, modèle GLB, glTF ou VRM piloté par les mêmes animations. Renvoie "" ou un message.
        public async Task<string> Use(string path)
        {
            _wanted = path;
            if (path == "")
            {
                if (OwnFile == "") return "";
                OwnFile = _fit = "";
                if (Look != null) Dress();
                return "";
            }
            var m = await Modele.Load(path);
            if (_gone || _wanted != path) return ""; // un autre avatar a été choisi pendant le chargement
            if (m.Error != "") return m.Error;
            var f = Tailleur.Frame(m);
            if (f.Error != "") return f.Error;
            await Corps.Prepare(m, null, new string[0]);
            if (_gone || _wanted != path) return "";
            OwnFile = path;
            _asked = "";
            Swap(new Corps(m, _rig, null, new string[0]), "");
            TouchUp();
            return "";
        }

        /// Retouches d'un avatar importé : pièces ajustées, puis couleurs.
        async void TouchUp()
        {
            if (Style == null) return;
            var path = OwnFile;
            var shown = Penderie.Mix(Look ?? Catalogue.DefaultLook(), Style, true);
            var wanted = Tenues.Pieces(shown);
            var gone = Penderie.Replaced(shown);
            bool bare = Penderie.IsBare(Style, shown, wanted);
            var k = _asked = bare ? "" : Tailleur.Key(path, wanted, gone);
            if (k == _fit && Body != null)
            {
                if (Style.O("paint").Count == 0 && bare && Body.Own.All(p => p.R.sharedMaterial == p.Base)) return;
                foreach (var p in Body.Own.Concat(Body.Parts)) p.R.sharedMaterial = p.Base;
                Tenues.PaintOwn(Body, shown, Style);
                Dressed?.Invoke();
                return;
            }
            var outfit = bare ? null : await Tailleur.Make(path, wanted, gone);
            var m = await Modele.Load(path);
            if (_gone || k != _asked || OwnFile != path) return;
            var bad = outfit?.Error ?? "";
            if (bad == "" && outfit != null && !Penderie.StaysDressed(outfit, gone)) bad = "Cette pièce ne couvre pas les mêmes endroits que l'originale sur cet avatar.";
            if (bad != "")
            {
                _asked = _fit;
                Refused?.Invoke(bad);
                return;
            }
            var hidden = outfit == null ? new List<string>() : gone;
            await Corps.Prepare(m, outfit, hidden);
            if (_gone || k != _asked || OwnFile != path) return;
            var b = new Corps(m, _rig, outfit, hidden);
            Tenues.PaintOwn(b, shown, Style);
            Swap(b, k);
        }

        // --- Gestes ---------------------------------------------------------------------------------

        public bool Rolling => Chair != null && !_stowed;

        public void Play(string id)
        {
            Emote = id;
            _emoteT = 0;
            // Le saut anime aussi les jambes, sauf en position assise.
            _move.Play(id, id == "jump" && Pose != "sit" && !Rolling);
            ClearIcons();
            if (id != "love" && id != "sleep" && id != "sad") return;
            for (int i = 0; i < (id == "sad" ? 1 : 3); i++) _icons.Add(Icon(id));
        }

        public void StopEmote() { if (Emote != "") _emoteT = Seconds; }
        /// Mouvement des lèvres pendant qu'une bulle s'affiche.
        public void Talk(float seconds) { if (Body != null) Body.Face.Talk = Mathf.Min(seconds, 4); }
        float _startle;
        /// Air surpris pendant quelques instants, sans interrompre la marche ni le geste en cours.
        public void Startle(float seconds) => _startle = seconds;
        /// À appeler après un déplacement instantané.
        public void Settle() => Body?.Settle();
        public void Face(float yaw, bool now = false) { Yaw = yaw; if (now) _yaw = yaw; }

        void ClearIcons()
        {
            foreach (var i in _icons) Destroy(i.gameObject);
            _icons.Clear();
        }

        Transform Icon(string id)
        {
            var g = new Forme();
            if (id == "love") for (int s = -1; s < 2; s += 2) g.Ball("glow_e5404f", new Vector3(0.028f * s, 0.01f, 0), new Vector3(0.036f, 0.058f, 0.022f), Color.white, Calc.Rot(0, 0, -38 * s), 10);
            else if (id == "sleep")
            {
                var z = new[] { new Vector3(-0.04f, 0.04f, 0), new Vector3(0.04f, 0.04f, 0), new Vector3(-0.04f, -0.04f, 0), new Vector3(0.04f, -0.04f, 0) };
                for (int i = 0; i < 3; i++) g.Tube("glow_7d4a9c", new[] { z[i], z[i + 1] }, new[] { 0.01f, 0.01f }, Color.white, 6);
            }
            else g.Ball("glass", Vector3.zero, new Vector3(0.018f, 0.028f, 0.018f), new Color(0.5f, 0.8f, 1, 0.85f), null, 8);
            var (mesh, mats) = g.Build();
            var r = Formes.Show(transform, "Émotion", mesh, false, mats);
            r.gameObject.layer = gameObject.layer;
            return r.transform;
        }

        public float FullHeight => Body?.Height ?? 1.62f;

        /// Hauteur du sommet de la tête au-dessus du sol, dans la pose actuelle.
        public float BodyHeight => Rolling ? FullHeight * 0.62f + Chair.Seat.Top - 0.055f : Pose == "sit" || Pose == "drive" ? FullHeight * 0.55f + 0.38f - (Seat?.Floor ?? 0) : FullHeight;

        Assise SeatNow()
        {
            if (!Rolling) return Pose == "sit" || Pose == "drive" ? Seat ?? new Assise() : null;
            var s = Chair.Seat;
            if (Pose == "drive" && Seat?.Hold != null) (s.Hold, s.HoldR, s.Turn, s.Bar) = (Seat.Hold, Seat.HoldR, Seat.Turn, Seat.Bar);
            return s;
        }

        /// Personne du monde : sa pose peut attendre quand aucune caméra ne la voit.
        public bool Thrifty;
        float _skipped;
        int _hidden;
        Corps _posed;

        void LateUpdate()
        {
            float delta = Mathf.Min(Time.deltaTime, 0.1f);
            _t += delta;
            _yaw = Mathf.LerpAngle(_yaw, Yaw, 1 - Mathf.Exp(-delta * 12));
            transform.localRotation = Quaternion.Euler(0, -_yaw, 0);
            _move.State = Pose == "drive" ? Seat != null && Seat.Ride ? "ride" : Seat?.Stick != null ? "steer" : "drive" : Rolling ? Pose == "dance" ? "roll_dance" : "roll" : Pose == "sit" || Pose == "dance" ? Pose : "walk";
            _move.Dance = Pose == "dance" ? Dance : "";
            // Départ et arrêt progressifs.
            _move.Speed = Mathf.Lerp(_move.Speed, Held ? 0 : Speed, 1 - Mathf.Exp(-delta * 8));
            _move.Push = Chair != null && Chair.Powered ? 0 : Mathf.Clamp01(_move.Speed);
            if (Rolling && Speed > 0 && !Held) Chair.Roll(delta * (Speed > 1.5f ? Pas.Run : Pas.Walk));
            _spin = Rolling ? Mathf.LerpAngle(_spin, Pose == "dance" ? Mathf.Sin(_t * 1.7f) * 40 : 0, delta * 5) : 0;
            _rig.localRotation = Quaternion.Euler(0, -_spin, 0);
            Chair?.Shine();
            if (Emote != "" && (_emoteT += delta) > Seconds)
            {
                Emote = "";
                _move.Stop();
                ClearIcons();
            }
            Icons();
            if (Body == null) return;
            var feel = Preview != "" ? Preview : Emote switch { "laugh" => "happy", "clap" => "happy", "wave" => "happy", "hello" => "happy", "bigwave" => "happy", "cheer" => "happy", "vip_salut" => "happy", "bow" => "relaxed", "shake_a" => "happy", "shake_b" => "happy", "love" => "relaxed", "jump" => "surprised", "sad" => "sad", _ => Pose == "dance" ? "relaxed" : "" };
            _startle = Mathf.Max(0, _startle - delta);
            if (_startle > 0 && Preview == "" && Emote == "") feel = "surprised";
            Body.Face.Mood = feel == "blink" ? "" : feel;
            Body.Face.Closed = Emote == "sleep" || feel == "blink";
            Body.Seat = SeatNow();
            Body.Gesture = Emote;
            Body.GestureT = _emoteT;
            // Les mains se touchent au milieu du geste.
            Body.Meet = Meet is Vector3 m && Emote.StartsWith("shake") && _emoteT > 0.95f && _emoteT < 2.75f ? Rep.V(_rig.InverseTransformPoint(m + Vector3.up * (0.025f * Mathf.Sin((_emoteT - 1.2f) * 9) * Mathf.Clamp01((_emoteT - 1.2f) * 3)))) : (Vector3?)null;
            Body.Dancing = Pose == "dance";
            Body.Pushing = Rolling && Speed > 0 && !Chair.Powered;
            Body.GazeAt = GazeAt;
            _move.Step(delta);
            // Hors champ, une pose sur six suffit.
            _skipped += delta;
            if (Thrifty && ++_hidden % 6 != 0 && Body == _posed && !Body.Seen) return;
            delta = Mathf.Min(_skipped, 0.1f);
            _skipped = 0;
            _posed = Body;
            Body.Step(_move.Now, delta, new Pos(Rep.V(_rig.position), Rep.Q(_rig.rotation), _rig.lossyScale.x));
        }

        void Icons()
        {
            for (int i = 0; i < _icons.Count; i++)
            {
                float q = (_emoteT * (Emote == "sad" ? 0.9f : 0.6f) + i / 3f) % 1;
                _icons[i].localPosition = Rep.V(Emote == "sad" ? new Vector3(0.13f, 1.18f - q * 0.22f, 0.31f) : new Vector3(Mathf.Sin(q * 5 + i * 2) * 0.12f + (i - 1) * 0.12f, 1.7f + q * 0.45f, 0.1f));
                _icons[i].localScale = Vector3.one * (1 - q * q);
            }
        }
    }
}
