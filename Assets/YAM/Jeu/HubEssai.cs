using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Faux VRoid Hub pour les essais automatiques (--essai --hub) : aucun réseau, aucun compte, les avatars d'exemple du jeu.
    public class HubEssai : IHub, IVignettes
    {
        public bool Offline, Expired, Slow, Broken;
        public int Downloads, Cleared, Repaired;
        public string Typed = "";
        TaskCompletionSource<bool> _wait;

        public bool Configured => true;
        public bool Saved { get; set; }
        public bool Manual { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start() { if (Options.Has("essai") && Options.Has("hub")) VroidHub.Source = new HubEssai { Saved = Options.Get("hub") == "connu" }; }

        public async Task<string> Login()
        {
            Check();
            if (!Saved)
            {
                _wait ??= new TaskCompletionSource<bool>();
                await _wait.Task;
                _wait = null;
            }
            await Awaitable.WaitForSecondsAsync(0.2f);
            Saved = true;
            return "Zouk";
        }

        /// Le navigateur a répondu.
        public void Answer() => _wait?.TrySetResult(true);
        public void Code(string code) { Typed = code; Answer(); }
        public void Logout() => Saved = false;
        public void Clear() => Cleared++;
        public void Repair() { Repaired++; Broken = false; }

        void Check()
        {
            if (Offline) throw new HubErreur("Pas de connexion Internet.");
            if (Expired) { Expired = false; Saved = false; throw new HubErreur("La connexion à VRoid Hub a expiré. Reconnectez-vous.", true); }
        }

        static ModeleHub Make(int i, string name, bool mine, string avatar, bool shared, bool adult = false) => new ModeleHub
        {
            Id = "essai" + i, Name = name, Author = mine ? "Zouk" : "Autrice " + i, Format = i % 2 == 0 ? "VRM 1.0" : "VRM 0.x", Thumb = i % 2 == 0 ? "naya" : "sol", Mine = mine, AsAvatar = avatar, Shared = shared, Adult = adult, Credit = true,
            Terms = new List<(string, string)> { ("Utilisation comme avatar", VroidHub.Value(avatar == "" ? "notset" : avatar)), ("Expressions violentes", "Interdit"), ("Expressions sexuelles", "Interdit"), ("Usage commercial par une entreprise", "Interdit"), ("Usage commercial par un particulier", VroidHub.Value("nonprofit")), ("Redistribution", "Interdit"), ("Modification", "Interdit"), ("Mention de l'auteur", VroidHub.Value("need", true)) },
        };

        static readonly List<ModeleHub> Mine_ = Enumerable.Range(0, 24).Select(i => Make(i, i == 0 ? "Naya du Hub" : i == 1 ? "Sol du Hub" : "Avatar " + i, true, i == 0 ? "ng" : "ok", false)).ToList();
        static readonly List<ModeleHub> Liked = new List<ModeleHub> { Make(100, "Partagée", false, "ok", true), Make(101, "Refusée", false, "ng", true), Make(102, "Privée", false, "ok", false), Make(103, "Adulte", false, "ok", true, true), Make(104, "Non précisée", false, "", true) };

        public async Task<(List<ModeleHub> Models, object Next)> List(string which, object next)
        {
            await Awaitable.WaitForSecondsAsync(0.2f);
            Check();
            var all = which == "miens" ? Mine_ : Liked;
            int at = next is int n ? n : 0;
            return (all.Skip(at).Take(20).ToList(), at + 20 < all.Count ? at + 20 : (object)null);
        }

        public async Task<ModeleHub> Find(string id)
        {
            await Awaitable.WaitForSecondsAsync(0.1f);
            Check();
            return Mine_.Concat(Liked).FirstOrDefault(m => m.Id == id) ?? throw new HubErreur("Cet avatar n'est plus disponible sur VRoid Hub.");
        }

        public async Task<byte[]> Bytes(ModeleHub m, Action<float> progress)
        {
            Check();
            if (Broken) throw new HubErreur("copie illisible", local: true);
            Downloads++;
            for (int i = 0; i <= 10; i++) { progress(i / 10f); await Awaitable.WaitForSecondsAsync(Slow ? 0.3f : 0.05f); }
            // Dans un navigateur, le fichier n'est là que le temps de sa lecture.
            var path = Path.Combine(Catalogue.Root, "avatars", m.Thumb + ".vrm");
            if (!await Fichiers.Need(path)) throw new HubErreur("Pas de connexion Internet.");
            var data = File.ReadAllBytes(path);
            Fichiers.Done(path);
            return data;
        }

        public Texture2D Thumb(string name) => Apercu.Saved(Path.Combine(Catalogue.Root, "avatars", name + ".png"));
    }
}
