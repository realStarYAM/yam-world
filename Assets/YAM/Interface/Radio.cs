using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// Une musique du lecteur. Le fichier n'est pas dans l'application : il est lu sur Internet.
    public class Titre
    {
        public string Id, Name, Genre;
        public long Bytes;
        public float Seconds, Gain;
        public string File_ => Id + ".mp3";
        public static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";
    }

    /// Musiques gardées un moment sur l'appareil, 10 Mo au plus. La plus anciennement écoutée part la première.
    public static class CacheMusique
    {
        public const long Limit = 10_000_000;
        const long Room = 9_700_000; // le reste sert à la tranche en cours de décodage
        /// Augmente à chaque ajout ou suppression.
        public static int Version { get; private set; }
        public static string Folder => Path.Combine(Options.Has("save") ? Reglages.Folder : Application.temporaryCachePath, "musiques");
        static string At(Titre t) => Path.Combine(Folder, t.File_);

        static List<FileInfo> Files()
        {
            try { return Directory.Exists(Folder) ? new DirectoryInfo(Folder).GetFiles().OrderBy(f => f.LastWriteTimeUtc).ToList() : new List<FileInfo>(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new List<FileInfo>(); }
        }

        public static long Size => Files().Sum(f => f.Length);
        public static bool Has(Titre t) { var f = new FileInfo(At(t)); return f.Exists && f.Length == t.Bytes; }

        /// Fichier gardé, null s'il manque. Le lire le rajeunit.
        public static byte[] Find(Titre t)
        {
            if (!Has(t)) return null;
            try
            {
                var data = File.ReadAllBytes(At(t));
                File.SetLastWriteTimeUtc(At(t), DateTime.UtcNow);
                return data;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        public static void Put(Titre t, byte[] data)
        {
            if (data == null || data.Length != t.Bytes || Has(t)) return;
            try
            {
                Directory.CreateDirectory(Folder);
                var files = Files();
                long size = files.Sum(f => f.Length);
                // La place est faite avant d'écrire : la limite n'est jamais dépassée, même un instant.
                foreach (var f in files)
                {
                    if (size + data.Length <= Room) break;
                    long n = f.Length;
                    try { f.Delete(); size -= n; }
                    catch (IOException) { } // fichier en cours de lecture
                }
                if (size + data.Length > Room) return;
                var part = At(t) + ".part";
                File.WriteAllBytes(part, data);
                if (File.Exists(At(t))) File.Delete(At(t));
                File.Move(part, At(t));
            }
            // Appareil plein ou dossier protégé : la musique se lit quand même.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Musique non gardée : " + e.Message); }
            Version++;
        }

        /// Vrai si tout est parti.
        public static bool Clear()
        {
            foreach (var f in Files())
                try { f.Delete(); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning(e.Message); }
            Version++;
            return Size == 0;
        }
    }

    /// Lecteur musical : lit un titre à la fois, au fil de son arrivée. Rien n'est téléchargé sans que la personne lance la lecture.
    public class Radio : MonoBehaviour
    {
        public enum Etat { Arret, Chargement, Lecture, Pause, Erreur }

        const string Home = "https://github.com/realStarYAM/yam-world/releases/download/musiques-v1/";
        const float Start = 4, Low = 0.6f; // secondes d'avance pour lancer, puis avance minimale
        const float Patience = 15; // secondes sans rien recevoir

        public static readonly Titre[] Titles =
        {
            T("rai-party", "YAM Raï Party", "Raï", 3834287, 239.56f, 0.93f),
            T("kabylie-dance", "YAM Kabylie Dance", "Kabyle", 3828527, 239.2f, 1),
            T("disco-fever", "YAM Disco Fever", "Electro Disco", 3833519, 239.52f, 0.95f),
            T("african-sunset", "YAM African Sunset", "Afrohouse", 3841199, 240, 0.76f),
            T("breakdance-battle", "YAM Breakdance Battle", "Hip-hop", 3860399, 241.2f, 0.87f),
            T("cyber-night", "YAM Cyber Night", "Techno", 3757871, 234.8f, 0.92f),
            T("oriental-nights", "YAM Oriental Nights", "Oriental", 3471791, 216.92f, 1),
            T("seoul-party", "YAM Seoul Party", "K-pop", 1729199, 108, 1),
            T("paris-groove", "YAM Paris Groove", "French Touch", 2753327, 172, 1),
            T("rio-festival", "YAM Rio Festival", "Brazilian Funk", 1479599, 92.4f, 0.98f),
        };

        static Titre T(string id, string name, string genre, long bytes, float s, float gain) => new Titre { Id = id, Name = name, Genre = genre, Bytes = bytes, Seconds = s, Gain = gain };

        public static Radio Me { get; private set; }
        /// Le lecteur occupe la place de la musique d'ambiance.
        public static bool Holds => Me != null && (Me.State == Etat.Lecture || Me.State == Etat.Pause || Me.State == Etat.Chargement && Me._heard);

        public Etat State { get; private set; }
        public Titre Now { get; private set; }
        /// Ce qui empêche la lecture, à montrer à la personne.
        public string Message { get; private set; } = "";
        /// Changement de titre, d'état ou de message.
        public event Action Changed;
        public float Position => _web2 != null ? _web2.Time : _src.clip != null && _heard ? Mathf.Min(_base + _src.time, Now.Seconds) : 0;
        /// Octets reçus d'Internet depuis le lancement.
        public long Received { get; private set; }
        public AudioSource Source => _src;

        AudioSource _src;
        UnityWebRequest _web;
        AudioClip _clip;
        FluxMp3 _flux;
        byte[] _data;
        SonWeb _web2; // lecture par le navigateur
        bool _heard, _local, _done, _offline, _resume;
        float _level, _seen, _still, _start, _base;
        int _bytes;
        readonly List<Titre> _bag = new List<Titre>(), _past = new List<Titre>();
        readonly System.Random _dice = new System.Random();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Me = null;

        void Awake()
        {
            Me = this;
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = _src.loop = false;
            _src.spatialBlend = 0;
            _src.priority = 1;
            Now = Titles.FirstOrDefault(t => t.Id == Reglages.S("track")) ?? Titles[0];
            Reglages.Changed += OnPref;
        }

        void OnDestroy() { Reglages.Changed -= OnPref; Drop(); }

        void OnPref(string key)
        {
            if (key == "music" && !Reglages.B("music")) Stop();
            if (key == "music_mobile" && !Allowed && _web != null) Fail(Paid);
            if (key == "shuffle") _bag.Clear();
        }

        static bool Mobile_ => Options.Has("donnees") || Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork;
        /// Faux en données mobiles, sauf accord de la personne.
        public static bool Allowed => !Mobile_ || Reglages.B("music_mobile");
        const string Paid = "Lecture bloquée en données mobiles. Activez « Musique en données mobiles » pour l'autoriser.";

        void Set(Etat s, string message = "")
        {
            if (State == s && Message == message) return;
            (State, Message) = (s, message);
            Changed?.Invoke();
        }

        void Drop()
        {
            if (_src != null) { _src.Stop(); _src.clip = null; }
            if (_clip != null) Destroy(_clip);
            _clip = null;
            _web2?.Free();
            _web2 = null;
            _web?.Abort();
            _web?.Dispose();
            _web = null;
            _flux?.Dispose();
            _flux = null;
            _data = null;
            _heard = _done = false;
        }

        void Fail(string message)
        {
            Drop();
            Debug.Log("YAM lecteur : " + message);
            Set(Etat.Erreur, message);
        }

        // --- Commandes -------------------------------------------------------------------------------

        public void Play(Titre t, bool remember = true)
        {
            if (remember && t != Now && (State != Etat.Arret || _past.Count > 0)) { _past.Add(Now); if (_past.Count > 50) _past.RemoveAt(0); }
            Drop();
            Now = t;
            _bag.Remove(t);
            _resume = true;
            Message = "";
            Reglages.Put("track", t.Id);
            if (!Reglages.B("music")) Reglages.Put("music", true); // lancer un titre, c'est vouloir l'entendre
            if (Fond.Web)
            {
                // Le navigateur lit et garde lui-même le fichier, au fil de l'eau.
                _web2 = new SonWeb(Options.Get("musiques", Home) + t.File_);
                _web2.Play();
                _still = Time.unscaledTime;
                State = Etat.Chargement;
                Changed?.Invoke();
                return;
            }
            _data = CacheMusique.Find(t);
            _local = _done = _data != null;
            _bytes = _local ? _data.Length : 0;
            if (!_local)
            {
                if (!Allowed) { Fail(Paid); return; }
                var into = new Arrivee(t.Bytes);
                _data = into.Data;
                _web = new UnityWebRequest(Options.Get("musiques", Home) + t.File_, UnityWebRequest.kHttpVerbGET) { downloadHandler = into };
                _web.SendWebRequest();
            }
            Begin(0);
            _still = _start = Time.unscaledTime;
            State = Etat.Chargement;
            Changed?.Invoke();
        }

        /// Prépare la lecture à partir d'une tranche.
        void Begin(int slice)
        {
            _src.Stop();
            _src.clip = null;
            if (_clip != null) Destroy(_clip);
            _clip = null;
            _flux?.Dispose();
            _flux = new FluxMp3(_data, CacheMusique.Folder, slice);
            _base = slice * FluxMp3.SliceTime;
            _heard = false;
        }

        public void Toggle()
        {
            if (State == Etat.Lecture) { _src.Pause(); _web2?.Pause(); _resume = false; Set(Etat.Pause); }
            else if (State == Etat.Chargement) { _resume = !_resume; if (!_resume && _heard) Set(Etat.Pause); else if (!_resume) Stop(); }
            else if (State == Etat.Pause) { _resume = true; if (_heard) { _src.UnPause(); _web2?.Play(); Set(Etat.Lecture); } }
            else Play(Now, false);
        }

        /// Arrête le lecteur et le téléchargement ; la musique d'ambiance revient.
        public void Stop() { Drop(); Set(Etat.Arret); }

        public void Next() => Go(false);

        void Go(bool alone)
        {
            // Sans Internet, on enchaîne sur les titres déjà gardés.
            bool Can(Titre t) => !alone || CacheMusique.Has(t) || Allowed && !_offline;
            var mode = Reglages.S("repeat");
            if (alone && mode == "titre") { Play(Now, false); return; }
            Titre to = null;
            if (Reglages.B("shuffle"))
            {
                _bag.RemoveAll(t => t == Now);
                if (!_bag.Any(Can))
                {
                    if (alone && mode == "non" && _past.Count > 0) { _past.Clear(); Stop(); return; }
                    _bag.Clear();
                    _bag.AddRange(Titles.Where(t => t != Now).OrderBy(_ => _dice.Next()));
                }
                to = _bag.FirstOrDefault(Can);
            }
            else
                for (int i = 1, at = Array.IndexOf(Titles, Now); i <= Titles.Length && to == null; i++)
                {
                    if (alone && mode == "non" && at + i >= Titles.Length) { Stop(); return; }
                    if (Can(Titles[(at + i) % Titles.Length])) to = Titles[(at + i) % Titles.Length];
                }
            if (to == null) Fail("Pas de connexion Internet. La musique d'ambiance continue.");
            else Play(to);
        }

        public void Previous()
        {
            if (_past.Count > 0)
            {
                var t = _past[_past.Count - 1];
                _past.RemoveAt(_past.Count - 1);
                Play(t, false);
            }
            else Play(Titles[(Array.IndexOf(Titles, Now) + Titles.Length - 1) % Titles.Length], false);
        }

        // --- Lecture au fil de l'eau -------------------------------------------------------------------

        void Update()
        {
            if (State == Etat.Lecture || State == Etat.Pause || State == Etat.Chargement) Run();
            float want = State == Etat.Lecture && !Quiet ? Mathf.Clamp01((float)Reglages.F("music_volume")) : 0;
            _level = Mathf.MoveTowards(_level, want, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 0.4f);
            _src.volume = _level * Now.Gain;
            if (_web2 != null) _web2.Volume = _level * Now.Gain;
        }

        bool _quiet;
        bool Quiet
        {
            get
            {
                if (Time.unscaledTime >= _seen) { _seen = Time.unscaledTime + 1; _quiet = Appareil.Silencieux; }
                return _quiet;
            }
        }

        void RunWeb()
        {
            if (_web2.Broken) { Fail("Pas de connexion Internet. La musique d'ambiance continue."); return; }
            if (_web2.Ended) { Go(true); return; }
            if (State == Etat.Pause) return;
            if (_web2.Plays) { _heard = true; _still = Time.unscaledTime; Set(Etat.Lecture); }
            else if (Time.unscaledTime - _still > 0.5f)
            {
                Set(Etat.Chargement);
                if (Time.unscaledTime - _still > Patience) Fail("La connexion est trop lente ou coupée. La musique d'ambiance continue.");
            }
        }

        void Run()
        {
            if (_web2 != null) { RunWeb(); return; }
            if (_flux == null) return;
            if (!_done) Arrive();
            if (_flux == null) return; // connexion perdue
            _flux.Run(_bytes);
            if (_flux.Error != "")
            {
                Debug.LogWarning("YAM lecteur : " + _flux.Error);
                Fail("Cette musique ne peut pas être lue. Videz le cache, puis réessayez.");
                return;
            }
            if (!_heard)
            {
                if (!_flux.Whole && _flux.Ahead < Start) return;
                var flux = _flux;
                _clip = AudioClip.Create(Now.Id, Mathf.CeilToInt((Now.Seconds - _base + 1) * FluxMp3.Hz), 2, FluxMp3.Hz, true, flux.Read);
                _src.clip = _clip;
                _level = 0;
                _src.Play();
                _heard = true;
                Set(Etat.Lecture);
                return;
            }
            if (State == Etat.Lecture)
            {
                if (_flux.Whole && _flux.Ahead <= 0 && Position > Now.Seconds - 0.3f || Position >= Now.Seconds) { Go(true); return; }
                // Avance épuisée : pause courte, plutôt qu'un son haché.
                if (!_flux.Whole && _flux.Ahead < Low) { _src.Pause(); Set(Etat.Chargement); return; }
                // Casque débranché : le système a coupé la source.
                if (!_src.isPlaying && !AudioListener.pause && Application.isFocused) Begin((int)(Position / FluxMp3.SliceTime));
            }
            else if (State == Etat.Chargement && _resume && (_flux.Whole || _flux.Ahead > Start)) { _src.UnPause(); Set(Etat.Lecture); }
        }

        /// Suit l'arrivée du fichier.
        void Arrive()
        {
            int got = ((Arrivee)_web.downloadHandler).Got;
            // Essai d'une connexion lente : --debit=octets par seconde.
            bool slow = float.TryParse(Options.Get("debit"), out float cap) && (got = Math.Min(got, (int)((Time.unscaledTime - _start) * cap))) < Now.Bytes && _web.responseCode == 200;
            if (got > _bytes) { Received += got - _bytes; _bytes = got; _still = Time.unscaledTime; }
            if (_web.isDone && !slow)
            {
                if (_web.result == UnityWebRequest.Result.Success && got == Now.Bytes)
                {
                    _done = true;
                    _offline = false;
                    _web.Dispose();
                    _web = null;
                    CacheMusique.Put(Now, _data);
                    return;
                }
                Debug.LogWarning($"YAM lecteur : {_web.error} ({_web.responseCode}, {got} octets)");
                _offline = true;
                Fail(_web.result == UnityWebRequest.Result.ProtocolError ? "Cette musique est introuvable pour le moment. Réessayez plus tard." : "Pas de connexion Internet. La musique d'ambiance continue.");
            }
            else if (Time.unscaledTime - _still > Patience)
            {
                _offline = true;
                Fail("La connexion est trop lente ou coupée. La musique d'ambiance continue.");
            }
        }

        /// Pour les essais : avance dans le titre, une fois reçu en entier.
        public bool Jump(float beforeEnd)
        {
            if (_web2 != null && _heard) { _web2.Time = Now.Seconds - beforeEnd; return true; }
            if (!_done || !_heard) return false;
            Begin((int)((Now.Seconds - beforeEnd) / FluxMp3.SliceTime));
            return true;
        }

        public bool Complete => _done;
    }
}
