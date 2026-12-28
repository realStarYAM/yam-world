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
            if (Appareil.Mobile) Application.lowMemory += Modele.Forget;
            var rest = Appareil.Preparer();
            Catalogue.Load();
            Reglages.Load();
            // Les essais automatiques la sautent, sauf celui qui la vérifie.
            bool intro = !Options.Has("essai") || Options.Get("ui") == "intro";
            if (intro)
            {
                Ouverture = await Intro.Open();
                Ouverture.Loaded = () => Partie.Profile.S("name") == "" || Vue.Me?.Avatar != null && (Reglages.S("model") == "" || Vue.Me.Avatar.OwnFile != "") && Vue.People.Values.All(p => p.Avatar == null || p.Avatar.Ready) && !Apercu.Working;
                if (Options.Has("essai")) gameObject.AddComponent<Essai>();
            }
            await rest; // premier lancement sur Android : fin de la copie des données
            // Le chargement est coupé en étapes : l'introduction reste fluide entre chacune.
            Partie.StartLocal();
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
            if (Partie.Profile.S("name") == "" && (!Options.Has("essai") || intro)) Ecran.CreatorWindow();
            if (intro) Ouverture.Shown = true;
            if (Options.Has("essai") && !intro) gameObject.AddComponent<Essai>();
        }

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
