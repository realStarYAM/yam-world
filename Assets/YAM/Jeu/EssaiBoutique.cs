using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    public partial class EssaiInterface
    {
        /// Vignettes des articles qui n'en ont pas, prises sur l'avatar de départ. Pour la préparation du jeu seulement.
        IEnumerator Stills()
        {
            foreach (var id in Catalogue.Wear.Where(e => !File.Exists(Path.Combine(Catalogue.Root, "fashion", "vignettes", e.Key + ".png"))).Select(e => e.Key).ToList())
            {
                var slot = Catalogue.Wear.O(id).S("slot");
                var look = Catalogue.DefaultLook().With("hair", "hair_court");
                if (slot == "eyes" || slot == "face") look["chair"] = "";
                if (slot == "jacket") Catalogue.PutOn(look, "top", "street_tee");
                Catalogue.PutOn(look, slot, id);
                var c = new Apercu.Coin("Vignette", 768, 768, new Vector3(-42, 28), 1.05f, 0.7f);
                var a = c.Person(look);
                a.Face(slot == "ear" ? 70 : 20, true);
                yield return Until(() => a.Ready, "prêt : " + id, 20);
                yield return new Pause(0.4f);
                float h = a.Body.Height;
                var (mid, size) = slot == "aid" ? (0.5f, 1.15f) : slot == "ear" ? (0.86f, 0.2f) : slot == "head" || slot == "face" ? (0.88f, 0.3f) : slot == "bottom" ? (0.33f, 0.62f) : slot == "shoes" ? (0.07f, 0.24f) : (0.62f, 0.52f);
                c.Cam.orthographic = true;
                c.Cam.orthographicSize = h * size * 0.5f;
                var at = new Vector3(0, h * mid, 0);
                c.Look(at + new Vector3(0, 0.2f, 1).normalized * 8, at);
                c.Cam.Render();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), id + ".png"), Apercu.Read(c.Image, 192, 192).EncodeToPNG());
                c.Free();
            }
        }

        IEnumerator Shop()
        {
            int Yams() => P.I("coins");
            int Iams() => P.I("iams");
            yield return Click("Boutique");
            yield return Until(() => H.Window?.Title == "YAM Shop", "YAM Shop ouvert");
            yield return new Pause(0.5f);
            yield return _shot("shop_streetwear");
            int y = Yams(), n = Iams();
            yield return Click("cadeau du jour");
            yield return Until(() => Yams() == y + 50, "cadeau de 50 YAMS");
            _check(H.Window.Q("cadeau du jour").enabledSelf == false, "cadeau éteint jusqu'à demain");

            foreach (var (tab, _) in new[] { ("Vêtements", 0), ("Accessoires", 0), ("Meubles", 0), ("Véhicules", 0), ("Gestes et danses", 0), ("Offerts", 0), ("Inventaire", 0) })
            {
                yield return Click(tab);
                yield return Until(() => !Apercu.Working, "images : " + tab, 30);
                yield return new Pause(0.2f);
                var bars = H.Window.Q<ScrollView>("rayon");
                _check(bars.Query<Button>().ToList().Count > 0, "rayon rempli : " + tab);
                _check(bars.worldBound.yMax <= Hud.Full.y + 1 && bars.worldBound.xMax <= Hud.Full.x + 1, "rayon dans l'écran : " + tab);
                yield return _shot("shop_" + tab.ToLower().Split(' ')[0]);
            }

            // Aperçu, annulation, achat, double clic, port.
            y = Yams();
            yield return Click("YAM Streetwear");
            yield return Click("Voir : Sweat Streetwear");
            yield return Until(() => H.Window?.Q<Scene>()?.Avatar.Ready == true, "aperçu vivant", 20);
            yield return new Pause(0.5f);
            _check(H.Window.Q<Scene>().Avatar.Look.S("top") == "street_hoodie" && P.O("look").S("top") != "street_hoodie", "aperçu sans achat ni changement de tenue");
            yield return _shot("shop_apercu");
            yield return Click("Payer en YAMS");
            yield return new Pause(0.3f);
            yield return _shot("shop_confirmer");
            _check(Yams() == y, "rien n'est payé avant la confirmation");
            yield return Click("Annuler");
            _check(Yams() == y && !P.L("wear").Contains("street_hoodie"), "annuler ne coûte rien");
            yield return Click("Payer en YAMS");
            var yes = Find("Confirmer");
            var at = Screen_(yes.worldBound.center);
            yield return ClickAt(at);
            yield return ClickAt(at);
            yield return Until(() => P.L("wear").Contains("street_hoodie"), "sweat acheté");
            _check(Yams() == y - 130, $"payé une fois : {y} puis {Yams()}");
            yield return Until(() => Find("Porter") != null, "bouton Porter");
            yield return Click("Porter");
            yield return Until(() => P.O("look").S("top") == "street_hoodie", "sweat porté");

            // Geste en IAMS.
            n = Iams();
            yield return Click("Retour à la boutique");
            yield return Click("Gestes et danses");
            yield return Click("Voir : Robot");
            yield return new Pause(1.4f);
            yield return _shot("shop_robot");
            yield return Click("Payer en IAMS");
            yield return Click("Confirmer");
            yield return Until(() => P.L("moves").Contains("dance_robot") && Iams() == n - 900, "danse payée 900 IAMS");
            yield return Click("Le faire");
            yield return Until(() => W.Me.Avatar.Pose == "dance" && W.Me.Avatar.Dance == "robot", "danse jouée");
            yield return new Pause(1.2f);
            yield return _shot("shop_danse");
            yield return Click("Expressions");
            yield return Click("Danses");
            _check(Find("Robot") != null && Find("Vague") == null, "seules les danses obtenues sont au menu");
            yield return Click("Expressions");

            // Les nouveaux gestes et danses, vus en aperçu : corps posé au sol.
            yield return Click("Boutique");
            foreach (var m in Catalogue.Moves)
            {
                yield return Click(Modules.VipItem(m.Key) ? "YVIP" : "Gestes et danses", H.Window);
                yield return Click("Voir : " + ((Obj)m.Value).S("name"));
                yield return Until(() => H.Window?.Q<Scene>()?.Avatar.Ready == true, "aperçu : " + m.Key, 20);
                float low = 9, high = -9;
                for (float t = 0; t < 2.4f; t += Time.deltaTime)
                {
                    yield return null;
                    if (t < 0.6f || !(H.Window?.Q<Scene>()?.Avatar.Body is Corps b)) continue;
                    (low, high) = (Mathf.Min(low, b.Lowest()), Mathf.Max(high, b.Lowest()));
                }
                yield return _shot("geste_" + m.Key);
                _check(low > -0.06f && high < 0.12f, $"{m.Key} : point le plus bas de {low:0.00} à {high:0.00} m");
                yield return Click("Retour à la boutique");
            }
            yield return Click("Inventaire");
            yield return Until(() => !Apercu.Working, "inventaire dessiné", 30);
            _check(Find("Voir : Sweat Streetwear") != null && Find("Voir : Robot") != null, "achats dans l'inventaire");
            yield return _shot("shop_inventaire");
            yield return Click("Fermer");

            // Studio de mode : deux appuis pour payer.
            y = Yams();
            H.Open("wardrobe");
            yield return Until(() => H.Window?.Q<StudioMode>() != null, "studio ouvert");
            var st = H.Window.Q<StudioMode>();
            st.Put("face", "face_soleil");
            yield return new Pause(0.4f);
            yield return Click("Acheter et porter : 60 YAMS");
            _check(Yams() == y, "studio : le premier appui ne paie pas");
            yield return _shot("studio_confirmer");
            yield return Click("Confirmer l'achat : 60 YAMS");
            yield return Until(() => P.L("wear").Contains("face_soleil") && Yams() == y - 60, "studio : payé après confirmation");
            yield return Click("Porte-monnaie");
            yield return new Pause(0.3f);
            yield return _shot("shop_journal");
            yield return Click("Fermer");
        }
    }
}
