using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Options de lancement : --cle=valeur ou --cle.
    public static class Options
    {
        static Dictionary<string, string> _v;

        public static string Get(string key, string by = "")
        {
            if (_v == null)
            {
                _v = new Dictionary<string, string>();
                foreach (var a in Given())
                    if (a.StartsWith("--"))
                    {
                        int i = a.IndexOf('=');
                        _v[i < 0 ? a.Substring(2) : a.Substring(2, i - 2)] = i < 0 ? "oui" : a.Substring(i + 1);
                    }
            }
            return _v.TryGetValue(key, out var v) ? v : by;
        }

        /// Dans un navigateur, les options d'essai viennent de l'adresse, et seulement sur l'ordinateur de développement.
        static IEnumerable<string> Given()
        {
            if (!Fond.Web) return Environment.GetCommandLineArgs();
            return Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var u) && u.IsLoopback ? u.Query.TrimStart('?').Split('&').Where(p => p != "").Select(p => "--" + Uri.UnescapeDataString(p)) : new string[0];
        }

        public static bool Has(string key) => Get(key) != "";

        public static void Set(string key, string value) { Get(key); _v[key] = value; }
    }

    /// Réglages de l'appareil, séparés de la sauvegarde du joueur. Mêmes clés que la v0.5.
    public static class Reglages
    {
        public static event Action<string> Changed;
        public static bool Calm { get; private set; }
        public static string Folder { get; private set; }
        static Obj _v;

        static Obj Defaults() => new Obj
        {
            ["opaque"] = false, ["muted"] = false, ["jingle"] = 0.8, ["music"] = true, ["music_volume"] = 0.5, ["voices"] = true, ["voice_volume"] = 0.7, ["voice"] = "auto", ["mode3d"] = true, ["theme"] = "clair", ["skin"] = "classic", ["track"] = "", ["shuffle"] = false, ["repeat"] = "liste", ["music_mobile"] = false, ["scale"] = 1.0, ["calm"] = Navigateur.Calm, ["quality"] = "auto", ["fps"] = Appareil.Mobile ? 60 : 120, ["battery"] = true, ["vsync"] = true,
            ["show_fps"] = false, ["daytime"] = "cycle", ["camera"] = "iso", ["run"] = false, ["model"] = "", ["car_model"] = "", ["drive_pointer"] = true, ["drive_latch"] = false, ["joueurs"] = new Obj(), ["teinte"] = "", ["eclat"] = 1.0, ["anime"] = true,
        };

        static string File_ => Path.Combine(Folder, "reglages.json");

        public static void Load()
        {
            // Une partie séparée (--save) garde ses propres réglages : les essais ne touchent jamais ceux du joueur.
            Folder = Options.Get("save", Application.persistentDataPath);
            _v = Defaults();
            Obj saved = null;
            if (File.Exists(File_)) saved = Json.Parse(File.ReadAllText(File_)) as Obj;
            else if (MayAdopt && AdoptFiles() && File.Exists(Path.Combine(OldFolder, "prefs.cfg"))) saved = FromGodot(File.ReadAllLines(Path.Combine(OldFolder, "prefs.cfg")));
            bool first = saved != null && !File.Exists(File_);
            foreach (var k in new List<string>(_v.Keys))
                if (saved != null && saved.TryGetValue(k, out var v) && (Obj.IsNum(v) && Obj.IsNum(_v[k]) || v?.GetType() == _v[k].GetType())) _v[k] = v;
            if (first)
            {
                AdoptVehicles();
                _v["model"] = FromGodotPath(S("model"));
                _v["car_model"] = FromGodotPath(S("car_model").Replace("vehicule.res", "fiche.json"));
                Save();
            }
            else AdoptVehicles();
            foreach (var k in new[] { "model", "car_model" }) _v[k] = Appareil.Retrouver(S(k));
            foreach (var k in new[] { "quality", "daytime", "camera" }) if (Options.Has(k)) _v[k] = Options.Get(k);
            Calm = B("calm");
        }

        /// Les essais (--save) ne reprennent rien, sauf une copie désignée par --ancien.
        public static bool MayAdopt => !Fond.Web && (!Options.Has("save") || Options.Has("ancien"));

        /// Premier lancement : copie les avatars, tenues, images et retouches de la v0.5. Faux si la copie a échoué : elle sera retentée.
        static bool AdoptFiles()
        {
            try
            {
                foreach (var name in new[] { "avatars", "fashion" })
                {
                    string from = Path.Combine(OldFolder, name), to = Path.Combine(Folder, name);
                    if (!Directory.Exists(from) || Directory.Exists(to)) continue;
                    // Copié à côté puis renommé : une copie interrompue n'est jamais prise pour une copie complète.
                    var part = to + ".reprise";
                    foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                    {
                        var dst = Path.Combine(part, Path.GetRelativePath(from, f));
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        File.Copy(f, dst, true);
                    }
                    if (Directory.Exists(part)) Directory.Move(part, to);
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Reprise des avatars de la v0.5 impossible : " + e.Message);
                return false;
            }
        }

        /// Véhicules GLB de la v0.5, copiés une fois. Leur version préparée pour Godot n'est pas reprise : elle est refaite ici.
        static void AdoptVehicles()
        {
            string from = Path.Combine(OldFolder, "vehicules"), to = Path.Combine(Folder, "vehicules"), part = to + ".reprise";
            try
            {
                if (!MayAdopt || Appareil.Mobile || !Directory.Exists(from) || Directory.Exists(to)) return;
                foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    if (f.EndsWith(".res")) continue;
                    var dst = Path.Combine(part, Path.GetRelativePath(from, f));
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(f, dst, true);
                }
                if (Directory.Exists(part)) Directory.Move(part, to);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Reprise des véhicules de la v0.5 impossible : " + e.Message); }
        }

        /// Chemin de la v0.5 vers son équivalent ici ; vide si le fichier n'a pas suivi.
        static string FromGodotPath(string path)
        {
            string root = path.StartsWith("user://") ? Folder : path.StartsWith("res://assets/") ? Catalogue.Root : "";
            if (root == "") return File.Exists(path) ? path : "";
            var file = Path.Combine(new[] { root }.Concat(path.Substring(root == Folder ? 7 : 13).Split('/')).ToArray());
            return File.Exists(file) ? file : "";
        }

        /// Dossier de la version Godot : lu pour reprendre la partie, jamais modifié.
        public static string OldFolder => Options.Has("ancien") ? Options.Get("ancien") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Application.platform == RuntimePlatform.LinuxPlayer ? "../.local/share/godot" : Application.platform == RuntimePlatform.OSXPlayer ? "Godot" : "Godot", "app_userdata", "YAM World");

        public static Obj FromGodot(IEnumerable<string> lines)
        {
            var o = new Obj();
            foreach (var l in lines)
            {
                int i = l.IndexOf('=');
                if (i > 0 && Json.Parse(l.Substring(i + 1)) is object v) o[l.Substring(0, i).Trim()] = v;
            }
            return o;
        }

        public static bool B(string k) => _v.B(k);
        public static string S(string k) => _v.S(k);
        public static int I(string k) => _v.I(k);
        public static double F(string k) => _v.F(k);

        public static void Put(string k, object v)
        {
            if (Obj.Same(_v[k], v)) return;
            _v[k] = v;
            Calm = B("calm");
            Save();
            Changed?.Invoke(k);
        }

        /// Réglage gardé à part pour chaque joueur de cet appareil.
        public static T Mine<T>(string k, T by) => _v.O("joueurs").O(Partie.Me)?.TryGetValue(k, out var v) == true && v is T t ? t : by;

        public static void SetMine(string k, object v)
        {
            var all = _v.O("joueurs");
            if (all.O(Partie.Me) == null) all[Partie.Me] = new Obj();
            all.O(Partie.Me)[k] = v;
            Save();
            Changed?.Invoke(k);
        }

        static void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(File_, Json.Write(_v, "\t"));
            Navigateur.Keep();
        }
    }
}
