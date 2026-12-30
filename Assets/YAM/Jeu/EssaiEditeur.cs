using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    public partial class EssaiInterface
    {
        static string FileHash(string path)
        {
            if (!File.Exists(path)) return "";
            using var s = File.OpenRead(path);
            using var h = SHA256.Create();
            return BitConverter.ToString(h.ComputeHash(s));
        }

        /// Vérifie l'éditeur d'avatars temps réel (BlendShapes, os humanoïdes, teintes, reset, sauvegarde, VRM 0.x / 1.0, VRoid Hub protégé, fauteuil).
        IEnumerator EditorTest()
        {
            string baseVrm = Tenues.BaseFile(Catalogue.DefaultLook());
            string nayaVrm = Path.Combine(Catalogue.Root, "avatars", "naya.vrm");
            string solVrm = Path.Combine(Catalogue.Root, "avatars", "sol.vrm");
            string hashBase = FileHash(baseVrm), hashNaya = FileHash(nayaVrm), hashSol = FileHash(solVrm);

            // 1. Avatar YAM dans YAM Fashion Studio
            yield return Click("Tenue");
            var s = H.Window.Q<StudioMode>();
            yield return Until(() => s != null && s.Stage.Avatar.Ready, "studio ouvert sur avatar YAM", 15);
            float baseHeight = s.Stage.Avatar.Body.Height;
            yield return Click("Éditeur", s);
            yield return new Pause(0.5f);
            var yamShapes = EditeurAvatar.DiscoverShapes(s.Stage.Avatar.Body);
            _check(yamShapes.Count > 0, $"YAM : {yamShapes.Count} BlendShapes découverts");
            yield return _shot("editeur_yam_visage");

            // Test BlendShape visage en direct
            var faceShape = yamShapes.FirstOrDefault(x => x.Key.Contains("Joy") || x.Key.Contains("Fun")) ?? yamShapes[0];
            s.SetEditorShape(faceShape.Key, 0.85f);
            yield return new Pause(0.4f);
            float maxW = s.Stage.Avatar.Body.Own.Where(p => p.R.sharedMesh != null && p.R.sharedMesh.blendShapeCount > 0)
                .SelectMany(p => Enumerable.Range(0, p.R.sharedMesh.blendShapeCount).Select(i => p.R.GetBlendShapeWeight(i))).DefaultIfEmpty(0).Max();
            _check(maxW >= 75f, $"YAM : BlendShape {faceShape.Key} appliqué ({maxW:0}%)");
            yield return _shot("editeur_yam_blendshape");

            // Test sous-onglet Yeux & Sourcils
            yield return Click("Yeux & Sourcils", s);
            s.SetEditorBone("eyes", 1.22f);
            s.SetEditorToneFloat("eye_light", 0.18f);
            yield return new Pause(0.6f);
            yield return _shot("editeur_yam_yeux");

            // Test sous-onglet Nez & Bouche
            yield return Click("Nez & Bouche", s);
            var mouthShape = yamShapes.FirstOrDefault(x => x.Region == EditeurAvatar.Region.Bouche);
            if (mouthShape != null) s.SetEditorShape(mouthShape.Key, 0.7f);
            yield return Click("Framboise", s);
            yield return new Pause(0.6f);
            yield return _shot("editeur_yam_bouche");

            // Test sous-onglet Corps (proportions réelles)
            yield return Click("Corps", s);
            s.SetEditorBone("height", 1.15f);
            s.SetEditorBone("head", 1.12f);
            s.SetEditorBone("shoulders", 1.16f);
            s.SetEditorBone("arms", 1.10f);
            s.SetEditorBone("legs", 1.12f);
            yield return new Pause(0.8f);
            float tallHeight = s.Stage.Avatar.Body.Height;
            _check(tallHeight > baseHeight + 0.12f, $"YAM : taille modifiée ({baseHeight:0.00} m -> {tallHeight:0.00} m)");
            float footY = Mathf.Min(
                Rep.V(s.Stage.Avatar.transform.InverseTransformPoint(s.Stage.Avatar.Body.Bone("LeftFoot").position)).y,
                Rep.V(s.Stage.Avatar.transform.InverseTransformPoint(s.Stage.Avatar.Body.Bone("RightFoot").position)).y);
            _check(footY > -0.04f && footY < 0.25f, $"YAM : pieds proches du sol après redimensionnement ({footY:0.00} m)");
            yield return _shot("editeur_yam_corps");

            // Test sous-onglet Peau & Cheveux
            yield return Click("Peau & Cheveux", s);
            s.SetEditorToneFloat("skin_warm", 0.20f);
            s.SetEditorToneFloat("skin_light", -0.10f);
            s.SetEditorToneFloat("hair_light", 0.18f);
            yield return new Pause(0.6f);
            yield return _shot("editeur_yam_teints");

            // Sauvegarde non destructive
            yield return Click("Porter cette tenue", s);
            yield return Until(() => H.Window == null, "éditeur sauvegardé");
            yield return new Pause(0.6f);
            _check(FileHash(baseVrm) == hashBase, "YAM : fichier .vrm original strictement intact");
            var saved = Penderie.LoadStyle("");
            _check(Mathf.Approximately((float)saved.O("editor").O("bones").F("height"), 1.15f), "éditeur : taille persistée dans le JSON");
            _check(Mathf.Approximately((float)saved.O("editor").O("shapes").F(faceShape.Key), 0.85f), "éditeur : BlendShape persisté dans le JSON");

            // Réouverture + compatibilité fauteuil roulant + audition
            yield return Click("Tenue");
            s = H.Window.Q<StudioMode>();
            yield return Until(() => s != null && s.Stage.Avatar.Ready, "studio rouvert", 15);
            yield return Click("Éditeur", s);
            _check(s.Stage.Avatar.Body.Height > baseHeight + 0.12f, "éditeur : taille rechargée au studio");
            s.Put("chair", "chair_sport");
            s.Put("ear", "ear_appareils");
            s.Stage.Focus("body");
            yield return new Pause(1.2f);
            yield return _shot("editeur_yam_fauteuil");

            // Thèmes YAM World
            Reglages.Put("skin", "verre_sombre");
            yield return new Pause(0.35f);
            yield return _shot("editeur_theme_or");
            Reglages.Put("skin", "rgb");
            yield return new Pause(0.35f);
            yield return _shot("editeur_theme_rgb_or");
            Reglages.Put("skin", "verre");

            // Réinitialisation complète
            yield return Click("Tout réinitialiser", s);
            yield return new Pause(0.6f);
            _check(EditeurAvatar.IsDefault(s.Style.O("editor")), "éditeur : réinitialisation remet editor à défaut");
            _check(Mathf.Abs(s.Stage.Avatar.Body.Height - baseHeight) < 0.03f, $"éditeur : taille restaurée ({s.Stage.Avatar.Body.Height:0.00} m)");
            float afterResetW = s.Stage.Avatar.Body.Own.Where(p => p.R.sharedMesh != null && p.R.sharedMesh.blendShapeCount > 0)
                .SelectMany(p => Enumerable.Range(0, p.R.sharedMesh.blendShapeCount).Select(i => p.R.GetBlendShapeWeight(i))).DefaultIfEmpty(0).Max();
            _check(afterResetW < 5f, $"éditeur : BlendShapes remis à 0 ({afterResetW:0}%)");
            yield return Click("Porter cette tenue", s);
            yield return Until(() => H.Window == null, "reset sauvegardé");

            // 2. Test direct VRM 1.0 (naya.vrm) et VRM 0.x (sol.vrm) sans modifier les fichiers d'origine
            foreach (var (name, path, expectedHash) in new[] { ("naya", nayaVrm, hashNaya), ("sol", solVrm, hashSol) })
            {
                Reglages.Put("model", path);
                yield return Click("Tenue");
                s = H.Window.Q<StudioMode>();
                yield return Until(() => s != null && !s.Busy && s.Target == path && s.Stage.Avatar.Ready, $"studio ouvert sur {name}", 20);
                yield return Click("Éditeur", s);
                yield return new Pause(0.5f);
                var found = EditeurAvatar.DiscoverShapes(s.Stage.Avatar.Body);
                _check(found.Count > 0, $"{name} : {found.Count} BlendShapes découverts");
                float h0 = s.Stage.Avatar.Body.Height;
                s.SetEditorBone("height", 0.90f);
                s.SetEditorBone("head", 1.15f);
                s.SetEditorShape(found[0].Key, 0.9f);
                yield return new Pause(0.6f);
                _check(s.Stage.Avatar.Body.Height < h0 - 0.08f, $"{name} : proportions appliquées ({h0:0.00} -> {s.Stage.Avatar.Body.Height:0.00})");
                yield return _shot($"editeur_{name}_visage");
                s.ResetEditorAll();
                yield return new Pause(0.4f);
                _check(Mathf.Abs(s.Stage.Avatar.Body.Height - h0) < 0.03f, $"{name} : reset restauré");
                _check(FileHash(path) == expectedHash, $"{name} : fichier .vrm original strictement intact");
                yield return Click("Fermer", H.Window);
                yield return new Pause(0.3f);
            }
            Reglages.Put("model", "");

            // 3. Test protection licence VRoid Hub
            var fake = VroidHub.Source;
            VroidHub.Source = new HubEssai { Saved = true };
            try
            {
                Reglages.Put("model", "vroidhub:essai1");
                yield return Click("Tenue");
                s = H.Window.Q<StudioMode>();
                yield return Until(() => s != null && !s.Busy && s.Target == "vroidhub:essai1", "studio ouvert sur VRoid Hub simulé", 20);
                yield return Click("Éditeur", s);
                yield return new Pause(0.4f);
                _check(s.Query<Slider>(className: "glissiere").First() == null, "VRoid Hub : aucun curseur de modification affiché");
                _check(s.Query<Label>().ToList().Any(l => l.text.Contains("VRoid Hub")), "VRoid Hub : avertissement de licence affiché");
                yield return _shot("editeur_vroidhub_protege");
                H.CloseWindow();
                yield return new Pause(0.2f);
            }
            finally
            {
                Reglages.Put("model", "");
                VroidHub.Source = fake;
            }
        }
    }
}
