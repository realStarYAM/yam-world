using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace Yam
{
    /// Essais de YAM Camera, du YAM Menu et de YAMIN. Ce dernier demande un serveur local, avec une deuxième personne simulée.
    public partial class EssaiInterface
    {
        // --- YAM Camera -------------------------------------------------------------------------------

        IEnumerator DragTo(Vector2 from, Vector2 to)
        {
            yield return Front();
            _at = from; Send(false); yield return null; yield return null;
            Send(true); yield return null; yield return null;
            for (int i = 1; i <= 6; i++) { _at = Vector2.Lerp(from, to, i / 6f); Send(true); yield return null; }
            yield return null;
            Send(false); yield return null; yield return null;
        }

        static float Differs(Texture2D a, Texture2D b)
        {
            float d = 0;
            for (int i = 0; i < 400; i++) { float x = i % 20 / 20f, y = i / 20 / 20f; Color p = a.GetPixelBilinear(x, y), q = b.GetPixelBilinear(x, y); d += Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b); }
            return d / 1200;
        }

        IEnumerator Camera_()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            _check(Hud.FullPhoto, "photo en plein écran activée au départ");
            var from = W.Me.Pos;
            yield return Click("YAM Camera : prendre une photo");
            yield return Until(() => H.Shooting, "YAM Camera ouverte");
            _check(!H.Bars.Any(Visible), "interface masquée");
            yield return _shot("camera");
            Fits("YAM Camera", H.Root.Q("yam camera").Query<Button>().ToList().Cast<VisualElement>().ToList());
            // Un clic dans le monde ne fait pas marcher ; la vue, elle, bouge.
            yield return ClickAt(new Vector2(Screen.width * 0.5f, Screen.height * 0.45f));
            yield return new Pause(0.4f);
            _check(!W.Me.Walking && W.Me.Pos == from, "aucun déplacement pendant la photo");
            float yaw = W.Rig.Yaw, far = W.Rig.Distance;
            yield return Click("Tourner la vue à droite");
            for (int i = 0; i < 3; i++) yield return Click("Zoomer");
            yield return Click("Vue plus haute");
            yield return new Pause(1);
            _check(W.Rig.Yaw != yaw && W.Rig.Distance < far * 0.8f, $"rotation et zoom : {far:0.0} vers {W.Rig.Distance:0.0}");
            yield return Click("Prendre une photo");
            yield return Until(() => H.Window?.Title == "Votre photo", "aperçu affiché");
            var full = H.Shot.Image;
            int wide = full.width; // la photo est libérée plus loin, sa taille sert encore
            _check(Mathf.Abs(full.width / (float)full.height - Screen.width / (float)Screen.height) < 0.02f && full.width >= 1600 - 1, $"scène entière : {full.width} x {full.height}");
            foreach (var (side, small, want) in new[] { (1334, true, 1600), (2400, true, 1920), (1920, false, 1920), (3840, false, 2560) })
                _check(Mathf.RoundToInt(side * Capture.Scale(side, small)) == want, $"écran de {side} points : photo de {want}");
            float min = 1, max = 0;
            foreach (var c in full.GetPixels32().Where((_, i) => i % 997 == 0)) { float g = ((Color)c).grayscale; min = Mathf.Min(min, g); max = Mathf.Max(max, g); }
            _check(max - min > 0.3f, $"photo contrastée : {max - min:0.00}");
            File.WriteAllBytes(Path.Combine(Options.Get("essai"), "photo.png"), full.EncodeToPNG());
            yield return new Pause(0.5f);
            yield return _shot("camera_apercu");
            Fits("aperçu photo", new[] { "Mes albums", "Mon appareil", "Publier", "Reprendre" }.Select(n => Find(n, H.Window)).ToList());
            var light = H.Shot.Light();
            _check(light.Length <= 400 * 1024 && light[0] == 0xff && light[1] == 0xd8, $"version légère : {light.Length / 1024} Ko");

            // Hors ligne : album de l'appareil, PNG, et publication expliquée.
            int had = Photos.Local().Count;
            yield return Click("Mes albums");
            yield return Until(() => Photos.Local().Count == had + 1, "photo rangée dans l'album");
            yield return Click("Mes albums");
            yield return new Pause(0.3f);
            _check(Photos.Local().Count == had + 1, "pas deux fois la même photo");
            yield return Click("Mon appareil");
            if (Fond.Web) yield return new Pause(1);
            else
            {
                string Last() => Directory.Exists(Path.Combine(Reglages.Folder, "images")) ? Directory.GetFiles(Path.Combine(Reglages.Folder, "images"), "*.png").FirstOrDefault() : null;
                yield return Until(() => Last() != null, "PNG enregistré");
                yield return new Pause(0.5f);
                var png = File.ReadAllBytes(Last());
                var back = new Texture2D(2, 2);
                _check(png[1] == 'P' && png[2] == 'N' && png[3] == 'G' && back.LoadImage(png) && back.width == full.width && Differs(back, full) < 0.01f, "PNG identique à la photo");
            }
            yield return Click("Publier");
            yield return new Pause(0.3f);
            _check(H.Window?.Title == "Votre photo" && H.Window.Query<Label>().ToList().Any(l => l.text.StartsWith("Publier demande un compte")), "publication hors ligne expliquée");
            yield return Click("Reprendre");
            _check(H.Shooting && H.Window == null, "retour à la prise de vue");

            // Réglage désactivé, depuis YAM Camera : le cadre ajustable.
            yield return Click("Réglages de YAM Camera");
            yield return new Pause(0.4f);
            yield return Click("Aide : Photo en plein écran");
            _check(Visible(H.Window.Q("aide photo")), "aide affichée");
            yield return _shot("camera_reglage");
            yield return Click("Photo en plein écran");
            _check(!Hud.FullPhoto && H.Frame != null, "réglage désactivé, cadre présent");
            yield return Click("Fermer");
            yield return new Pause(0.4f);
            var z = H.Frame.Zone;
            Vector2 P_(Vector2 v) => Screen_(v);
            yield return DragTo(P_(z.center), P_(z.center + new Vector2(-60, 30)));
            _check(Vector2.Distance(H.Frame.Zone.center, z.center + new Vector2(-60, 30)) < 4, "cadre déplacé");
            float down = Fenetre.Low ? 15 : 40;
            z = H.Frame.Zone;
            yield return DragTo(P_(z.max), P_(z.max + new Vector2(-80, -down)));
            _check(Mathf.Abs(H.Frame.Zone.width - z.width + 80) < 5 && Mathf.Abs(H.Frame.Zone.height - z.height + down) < 5, "cadre redimensionné par un coin");
            yield return Click("Carré");
            _check(Mathf.Abs(H.Frame.Zone.width - H.Frame.Zone.height) < 1, "format carré");
            yield return Click("Agrandir le cadre");
            yield return _shot("camera_cadre");
            foreach (var g in H.Frame.Query<VisualElement>().ToList().Where(e => e.name.StartsWith("Coin ")))
                _check(H.Root.panel.Pick(g.worldBound.center) == g, g.name + " du cadre toujours attrapable");
            Fits("YAM Camera avec cadre", H.Root.Q("yam camera").Query<Button>().ToList().Cast<VisualElement>().ToList());
            z = H.Frame.Zone;
            yield return Click("Prendre une photo");
            yield return Until(() => H.Window?.Title == "Votre photo", "aperçu du cadre");
            var part = H.Shot.Image;
            _check(Mathf.Abs(part.width - part.height) <= 2 && part.width < wide, $"seule la zone du cadre : {part.width} x {part.height}");
            // La même zone, découpée dans la scène entière prise au même instant.
            var whole = Capture.Take(W.Rig.Cam, new Rect(0, 0, 1, 1));
            int cx = Mathf.RoundToInt(z.x / Hud.Full.x * whole.Image.width), cy = Mathf.RoundToInt((1 - z.yMax / Hud.Full.y) * whole.Image.height);
            var cut = new Texture2D(part.width, part.height, TextureFormat.RGB24, false);
            cut.SetPixels(whole.Image.GetPixels(Mathf.Min(cx, whole.Image.width - part.width), Mathf.Min(cy, whole.Image.height - part.height), part.width, part.height));
            cut.Apply();
            float off = Differs(cut, part);
            _check(off < 0.06f, $"cadrage exact, écart {off:0.000}");
            whole.Free();
            yield return Click("Fermer");
            yield return Click("Quitter YAM Camera");
            _check(!H.Shooting && !W.Posing && H.Bars.All(Visible), "interface revenue");
            // Gardé pour ce joueur, et seulement pour lui.
            Reglages.Load();
            _check(!Hud.FullPhoto, "réglage mémorisé");
            H.SettingsWindow(6);
            yield return new Pause(0.4f);
            yield return Click("Photo en plein écran");
            _check(Hud.FullPhoto, "réglage réactivé");
            H.CloseWindow();

            // Albums hors ligne.
            H.YaminWindow("albums");
            yield return Until(() => H.Window.Q<Photo>()?.Ready == true, "photo visible dans l'album");
            yield return _shot("album_appareil");
            yield return Click("Photo de l'appareil");
            yield return Click("Effacer");
            yield return Click("Effacer");
            yield return new Pause(0.3f);
            _check(Photos.Local().Count == had, "photo effacée");
            H.CloseWindow();
        }

        // --- YAM Menu ---------------------------------------------------------------------------------------

        IEnumerator Menu_()
        {
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            foreach (var skin in new[] { "verre", "verre_sombre", "rgb" })
            {
                Reglages.Put("skin", skin);
                yield return Click("YAM Menu");
                yield return Until(() => H.Window?.Title == "YAM Menu", "menu ouvert");
                yield return new Pause(0.5f);
                yield return _shot("menu_" + skin);
                H.CloseWindow();
            }
            H.MenuWindow();
            yield return new Pause(0.3f);
            var all = new[] { "Dressing", "Inventaire", "Atelier de fabrication", "Animaux de compagnie", "Mes maisons", "YAM Avatar Studio", "Garage", "Amis et meilleurs amis", "Historique du chat", "Chat privé", "Chat rapide", "Messagerie", "YAMIN", "Carte du monde", "Destination aléatoire", "Lieu précédent", "Concours", "Classements", "Collections", "Actualités", "Journal des quêtes", "Défis quotidiens", "YAM Camera", "Mes albums", "YAM Shop", "Marché entre joueurs", "Récompense quotidienne", "Centre de missions IAMS", "50 YAMS gratuits par jour", "Demandes d'échanges", "Mini-jeux", "Mon profil", "Notifications", "Aide et assistance", "Confidentialité", "Accessibilité", "Réglages", "Déconnexion" };
            var missing = all.Where(n => H.Window.Q<Button>(n) == null).ToList();
            _check(missing.Count == 0, "toutes les fonctions demandées sont là, sauf : " + string.Join(", ", missing));
            foreach (var b in H.Window.Query<Button>().ToList().Where(b => !b.enabledSelf)) _check(b.Query<Label>().ToList().Any(l => l.text == "Bientôt"), "fonction absente annoncée : " + b.name);

            // Catégorie repliée, puis gardée.
            yield return Click("Catégorie Social");
            yield return new Pause(0.2f);
            _check(H.Window.Q<Button>("Messagerie") == null, "catégorie repliée");
            H.CloseWindow();
            H.MenuWindow();
            yield return new Pause(0.3f);
            _check(H.Window.Q<Button>("Messagerie") == null, "repli mémorisé");
            yield return Click("Catégorie Social");
            yield return new Pause(0.2f);

            // Recherche, sans accents.
            var find = H.Window.Q<TextField>();
            find.value = "accessibilite";
            yield return new Pause(0.2f);
            _check(H.Window.Q<Button>("Accessibilité") != null && H.Window.Q<Button>("YAM Shop") == null, "recherche rapide");
            find.value = "zzz";
            yield return new Pause(0.2f);
            _check(H.Window.Query<Label>().ToList().Any(l => l.text.StartsWith("Aucune fonction")), "recherche vide expliquée");
            find.value = "";
            yield return new Pause(0.2f);

            // Raccourcis.
            yield return Click("Épingler : Carte du monde");
            yield return new Pause(0.2f);
            _check(H.Window.Query<Button>("Carte du monde").ToList().Count == 2, "raccourci épinglé");
            yield return _shot("menu_epingle");
            yield return Click("Carte du monde");
            yield return Until(() => H.Window?.Title == "Où aller ?", "le raccourci ouvre la carte");
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("Désépingler : Carte du monde");
            yield return new Pause(0.2f);
            _check(H.Window.Query<Button>("Carte du monde").ToList().Count == 1, "raccourci retiré");

            // Chaque bouton ouvre la bonne fenêtre.
            foreach (var (name, title) in new[] { ("Dressing", "YAM Fashion Studio"), ("Inventaire", "YAM Shop"), ("YAM Avatar Studio", "YAM Avatar Studio"), ("Garage", ""), ("YVIP", "YVIP"), ("YAM Calendar", "YAM Calendar"), ("YAM Wheel", "YAM Wheel"), ("Centre de missions IAMS", "YAM Missions"), ("Journal des quêtes", "YAM Missions"), ("Défis quotidiens", "YAM Missions"), ("YAM Explorer", "YAM Explorer"), ("Mes maisons", "YAM Explorer"), ("Concours", "YAM Explorer"), ("Collections", "Collections"), ("YAM Links", "YAMIN"), ("Terrains et maisons", "YAM Shop"), ("Amis et meilleurs amis", "YAMIN"), ("Historique du chat", "Historique du chat"), ("Messagerie", "YAMIN"), ("Agenda", "Agenda"), ("Actualités", "YAMIN"), ("Mes albums", "YAMIN"), ("YAM Shop", "YAM Shop"), ("Récompense quotidienne", "Récompense quotidienne"), ("Mini-jeux", "Mini-jeux"), ("Mon profil", "YAMIN"), ("Aide et assistance", "Aide et assistance"), ("Confidentialité", "Sécurité et réglages"), ("Thèmes", "Sécurité et réglages"), ("Lecteur musical", ""), ("Déconnexion", "Déconnexion") })
            {
                H.MenuWindow();
                yield return new Pause(0.3f);
                yield return Click(name);
                yield return new Pause(0.5f);
                _check(H.Window != null && H.Window.Title != "YAM Menu" && (title == "" || H.Window.Title == title), $"{name} ouvre : {H.Window?.Title}");
            }
            int coins = P.I("coins");
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("50 YAMS gratuits par jour");
            yield return Until(() => P.I("coins") == coins + 50, "50 YAMS reçus");
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("50 YAMS gratuits par jour");
            yield return new Pause(0.4f);
            _check(P.I("coins") == coins + 50, "une seule fois par jour");
            var was = Partie.Room.S("id");
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("Destination aléatoire");
            yield return Until(() => Partie.Room.S("id") != was, "destination aléatoire", 15);
            yield return new Pause(0.6f);
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("Lieu précédent");
            yield return Until(() => Partie.Room.S("id") == was, "lieu précédent", 15);
            yield return new Pause(0.4f);
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("Chat rapide");
            yield return new Pause(0.2f);
            _check(Visible(Find(Catalogue.Quick[0])), "phrases rapides ouvertes");
            H.MenuWindow();
            yield return new Pause(0.3f);
            yield return Click("YAM Camera");
            _check(H.Shooting, "YAM Camera ouverte depuis le menu");
            H.EndCamera();
        }

        // --- YAMIN ----------------------------------------------------------------------------------------------

        /// Deuxième personne, avec son propre compte et sa propre liaison.
        class Autre
        {
            public string Id = "";
            public LienEnLigne Link;
            public readonly List<Obj> News = new List<Obj>();

            public async Task Start(string name, string born = "1990-05-17", string chair = "")
            {
                using var web = new UnityEngine.Networking.UnityWebRequest(Compte.Server + "/api/compte", "POST", new UnityEngine.Networking.DownloadHandlerBuffer(), new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(Json.Write(new Obj { ["pseudo"] = name, ["genre"] = "autre", ["naissance"] = born }))));
                await web.SendWebRequest();
                var r = (Obj)Json.Parse(web.downloadHandler.text);
                Id = r.S("id");
                Link = new LienEnLigne(Compte.Server, r.S("jeton"));
                Link.Event += (ev, d) => { if (ev == "yamin") News.Add(d); };
                while (Link.State != "ouvert") { Link.Tick(0); await Awaitable.NextFrameAsync(); }
                await Do("create_profile", new Obj { ["name"] = name, ["look"] = chair == "" ? Catalogue.DefaultLook() : Catalogue.DefaultLook().With("chair", chair) });
                await Do("set_guided", new Obj { ["on"] = false });
                await Do("yamin_nombre");
            }

            public async Task<Obj> Do(string action, Obj p = null)
            {
                var t = Link.Request(action, p ?? new Obj());
                while (!t.IsCompleted) { Link.Tick(0); await Awaitable.NextFrameAsync(); }
                return t.Result;
            }
        }

        bool Reads(string text) => Reads(text, H.Window);

        static bool Reads(string text, VisualElement under) => under != null && under.Query<Label>().ToList().Any(l => l.text.Contains(text) && Visible(l));

        IEnumerator Social()
        {
            H.YaminWindow();
            yield return new Pause(0.5f);
            _check(Reads("YAMIN relie les personnes"), "hors ligne expliqué");
            yield return _shot("yamin_horsligne");
            H.CloseWindow();
            var made = Compte.Create();
            yield return Done(made, "compte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            string me = "Zoé " + UnityEngine.Random.Range(100, 999), other = "Milo " + UnityEngine.Random.Range(100, 999);
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = me, ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            yield return Done(Partie.Act("set_guided", new Obj { ["on"] = false }), "chat libre");
            H.CloseWindow();
            var b = new Autre();
            yield return Done(b.Start(other), "deuxième personne");
            yield return Until(() => W.Me?.Avatar?.Ready == true, "avatar prêt", 40);
            Reglages.Put("skin", "verre");

            // Demande d'ami, acceptation, meilleur ami.
            yield return Click("YAMIN, le réseau social");
            yield return Until(() => H.Window?.Title == "YAMIN", "YAMIN ouvert");
            yield return Click("Amis");
            yield return new Pause(0.4f);
            H.Window.Q<TextField>("Chercher un nom").value = other;
            yield return Click("Chercher");
            yield return Until(() => Find("Voir le profil") != null, "personne trouvée");
            yield return Click("Voir le profil");
            yield return Until(() => Find("Ajouter en ami") != null, "profil affiché");
            yield return new Pause(0.8f);
            yield return _shot("yamin_profil_autre");
            yield return Click("Ajouter en ami");
            yield return Until(() => Find("Annuler ma demande") != null, "demande envoyée");
            yield return Done(b.Do("yamin_repondre", new Obj { ["id"] = Partie.Me, ["oui"] = true }), "demande acceptée");
            yield return Until(() => Yamin.Notes == 1, "notification reçue");
            yield return Click("Amis");
            yield return Until(() => Find("Mettre dans mes meilleurs amis") != null, "ami dans la liste");
            yield return Click("Mettre dans mes meilleurs amis");
            yield return Until(() => Reads("Meilleurs amis (1)"), "meilleur ami");
            yield return new Pause(0.6f);
            yield return _shot("yamin_amis");

            // Messages.
            yield return Click("Message");
            yield return Until(() => H.Window.Q<TextField>("Écrire un message privé") != null, "conversation ouverte");
            H.Window.Q<TextField>("Écrire un message privé").value = "Tu viens au jardin ?";
            yield return Click("Envoyer le message privé");
            yield return Until(() => b.News.Any(n => n.S("texte") == "Tu viens au jardin ?") || Pump(b), "message envoyé et reçu");
            yield return Done(b.Do("yamin_ecrire", new Obj { ["id"] = Partie.Me, ["texte"] = "Oui, à tout de suite !" }), "réponse");
            yield return Until(() => Reads("Oui, à tout de suite !"), "réponse affichée en direct");
            yield return Until(() => Yamin.Mails == 0, "message lu, compteur à zéro");
            yield return _shot("yamin_messages");
            H.CloseWindow();
            yield return Done(b.Do("yamin_ecrire", new Obj { ["id"] = Partie.Me, ["texte"] = "Je suis devant la serre" }), "deuxième message");
            yield return Until(() => Yamin.Mails == 1 && _said.Any(s => s.Contains("devant la serre")), "message signalé pendant le jeu");

            // Photo, publication, réaction, commentaire.
            yield return Click("YAM Camera : prendre une photo");
            yield return Click("Prendre une photo");
            yield return Until(() => H.Window?.Title == "Votre photo", "aperçu");
            var shot = H.Shot;
            yield return Click("Mes albums");
            yield return Until(() => shot.Id != "", "photo acceptée par le serveur", 15);
            yield return Click("Publier");
            yield return Until(() => H.Window?.Title == "YAMIN" && H.Window.Q<Photo>("photo choisie")?.Ready == true, "photo prête à publier", 10);
            H.Window.Query<TextField>().First().value = "Première photo du jardin";
            yield return new Pause(0.2f);
            yield return _shot("yamin_publier");
            yield return Click("Publier");
            yield return Until(() => Reads("Première photo du jardin") && H.Window.Query<Photo>().ToList().Any(p => p.Ready), "publication dans le fil", 10);
            var got = b.Do("yamin_fil", new Obj { ["genre"] = "amis", ["avant"] = 0 });
            yield return Done(got, "fil de l'ami");
            var post = (Obj)got.Result.O("data").L("publications")[0];
            _check(post.S("texte") == "Première photo du jardin" && post.S("photo") == shot.Id && post.I("large") > 1000, "l'ami voit la publication et la photo");
            yield return Done(b.Do("yamin_reagir", new Obj { ["id"] = post.I("id"), ["genre"] = "bravo" }), "réaction");
            yield return Done(b.Do("yamin_commenter", new Obj { ["id"] = post.I("id"), ["texte"] = "Superbe !" }), "commentaire");
            // Seulement la publication de cet essai : d'autres peuvent rester dans le fil.
            VisualElement Mine() => H.Window?.Q("publication " + post.I("id"));
            yield return Click("Fil");
            yield return Until(() => Reads("Commenter (1)", Mine()) && Reads("Réagir (1)", Mine()), "réaction et commentaire comptés");
            yield return Click("Réagir", Mine());
            yield return new Pause(0.2f);
            yield return Click("Soutien", Mine());
            yield return Until(() => Reads("Soutien (2)", Mine()), "ma réaction");
            yield return Click("Commenter", Mine());
            yield return Until(() => Reads("Superbe !", Mine()), "commentaire affiché");
            Mine().Q<TextField>("Écrire un commentaire").value = "Merci !";
            yield return Click("Envoyer le commentaire", Mine());
            yield return Until(() => Reads("Commenter (2)", Mine()), "commentaire envoyé");
            yield return new Pause(0.4f);
            yield return _shot("yamin_fil");
            yield return Click("Partager", Mine());
            yield return Until(() => Reads("Partager (1)", Mine()), "partage");

            // Notifications, profil, réglages, albums, actualités.
            yield return Click("Notifications");
            yield return Until(() => Reads("a commenté votre publication") && Yamin.Notes == 0, "notifications lues");
            yield return _shot("yamin_avis");
            yield return Click("Voir");
            yield return Until(() => Reads("Première photo du jardin"), "publication ouverte depuis l'avis");
            yield return Click("Profil");
            yield return Until(() => Find("Modifier mon profil") != null, "mon profil");
            if (!Fenetre.Low) yield return Until(() => H.Window.Q<Scene>()?.Avatar.Ready == true, "avatar 3D du profil", 20);
            yield return new Pause(0.5f);
            yield return _shot("yamin_profil");
            yield return Click("Modifier mon profil");
            yield return Until(() => Find("Bannière 5") != null, "réglages du profil");
            yield return Click("Bannière 5");
            yield return Click("Occupé");
            H.Window.Query<TextField>().First().value = "Je photographie les jardins";
            yield return Click("Enregistrer la biographie");
            yield return Until(() => _said.Contains("Profil enregistré"), "profil enregistré");
            yield return new Pause(0.3f);
            yield return _shot("yamin_reglages");
            yield return Click("RGB personnalisé");
            yield return Click("Arc-en-ciel");
            yield return new Pause(0.4f);
            var red = H.Window.Q<Slider>("Rouge");
            _check(red != null && Reglages.S("teinte").Length == 6, "teinte personnelle");
            if (red != null) red.value = 255;
            H.Window.Q<Slider>("Bleu").value = 80;
            yield return new Pause(0.4f);
            _check(Reglages.S("teinte").StartsWith("ff") && Reglages.S("teinte").EndsWith("50"), "couleur choisie : " + Reglages.S("teinte"));
            yield return _shot("yamin_rgb");
            yield return Click("Profil");
            yield return Until(() => Reads("Je photographie les jardins") && Reads("Occupé"), "biographie et statut affichés");
            Reglages.Put("skin", "verre_sombre");
            yield return Click("Albums");
            yield return Until(() => H.Window.Query<Photo>().ToList().Any(p => p.Ready), "album", 10);
            yield return _shot("yamin_albums_sombre");
            yield return Click("Actualités");
            yield return Until(() => Reads("Annonces officielles"), "actualités");
            Fits("YAMIN", H.Window.Q<Yamin>().Children().First().Query<Button>().ToList().Cast<VisualElement>().ToList());

            // Rejoindre un ami, puis le bloquer.
            yield return Done(b.Do("travel", new Obj { ["room"] = "garden" }), "l'ami part au jardin");
            yield return Click("Amis");
            yield return Until(() => Find("Rejoindre") != null, "bouton Rejoindre");
            yield return Click("Rejoindre");
            yield return Until(() => Partie.Room.S("id") == "garden" && W.People.ContainsKey(b.Id), "ami rejoint dans le monde 3D", 20);
            H.YaminWindow("profil", b.Id);
            yield return Until(() => Find("Bloquer") != null, "profil de l'ami");
            yield return Click("Bloquer");
            yield return Click("Bloquer");
            yield return Until(() => !W.People.ContainsKey(b.Id), "personne bloquée : elle disparaît du monde");
            yield return Until(() => Reads("Cherchez un nom ci-dessus"), "plus dans les amis");
            yield return Click("YAM Shop");
            yield return Until(() => H.Window?.Title == "YAM Shop", "vers YAM Shop");
            yield return Click("Ouvrir YAMIN");
            yield return Until(() => H.Window?.Title == "YAMIN", "retour à YAMIN");
            yield return Click("YAM World");
            _check(H.Window == null, "retour au monde");
            b.Link.Stop();
            yield return Done(Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" }), "compte d'essai supprimé");
            yield return Done(Partie.GoLocal(), "retour hors ligne");
        }

        static bool Pump(Autre b) { b.Link.Tick(0); return false; }
    }
}
