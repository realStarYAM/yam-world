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
        float Seconds => Gestes.Length(Emote) is float l && l > 0 ? l : Emote.StartsWith("duo_") ? Poses.Length(Emote) : Usual;
        public float Length => Seconds;
        public float Turned => _yaw; // cap affiché
        public float EmoteT => _emoteT;
        /// Dans une interaction à deux.
        public bool Together => Emote.StartsWith("shake") || Emote.StartsWith("duo_");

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
        public Vector3? Other; // pieds de l'autre personne, dans le monde, pendant une interaction à deux
        public float OtherTall = 1.6f;
        /// Fauteuil que l'on pousse : ses poignées, dans le repère de cet avatar. Null sinon.
        public Vector3? Handles;
        Transform _chairTr;
        Vector3 _handleLocal;
        /// Lie directement les deux mains aux poignées réelles du fauteuil (recalculées à chaque image sans latence).
        public void SetHandles(Transform chairRoot, Vector3 localHandle)
        {
            _chairTr = chairRoot;
            _handleLocal = localHandle;
            UpdateHandles();
        }
        void UpdateHandles()
        {
            if (_chairTr == null) { Handles = null; return; }
            var l = Rep.V(_rig.InverseTransformPoint(_chairTr.TransformPoint(Rep.V(_handleLocal.x, _handleLocal.y, _handleLocal.z))));
            var r = Rep.V(_rig.InverseTransformPoint(_chairTr.TransformPoint(Rep.V(-_handleLocal.x, _handleLocal.y, _handleLocal.z))));
            Handles = (l + r) * 0.5f;
        }
        public void ClearHandles() { _chairTr = null; Handles = null; }
        public bool Flat; // dossier sans poignées : mains à plat
        public bool Guided; // fauteuil électrique conduit par l'accompagnateur : la main quitte le joystick
        public bool Towed; // assis dans un fauteuil que quelqu'un pousse : les mains restent sur les genoux
        public float? Travel; // distance parcourue depuis la dernière image, quand quelqu'un nous accompagne
        public Equipement Aid { get; private set; }
        public Accroche Grip; // câlin, bisou ou baiser en cours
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
            _rig = new GameObject("Repère") { layer = gameObject.layer }.transform;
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
            else SyncOwnEar();
            Chair?.Free();
            Chair = look.S("chair") == "" ? null : new Fauteuil(look, _rig);
            if (Chair != null) Chair.Root.SetActive(!_stowed);
            Aid?.Free();
            Aid = look.S("aid") == "" ? null : new Equipement(look, _rig);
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

        /// Mise à jour instantanée de l'éditeur d'avatars (BlendShapes, proportions d'os, teintes) sans recharger le modèle.
        public void ApplyEditorLive(Obj style)
        {
            Style = style?.Copy();
            if (Body == null) return;
            bool allowed = EditeurAvatar.CanEdit(Body.M, Style);
            Body.ApplyEditor(Style?.O("editor"), allowed);
            Tenues.UpdateEditorTones(Body, Penderie.Mix(Look ?? Catalogue.DefaultLook(), Style, OwnFile != ""), Style, OwnFile != "");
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
                Body.ApplyEditor(Style?.O("editor"), EditeurAvatar.CanEdit(Body.M, Style));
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
            Body.ApplyEditor(Style?.O("editor"), EditeurAvatar.CanEdit(Body.M, Style));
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
            SyncOwnEar();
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
                bool hasTones = EditeurAvatar.CanEdit(Body.M, Style) && EditeurAvatar.HasTones(Style?.O("editor"));
                Body.ApplyEditor(Style?.O("editor"), EditeurAvatar.CanEdit(Body.M, Style));
                if (Style.O("paint").Count == 0 && !hasTones && bare && Body.Own.All(p => p.R.sharedMaterial == p.Base)) { SyncOwnEar(); return; }
                foreach (var p in Body.Own.Concat(Body.Parts)) p.R.sharedMaterial = p.Base;
                Tenues.PaintOwn(Body, shown, Style);
                SyncOwnEar();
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
            SyncOwnEar();
        }

        /// Accroche ou retire les appareils auditifs sur un avatar importé / VRoid Hub sans modifier ni le VRM ni ses matériaux.
        void SyncOwnEar()
        {
            if (OwnFile == "" || Body == null || Look == null) return;
            if (Body.Worn != null)
            {
                Body.Unhang();
                Accessoires.PutOn(Body, Penderie.Mix(Look, Style, true));
                Accessoires.Gear(Body, Style?.L("gear"));
                return;
            }
            Body.Unhang();
            if (Look.S("ear") == "ear_appareils") Accessoires.PutOn(Body, Look);
        }

        // --- Gestes ---------------------------------------------------------------------------------

        public bool Rolling => Chair != null && !_stowed;

        public void Play(string id)
        {
            Emote = id;
            _emoteT = 0;
            // Le saut anime aussi les jambes, sauf en position assise.
            _move.Play(id, (id == "jump" || id.StartsWith("duo_danse")) && Pose != "sit" && !Rolling);
            ClearIcons();
            if (id.StartsWith("duo_bisou") || id.StartsWith("duo_embrasser") || id.StartsWith("duo_amour")) id = "love";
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
            float was = _yaw;
            // Avant un câlin ou un baiser, le fauteuil pivote sans hâte.
            _yaw = Grip != null && Etreinte.Handles(Emote) ? Mathf.MoveTowardsAngle(_yaw, Yaw, delta * 170) : Mathf.LerpAngle(_yaw, Yaw, 1 - Mathf.Exp(-delta * 12));
            transform.localRotation = Quaternion.Euler(0, -_yaw, 0);
            _move.State = Pose == "drive" ? Seat != null && Seat.Ride ? "ride" : Seat?.Stick != null || Seat?.ByHand == true ? "steer" : "drive" : Rolling ? Pose == "dance" ? "roll_dance" : "roll" : Pose == "sit" || Pose == "dance" ? Pose : "walk";
            _move.Dance = Pose == "dance" ? Dance : "";
            // Départ et arrêt progressifs.
            bool slow = Aid != null || Handles != null;
            _move.Speed = Mathf.Lerp(_move.Speed, Held ? 0 : slow ? Mathf.Min(Speed, Aid != null && Handles == null ? Short : 1) : Speed, 1 - Mathf.Exp(-delta * 8));
            _move.Push = Towed || Chair != null && !Chair.Manual ? 0 : Mathf.Clamp01(_move.Speed);
            if (Rolling && Travel is float path) Chair.Roll(path);
            else if (Rolling && Speed > 0 && !Held) Chair.Roll(delta * (Speed > 1.5f ? Pas.Run : Pas.Walk));
            _spin = Rolling ? Mathf.LerpAngle(_spin, Pose == "dance" ? Mathf.Sin(_t * 1.7f) * 40 : 0, delta * 5) : 0;
            _rig.localRotation = Quaternion.Euler(0, -_spin, 0);
            if (Rolling && Pose != "drive") Chair.Stick?.Drive(Guided ? Vector2.zero : new Vector2(Mathf.DeltaAngle(was, _yaw) / Mathf.Max(delta, 0.005f) / 150, _move.Speed), delta);
            Chair?.Shine();
            if (Emote != "" && (_emoteT += delta) > Seconds)
            {
                Emote = "";
                _move.Stop();
                ClearIcons();
            }
            Icons();
            if (Body == null) return;
            var feel = Preview != "" ? Preview : Emote switch { "laugh" => "happy", "clap" => "happy", "wave" => "happy", "hello" => "happy", "bigwave" => "happy", "cheer" => "happy", "vip_salut" => "happy", "bow" => "relaxed", "shake_a" => "happy", "shake_b" => "happy", "love" => "relaxed", "jump" => "surprised", "sad" => "sad", _ => Emote.StartsWith("duo_") ? "happy" : Pose == "dance" ? "relaxed" : "" };
            if (Body.Grip != null && Preview == "") feel = ""; // bouche fermée, visage doux
            _startle = Mathf.Max(0, _startle - delta);
            if (_startle > 0 && Preview == "" && Emote == "") feel = "surprised";
            Body.Face.Mood = feel == "blink" ? "" : feel;
            Body.Face.Closed = Emote == "sleep" || feel == "blink" || (Emote.StartsWith("duo_calin") || Emote.StartsWith("duo_embrasser") || Emote.StartsWith("duo_bisou")) && _emoteT > 1 && _emoteT < Seconds - 0.8f;
            Body.Seat = SeatNow();
            Body.Gesture = Emote;
            Body.GestureT = _emoteT;
            // Les mains se touchent au milieu du geste.
            Body.Meet = Meet is Vector3 m && Emote.StartsWith("shake") && _emoteT > 0.95f && _emoteT < 2.75f ? Rep.V(_rig.InverseTransformPoint(m + Vector3.up * (0.025f * Mathf.Sin((_emoteT - 1.2f) * 9) * Mathf.Clamp01((_emoteT - 1.2f) * 3)))) : (Vector3?)null;
            Body.Other = Other is Vector3 o ? Rep.V(_rig.InverseTransformPoint(o)) : (Vector3?)null;
            Body.OtherTall = OtherTall;
            Body.Grip = Etreinte.Handles(Emote) ? Grip : null;
            Body.Tall = BodyHeight;
            Body.GestureLength = Seconds;
            Body.Dancing = Pose == "dance";
            float self = Pose == "drive" ? Seat?.Self ?? 0 : 0;
            Body.LetGo = Guided && Rolling && Pose != "drive";
            Body.Pushing = Rolling && Speed > 0 && Chair.Manual && !Towed || Mathf.Abs(self) > 0.1f;
            Body.PushRate = self != 0 ? Mathf.Sign(self) * Mathf.Clamp(Mathf.Abs(self) / 3, 0.6f, 1.5f) : 1;
            Carry(delta);
            Body.GazeAt = GazeAt;
            _move.Step(delta);
            // Hors champ, une pose sur six suffit.
            _skipped += delta;
            if (Thrifty && ++_hidden % 6 != 0 && Body == _posed && !Body.Seen) return;
            delta = Mathf.Min(_skipped, 0.1f);
            _skipped = 0;
            _posed = Body;
            Body.Step(_move.Now, delta, new Pos(Rep.V(_rig.position), Rep.Q(_rig.rotation), _rig.lossyScale.x));
            if (Aid != null && Aid.Root.activeSelf) Aid.Align(Body, Seat?.Floor ?? 0);
        }

        const float Short = 0.65f; // pas plus courts avec une aide à la marche

        /// Mains occupées : poignées du fauteuil que l'on pousse, ou aide à la marche.
        void Carry(float delta)
        {
            Body.Carry[0] = Body.Carry[1] = null;
            bool upright = Pose != "sit" && Pose != "drive" && !Rolling && !Emote.StartsWith("jump"), greet = Emote == "wave" || Emote == "hello" || Emote == "bigwave" || Emote == "point";
            // Pour saluer, la main droite se libère ; pour les autres gestes, les deux.
            bool right = upright && Pose != "dance" && Emote == "", left = upright && Pose != "dance" && (Emote == "" || greet);
            float bend = 0;
            if (_chairTr != null && upright)
            {
                float palm = Body.Palm;
                var leftH = Rep.V(_rig.InverseTransformPoint(_chairTr.TransformPoint(Rep.V(_handleLocal.x, _handleLocal.y, _handleLocal.z))));
                var rightH = Rep.V(_rig.InverseTransformPoint(_chairTr.TransformPoint(Rep.V(-_handleLocal.x, _handleLocal.y, _handleLocal.z))));
                Handles = (leftH + rightH) * 0.5f;
                if (left) Body.Carry[0] = Flat ? Equipement.Against(1, leftH, palm) : Equipement.Behind(1, leftH, palm);
                if (right) Body.Carry[1] = Flat ? Equipement.Against(-1, rightH, palm) : Equipement.Behind(-1, rightH, palm);
                bend = 5 + 5 * Mathf.Clamp01(_move.Speed);
            }
            else if (Handles is Vector3 h && upright)
            {
                float palm = Body.Palm;
                if (left) Body.Carry[0] = Flat ? Equipement.Against(1, h, palm) : Equipement.Behind(1, h, palm);
                if (right) Body.Carry[1] = Flat ? Equipement.Against(-1, new Vector3(-h.x, h.y, h.z), palm) : Equipement.Behind(-1, new Vector3(-h.x, h.y, h.z), palm);
                bend = 5 + 5 * Mathf.Clamp01(_move.Speed);
            }
            else if (Body.Pushing)
            {
                // En propulsion manuelle, on se penche légèrement en avant pour atteindre confortablement les mains courantes.
                var s = Body.Seat;
                float drop = s != null ? Mathf.Max(0, s.Top - (s.Wheel.y + s.WheelR * 0.85f)) : 0;
                // Roues placées en arrière du corps : se pencher éloignerait les épaules, on reste contre le dossier.
                float ahead = s != null ? Mathf.Clamp01(2 + s.Wheel.z * 10) : 1;
                bend = Mathf.Clamp(6 * ahead + drop * 85, 0, 18);
            }
            if (Aid != null)
            {
                bool riding = Pose == "drive" || _stowed;
                if (Aid.Root.activeSelf == riding) Aid.Root.SetActive(!riding);
                bool busy = Handles != null;
                if (!riding) Aid.Step(delta, _move.Phase, Mathf.Clamp01(_move.Speed / Short), left && !busy, right && !busy, Body, Seat?.Floor ?? 0);
                if (upright && !busy && (Aid.Kind == "aid_deambulateur" || Aid.Kind == "aid_bequilles")) bend = Aid.Kind == "aid_deambulateur" ? 5 : 4;
            }
            Body.Bend = Mathf.Lerp(Body.Bend, bend, 1 - Mathf.Exp(-delta * 6));
        }

        /// Distance entre l'avatar et le centre du fauteuil qu'il pousse, selon la longueur de ses bras.
        public float PushGap(Fauteuil chair)
        {
            var h = chair.Handles;
            float ahead = 0.42f;
            if (Body != null)
            {
                var (shoulder, arm) = Body.Span;
                float drop = shoulder - h.y - (chair.Flat ? -0.045f : 0.045f), wide = h.x - 0.11f;
                ahead = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(arm * arm * 0.88f - drop * drop - wide * wide, 0)) + (chair.Flat ? 0.01f : 0.06f), 0.32f, 0.5f);
            }
            return ahead - h.z;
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
