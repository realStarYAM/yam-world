using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Nouveautés de la v0.6 : lecteur musical et thèmes.
    public partial class EssaiInterface
    {
        static float Loud(AudioSource s)
        {
            var d = new float[1024];
            s.GetOutputData(d, 0);
            return Mathf.Sqrt(d.Sum(x => x * x) / d.Length);
        }

        IEnumerator Player()
        {
            var r = Radio.Me;
            var m = Jeu.Ambiance;
            Titre T(string id) => Radio.Titles.First(t => t.Id == id);
            Reglages.Put("music", true);
            Reglages.Put("music_volume", 0.4);
            yield return new Pause(2);
            _check(r.State == Radio.Etat.Arret && r.Received == 0 && CacheMusique.Size == 0, "rien n'est téléchargé tout seul");
            _check(m.Day.Playing || m.Night.Playing, "musique d'ambiance sans Internet");
            yield return Click("Lecteur musical");
            yield return new Pause(0.5f);
            _check(H.Window != null && H.Window.Title == "Musique", "fenêtre du lecteur");
            _check(Radio.Titles.All(t => Find(t.Name) != null), "dix titres dans la liste");
            _check(r.Received == 0, "ouvrir la fenêtre ne télécharge rien");
            yield return _shot("lecteur_arret");

            // Lecture au fil de l'eau, avec une connexion ralentie pour voir le début avant la fin de l'arrivée.
            Options.Set("debit", "400000");
            float from = Time.realtimeSinceStartup;
            var disco = T("disco-fever");
            yield return Click(disco.Name);
            yield return Until(() => r.State == Radio.Etat.Lecture, "le titre commence", 20);
            _check(!r.Complete && r.Received < disco.Bytes / 2, $"lecture avant la fin de l'arrivée : {r.Received} octets sur {disco.Bytes}, après {Time.realtimeSinceStartup - from:0.0} s");
            var levels = new List<float>();
            for (int i = 0; i < 12; i++) { yield return new Pause(0.2f); levels.Add(Loud(r.Source)); }
            Debug.Log("YAM niveaux : " + string.Join(" ", levels.Select(x => x.ToString("0.000"))));
            _check(r.Position > 1 && levels.Count(x => x > 0.001f) >= 9, "on l'entend dès le début");
            _check(!m.Day.Playing && !m.Night.Playing, "l'ambiance se tait");
            yield return _shot("lecteur");
            yield return Click("Pause");
            float at = r.Position;
            yield return new Pause(1);
            _check(r.State == Radio.Etat.Pause && Mathf.Abs(r.Position - at) < 0.1f, "pause");
            _check(!m.Day.Playing && !m.Night.Playing, "silence en pause");
            yield return Click("Reprendre");
            yield return new Pause(1);
            _check(r.State == Radio.Etat.Lecture && r.Position > at + 0.4f, "reprise au même endroit");
            Reglages.Put("music_volume", 0.2);
            yield return new Pause(0.6f);
            _check(Mathf.Abs(r.Source.volume - 0.2f * disco.Gain) < 0.02f, $"volume réglable : {r.Source.volume:0.00}");
            yield return Until(() => r.Complete, "titre reçu en entier", 25);
            _check(CacheMusique.Has(disco) && CacheMusique.Size == disco.Bytes, "titre gardé dans le cache");
            Options.Set("debit", "");

            // Connexion trop lente : pause courte, puis reprise seule.
            Options.Set("debit", "13000");
            var rio = T("rio-festival");
            r.Play(rio);
            yield return Until(() => r.State == Radio.Etat.Lecture, "départ sur connexion lente", 20);
            yield return Until(() => r.State == Radio.Etat.Chargement, "attente quand l'avance manque", 60);
            at = r.Position;
            _check(!r.Source.isPlaying && Radio.Holds, "pas de son haché, ni d'ambiance par-dessus");
            Options.Set("debit", "900000");
            yield return Until(() => r.State == Radio.Etat.Lecture && r.Position > at + 0.3f, "reprise toute seule", 10);
            Options.Set("debit", "");
            yield return Until(() => r.Complete, "deuxième titre reçu", 25);
            r.Jump(40);
            yield return Until(() => r.Position > rio.Seconds - 30, "les tranches s'enchaînent", 20);
            _check(r.State == Radio.Etat.Lecture && Loud(r.Source) > 0.001f, "lecture continue");

            // Boucle sur un titre : relu depuis le cache.
            long net = r.Received;
            Reglages.Put("repeat", "titre");
            r.Jump(2);
            yield return Until(() => r.Now == rio && r.State == Radio.Etat.Lecture && r.Position < 5 && r.Position > 0.2f, "le titre recommence", 12);
            _check(r.Received == net, "relu sans Internet");
            yield return Click("Précédent");
            yield return Until(() => r.Now == disco && r.State == Radio.Etat.Lecture, "précédent", 12);
            Reglages.Put("repeat", "liste");
            yield return Click("Suivant");
            yield return Until(() => r.Now.Id == "african-sunset" && r.State == Radio.Etat.Lecture, "suivant", 20);
            yield return Until(() => r.Complete, "troisième titre reçu", 30);
            _check(CacheMusique.Size <= CacheMusique.Limit && CacheMusique.Has(r.Now), $"cache sous la limite : {CacheMusique.Size}");
            r.Jump(2);
            yield return Until(() => r.Now.Id == "breakdance-battle" && r.State == Radio.Etat.Lecture, "enchaînement en fin de titre", 20);
            yield return Until(() => r.Complete, "quatrième titre reçu", 30);
            _check(CacheMusique.Size <= CacheMusique.Limit && CacheMusique.Has(r.Now) && !CacheMusique.Has(rio), $"le plus ancien laisse sa place : {CacheMusique.Size}");
            // Fin de liste sans boucle.
            r.Play(rio);
            yield return Until(() => r.Complete, "dernier titre", 30);
            yield return new Pause(0.3f);
            Reglages.Put("repeat", "non");
            r.Jump(2);
            yield return Until(() => r.State == Radio.Etat.Arret, "arrêt en fin de liste", 12);
            yield return Until(() => m.Day.Playing || m.Night.Playing, "l'ambiance revient", 3);
            // Aléatoire : les dix titres passent avant qu'un seul revienne.
            Reglages.Put("repeat", "liste");
            yield return Click("Lecture aléatoire");
            _check(Reglages.B("shuffle"), "aléatoire activé");
            var seen = new List<string> { r.Now.Id };
            for (int i = 0; i < 9; i++) { r.Next(); seen.Add(r.Now.Id); yield return null; }
            _check(seen.Distinct().Count() == 10, "aléatoire sans répétition : " + string.Join(" ", seen));
            r.Stop();

            // Hors connexion.
            Options.Set("musiques", "https://127.0.0.1:9/");
            var kept = Radio.Titles.First(CacheMusique.Has);
            var gone = Radio.Titles.First(t => !CacheMusique.Has(t));
            r.Play(gone);
            yield return Until(() => r.State == Radio.Etat.Erreur, "erreur annoncée sans Internet", 20);
            _check(r.Message.Contains("connexion"), "message : " + r.Message);
            yield return Until(() => m.Day.Playing || m.Night.Playing, "l'ambiance continue hors connexion", 3);
            yield return _shot("lecteur_hors_ligne");
            r.Play(kept);
            yield return Until(() => r.State == Radio.Etat.Lecture, "un titre gardé se lit hors connexion", 10);
            yield return new Pause(0.5f);
            r.Jump(2);
            var before = r.Now;
            yield return Until(() => r.Now != before && r.State == Radio.Etat.Lecture, "enchaîne sur un autre titre gardé", 12);
            _check(CacheMusique.Has(r.Now), "titre gardé");
            r.Stop();
            Options.Set("musiques", "https://github.com/realStarYAM/yam-world/releases/download/musiques-v1/");

            // Données mobiles.
            Options.Set("donnees", "oui");
            net = r.Received;
            r.Play(gone);
            yield return new Pause(1);
            _check(r.State == Radio.Etat.Erreur && r.Received == net && r.Message.Contains("données mobiles"), "données mobiles économisées");
            yield return new Pause(0.2f);
            Reglages.Put("music_mobile", true);
            yield return Click("Réessayer");
            yield return Until(() => r.State == Radio.Etat.Lecture, "données mobiles autorisées", 20);
            // Musique coupée : plus aucun octet.
            Reglages.Put("music", false);
            yield return new Pause(0.8f);
            net = r.Received;
            yield return new Pause(1.5f);
            _check(r.State == Radio.Etat.Arret && r.Received == net && !m.Day.Playing && !m.Night.Playing, "musique désactivée : ni son ni téléchargement");
            Options.Set("donnees", "");
            // Vider le cache.
            var clear = Find("Vider le cache");
            clear.GetFirstAncestorOfType<ScrollView>().ScrollTo(clear);
            yield return new Pause(0.3f);
            yield return _shot("lecteur_bas");
            yield return Click("Vider le cache");
            yield return new Pause(0.3f);
            _check(CacheMusique.Size == 0, "cache vidé");
            H.CloseWindow();
        }

        IEnumerator Skins()
        {
            H.Open("safety");
            yield return new Pause(0.4f);
            yield return Click("Interface");
            yield return new Pause(0.4f);
            foreach (var t in Theme.All)
            {
                var card = Find(t.Name);
                _check(card != null, "carte : " + t.Name);
                if (card == null) continue;
                card.GetFirstAncestorOfType<ScrollView>().ScrollTo(card);
                yield return new Pause(0.15f);
                yield return Click(t.Name);
                yield return new Pause(0.35f);
                _check(Ui.T.Id == t.Id && Reglages.S("skin") == t.Id, "appliqué : " + t.Name);
                _check(File.ReadAllText(Path.Combine(Reglages.Folder, "reglages.json")).Contains($"\"{t.Id}\""), "enregistré : " + t.Name);
                var ink = H.Bars[2].Q<Label>().resolvedStyle.color;
                _check(t.Id == "classic" || Mathf.Abs(ink.r - t.Ink.r) + Mathf.Abs(ink.g - t.Ink.g) + Mathf.Abs(ink.b - t.Ink.b) < 0.02f, "toute l'interface change : " + t.Name);
                yield return _shot("theme_" + t.Id);
            }
            // Décor lent, puis immobile sans animations.
            Reglages.Put("skin", "sakura");
            float at = Decor.Clock;
            yield return new Pause(1);
            _check(Decor.Clock > at + 0.5f, "décor animé");
            Reglages.Put("calm", true);
            yield return null;
            at = Decor.Clock;
            yield return new Pause(1);
            _check(Decor.Clock == at, "décor immobile en mode calme");
            Reglages.Put("calm", false);
            foreach (var id in new[] { "retro", "neon", "kabylie", "glace" })
            {
                Reglages.Put("skin", id);
                foreach (var what in new[] { "music", "wardrobe" })
                {
                    H.Open(what);
                    yield return new Pause(1.2f);
                    yield return _shot($"theme_{id}_{what}");
                    H.CloseWindow();
                }
            }
            Reglages.Put("skin", "classic");
        }
    }
}
