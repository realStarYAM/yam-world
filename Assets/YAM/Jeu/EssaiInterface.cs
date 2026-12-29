using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace Yam
{
    /// Essais de l'interface à la souris seule : chaque clic passe par une souris simulée, comme ceux d'un joueur.
    public partial class EssaiInterface
    {
        readonly Action<bool, string> _check;
        readonly Func<string, IEnumerator> _shot;
        readonly Mouse _mouse;
        readonly List<string> _said = new List<string>(); // messages vus par la personne
        Vector2 _at;

        static Hud H => Jeu.Ecran;
        static MondeVue W => Jeu.Vue;
        static Obj P => Partie.Profile;

        public EssaiInterface(Action<bool, string> check, Func<string, IEnumerator> shot)
        {
            Partie.Toast += (text, kind) => { _said.Add(text); if (_said.Count > 5) _said.RemoveAt(0); };
            (_check, _shot) = (check, shot);
            // La vraie souris ne doit pas gêner l'essai.
            foreach (var m in InputSystem.devices.OfType<Mouse>().ToList()) InputSystem.DisableDevice(m);
            _mouse = InputSystem.AddDevice<Mouse>("Souris d'essai");
            _mouse.MakeCurrent();
        }

        public IEnumerator Run(string what)
        {
            foreach (var real in InputSystem.devices.OfType<Mouse>().Where(m => m != _mouse).ToList()) InputSystem.DisableDevice(real); // la vraie souris ne gêne pas l'essai
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // l'essai continue si une autre fenêtre passe devant
            if (what != "reprise" && what != "intro") Reglages.Put("daytime", "jour");
            if (what == "creation") yield return Creation();
            else if (what == "maison") yield return Home();
            else if (what == "enligne") yield return OnServer();
            else if (what == "jeux") yield return Games();
            else if (what == "fusion") yield return Merge();
            else if (what == "boutique") yield return Shop();
            else if (what == "vignettes") yield return Stills();
            else if (what == "studio") yield return Studio();
            else if (what == "hub") yield return Hub_();
            else if (what == "hubligne") yield return HubOnline();
            else if (what == "tailles") yield return Sizes();
            else if (what == "mobile") yield return Phone();
            else if (what == "musique") yield return Music();
            else if (what == "voix") yield return Voices();
            else if (what == "reprise") yield return Adopted();
            else if (what == "intro") yield return Opening();
            else if (what == "voiture") yield return Driving();
            else if (what == "garage") yield return Garage_();
            else if (what == "vehicules") yield return Each();
            else if (what == "gestes") yield return Moves();
            else if (what == "confort") yield return Comfort();
            else if (what == "mobile_voiture") yield return PhoneDrive();
            else if (what == "conduite_tailles") yield return DriveSizes();
            else if (what == "essais") yield return Tries();
            else if (what == "fauteuils") yield return Chairs();
            else if (what == "hauts") yield return Tops();
            else if (what == "noms") yield return Names();
            else if (what == "bras") yield return Arms();
            else if (what == "perf") yield return Perf();
            else if (what == "radio") yield return Player();
            else if (what == "themes") yield return Skins();
            else if (what == "camera") yield return Camera_();
            else if (what == "menu") yield return Menu_();
            else if (what == "yamin") yield return Social();
            else if (what == "yvip") yield return Member();
            else if (what == "cadeaux") yield return Gifts();
            else if (what == "missions") yield return Quests();
            else if (what == "explorer") yield return Atlas_();
            else if (what == "liens") yield return Ties_();
            else if (what == "roles") yield return Ranks();
            else _check(false, "essai inconnu : " + what);
        }

        // --- Souris -------------------------------------------------------------------------------

        void Send(bool down, bool right = false)
        {
            var s = new MouseState { position = _at };
            if (down) s = s.WithButton(right ? MouseButton.Right : MouseButton.Left);
            InputSystem.QueueStateEvent(_mouse, s);
        }

        /// L'interface d'Unity ignore les clics quand une autre fenêtre est devant : l'essai attend de revenir au premier plan.
        IEnumerator Front()
        {
            if (Application.isFocused || Application.isMobilePlatform) yield break;
            float since = Time.realtimeSinceStartup;
            Debug.Log("YAM attente : une autre fenêtre est devant");
            for (int n = 0; !Application.isFocused && Time.realtimeSinceStartup - since < 60; n++)
            {
#if UNITY_STANDALONE_WIN
                if (n % 120 == 60) SetForegroundWindow(Game);
#endif
                yield return null;
            }
            Debug.Log($"YAM reprise après {Time.realtimeSinceStartup - since:0.0} s");
            yield return new Pause(0.2f);
        }

        IEnumerator ClickAt(Vector2 screen, bool right = false)
        {
            yield return Front();
            _at = screen;
            Send(false);
            yield return null;
            yield return null;
            Send(true, right);
            yield return null;
            yield return null;
            Send(false);
            yield return null;
            yield return null;
        }

        static Vector2 Screen_(Vector2 panel) => new Vector2(panel.x, Hud.Full.y - panel.y) * Screen.width / Hud.Full.x;

        static VisualElement Find(string what, VisualElement under = null) => (under ?? H.Root).Query<VisualElement>().Where(e => (e is Button b && (b.text == what || b.Query<Label>().Where(l => l.text == what).First() != null) || e.name == what) && Visible(e)).ToList().LastOrDefault();

        static bool Visible(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return e.worldBound.width > 1;
        }

        /// Clique un bouton comme un joueur : il doit exister, être actif et vraiment sous la souris.
        IEnumerator Click(string what, VisualElement under = null)
        {
            VisualElement e = null;
            for (float t = 0; t < 2 && (e = Find(what, under)) == null; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f)) yield return null;
            _check(e != null, "bouton présent : " + what);
            if (e != null) yield return Click(e, what);
        }

        IEnumerator Click(VisualElement e, string what)
        {
            for (var s = e.GetFirstAncestorOfType<ScrollView>(); s != null; s = s.GetFirstAncestorOfType<ScrollView>())
            {
                s.ScrollTo(e);
                yield return null;
                yield return null;
            }
            _check(e.enabledInHierarchy, "bouton actif : " + what);
            var hit = e.panel?.Pick(e.worldBound.center);
            _check(hit != null && (hit == e || e.Contains(hit)), $"bouton à portée : {what} (sous la souris : {hit?.name} {hit?.GetType().Name})");
            yield return ClickAt(Screen_(e.worldBound.center));
            yield return new Pause(0.12f);
        }

#if UNITY_STANDALONE_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(IntPtr window, uint what, IntPtr a, IntPtr b);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        static IntPtr Game => System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
#endif

        /// Touche un champ puis écrit comme le fait le système : caractères envoyés à la fenêtre sous Windows.
        IEnumerator Write(TextField field, string text)
        {
            yield return ClickAt(Screen_(field.worldBound.center));
            field.value = "";
            yield return new Pause(0.2f);
#if UNITY_STANDALONE_WIN
            var w = Game;
            foreach (char c in text) { PostMessageW(w, 0x102, (IntPtr)c, (IntPtr)1); yield return null; }
            yield return Until(() => field.value == text, "texte saisi : " + text);
            if (field.value != text) { Debug.Log("YAM reçu : " + field.value + " (" + string.Join(" ", field.value.Select(c => ((int)c).ToString("x"))) + ")"); field.value = text; }
#else
            field.value = text;
#endif
        }

        /// Cases autour de la personne : # bloquée, w mur sans blocage, o trajet, P quelqu'un.
        void Around_()
        {
            var at = Vector2Int.RoundToInt(W.Me.Pos);
            var text = $"YAM trajet {string.Join(" ", W.Me.Route)}, but ";
            for (int y = at.y - 6; y <= at.y + 6; y++)
            {
                text += "\nYAM ";
                for (int x = at.x - 9; x <= at.x + 9; x++)
                {
                    var t = new Vector2Int(x, y);
                    text += t == at ? "M" : W.People.Values.Any(p => Vector2Int.RoundToInt(p.Pos) == t) ? "P" : W.Me.Route.Any(r => Vector2Int.RoundToInt(r) == t) ? "o" : W.Grid.Solid(t) ? "#" : W.Walls.Any(r => r.Contains(t)) ? "w" : ".";
                }
            }
            Debug.Log(text);
        }

        IEnumerator Until(Func<bool> ok, string label, float most = 5)
        {
            for (float t = 0; t < most && !ok(); t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) yield return null;
            if (!ok() && W?.Me != null) Around_();
            if (!ok() && W?.Me != null) Debug.Log($"YAM bloqué ({label}) : en {W.Me.Pos}, marche {W.Me.Walking}, état {W.Me.State}, devant {Application.isFocused}, messages : {string.Join(" | ", _said)}");
            _check(ok(), label);
        }

        // --- Création, sécurité et chat --------------------------------------------------------------

        IEnumerator Creation()
        {
            H.CreatorWindow();
            yield return new Pause(2);
            yield return _shot("creation");
            yield return ClickAt(new Vector2(5, 5));
            _check(H.Window != null, "la création ne se ferme pas d'un clic dehors");
            yield return Click("Entrer dans YAM World");
            _check(P.S("name") == "", "pseudo vide refusé");
            yield return Click("Cheveux");
            yield return Click(H.Window.Query<Button>().Where(b => b.userData is string s && s.StartsWith("hair_")).ToList()[3], "coiffure");
            yield return Click("Fauteuil");
            yield return Click(H.Window.Query<Button>().Where(b => b.userData as string == "chair_ville").First(), "fauteuil");
            yield return Click("Tenue au hasard");
            yield return Write(H.Window.Q<TextField>(), "Zouk");
            yield return _shot("pseudo");
            yield return Click("Entrer dans YAM World");
            yield return Until(() => P.S("name") == "Zouk", "personnage créé avec le clavier du système : " + P.S("name"));
            _check(P.O("look").S("chair") == "chair_ville", "fauteuil gardé");
            _check(P.I("coins") == 150 && P.I("iams") == 2500, $"cadeau de bienvenue : {P.I("coins")} YAMS et {P.I("iams")} IAMS");
            _check(H.Window.Q("piece-yams") != null && H.Window.Q("piece-iams") != null, "les deux monnaies sont dans la fenêtre");
            yield return new Pause(0.5f);
            Fits("bienvenue", H.Window.Query<Button>().ToList().Cast<VisualElement>().Append(H.Window.Q("cadeau-yams")).Append(H.Window.Q("cadeau-iams")).ToList());
            yield return _shot("bienvenue");
            yield return Click("C'est parti");
            yield return Click("Porte-monnaie");
            yield return new Pause(0.3f);
            yield return _shot("cadeau_portemonnaie");
            yield return Click("Fermer");
            _check(H.Window == null, "bienvenue fermée");
            // Chat guidé, puis libre.
            yield return Click("Expressions");
            yield return _shot("expressions");
            yield return Click((string)Catalogue.Emotes["wave"]);
            yield return Until(() => W.Me.Avatar.Emote == "wave", "expression jouée");
            yield return Click("Phrases rapides");
            yield return Click(Catalogue.Quick[0]);
            yield return _shot("phrase");
            _check(H.Root.Query<Label>().Where(l => l.text == Catalogue.Quick[0] && l.ClassListContains("parole")).First() != null, "bulle au-dessus de la tête");
            yield return Click("Réglages");
            yield return Click("Chat guidé");
            yield return Until(() => !P.B("guided"), "chat guidé désactivé");
            yield return Click("Fermer");
            foreach (var text in new[] { "bonjour", "Été à Noël 😀 ❤️ 👍🏽", "你好 こんにちは 안녕", "Привет Γειά مرحبا" })
            {
                yield return Write(H.Bars[3].Q<TextField>(), text);
                yield return Click("Envoyer");
                yield return Until(() => H.Root.Query<Label>().Where(l => l.text == "Zouk : " + text).First() != null, "message envoyé et affiché : " + text);
                yield return new Pause(1.2f);
            }
            yield return _shot("langues");
            var chat = H.Bars[3].Q<TextField>();
            GUIUtility.systemCopyBuffer = "collé 😀";
            yield return ClickAt(Screen_(chat.worldBound.center));
            using (var e = ExecuteCommandEvent.GetPooled("Paste")) { e.target = chat.Q<TextElement>(); chat.Q<TextElement>().SendEvent(e); }
            yield return Until(() => chat.value == "collé 😀", "coller : " + chat.value);
            chat.value = "";
            // Personne : fenêtre, signalement, blocage.
            for (int i = 0; i < 30 && H.Window == null; i++)
            {
                var other = W.People.Values.Where(p => !p.IsMe).OrderBy(p => p.Walking).ElementAt(i % W.People.Values.Count(p => !p.IsMe));
                var at = W.Rig.Cam.WorldToScreenPoint(other.transform.position + Vector3.up * other.Tall * 0.55f);
                if (!other.Walking && !W.OverUi(at)) yield return ClickAt(at);
                yield return new Pause(0.3f);
            }
            _check(H.Window != null && W.People.Values.Any(p => p.Name == H.Window.Title), "clic sur une personne : " + H.Window?.Title);
            yield return _shot("personne");
            if (H.Window == null) yield break;
            var pid = W.People.Values.First(p => p.Name == H.Window.Title).Pid;
            yield return Click("Signaler");
            yield return Click((string)Catalogue.Reasons.First().Value);
            yield return _shot("signalement");
            yield return Click("Bloquer");
            yield return Until(() => P.O("blocked").ContainsKey(pid) && !W.People.ContainsKey(pid), "personne bloquée et invisible");
            yield return Click("Réglages");
            yield return Click("Débloquer");
            yield return Until(() => P.O("blocked").Count == 0, "personne débloquée");
            yield return ClickAt(new Vector2(6, 6));
            _check(H.Window == null, "clic dehors : fenêtre fermée");
        }

        // --- Noms des personnes cachées -----------------------------------------------------------------

        IEnumerator Names()
        {
            yield return new Pause(1);
            foreach (var chair in new[] { "", "chair_ville" })
            {
                yield return Partie.Act("set_look", new Obj { ["look"] = P.O("look").Copy().With("chair", chair) }, true);
                foreach (bool near in new[] { true, false })
                {
                    W.Rig.SetThird(near);
                    yield return new Pause(1.5f);
                    string how = (chair == "" ? "debout" : "en fauteuil") + (near ? ", vue proche" : ", vue de dessus");
                    var other = W.People.Values.First(p => !p.IsMe && p.State != "sit");
                    // Garde la personne à cet endroit, vue depuis la caméra : derrière (+) ou devant (-), et sur le côté.
                    IEnumerator Hold(float back, float side)
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            Vector3 f = W.Rig.Cam.transform.forward, r = W.Rig.Cam.transform.right;
                            f.y = 0;
                            other.transform.position = W.Me.transform.position + f.normalized * back + r * side;
                            yield return null;
                        }
                    }
                    float behind = near ? 1.2f : 0.35f;
                    yield return Hold(behind, 0);
                    _check(!H.Named(other.Pid), "nom masqué derrière moi, " + how);
                    _check(H.Named(W.Me.Pid), "mon nom reste affiché, " + how);
                    yield return Hold(behind, 0);
                    yield return _shot("cache-" + (chair == "" ? "debout" : "fauteuil") + (near ? "-proche" : "-dessus"));
                    yield return Hold(behind, 1.1f);
                    _check(H.Named(other.Pid), "nom affiché à côté de moi, " + how);
                    yield return Hold(-0.6f, 0);
                    _check(H.Named(other.Pid) && H.Named(W.Me.Pid), "noms affichés quand la personne est devant moi, " + how);
                }
            }
        }

        // --- Boutique, maison, voyage ------------------------------------------------------------------

        IEnumerator Floor(int x, int y, bool right = false) => ClickAt(W.Rig.Cam.WorldToScreenPoint(Rep.Tile(new Vector2(x, y))), right);

        IEnumerator Home()
        {
            yield return Click("Carte");
            yield return Click(H.Window.Query<Button>().Where(b => b.text == "Y aller").ToList()[1], "Y aller, café");
            yield return Until(() => Partie.Room.S("id") == "cafe", "voyage par la carte : " + Partie.Room.S("id"));
            yield return Click("Boutique");
            var item = Catalogue.Furniture.First(f => ((Obj)f.Value).I("price") > 0 && ((Obj)f.Value).I("price") <= 60 && Catalogue.Footprint(f.Key, 0) == Vector2Int.one && !Catalogue.Flat(f.Key));
            var name = ((Obj)item.Value).S("name");
            int coins = P.I("coins"), had = P.O("furniture").I(item.Key);
            yield return Click("Meubles");
            yield return Click("Voir : " + name);
            yield return Click("Payer en YAMS");
            yield return Click("Confirmer");
            yield return Until(() => P.O("furniture").I(item.Key) == had + 1 && P.I("coins") == coins - ((Obj)item.Value).I("price"), "achat : " + name);
            yield return Click("Fermer");
            yield return Click("Porte-monnaie");
            yield return _shot("portemonnaie");
            yield return Click("Fermer");
            yield return Click("Maison");
            yield return Until(() => Partie.AtHome && W.Editing, "aménagement ouvert");
            yield return new Pause(1);
            yield return _shot("amenager");
            List<Obj> Items() => P.O("home").L("items").Cast<Obj>().ToList();
            int before = Items().Count;
            yield return Click("Placer : " + name);
            _at = W.Rig.Cam.WorldToScreenPoint(Rep.Tile(new Vector2(6, 5)));
            Send(false);
            yield return new Pause(0.2f);
            yield return _shot("placer");
            yield return Click("Tourner");
            yield return Floor(6, 5);
            yield return Until(() => Items().Count == before + 1, "meuble posé");
            var put = Items().LastOrDefault();
            _check(put != null && put.I("x") == 6 && put.I("y") == 5 && put.I("rot") == 1, $"à la bonne place et tourné : {put?.I("x")},{put?.I("y")} r{put?.I("rot")}");
            if (W.Editing && Find("Annuler") != null) yield return Click("Annuler");
            var f = W.Place.Furniture[put.I("uid")];
            yield return ClickAt(W.Rig.Cam.WorldToScreenPoint(f.transform.position + Vector3.up * f.Height * 0.5f));
            _check(Find("Remettre dans la réserve") != null, "meuble choisi d'un clic");
            yield return Floor(3, 6, true); // clic droit : tourne
            yield return Floor(3, 6);
            put = Items().First(i => i.I("uid") == put.I("uid"));
            _check(put.I("x") == 3 && put.I("y") == 6 && put.I("rot") == 2, $"meuble déplacé et tourné au clic droit : {put.I("x")},{put.I("y")} r{put.I("rot")}");
            f = W.Place.Furniture[put.I("uid")];
            yield return ClickAt(W.Rig.Cam.WorldToScreenPoint(f.transform.position + Vector3.up * f.Height * 0.5f));
            yield return Click("Remettre dans la réserve");
            yield return Until(() => Items().Count == before && P.O("furniture").I(item.Key) == had + 1, "meuble rangé");
            int floor = P.O("home").I("floor");
            yield return Click("Sol : " + ((Obj)Catalogue.Floors[floor]).S("name"));
            yield return Until(() => P.O("home").I("floor") == (floor + 1) % Catalogue.Floors.Count, "sol changé");
            yield return _shot("sol");
            yield return Click("Terminer");
            _check(!W.Editing, "aménagement terminé");
            yield return Click("Agenda");
            yield return _shot("agenda");
            yield return Click("Participer");
            yield return Until(() => H.Window?.Title == "Mini-jeux" || H.Window == null && !Partie.AtHome, "événement ouvert");
            _check(H.Window?.Title == "Mini-jeux" || H.Window == null && !Partie.AtHome, "participer à l'événement");
            // La caméra et la course à la souris seule.
            float yaw = W.Rig.Yaw;
            H.CloseWindow();
            yield return Click("Tourner la vue à droite");
            _check(Mathf.Abs(W.Rig.Yaw - yaw - 45) < 1, "vue tournée");
            yield return Click("Toujours courir");
            _check(Reglages.B("run"), "course activée");
            yield return Click("Changer de caméra");
            _check(W.Rig.Third, "troisième personne");
        }

        // --- Mini-jeux ------------------------------------------------------------------------------------

        IEnumerator Games()
        {
            yield return Click("Jeux");
            yield return Until(() => H.Window?.Title == "Mini-jeux", "mini-jeux ouverts");
            yield return Click(H.Window.Query<Button>().Where(b => b.text == "Jouer").ToList()[Catalogue.Games.Keys.ToList().FindIndex(k => k != "harvest")], "Jouer, mémo");
            yield return Until(() => H.Window?.Q<Memo>() != null, "mémo ouvert");
            yield return new Pause(1.5f);
            var memo = H.Window.Q<Memo>();
            var cards = memo.Query<Button>().ToList();
            // Une erreur volontaire, puis toutes les paires.
            yield return Click(cards[0], "carte");
            yield return Click(cards.First(c => !Equals(c.userData, cards[0].userData)), "carte différente");
            yield return _shot("memo");
            yield return new Pause(1);
            int coins = P.I("coins"), iams = P.I("iams");
            foreach (var pair in cards.GroupBy(c => c.userData))
                foreach (var c in pair) yield return Click(c, "carte " + pair.Key);
            yield return Until(() => H.Window?.Title == "Partie terminée", "mémo terminé");
            _check(P.I("iams") > iams && P.I("coins") == coins, $"IAMS gagnés au mémo : {P.I("iams") - iams}, YAMS inchangés");
            yield return _shot("fin_memo");
            yield return Click("Fermer");
            yield return Click("Jeux");
            yield return Until(() => H.Window?.Title == "Mini-jeux", "mini-jeux ouverts");
            yield return Click(H.Window.Query<Button>().Where(b => b.text == "Jouer").ToList()[Catalogue.Games.Keys.ToList().IndexOf("harvest")], "Jouer, récolte");
            var game = H.Window.Q<Recolte>();
            iams = P.I("iams");
            float t0 = Time.realtimeSinceStartup;
            bool shot = false;
            while (H.Window?.Title != "Partie terminée" && Time.realtimeSinceStartup - t0 < 36)
            {
                var r = game.worldBound;
                if (r.width > 1) _at = Screen_(new Vector2(r.x + r.width * game.Best, r.y + r.height * 0.85f));
                Send(false);
                if (!shot && Time.realtimeSinceStartup - t0 > 10) { shot = true; yield return _shot("recolte"); }
                yield return null;
            }
            _check(game.Score > 5, "ignames récoltées à la souris : " + game.Score);
            _check(H.Window?.Title == "Partie terminée" && P.I("iams") > iams && P.I("coins") == coins && P.I("iams_today") <= 200, $"IAMS gagnés à la récolte : {P.I("iams") - iams}, YAMS inchangés");
        }

        // --- Studios --------------------------------------------------------------------------------------------

        IEnumerator Hub_()
        {
            var hub = (HubEssai)VroidHub.Source;
            string Worn() => W.Me.Avatar.OwnFile;
            Button CardOf(string id) => H.Window.Query<Button>().Where(b => b.userData as string == id).First();
            if (Options.Get("hub") == "connu")
            {
                // Relance du jeu : l'avatar choisi revient seul.
                yield return Until(() => Worn() == Reglages.S("model") && VroidHub.Is(Worn()), "avatar VRoid Hub retrouvé au lancement", 15);
                yield return new Pause(1.5f);
                yield return _shot("relance");
                yield break;
            }
            int files = System.IO.Directory.GetFiles(Reglages.Folder, "*.vrm", System.IO.SearchOption.AllDirectories).Length;
            H.StudioWindow();
            yield return new Pause(1);
            var a = H.Window.Q<StudioAvatar>();
            yield return Click("VRoid Hub", a);
            yield return _shot("connexion");
            // Attente du navigateur, abandonnée puis reprise.
            yield return Click("Se connecter avec pixiv");
            yield return _shot("attente");
            yield return Click("Ne plus attendre");
            _check(!VroidHub.Waiting && !VroidHub.Connected, "attente abandonnée");
            hub.Manual = true;
            yield return Click("Se connecter avec pixiv");
            yield return Write(H.Window.Q<TextField>(), "code-123");
            yield return _shot("code");
            yield return Click("Valider");
            yield return Until(() => VroidHub.Connected && hub.Typed == "code-123", "connexion avec un code");
            yield return Until(() => CardOf("essai0") != null, "mes avatars affichés");
            _check(CardOf("essai19") != null && CardOf("essai20") == null, "vingt avatars à la fois");
            yield return new Pause(0.5f);
            yield return _shot("liste");
            _check(hub.Downloads == 0, "aucun avatar téléchargé avant le choix");
            yield return Click("Voir plus");
            yield return Until(() => CardOf("essai23") != null, "suite de la liste");
            yield return Click("Avatars aimés");
            yield return Until(() => CardOf("essai100") != null, "avatars aimés affichés");
            foreach (var id in new[] { "essai101", "essai102", "essai103", "essai104" }) _check(CardOf(id) == null, "avatar non permis masqué : " + id);
            yield return _shot("aimes");
            yield return Click("Mes avatars");
            yield return Until(() => CardOf("essai0") != null, "retour à mes avatars");
            yield return Click(CardOf("essai0"), "Naya du Hub");
            _check(a.Query<Label>().Where(l => l.text == VroidHub.Terms).First() != null && a.Query<Label>().Where(l => l.text.Contains("Auteur : Zouk")).First() != null, "conditions et auteur affichés");
            _check(hub.Downloads == 0, "conditions affichées avant le téléchargement");
            yield return _shot("conditions");
            // Panne pendant le chargement.
            hub.Offline = true;
            yield return Click("J'accepte, charger l'avatar");
            yield return Until(() => !a.Busy, "panne signalée");
            _check(a.Chosen.File_ == "", "avatar YAM gardé pendant la panne");
            yield return _shot("panne");
            hub.Offline = false;
            hub.Slow = true;
            hub.Broken = true;
            yield return Click(CardOf("essai0"), "Naya du Hub");
            yield return Click("J'accepte, charger l'avatar");
            yield return new Pause(1.6f);
            yield return _shot("telechargement");
            yield return Until(() => !a.Busy && a.Chosen.File_ == "vroidhub:essai0", "avatar du Hub chargé", 20);
            hub.Slow = false;
            yield return new Pause(1);
            yield return _shot("apercu");
            yield return Click("Expressions", a);
            yield return Click("Joie", a);
            _check(a.Stage.Avatar.Body.Face.Has("happy"), "expressions de l'avatar du Hub");
            yield return Click("Gestes", a);
            yield return Click("Assis", a);
            yield return Click("Fiche", a);
            _check(a.Query<Label>().Where(l => l.text == VroidHub.Terms).First() != null && a.Query<Button>().Where(b => b.text == "Supprimer de la bibliothèque" || b.text == "Renommer").First() == null, "fiche : conditions, sans copie locale");
            yield return _shot("fiche");
            yield return Click("Porter cet avatar");
            yield return Until(() => Worn() == "vroidhub:essai0" && Reglages.S("model") == Worn(), "avatar du Hub porté", 15);
            _check(hub.Downloads == 1, "un seul téléchargement : " + hub.Downloads);
            _check(hub.Repaired == 1, "copie locale illisible : jetée une fois, avatar retéléchargé");
            yield return new Pause(1.5f);
            yield return _shot("porte");
            W.Me.Avatar.Play("dance_swing");
            yield return new Pause(1.5f);
            yield return _shot("danse");
            // Fauteuil roulant.
            _ = Partie.Act("set_look", new Obj { ["look"] = P.O("look").With("chair", "chair_ville") });
            yield return Until(() => W.Me.Avatar.Rolling && Worn() == "vroidhub:essai0", "fauteuil roulant avec un avatar du Hub", 10);
            yield return new Pause(1.5f);
            yield return _shot("fauteuil");
            // Tenue : l'avatar du Hub n'est pas modifiable.
            yield return Click("Tenue");
            var s = H.Window.Q<StudioMode>();
            yield return Until(() => s.Section == "Matériaux", "studio de mode avec un avatar du Hub");
            yield return new Pause(0.5f);
            _check(s.Query<Bascule>().First() == null && s.Query<Label>().Where(l => l.text.StartsWith("Un avatar VRoid Hub se porte")).First() != null, "avatar du Hub non modifiable");
            yield return _shot("tenue");
            yield return Click("Fermer");
            // Rien n'a été écrit par YAM World.
            _check(System.IO.Directory.GetFiles(Reglages.Folder, "*.vrm", System.IO.SearchOption.AllDirectories).Length == files, "aucun fichier VRM écrit");
            // L'importation locale reste disponible.
            H.StudioWindow();
            yield return new Pause(1);
            a = H.Window.Q<StudioAvatar>();
            yield return Until(() => !a.Busy, "studio rouvert", 10);
            _check(a.Chosen.File_ == "vroidhub:essai0" && a.Chosen.Name == "Naya du Hub", "avatar du Hub retrouvé dans le studio");
            a.ImportFile(System.IO.Path.Combine(Catalogue.Root, "avatars", "sol.vrm"));
            yield return Until(() => !a.Busy && a.Chosen.File_.StartsWith(Bibliotheque.Root), "importation locale d'un VRM", 15);
            yield return Click("Porter cet avatar");
            yield return Until(() => Worn().StartsWith(Bibliotheque.Root), "avatar local porté", 10);
            // Session expirée, puis déconnexion.
            H.StudioWindow();
            yield return new Pause(1);
            a = H.Window.Q<StudioAvatar>();
            yield return Until(() => !a.Busy, "studio prêt", 10);
            hub.Expired = true;
            yield return Click("VRoid Hub", a);
            yield return Until(() => !VroidHub.Connected, "session expirée");
            yield return new Pause(0.4f);
            yield return _shot("expiree");
            hub.Manual = false;
            yield return Click("Se connecter avec pixiv");
            yield return new Pause(0.3f);
            hub.Answer();
            yield return Until(() => VroidHub.Connected && CardOf("essai1") != null, "reconnexion par le navigateur");
            yield return Click(CardOf("essai1"), "Sol du Hub");
            yield return Click("J'accepte, charger l'avatar");
            yield return Until(() => !a.Busy && a.Chosen.File_ == "vroidhub:essai1", "deuxième avatar", 15);
            yield return Click("Porter cet avatar");
            yield return Until(() => Worn() == "vroidhub:essai1", "deuxième avatar porté", 10);
            H.StudioWindow();
            yield return new Pause(1);
            a = H.Window.Q<StudioAvatar>();
            yield return Until(() => !a.Busy, "studio prêt encore", 10);
            yield return Click("VRoid Hub", a);
            yield return new Pause(0.5f);
            yield return Click("Libérer l'espace");
            _check(hub.Cleared == 1, "cache vidé");
            yield return Click("Se déconnecter");
            yield return Until(() => !VroidHub.Connected && Reglages.S("model") == "" && Worn() == "" && hub.Cleared == 2, "déconnexion : avatar YAM remis, cache vidé");
            yield return new Pause(1);
            yield return _shot("deconnecte");
            // Pour l'essai de relance.
            Reglages.Put("model", "vroidhub:essai1");
        }

        IEnumerator Studio()
        {
            var dir = Options.Get("modeles");
            var gear = Options.Get("accessoire");
            yield return Click("Tenue");
            var s = H.Window.Q<StudioMode>();
            yield return Click("Vêtements");
            var free = s.Query<Button>().Where(b => b.userData is string u && u.StartsWith("top_") && Catalogue.Wear.O(u).I("price") == 0 && u != s.Look.S("top")).First();
            var top = (string)free.userData;
            yield return Click(free, top);
            _check(s.Look.S("top") == top, "haut choisi");
            yield return Click((string)Catalogue.Data.L("FINISHES")[2]);
            _check(s.Look.I("top_mat") == 2, "matière choisie");
            yield return Click(s.Query<Button>().Where(b => b.name == "Couleur 5").First(), "Couleur 5");
            _check(s.Look.I("top_color") == 4, "couleur choisie");
            yield return Click((string)Catalogue.Data.L("MOTIFS")[3]);
            _check(s.Look.I("top_tex") == 3, "motif choisi");
            yield return new Pause(1.5f);
            yield return _shot("vetements");
            yield return Click("Mes tenues");
            yield return Click("Enregistrer la tenue affichée");
            _check(Bibliotheque.Entries().Count(e => e.Look != null) == 1, "tenue enregistrée");
            yield return _shot("tenues");
            yield return Click("Porter cette tenue");
            yield return Until(() => H.Window == null && P.O("look").S("top") == top, "tenue portée");
            if (dir == "") yield break;
            // Importation par le choix de fichier.
            yield return Click("Studio");
            yield return Click("Importer un VRM, GLB ou glTF");
            yield return new Pause(0.4f);
            yield return _shot("fichiers");
            Choix.Now.Go(dir);
            yield return null;
            yield return Click("m1.vrm");
            var a = H.Window.Q<StudioAvatar>();
            yield return Until(() => !a.Busy && a.Chosen.File_ != "", "avatar importé", 20);
            yield return new Pause(2);
            foreach (var tab in new[] { "Expressions", "Gestes", "Fiche", "VRoid Hub" })
            {
                yield return Click(tab, a);
                if (tab == "Gestes") yield return Click("Danse");
                yield return _shot(tab.Replace(" ", ""));
            }
            yield return Click("Bibliothèque");
            yield return Click("Porter cet avatar");
            yield return Until(() => W.Me.Avatar.OwnFile != "" && W.Me.Avatar.OwnFile == Reglages.S("model"), "avatar importé porté dans le monde", 10);
            yield return new Pause(2);
            yield return _shot("porte");
            yield return Click("Tenue");
            s = H.Window.Q<StudioMode>();
            yield return Until(() => s.Section == "Matériaux", "retouches de l'avatar importé");
            yield return new Pause(0.6f);
            yield return _shot("materiaux");
            yield return Click("Avatar YAM");
            yield return Click("Importer");
            foreach (var file in System.IO.Directory.GetFiles(dir, "*.vrm").OrderBy(f => f))
            {
                int had = Penderie.Pieces().Count;
                s.ImportFile(file, true);
                yield return new Pause(0.3f);
                yield return Until(() => !s.Busy, "import de vêtements fini", 20);
                Debug.Log($"YAM vêtements {System.IO.Path.GetFileName(file)} : {Penderie.Pieces().Count - had} pièces, {s.Status}");
            }
            _check(Penderie.Pieces().Count > 0, "vêtements importés");
            yield return new Pause(2);
            yield return _shot("importes");
            foreach (bool clothes in new[] { true, false })
            {
                s.ImportFile(System.IO.Path.Combine(dir, "absent.glb"), clothes);
                yield return Until(() => !s.Busy && s.Status != "", "fichier disparu : " + s.Status);
            }
            if (gear != "")
            {
                s.ImportFile(gear, false);
                yield return Until(() => !s.Busy && s.Style.L("gear").Count == 1, "accessoire importé : " + s.Status, 20);
                yield return new Pause(0.5f);
                yield return _shot("accessoire");
            }
            s.ShowSection("Vêtements", "top");
            s.Put("top", "top_tee");
            s.SetPicture("top", System.IO.Path.Combine(Catalogue.Root, "avatars", "naya.png"));
            _check(s.Style.O("paint").O("top")?.ContainsKey("picture") == true, "image personnelle posée");
            yield return new Pause(1.5f);
            yield return _shot("image");
            _check(Penderie.Decent(s.Stage.Avatar.Body.Worn), "avatar toujours habillé");
            yield return Click("Porter cette tenue");
            yield return Until(() => H.Window == null, "retouches enregistrées");
        }

        // --- Introduction ------------------------------------------------------------------------------------

        IEnumerator Opening()
        {
            var how = Options.Get("intro", "complete");
            var intro = Jeu.Ouverture;
            _check(intro != null && Intro.Active, "introduction affichée");
            var shots = new List<(float at, Texture2D pic)>();
            var frames = new List<float>();
            float worst = 0, worstLoad = 0, next = 0, born = Time.realtimeSinceStartup - intro.Age, end = 0, asked = 0;
            bool acted = false, inside = true, heard = false;
            float hit = -1, silent = -1, left = -1;
            var jingle = intro.Sound;
            bool quiet = Reglages.B("muted") || Appareil.Silencieux || Reglages.F("jingle") <= 0;
            _check(jingle.Source.clip != null && jingle.Source.clip.length > 4.9f && jingle.Source.spatialBlend == 0 && !jingle.Source.loop, "jingle prêt, en 2D et sans boucle");
            var sound = new float[256];
            var end_ = new WaitForEndOfFrame();
            while (intro != null)
            {
                yield return end_;
                if (intro == null) break;
                float dt = Time.unscaledDeltaTime;
                var src = jingle.Source;
                if (src.isPlaying) { AudioListener.GetOutputData(sound, 0); heard |= sound.Any(v => Mathf.Abs(v) > 0.005f); }
                if (hit < 0 && src.isPlaying && src.time >= Jingle.Accent) hit = intro.At;
                if (intro.Skipped && left < 0) left = Time.realtimeSinceStartup;
                if (left > 0 && silent < 0 && !src.isPlaying) silent = Time.realtimeSinceStartup - left;
                if (intro.At > Intro.First) { worst = Mathf.Max(worst, dt); frames.Add(dt); if (dt > 0.025f && how != "images") Debug.Log($"YAM à-coup : {dt * 1000:0} ms à {intro.At:0.00} s, image {Time.frameCount}, mémoire {GC.CollectionCount(0)}, prêt {intro.Loaded()}"); } else worstLoad = Mathf.Max(worstLoad, dt);
                var r = intro.Picture.worldBound;
                var panel = intro.Skip.panel.visualTree.worldBound;
                inside &= !(r.width > 0) || intro.Leaving || intro.Drawn <= Mathf.Min(Screen.width, Screen.height) * 0.98f && r.xMin >= -1 && r.yMin >= -1 && r.xMax <= panel.width + 1 && r.yMax <= panel.height + 1 && Mathf.Abs(r.center.x - panel.width / 2) < 1 && Mathf.Abs(r.center.y - panel.height / 2) < 1;
                end = intro.Age;
                if (how == "images" && end >= next) { next = end + 0.09f; shots.Add((end, ScreenCapture.CaptureScreenshotAsTexture())); }
                // Le bouton est essayé en pleine animation, la touche dès le début.
                if (acted || intro.At < (how == "touche" ? 0.45f : 1.2f)) continue;
                asked = Time.realtimeSinceStartup;
                if (how == "clic")
                {
                    acted = true;
                    var c = intro.Skip.worldBound.center;
                    yield return ClickAt(new Vector2(c.x, panel.height - c.y) * Screen.width / panel.width);
                    _check(intro == null || intro.Skipped, "bouton Passer");
                }
                else if (how == "touche")
                {
                    acted = true;
                    var k = InputSystem.AddDevice<Keyboard>("Clavier d'essai");
                    InputSystem.QueueStateEvent(k, new KeyboardState(Key.Space));
                    yield return null;
                    InputSystem.QueueStateEvent(k, new KeyboardState());
                    yield return null;
                    _check(intro == null || intro.Skipped, "touche pour passer");
                }
            }
            float took = Time.realtimeSinceStartup - born;
            Debug.Log($"YAM ouverture ({how}, {Screen.width}x{Screen.height}) : {took:0.00} s, image la plus longue {worst * 1000:0} ms en animation, {worstLoad * 1000:0} ms au chargement");
            if (frames.Count > 0 && how != "images") Debug.Log($"YAM fluidité : {frames.Count / frames.Sum():0} img/s en moyenne, 95 % des images sous {frames.OrderBy(f => f).ElementAt((int)(frames.Count * 0.95f)) * 1000:0.0} ms, {frames.Count(f => f > 0.025f)} image(s) au-delà de 25 ms sur {frames.Count}");
            _check(inside, "logo centré et entier");
            Debug.Log($"YAM jingle : accent à {hit:0.00} s de l'animation, logo YAM World formé à {Intro.First + Intro.Play * 0.85f:0.00} s, silence {silent:0.00} s après « Passer »");
            if (quiet) _check(!heard && hit < 0, "son coupé : aucun jingle");
            else if (how == "clic" || how == "touche") _check(silent >= 0 && silent < 0.4f, $"jingle arrêté avec l'introduction : {silent:0.00} s");
            else
            {
                _check(heard, "jingle entendu");
                if (how != "images") _check(Mathf.Abs(hit - Intro.First - Intro.Play * 0.85f) < 0.12f, $"accent sur l'arrivée du logo YAM World : {hit:0.00} s");
            }
            if (how == "clic" || how == "touche") {
                float wait = Time.realtimeSinceStartup - asked;
                Debug.Log($"YAM passer : jeu affiché {wait:0.00} s après l'appui");
                _check(how == "clic" ? wait < 1.1f : took < 2.8f, $"passée rapidement : {wait:0.00} s après l'appui, {took:0.00} s en tout");
            }
            else _check(took >= 3 && took <= 5.2f, $"durée de 3 à 5 s : {took:0.00} s");
            _check(!Intro.Active && H != null && W.Place != null, "jeu affiché derrière");
            if (P.S("name") == "") _check(H.Window != null, "création du personnage ouverte");
            else _check(W.Me?.Avatar?.Body != null, "avatar déjà chargé");
            yield return _shot("apres");
            if (how != "images") yield break;
            // Flashs : dans chaque zone de l'écran, on compte les allers-retours de luminosité d'au moins 10 %.
            const int gx = 16, gy = 9;
            var last = new float[gx * gy];
            var dir = new int[gx * gy];
            var turns = new List<float>[gx * gy];
            for (int i = 0; i < turns.Length; i++) turns[i] = new List<float>();
            foreach (var (at, pic) in shots)
            {
                var px = pic.GetPixels32();
                for (int c = 0; c < gx * gy; c++)
                {
                    float sum = 0;
                    int n = 0;
                    for (int y = c / gx * pic.height / gy; y < (c / gx + 1) * pic.height / gy; y += 5)
                        for (int x = c % gx * pic.width / gx; x < (c % gx + 1) * pic.width / gx; x += 5)
                        {
                            var q = ((Color)px[y * pic.width + x]).linear;
                            sum += 0.2126f * q.r + 0.7152f * q.g + 0.0722f * q.b;
                            n++;
                        }
                    float v = sum / n;
                    if (at == shots[0].at) { last[c] = v; continue; }
                    if (Mathf.Abs(v - last[c]) >= 0.1f)
                    {
                        int d = v > last[c] ? 1 : -1;
                        if (d != dir[c]) turns[c].Add(at);
                        (dir[c], last[c]) = (d, v);
                    }
                    else if (dir[c] > 0 && v > last[c] || dir[c] < 0 && v < last[c]) last[c] = v;
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Options.Get("essai"), $"i_{at:0.00}.png".Replace(',', '.')), pic.EncodeToPNG());
                UnityEngine.Object.Destroy(pic);
            }
            int most = turns.Max(t => t.Count == 0 ? 0 : t.Max(a => t.Count(b => b >= a && b < a + 1)));
            Debug.Log($"YAM flashs : {shots.Count} images, au plus {most} changement(s) de sens par seconde dans une zone (limite 6, soit 3 flashs)");
            _check(most <= 3, "aucun flash lumineux");
        }

        // --- Musique --------------------------------------------------------------------------------------

        /// Écoute la sortie audio du jeu, telle qu'elle part vers les haut-parleurs.
        class Oreille : MonoBehaviour
        {
            public readonly List<float> Heard = new List<float>();
            public int Channels;
            void OnAudioFilterRead(float[] d, int channels) { Channels = channels; lock (Heard) Heard.AddRange(d); }
        }

        IEnumerator Music()
        {
            var m = Jeu.Ambiance;
            var ear = UnityEngine.Object.FindAnyObjectByType<AudioListener>().gameObject.AddComponent<Oreille>();
            Reglages.Put("muted", true); // les effets coupés ne coupent pas la musique
            Reglages.Put("music", true);
            Reglages.Put("music_volume", 1.0);
            yield return Until(() => m.Day.Playing && m.Level >= 1, "musique de jour lancée");
            _check(!m.Night.Playing, "musique de nuit à l'arrêt");
            // Dans un navigateur, c'est lui qui lit la musique : ses réglages internes n'existent pas ici.
            if (!Fond.Web) _check(m.Day.Now.spatialBlend == 0 && m.Day.Now.clip.loadType == AudioClipLoadType.Streaming, "2D, lue au fil de l'eau");
            if (!Fond.Web) _check(Mathf.Abs(m.Day.Now.clip.length - 91.76f) < 0.1f && Mathf.Abs(m.Night.Now.clip.length - 163) < 0.1f, "morceaux entiers");
            var log = new System.Text.StringBuilder();
            int rate = AudioSettings.outputSampleRate;
            float Mark(string what) { float t; lock (ear.Heard) t = ear.Heard.Count / (float)Mathf.Max(1, ear.Channels) / rate; log.Append(what + " " + t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\n"); return t; }
            yield return new Pause(1);
            // Reprise de la musique de jour.
            m.Day.Jump(7);
            Mark("boucle_jour");
            yield return Until(() => m.Day.Loops == 1, "la musique de jour recommence", 12);
            yield return new Pause(1.5f);
            // Jour vers nuit.
            float from = Time.realtimeSinceStartup;
            Mark("vers_nuit");
            Reglages.Put("daytime", "nuit");
            yield return Until(() => m.Blend >= 0.5f, "fondu à moitié", 8);
            _check(m.Day.Playing && m.Night.Playing && Mathf.Abs(m.Day.Gain - m.Night.Gain) < 0.1f, "les deux musiques se croisent");
            yield return Until(() => m.Blend >= 1, "fondu terminé", 8);
            float took = Time.realtimeSinceStartup - from;
            _check(took > 4.7f && took < 5.5f, $"fondu de 5 secondes : {took:0.00} s");
            yield return null;
            _check(!m.Day.Playing && m.Night.Playing, "seule la musique de nuit reste");
            m.Night.Jump(7);
            Mark("boucle_nuit");
            yield return Until(() => m.Night.Loops == 1, "la musique de nuit recommence", 12);
            yield return new Pause(1.5f);
            // Changement d'avis au milieu du fondu.
            Mark("aller_retour");
            Reglages.Put("daytime", "jour");
            yield return new Pause(2);
            Reglages.Put("daytime", "nuit");
            yield return Until(() => m.Blend >= 1, "retour en plein fondu", 8);
            Mark("fin");
            // Volume, coupure et silencieux.
            Reglages.Put("music_volume", 0.25);
            yield return new Pause(1);
            if (!Fond.Web) _check(Mathf.Abs(m.Night.Now.volume - 0.25f) < 0.01f, $"volume réglable : {m.Night.Now.volume:0.00}");
            Reglages.Put("music", false);
            yield return new Pause(1);
            _check(!m.Night.Playing && !m.Day.Playing, "musique désactivée");
            Reglages.Put("music", true);
            yield return Until(() => m.Night.Playing, "musique réactivée");
            Options.Set("silencieux", "oui");
            yield return new Pause(2);
            if (!Application.isMobilePlatform) _check(!m.Night.Playing, "silencieux respecté"); // sur téléphone, le vrai mode silencieux est essayé à part
            Options.Set("silencieux", "");
            if (Fond.Web) yield break;
            // Haut-parleurs changés en cours de jeu.
            yield return Until(() => m.Night.Playing, "musique de retour");
            foreach (var s in m.GetComponents<AudioSource>()) s.Stop();
            yield return new Pause(0.3f);
            _check(m.Night.Playing, "reprise après une coupure du système");
            float[] all;
            lock (ear.Heard) all = ear.Heard.ToArray();
            var dir = Options.Get("essai");
            var bytes = new byte[all.Length * 4];
            Buffer.BlockCopy(all, 0, bytes, 0, bytes.Length);
            System.IO.File.WriteAllBytes(dir + "/sortie.f32", bytes);
            System.IO.File.WriteAllText(dir + "/sortie.txt", $"{rate} {ear.Channels}\n{log}");
        }

        // --- Réactions vocales ---------------------------------------------------------------------------

        /// Marche vers une personne et la dépasse, jusqu'à obtenir la réaction attendue de notre part ou de la sienne.
        IEnumerator Meet(Func<Personne, bool> which, string kind, string label)
        {
            var v = Jeu.Voix;
            int from = v.Log.Count;
            float least = 9;
            for (float t = 0, ask = 0; t < 60 && !v.Log.Skip(from).Any(l => l.Kind == kind); t += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
            {
                var o = W.People.Values.Where(p => !p.IsMe && which(p)).OrderBy(p => Vector2.Distance(p.Pos, W.Me.Pos)).First();
                least = Mathf.Min(least, Vector2.Distance(o.Pos, W.Me.Pos));
                if (Vector2.Distance(o.Pos, W.Me.Pos) < 2 && !o.Walking && W.Me.Walking) ((LienLocal)Partie.Link).Bots.Hold(o.Pid, 0.8);
                if (Time.time >= ask || !W.Me.Walking && Time.time >= ask - 1.8f)
                {
                    // On traverse, on s'éloigne, puis on revient : une même rencontre ne compte qu'une fois.
                    ask = Time.time + 2.6f;
                    var way = (Vector2)(Quaternion.Euler(0, 0, UnityEngine.Random.Range(-45f, 45f)) * (o.Pos - W.Me.Pos).normalized);
                    var to = Enumerable.Range(0, 24).Select(i => (Vector2)(Quaternion.Euler(0, 0, (i % 2 == 0 ? 1 : -1) * (i / 2) * 15) * way)).Select(d => Vector2Int.RoundToInt(o.Pos + d * 2.8f)).Where(c => W.Grid.Has(c) && !W.Grid.Solid(c)).DefaultIfEmpty(Vector2Int.RoundToInt(o.Pos)).First();
                    Partie.Act("move", new Obj { ["x"] = to.x, ["y"] = to.y }, true);
                }
                yield return null;
            }
            var got = v.Log.Skip(from).FirstOrDefault(l => l.Kind == kind);
            _check(got != null, $"{label} : {(got == null ? "rien" : W.People[got.Pid].Name + ", " + got.Text)} (au plus près {least:0.00})");
        }

        /// Case dont le trajet, depuis notre place, passe au ras d'un meuble. À défaut, une case au hasard.
        Vector2Int Grazing()
        {
            var free = Enumerable.Range(0, W.Grid.Size.x * W.Grid.Size.y).Select(i => new Vector2Int(i % W.Grid.Size.x, i / W.Grid.Size.x))
                .Where(t => !W.Grid.Solid(t) && Vector2.Distance(t, W.Me.Pos) > 2).OrderBy(_ => UnityEngine.Random.value).ToList();
            foreach (var t in free)
            {
                var from = W.Me.Pos;
                foreach (var p in Marcheur.ByTiles(W.Grid, from, new List<Vector2Int> { t }, W.Walls))
                {
                    var step = (p - from).normalized;
                    for (float d = 0; d < Vector2.Distance(from, p); d += 0.05f)
                    {
                        var at = from + step * d;
                        foreach (var r in W.Walls)
                        {
                            var to = new Vector2(Mathf.Clamp(at.x, r.xMin, r.xMax), Mathf.Clamp(at.y, r.yMin, r.yMax)) - at;
                            if (to.magnitude < 0.34f && Vector2.Dot(step, to.normalized) > 0.25f) return t;
                        }
                    }
                    from = p;
                }
            }
            return free[0];
        }

        IEnumerator Voices()
        {
            var v = Jeu.Voix;
            var ear = UnityEngine.Object.FindAnyObjectByType<AudioListener>().gameObject.AddComponent<Oreille>();
            Reglages.Put("muted", true); // les effets coupés ne coupent pas les voix
            Reglages.Put("music", false);
            Reglages.Put("voice_volume", 1.0);
            // Fichiers et niveaux.
            foreach (var s in "FM") foreach (var t in Reactions.Texts.Keys)
            {
                var c = v.Clip(s + "_" + t);
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                Reactions.Measure(d, out float mean, out float peak);
                _check(c.length > 1.5f && mean > (t == "Cri" ? 0.05f : 0.07f) && mean < (t == "Cri" ? 0.075f : 0.105f) && peak <= 0.71f, $"voix {s}_{t} : {c.length:0.00} s, niveau {mean:0.000}, crête {peak:0.00}");
            }
            foreach (var id in new[] { "Boom", "CollisionVoiture" })
            {
                var c = v.Clip(id);
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                Reactions.Measure(d, out float mean, out float peak);
                _check(mean > 0.03f && mean < 0.065f && peak < 0.71f, $"effet {id} : {c.length:0.00} s, niveau {mean:0.000}, crête {peak:0.00}");
            }
            _check(v.Source.spatialBlend == 1 && v.Boom.spatialBlend == 1 && v.Car.spatialBlend == 1 && v.Source.rolloffMode == AudioRolloffMode.Linear, "source sonore 3D");
            // Profil vocal.
            var bases = Catalogue.Wear.Where(e => ((Obj)e.Value).S("slot") == "base").Select(e => Tenues.Voice(new Obj { ["base"] = e.Key })).ToList();
            _check(bases.Contains("F") && bases.Contains("M"), $"voix selon l'avatar : {bases.Count(x => x == "F")} féminines, {bases.Count(x => x == "M")} masculines");
            _check(Reactions.Voice(W.Me) == Tenues.Voice(W.Me.Look), "voix automatique");
            var other = Tenues.Voice(W.Me.Look) == "F" ? "M" : "F";
            yield return Click("Réglages");
            yield return Click("Accessibilité");
            yield return Until(() => H.Window.Query<Label>().Where(l => l.text == "Réactions vocales").First() != null, "réglages des voix présents");
            var pick = H.Window.Query<Button>().Where(b => b.text == (other == "M" ? "Masculine" : "Féminine")).First();
            pick.GetFirstAncestorOfType<ScrollView>().ScrollTo(pick);
            yield return new Pause(0.3f);
            yield return _shot("voix_reglages");
            yield return Click(pick, "voix choisie");
            yield return Until(() => v.Source.isPlaying && v.Source.clip == v.Clip(other + "_Pied"), "voix entendue en la choisissant");
            _check(Reactions.Voice(W.Me) == other && W.People.Values.Where(p => !p.IsMe).All(p => Reactions.Voice(p) == Tenues.Voice(p.Look)), "le choix ne change que notre avatar");
            yield return Click("Fermer");
            Reglages.Put("muted", false); // effets de contact
            // Fauteuil roulant frôlé.
            yield return Meet(p => p.Avatar.Rolling, "contact", "surprise au contact d'un fauteuil");
            var hit = v.Log.LastOrDefault(l => l.Kind == "contact");
            if (hit != null)
            {
                _check(!W.People[hit.Pid].Avatar.Rolling || W.People.Values.Count(p => p.Avatar.Rolling) > 1, "la personne à pied réagit");
                _check(!v.Car.isPlaying && !v.Sounds.Any(b => b.Id == "CollisionVoiture"), "fauteuil : la voix seule, sans bruit de voiture");
                _check(v.Source.isPlaying && v.Source.spatialBlend == 1 && Vector3.Distance(v.Source.transform.position, W.People[hit.Pid].transform.position) < 2.2f, "la voix part de l'avatar");
                yield return new Pause(0.35f);
                var sub = H.Root.Query<Label>().Where(l => l.ClassListContains("sous-titre")).First();
                _check(sub != null && sub.text == hit.Text, "sous-titre : " + sub?.text);
                _check(W.People[hit.Pid].Avatar.Body == null || W.People[hit.Pid].Avatar.Body.Face.Mood == "surprised", "visage surpris");
                yield return _shot("voix_contact");
            }
            yield return Meet(p => !p.Avatar.Rolling, "obstacle", "avertissement devant un obstacle");
            yield return new Pause(0.3f);
            yield return _shot("voix_obstacle");
            // Contact avec un meuble : on longe le décor jusqu'à le toucher.
            int first = v.Sounds.Count;
            for (int i = 0; i < 24 && !v.Sounds.Skip(first).Any(b => b.Id == "Boom"); i++)
            {
                var to = Grazing();
                Partie.Act("move", new Obj { ["x"] = to.x, ["y"] = to.y }, true);
                yield return new Pause(0.3f);
                for (float t = 0; t < 7 && W.Me.Walking && !v.Sounds.Skip(first).Any(b => b.Id == "Boom"); t += Time.deltaTime) yield return null;
            }
            var bump = v.Sounds.Skip(first).FirstOrDefault(b => b.Id == "Boom");
            _check(bump != null, "bruit de contact contre un meuble : " + (bump == null ? "aucun" : W.People[bump.Pid].Name));
            // La personne du plus près au plus loin : la voix faiblit.
            _check(v.Source.maxDistance > v.Source.minDistance && v.Source.minDistance > W.Rig.Distance, "portée liée à la caméra");
            // Muet : sous-titres seuls.
            Options.Set("silencieux", "oui");
            if (!Application.isMobilePlatform)
            {
                yield return Meet(p => p.Avatar.Rolling, "contact", "réaction en mode silencieux");
                _check(!v.Source.isPlaying && !v.Boom.isPlaying && !v.Car.isPlaying, "aucun son en mode silencieux");
                yield return new Pause(0.2f);
                _check(H.Root.Query<Label>().Where(l => l.ClassListContains("sous-titre")).First() != null, "sous-titre conservé");
            }
            Options.Set("silencieux", "");
            // Réactions coupées.
            Reglages.Put("voices", false);
            int count = v.Log.Count;
            for (int i = 0; i < 6; i++)
            {
                var o = W.People.Values.Where(p => !p.IsMe).OrderBy(p => Vector2.Distance(p.Pos, W.Me.Pos)).First();
                var to = Vector2Int.RoundToInt(o.Pos + (o.Pos - W.Me.Pos).normalized * 2);
                if (W.Grid.Has(to) && !W.Grid.Solid(to)) Partie.Act("move", new Obj { ["x"] = to.x, ["y"] = to.y }, true);
                yield return new Pause(1.2f);
            }
            _check(v.Log.Count == count && !v.Source.isPlaying, "réactions désactivées");
            var gaps = v.Log.Zip(v.Log.Skip(1), (a, b) => b.At - a.At).ToList();
            _check(gaps.Count > 0 && gaps.Min() >= Reactions.Pause, $"5 secondes au moins entre deux réactions : {(gaps.Count > 0 ? gaps.Min() : 0):0.0} s, {v.Log.Count} réactions");
            // Catégories séparées. Le choc en conduisant est vérifié par l'essai « voiture ».
            _check(v.Sounds.All(b => b.Id == "Boom" && W.People[b.Pid].Avatar.Rolling == false), $"boom : {v.Sounds.Count}, à pied et contre le décor seulement");
            v.Crash(Partie.Me, W.Me.transform.position);
            v.Crash(Partie.Me, W.Me.transform.position);
            _check(v.Car.isPlaying && v.Car.clip == v.Clip("CollisionVoiture") && v.Sounds.Count(b => b.Id == "CollisionVoiture") == 1, "voiture : son propre bruit, sans répétition");
            yield return new Pause(0.5f);
            v.Sounds.RemoveAll(b => b.Id == "CollisionVoiture");
            var apart = v.Sounds.Zip(v.Sounds.Skip(1), (a, b) => b.At - a.At).ToList();
            _check(apart.All(g => g >= Reactions.Pause), $"5 secondes au moins entre deux effets : {(apart.Count > 0 ? apart.Min() : 0):0.0} s, {v.Sounds.Count} effets");
            foreach (var b in v.Sounds) Debug.Log($"YAM effet : {b.At:0.0} s, {b.Id}, {b.Pid}");
            _check(v.Log.Zip(v.Log.Skip(1), (a, b) => a.Clip != b.Clip).All(x => x), "jamais deux fois la même de suite");
            foreach (var l in v.Log) Debug.Log($"YAM voix : {l.At:0.0} s, {l.Kind}, {l.Pid}, {l.Clip}");
            float top;
            lock (ear.Heard) top = ear.Heard.Count == 0 ? 0 : ear.Heard.Max(Mathf.Abs);
            _check(top > 0.02f && top <= 0.75f, $"voix entendues sans saturer : {top:0.00}");
        }

        // --- Gestes et danses enregistrés ------------------------------------------------------------------

        IEnumerator Moves()
        {
            _check(Gestes.Added.All(g => Gestes.Has(g.id.Replace("dance_", ""))) && Gestes.Has("shake_a") && Gestes.Has("shake_b"), "gestes enregistrés lus");
            _ = Partie.Act("travel", new Obj { ["room"] = "plaza" });
            yield return Until(() => W.Me != null && W.Me.Avatar.Body != null, "avatar affiché", 40);
            var me = W.Me.Avatar;
            W.Rig.Zoom(2.6f);
            foreach (var (id, name) in Gestes.Added)
            {
                yield return Click("Expressions");
                yield return Click(id.StartsWith("dance") ? "Danses" : "Gestes");
                yield return new Pause(0.2f);
                if (id == "hello" || id == "dance_swing") yield return _shot("menu_" + id);
                yield return Click(name);
                bool dance = id.StartsWith("dance_");
                yield return Until(() => dance ? me.Pose == "dance" && me.Dance == id.Substring(6) : me.Emote == id, "joué : " + name);
                float low = 9, high = -9, worst = 0, last = Time.deltaTime;
                var was = me.Body.Bone("RightHand").position;
                int shots = 0;
                float length = dance ? 3.2f : 1.3f;
                for (float t = 0; t < length; t += Time.deltaTime)
                {
                    yield return null;
                    if (t > 0.5f)
                    {
                        float l = me.Body.Lowest();
                        (low, high) = (Mathf.Min(low, l), Mathf.Max(high, l));
                    }
                    var now = me.Body.Bone("RightHand").position;
                    worst = Mathf.Max(worst, (now - was).magnitude / Mathf.Max(last, 1f / 60)); // la pose lue date de l'image précédente
                    last = Time.deltaTime;
                    was = now;
                    if (shots < (dance ? 2 : 1) && t > (shots + 1) * (dance ? 1.2f : 0.7f)) { yield return _shot($"{id}_{++shots}"); was = me.Body.Bone("RightHand").position; last = Time.deltaTime; }
                }
                if (dance) _check(low > -0.06f && high < 0.3f, $"{name} : corps posé au sol, point le plus bas de {low:0.00} à {high:0.00} m");
                _check(worst < 18, $"{name} : sans saut, la main va au plus à {worst:0.0} m/s");
            }
            // Marcher arrête la danse.
            var to = Vector2Int.RoundToInt(W.Me.Pos) + new Vector2Int(0, 2);
            for (int i = 0; i < 40 && !W.Grid.Free(to); i++) to = Vector2Int.RoundToInt(W.Me.Pos) + new Vector2Int(i % 7 - 3, i / 7 - 3);
            _ = Partie.Act("move", new Obj { ["x"] = to.x, ["y"] = to.y });
            yield return new Pause(0.4f);
            _check(me.Pose != "dance", "marcher arrête la danse");
            yield return Handshake("");
            // En fauteuil roulant.
            yield return Partie.Act("set_look", new Obj { ["look"] = P.O("look").Copy().With("chair", "chair_epilot") }, true);
            yield return Until(() => W.Me.Avatar.Rolling && W.Me.Avatar.Body != null, "en fauteuil");
            foreach (var id in new[] { "point", "dance_gangnam", "dance_hiphop", "dance_footwork" })
            {
                yield return Partie.Act("emote", new Obj { ["id"] = id }, true);
                yield return new Pause(1.4f);
                _check(id == "point" ? me.Emote == id : me.Pose == "dance", "en fauteuil : " + id);
                yield return _shot("fauteuil_" + id);
            }
            yield return Handshake("_fauteuil");
        }

        IEnumerator Handshake(string mark)
        {
            var who = W.People.Values.Where(p => !p.IsMe && p.State == "").OrderBy(p => Vector2.Distance(p.Pos, W.Me.Pos)).First();
            W.PersonOpen(who.Pid);
            yield return new Pause(0.6f);
            yield return Click("Serrer la main");
            yield return Until(() => W.Me.Avatar.Emote.StartsWith("shake"), "poignée de main acceptée par " + who.Name, 25);
            yield return new Pause(1.9f);
            Vector3 a = W.Me.Avatar.Body.Bone("RightHand").position, b = who.Avatar.Body.Bone("RightHand").position;
            _check(Vector3.Distance(a, b) < 0.27f, $"les mains se rejoignent : {Vector3.Distance(a, b):0.00} m entre les poignets");
            W.Rig.Zoom(1.6f);
            yield return new Pause(0.3f);
            yield return _shot("main" + mark);
            yield return Until(() => W.Me.Avatar.Emote == "", "geste terminé", 6);
        }

        // --- Téléphone et tablette ------------------------------------------------------------------------

        Touchscreen _screen;

        void Finger(int id, Vector2 at, UnityEngine.InputSystem.TouchPhase phase) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, position = at, phase = phase, pressure = 1 });

        IEnumerator Tap(Vector2 at, float hold = 0)
        {
            yield return Front();
            Finger(1, at, UnityEngine.InputSystem.TouchPhase.Began);
            yield return new Pause(0.08f + hold);
            Finger(1, at, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return new Pause(0.12f);
        }

        IEnumerator Swipe(Vector2 a, Vector2 b, Vector2? a2 = null, Vector2? b2 = null)
        {
            Finger(1, a, UnityEngine.InputSystem.TouchPhase.Began);
            yield return null;
            if (a2 != null) Finger(2, a2.Value, UnityEngine.InputSystem.TouchPhase.Began);
            yield return null;
            for (int i = 1; i <= 12; i++)
            {
                Finger(1, Vector2.Lerp(a, b, i / 12f), UnityEngine.InputSystem.TouchPhase.Moved);
                if (a2 != null) Finger(2, Vector2.Lerp(a2.Value, b2.Value, i / 12f), UnityEngine.InputSystem.TouchPhase.Moved);
                yield return null;
            }
            Finger(1, b, UnityEngine.InputSystem.TouchPhase.Ended);
            if (b2 != null) Finger(2, b2.Value, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return new Pause(0.9f);
        }

        IEnumerator TapOn(string what)
        {
            var b = Find(what);
            _check(b != null, "bouton présent : " + what);
            if (b == null) yield break;
            yield return Tap(Screen_(b.worldBound.center));
            yield return new Pause(0.4f);
        }

        IEnumerator Phone()
        {
            _screen = Touchscreen.current ?? InputSystem.AddDevice<Touchscreen>("Écran d'essai");
            _check(Appareil.Mobile, "mode mobile actif");
            Reglages.Put("camera", "iso");
            yield return new Pause(1.2f);
            foreach (var b in H.Bars.SelectMany(x => x.Query<Button>().ToList()).Where(Visible))
            {
                float mm = Mathf.Min(b.worldBound.width, b.worldBound.height) * Screen.width / Hud.Full.x / Appareil.Dpi * 25.4f;
                if (mm < 6) _check(false, $"bouton assez grand au doigt : {b.name} {mm:0.0} mm");
            }
            Fits("bandeau", H.Bars);
            Apart("bandeau", H.Bars);
            var dock = H.Bars[2].worldBound;
            _check(H.Bars[2].Query<Button>().ToList().All(b => b.worldBound.yMax <= dock.yMax && b.worldBound.xMax <= dock.xMax), "les boutons de la barre latérale sont visibles");
            yield return _shot("m_monde");
            var cam = W.Rig.Cam;
            var mid = new Vector2(Screen.width, Screen.height) * 0.5f;
            // Un doigt : marcher.
            var from = W.Me.Pos;
            var goal = Vector2Int.RoundToInt(from) + new Vector2Int(1, 2);
            for (int i = 0; i < 60 && !W.Grid.Free(goal); i++) goal = Vector2Int.RoundToInt(from) + new Vector2Int(i % 7 - 3, i / 7 - 3);
            yield return Tap(cam.WorldToScreenPoint(Rep.Tile(goal)));
            yield return Until(() => Vector2.Distance(W.Me.Pos, goal) < 0.2f, $"marche d'un doigt de {from} vers {goal}", 8);
            // Un appui long ne fait rien marcher.
            yield return Until(() => !W.Me.Walking, "arrivée");
            yield return new Pause(0.3f);
            from = W.Me.Pos;
            yield return Tap(mid + new Vector2(0, -Screen.height * 0.08f), 1);
            yield return new Pause(0.6f);
            _check(Vector2.Distance(W.Me.Pos, from) < 0.05f, "appui long sans effet");
            // Un doigt : déplacer la vue. Le point touché suit le doigt.
            yield return new Pause(1);
            var spot = W.Me.transform.position;
            Vector2 before = cam.WorldToScreenPoint(spot);
            yield return Swipe(mid, mid + new Vector2(Screen.width * 0.15f, 0));
            Vector2 after = cam.WorldToScreenPoint(spot);
            _check(Mathf.Abs(after.x - before.x - Screen.width * 0.15f) < Screen.width * 0.06f, $"glisser déplace la vue : {after.x - before.x:0} px pour {Screen.width * 0.15f:0}");
            _check(Vector2.Distance(W.Me.Pos, from) < 0.05f, "glisser ne fait pas marcher");
            yield return TapOn("Recentrer la vue");
            yield return new Pause(1.2f);
            // Deux doigts : pincer, puis tourner.
            float near = W.Rig.Distance, r = Mathf.Min(Screen.width, Screen.height) * 0.1f;
            yield return Swipe(mid - new Vector2(r, 0), mid - new Vector2(r * 1.5f, 0), mid + new Vector2(r, 0), mid + new Vector2(r * 1.5f, 0));
            _check(W.Rig.Distance < near * 0.8f, $"écarter deux doigts rapproche : {near:0.0} puis {W.Rig.Distance:0.0} m");
            var pin = W.Me.transform.position;
            Vector2 A() => (Vector2)cam.WorldToScreenPoint(pin + new Vector3(1, 0, 0)) - (Vector2)cam.WorldToScreenPoint(pin - new Vector3(1, 0, 0));
            var was = A();
            float yaw = W.Rig.Yaw;
            yield return Swipe(mid - new Vector2(r, 0), mid + (Vector2)(Quaternion.Euler(0, 0, 30) * new Vector2(-r, 0)), mid + new Vector2(r, 0), mid + (Vector2)(Quaternion.Euler(0, 0, 30) * new Vector2(r, 0)));
            float turned = Vector2.SignedAngle(was, A());
            _check(Mathf.Abs(W.Rig.Yaw - yaw) > 15 && turned > 5, $"tourner deux doigts : caméra {W.Rig.Yaw - yaw:0}°, image {turned:0}°");
            _check(Vector2.Distance(W.Me.Pos, from) < 0.05f, "deux doigts ne font pas marcher");
            yield return TapOn("Recentrer la vue");
            // Nom d'un bouton en gardant le doigt.
            yield return Front();
            var hint = Find("Expressions");
            Finger(1, Screen_(hint.worldBound.center), UnityEngine.InputSystem.TouchPhase.Began);
            yield return new Pause(0.8f);
            _check(Hud.Top.Query<Label>().Where(l => l.ClassListContains("bulle")).First() != null, "nom du bouton en gardant le doigt");
            Finger(1, Screen_(hint.worldBound.center), UnityEngine.InputSystem.TouchPhase.Ended);
            yield return new Pause(0.5f);
            yield return _shot("m_expressions");
            yield return TapOn("Expressions");
            yield return TapOn("Phrases rapides");
            yield return _shot("m_phrases");
            yield return TapOn("Phrases rapides");
            // Toutes les fenêtres, dans la partie libre de l'écran.
            foreach (var what in new[] { "map", "wardrobe", "studio", "shop", "games", "events", "safety" })
            {
                H.Open(what);
                for (int tab = 0; tab < (what == "safety" ? 3 : 1); tab++)
                {
                    if (what == "safety") H.SettingsWindow(tab);
                    yield return new Pause(what == "studio" || what == "wardrobe" ? 2 : 0.8f);
                    var panel = H.Window.Q<Verre>();
                    Fits("fenêtre " + what, new VisualElement[] { panel }.Concat(H.Window.Query<Button>().Where(b => b.text != "" && b.GetFirstAncestorOfType<ScrollView>()?.mode != ScrollViewMode.Horizontal).ToList()).ToList(), true);
                    yield return _shot($"m_{what}{tab}");
                }
                H.CloseWindow();
            }
            H.CreatorWindow();
            yield return new Pause(1.5f);
            yield return _shot("m_creation");
            // Clavier du système, imité par une hauteur : le champ remonte au-dessus, puis tout redescend.
            foreach (var field in new[] { H.Window.Q<TextField>(), H.Bars[3].Q<TextField>() })
            {
                if (field != H.Window?.Q<TextField>()) H.CloseWindow();
                field.SetEnabled(true);
                yield return new Pause(0.5f);
                float rest = field.worldBound.y;
                Options.Set("clavier", "55");
                field.Focus();
                yield return new Pause(0.6f);
                _check(field.worldBound.yMax < Hud.Full.y * 0.45f && field.worldBound.y >= Hud.Marge.z - 1, $"champ visible au-dessus du clavier : {field.worldBound.y:0} à {field.worldBound.yMax:0} sur {Hud.Full.y:0}");
                yield return _shot("m_clavier" + (H.Window == null ? "chat" : ""));
                field.Blur();
                yield return new Pause(0.6f);
                _check(Mathf.Abs(field.worldBound.y - rest) < 1, "l'interface redescend");
                Options.Set("clavier", "");
            }
            H.CloseWindow();
            // Meuble posé au doigt.
            H.Open("home");
            yield return Until(() => W.Editing, "aménagement ouvert", 8);
            yield return new Pause(1);
            yield return _shot("m_amenagement");
        }

        // --- Reprise de la v0.5 ---------------------------------------------------------------------------

        IEnumerator Adopted()
        {
            var old = Options.Get("ancien");
            var was = Json.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(old, "offline", "players", "local.json"))) as Obj;
            foreach (var k in new[] { "name", "garage", "furniture", "wear", "blocked", "look" })
                _check(Obj.Same(P[k], was[k]), "repris à l'identique : " + k);
            foreach (var e in was.O("home")) _check(Obj.Same(P.O("home")[e.Key], e.Value), "maison reprise : " + e.Key); // des dimensions et un nom s'y ajoutent
            _check(P.I("coins") >= was.I("coins"), "yams repris");
            var prefs = Reglages.FromGodot(System.IO.File.ReadAllLines(System.IO.Path.Combine(old, "prefs.cfg")));
            foreach (var k in new[] { "theme", "camera", "scale", "calm", "quality", "daytime", "opaque", "muted" })
                _check(Json.Write(prefs[k]) == Json.Write(Reglages.S(k) != "" ? Reglages.S(k) : prefs[k] is bool ? Reglages.B(k) : (object)Reglages.F(k)), "réglage repris : " + k);
            int n = System.IO.Directory.GetDirectories(System.IO.Path.Combine(old, "avatars")).Length;
            _check(Bibliotheque.Entries().Count == n, $"avatars repris : {Bibliotheque.Entries().Count} sur {n}");
            if (prefs.S("model") != "") yield return Until(() => W.Me.Avatar.OwnFile != "" && W.Me.Avatar.OwnFile == Reglages.S("model"), "avatar importé porté dès l'ouverture", 10);
            yield return new Pause(2);
            yield return _shot("reprise");
            yield return Click("Studio");
            yield return new Pause(3);
            yield return _shot("reprise_studio");
            yield return Click("Fermer");
            yield return Click("Tenue");
            yield return Click("Avatar YAM");
            yield return new Pause(2);
            yield return _shot("reprise_tenue");
            yield return Click("Fermer");
            yield return Click("Maison");
            yield return new Pause(2);
            yield return _shot("reprise_maison");
        }

        // --- Tailles d'écran -----------------------------------------------------------------------------------------

        IEnumerator Sizes()
        {
            foreach (var (w, h, scale) in new[] { (960, 600, 1.0), (1280, 720, 1.3), (1920, 1080, 1.0), (2300, 960, 1.0), (900, 1100, 1.0) })
            {
                Screen.SetResolution(w, h, false);
                Reglages.Put("scale", scale);
                yield return new Pause(0.8f);
                var size = $"{Screen.width}x{Screen.height} x{scale}";
                var name = $"t{w}x{h}";
                Fits(size + " bandeau", H.Bars);
                Apart(size, H.Bars);
                yield return _shot(name);
                foreach (var what in new[] { "wardrobe", "studio", "shop", "safety", "music" })
                {
                    H.Open(what);
                    if (what == "safety") H.SettingsWindow(1);
                    yield return new Pause(0.7f);
                    var panel = H.Window.Q<Verre>();
                    Fits($"{size} {what}", new VisualElement[] { panel }.Concat(H.Window.Query<Button>().Where(b => b.GetFirstAncestorOfType<ScrollView>()?.GetFirstAncestorOfType<ScrollView>() == null && b.text != "").ToList()).Cast<VisualElement>().ToList(), what == "safety" || true);
                    yield return _shot(name + "_" + what);
                    H.CloseWindow();
                }
            }
        }

        void Fits(string label, IList<VisualElement> list, bool wide = false)
        {
            foreach (var e in list.Where(Visible))
            {
                var r = e.worldBound;
                r.position -= new Vector2(Hud.Marge.x, Hud.Marge.z); // la partie libre commence après l'encoche
                bool ok = r.xMin >= -1 && r.xMax <= Hud.View.x + 1 && (wide && !(e is Verre) || r.yMin >= -1 && r.yMax <= Hud.View.y + 1);
                _check(ok, $"dans l'écran ({label}) : {(e as Button)?.text ?? e.name} {r}, écran {Hud.View}");
            }
        }

        void Apart(string label, IList<VisualElement> list)
        {
            var l = list.Where(Visible).ToList();
            for (int i = 0; i < l.Count; i++)
                for (int j = i + 1; j < l.Count; j++) _check(!l[i].worldBound.Overlaps(l[j].worldBound), $"sans chevauchement ({label}) : {l[i].name} et {l[j].name} {l[i].worldBound} {l[j].worldBound}");
        }
    }
}
