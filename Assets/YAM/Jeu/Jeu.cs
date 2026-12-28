using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Point d'entrée : charge les données, relie l'autorité, puis affiche le monde.
    public class Jeu : MonoBehaviour
    {
        public static MondeVue Vue { get; private set; }
        public static Hud Ecran { get; private set; }
        public static Intro Ouverture { get; private set; }
        public static Musique Ambiance { get; private set; }
        public static Reactions Voix { get; private set; }

        async void Start()
        {
            Application.runInBackground = true;
            if (Appareil.Leger) Application.lowMemory += Modele.Forget;
            var rest = Appareil.Preparer();
            if (Fond.Web) await rest; // les données arrivent du réseau
            Catalogue.Load();
            Reglages.Load();
            if (Fond.Web) await Arrive();
            // Les essais automatiques la sautent, sauf celui qui la vérifie.
            bool intro = !Options.Has("essai") || Options.Get("ui") == "intro";
            if (intro)
            {
                Ouverture = await Intro.Open();
                Ouverture.Loaded = () => Partie.Profile.S("name") == "" || Vue.Me?.Avatar != null && (Reglages.S("model") == "" || Vue.Me.Avatar.OwnFile != "" || VroidHub.Is(Reglages.S("model"))) && Vue.People.Values.All(p => p.Avatar == null || p.Avatar.Ready) && !Apercu.Working;
                if (Options.Has("essai")) gameObject.AddComponent<Essai>();
            }
            await rest; // premier lancement sur Android : fin de la copie des données
            // Le chargement est coupé en étapes : l'introduction reste fluide entre chacune.
            Partie.StartLocal();
            bool far = !Options.Has("essai") && await Compte.Alive();
            if (intro) await Awaitable.NextFrameAsync();
            Vue = new GameObject("Monde").AddComponent<MondeVue>();
            if (intro) await Awaitable.NextFrameAsync();
            Ecran = new GameObject("Interface").AddComponent<Hud>();
            Ecran.Setup(Vue);
            Voix = new GameObject("Voix").AddComponent<Reactions>();
            Voix.Spoken += Ecran.Subtitle;
            Ambiance = new GameObject("Musique").AddComponent<Musique>();
            new GameObject("Lecteur").AddComponent<Radio>();
            if (intro) await Awaitable.NextFrameAsync();
            await Partie.Act("hello");
            // Compte connu : la partie en ligne. Sinon le choix est proposé une fois, puis reste dans les réglages.
            if (far && Compte.Has && !Compte.Away) Ecran.Online();
            else if (far && !Compte.Has && !Compte.Away) Ecran.OnlineWindow(true);
            else if (Partie.Profile.S("name") == "" && (!Options.Has("essai") || intro)) Ecran.CreatorWindow();
            if (!far && Compte.Has && !Compte.Away) Partie.Say("Le serveur ne répond pas : vous jouez hors ligne. Réglages, Compte pour réessayer.");
            if (intro) Ouverture.Shown = true;
            if (Options.Has("essai") && !intro) gameObject.AddComponent<Essai>();
        }

        /// Dans un navigateur : le décor d'arrivée est reçu derrière la page d'accueil, puis la personne entre d'un geste, qui autorise aussi le son.
        static async System.Threading.Tasks.Task Arrive()
        {
            Navigateur.Watch();
            var first = Formes.Ahead(Lieu.Files("plaza"));
            while (!await Fichiers.Pack("meubles")) await Awaitable.WaitForSecondsAsync(3);
            await first;
            Navigateur.Ready();
            while (!Navigateur.Enter && !Options.Has("essai")) await Awaitable.NextFrameAsync();
            _ = Fichiers.Pack("vignettes");
        }

        /// Appelé par la page quand l'onglet passe au second plan ou se ferme.
        void Cache() { Partie.Link?.Close(); Navigateur.KeepNow(); }

        void Update()
        {
            Partie.Link?.Tick(Time.deltaTime);
            Qualite.Tick();
        }

        void OnDestroy() => Application.lowMemory -= Modele.Forget;
        void OnApplicationQuit() => Partie.Link?.Close();
        void OnApplicationPause(bool paused) { if (paused) Partie.Link?.Close(); }
    }
}
