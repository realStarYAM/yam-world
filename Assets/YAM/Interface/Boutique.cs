using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// YAM Shop : rayons, aperçu, confirmation, inventaire et cadeau du jour. L'autorité vérifie et enregistre chaque achat.
    public partial class Hud
    {
        static readonly (string id, string name)[] Aisles =
        {
            ("street", "YAM Streetwear"), ("clothes", "Vêtements"), ("extra", "Accessoires"), ("home", "Meubles"), ("terrains", "Terrains"), ("yvip", "YVIP"),
            ("cars", "Véhicules"), ("moves", "Gestes et danses"), ("free", "Offerts"), ("mine", "Inventaire"),
        };
        static readonly HashSet<string> Clothes = new HashSet<string> { "hair", "top", "bottom", "shoes", "jacket", "legs" }, Extras = new HashSet<string> { "head", "face", "back", "neck", "chair" };

        /// Articles d'un rayon, du moins cher au plus cher.
        static List<string> Aisle(string tab)
        {
            IEnumerable<string> Worn(Func<Obj, bool> ok) => Catalogue.Wear.Where(e => ok((Obj)e.Value)).Select(e => e.Key);
            bool Sold(string id) => Catalogue.Price(id) > 0;
            var l = tab switch
            {
                "street" => Worn(w => w.S("set") == "street"),
                "clothes" => Worn(w => Clothes.Contains(w.S("slot")) && w.S("set") != "street" && !w.B("vip")).Where(Sold),
                "extra" => Worn(w => Extras.Contains(w.S("slot")) && w.S("set") != "street" && !w.B("vip")).Where(Sold),
                "home" => Catalogue.Furniture.Keys.Where(Sold).Where(id => !Modules.VipItem(id)),
                "yvip" => Catalogue.Wear.Keys.Concat(Catalogue.Furniture.Keys).Concat(Catalogue.Moves.Keys).Where(Modules.VipItem),
                "cars" => Voitures.All.Keys.Where(Sold),
                "moves" => Catalogue.Moves.Keys.Where(id => !Modules.VipItem(id)),
                "free" => Worn(w => w.I("price") == 0 && w.S("slot") != "base" && w.S("slot") != "chair" && w.S("slot") != "aid" && w.S("slot") != "ear"),
                _ => Catalogue.Wear.Keys.Concat(Catalogue.Moves.Keys).Concat(Voitures.All.Keys).Where(id => Catalogue.Price(id) != 0).Concat(Catalogue.Furniture.Keys).Where(id => Profil.Count(Partie.Profile, id) > 0),
            };
            return l.OrderBy(id => Catalogue.Price(id)).ToList();
        }

        static VisualElement Purse() => Ui.Row(6, new Icone("coin", 22), Roles.Purse("", 17), new VisualElement().Size(4), new Icone("iams", 22), Roles.Purse("iams", 17));

        static bool GiftReady => !Partie.Profile.L("gift_days").Any(d => Obj.Int(d) == (int)(Partie.Now / 86400));

        public void ShopWindow(string tab = "street", float scroll = 0)
        {
            var w = ShowWindow(Catalogue.Data.O("SHOP").S("name"), 760);
            var gift = Ui.Button(GiftReady ? $"Cadeau du jour : {Catalogue.ShopGift} YAMS" : "Cadeau reçu, revenez demain", null, GiftReady);
            gift.SetEnabled(GiftReady);
            gift.clicked += async () =>
            {
                gift.SetEnabled(false);
                if ((await Partie.Act("shop_gift")).B("ok")) Sons.Play("coin");
                if (Window == w) ShopWindow(tab, w.Q<ScrollView>("rayon")?.scrollOffset.y ?? 0);
            };
            gift.name = "cadeau du jour";
            var grid = Ui.Flow(10);
            if (tab == "terrains") foreach (var l in Modules.Lands) { var land = l.Key; grid.Put(LandCard(land, () => LandWindow(land))); }
            else foreach (var id in Aisle(tab)) grid.Put(ItemCard(id, () => ItemWindow(id, tab, w.Q<ScrollView>("rayon")?.scrollOffset.y ?? 0)));
            var s = Ui.Scroll(grid.childCount > 0 ? grid : (VisualElement)Ui.Para("Vos achats apparaîtront ici."), 340);
            s.name = "rayon";
            s.schedule.Execute(() => s.scrollOffset = new Vector2(0, scroll)).StartingIn(30);
            w.Body.Put(Ui.Row(8, Purse(), Ui.Spacer(), Ui.IconButton("yamin", "Ouvrir YAMIN", () => Open("yamin")), gift), Ui.Segments(Aisles, tab, t => ShopWindow(t), 36), tab == "yvip" ? Ui.Row(10, new Icone("yvip", 26), Ui.Para(Yvip.On ? $"Membre YVIP, encore {Yvip.Many(Yvip.Days, "jour")}." : "Ces articles sont réservés aux membres YVIP actifs. Une fois achetés, ils restent à vous.").Grow(), Ui.Button(Yvip.On ? "Mon YVIP" : "Découvrir YVIP", () => VipWindow())) : null, s,
                Ui.Para("Tout se paie en YAMS ou en IAMS gagnés en jouant. Aucun achat en argent réel.", 14));
        }

        public static VisualElement Still(string id, float w, float h)
        {
            VisualElement pic = null;
            switch (Catalogue.Kind(id))
            {
                case "furniture": return Apercu.Furniture(id, w, h);
                case "car": return Apercu.Car(id, Voitures.All.O(id).I("paint"), w, h);
                case "wear": if (Apercu.Saved(Path.Combine(Catalogue.Root, "fashion", "vignettes", id + ".png")) is Texture2D t) pic = Ui.Picture(t, h * 1.1f, h); break;
            }
            pic ??= new Icone(Catalogue.Moves.ContainsKey(id) ? id : "shirt", h * 0.62f);
            var box = new VisualElement().Size(w, h);
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.Add(pic);
            return box;
        }

        static VisualElement Tag(string id)
        {
            int had = Profil.Count(Partie.Profile, id), price = Catalogue.Price(id);
            if (Catalogue.Kind(id) != "furniture" && had > 0) return Ui.Label(price != 0 ? "Obtenu" : "Offert", 14, 700, "bon").Class("centre");
            if (price <= 0) return Ui.Label("Obtenu", 14, 700, "bon").Class("centre");
            var both = Ui.Row(8, Ui.Price(price), Ui.Price(Catalogue.Price(id, "iams"), "iams"));
            both.style.justifyContent = Justify.Center;
            return both;
        }

        static Button ItemCard(string id, Action open)
        {
            var name = Catalogue.Article(id).S("name");
            int had = Catalogue.Kind(id) == "furniture" ? Partie.Profile.O("furniture").I(id) : 0;
            var b = Ui.Button("", open).Class("carte").Size(162, 150).Hint("Voir : " + name);
            b.Add(Ui.Col(2, Still(id, 148, 86), Ui.Label(name + (had > 0 ? $" ({had})" : ""), 14, 600, "centre").Class("une-ligne"), Tag(id)).Ghost());
            if (Modules.VipItem(id))
            {
                var badge = new Icone("yvip", 20);
                badge.style.position = Position.Absolute;
                badge.style.top = 6;
                badge.End(6);
                b.Add(badge);
            }
            return b;
        }

        /// Fiche d'un article, avec un aperçu vivant sur votre avatar YAM.
        void ItemWindow(string id, string tab, float scroll = 0)
        {
            var kind = Catalogue.Kind(id);
            var def = Catalogue.Article(id);
            var w = ShowWindow(def.S("name"), 700);
            float high = Fenetre.Low ? Mathf.Max(150, View.y - 130) : 330, wide = Fenetre.Low ? 230 : 290;
            var stage = new VisualElement().Class("fond");
            stage.style.flexShrink = 0;
            stage.style.alignItems = Align.Center;
            VisualElement tools = null;
            if (kind == "wear" || kind == "move")
            {
                var scene = new Scene(wide, high - 40);
                var look = Partie.Profile.O("look").Copy();
                if (kind == "wear") Catalogue.PutOn(look, def.S("slot"), id);
                scene.Avatar.SetLook(look);
                if (kind == "move")
                {
                    scene.Act(id);
                    if (!id.StartsWith("dance")) scene.schedule.Execute(() => scene.Act(id)).Every(3600);
                }
                else tools = StudioMode.Tools(scene, false);
                scene.name = "aperçu";
                stage.Add(scene);
            }
            else
            {
                var pic = Still(id, wide, wide * 0.7f);
                pic.name = "aperçu";
                stage.Add(pic);
            }
            bool one = kind != "furniture";
            int had = Profil.Count(Partie.Profile, id), price = Catalogue.Price(id);
            var side = Ui.Col(10, Purse()).Grow();
            if (def.S("set") == "street") side.Put(Ui.Label("Collection YAM Streetwear", 15, 700, "prune"));
            if (def.S("about") != "") side.Put(Ui.Para(def.S("about")));
            if (def.S("gift") != "") side.Put(Ui.Para("Objet reçu en cadeau : " + def.S("gift") + ". Il ne se vend pas."));
            if (def.B("vip")) side.Put(Ui.Row(8, new Icone("yvip", 22), Ui.Label("Exclusivité YVIP", 15, 700, "prune")));
            if (kind == "furniture" && had > 0) side.Put(Ui.Para($"Dans votre réserve : {had}"));
            if (had > 0) side.Put(Ui.Label(price != 0 ? "Vous l'avez" : "Offert à tous", 15, 700, "bon"), UseButton(id, kind));
            if (def.B("vip") && !Yvip.On && !(one && had > 0)) side.Put(Ui.Para("Réservé aux membres YVIP actifs."), Ui.Button("Découvrir YVIP", () => VipWindow(), true));
            else if (price > 0 && !(one && had > 0))
                foreach (var cur in new[] { "", "iams" })
                {
                    int cost = Catalogue.Price(id, cur), have = Roles.Have(cur);
                    var unit = cur == "iams" ? "IAMS" : "YAMS";
                    var b = Ui.Button($"Payer {Ui.Count(cost)} {unit}", () => ConfirmWindow(id, cur, tab, scroll), cur == "");
                    b.name = "Payer en " + unit;
                    b.style.minHeight = 46;
                    b.SetEnabled(have >= cost);
                    side.Put(b);
                    if (have < cost) side.Put(Ui.Para($"Il vous manque {Ui.Count(cost - have)} {unit}.", 14));
                }
            var back = Ui.Button("Retour à la boutique", () => ShopWindow(tab, scroll));
            side.Put(back);
            var row = Ui.Row(18, Ui.Col(8, stage, tools), side);
            row.style.alignItems = Align.FlexStart;
            w.Body.Put(row);
        }

        Button UseButton(string id, string kind)
        {
            if (kind == "furniture") return Ui.Button("Placer chez moi", HomeAction);
            if (kind == "car") return Ui.Button("Ouvrir le garage", () => GarageWindow(id));
            if (kind == "move") return Ui.Button("Le faire", () => { CloseWindow(); _ = Partie.Act("emote", new Obj { ["id"] = id }); });
            return Ui.Button("Porter", async () =>
            {
                // Un avatar importé s'habille dans le studio.
                if (Reglages.S("model") != "") { WardrobeWindow(); return; }
                var look = Partie.Profile.O("look").Copy();
                Catalogue.PutOn(look, Catalogue.Wear.O(id).S("slot"), id);
                if (!(await Partie.Act("set_look", new Obj { ["look"] = look })).B("ok")) return;
                World.Me?.Mine();
                Toast("Vous portez : " + Catalogue.Wear.O(id).S("name"));
            });
        }

        void ConfirmWindow(string id, string cur, string tab, float scroll)
        {
            var name = Catalogue.Article(id).S("name");
            int cost = Catalogue.Price(id, cur);
            Confirm("Confirmer l'achat ?", Still(id, 120, 84), name, cost, cur, order => Partie.Act("shop_buy", new Obj { ["item"] = id, ["cur"] = cur, ["price"] = cost, ["order"] = order }), "Acheté : " + name, () => ItemWindow(id, tab, scroll));
        }

        // --- Terrains --------------------------------------------------------------------------------

        static string Sides(Obj def) => $"jusqu'à {def.I("max")} cases sur {def.I("max")}";

        static Button LandCard(string id, Action open)
        {
            var def = Modules.Lands.O(id);
            var b = Ui.Button("", open).Class("carte").Size(200, 168).Hint("Voir : " + def.S("name"));
            var pic = new Plan(def.I("max"), def.I("max"), def.B("outdoor") ? 6 : 0, 0, def.B("outdoor")).Size(150, 88);
            pic.style.alignSelf = Align.Center;
            var both = Ui.Row(8, Ui.Price(def.I("price")), Ui.Price(def.I("price") * Catalogue.IamsRate, "iams"));
            both.style.justifyContent = Justify.Center;
            b.Add(Ui.Col(3, pic, Ui.Label(def.S("name"), 14, 700, "centre"), id == "extension" && Partie.Profile.B("bigger") ? Ui.Label("Obtenu", 14, 700, "bon").Class("centre") : both).Ghost());
            return b;
        }

        /// Fiche d'un terrain : dimensions, règles, puis achat.
        void LandWindow(string id)
        {
            var def = Modules.Lands.O(id);
            var w = ShowWindow(def.S("name"), 660);
            int max = def.I("max"), lots = Partie.Profile.L("lots").Count, most = Modules.M.I("LOTS_MAX");
            bool more = id == "extension", had = more && Partie.Profile.B("bigger");
            var side = Ui.Col(9, Purse(), Ui.Para(def.S("about")), Ui.Label("Dimensions : " + Sides(def), 15, 700),
                Ui.Para(more ? "Après l'achat, changez la longueur et la largeur dans « Aménager »." : def.B("outdoor") ? "En plein air : clôture, pelouse et ciel. Sol, dimensions et décorations se changent quand vous voulez." : "Sol, murs, dimensions et décorations se changent quand vous voulez.")).Grow();
            if (had) side.Put(Ui.Label("Vous l'avez", 15, 700, "bon"), Ui.Button("Aménager ma maison", () => Travel(Modules.PlaceId(Partie.Me, 0))));
            else if (!more && lots >= most) side.Put(Ui.Para($"Vous avez déjà {most} terrains, le maximum."));
            else
                foreach (var cur in new[] { "", "iams" })
                {
                    int cost = def.I("price") * (cur == "iams" ? Catalogue.IamsRate : 1), have = Roles.Have(cur);
                    var unit = cur == "iams" ? "IAMS" : "YAMS";
                    var b = Ui.Button($"Payer {Ui.Count(cost)} {unit}", () => Confirm("Confirmer l'achat ?", new Plan(max, max, def.B("outdoor") ? 6 : 0, 0, def.B("outdoor")).Size(120, 72), def.S("name"), cost, cur, order => Partie.Act("land_buy", new Obj { ["land"] = id, ["cur"] = cur, ["price"] = cost, ["order"] = order }), "Acheté : " + def.S("name"), () => LandWindow(id), d => LandBought(def, d.S("id"))), cur == "");
                    b.name = "Payer en " + unit;
                    b.style.minHeight = 46;
                    b.SetEnabled(have >= cost);
                    side.Put(b);
                    if (have < cost) side.Put(Ui.Para($"Il vous manque {Ui.Count(cost - have)} {unit}.", 14));
                }
            side.Put(Ui.Button("Retour aux terrains", () => ShopWindow("terrains")));
            var pic = new Plan(max, max, def.B("outdoor") ? 6 : 0, 0, def.B("outdoor")).Size(Fenetre.Low ? 210 : 280, Fenetre.Low ? 130 : 180);
            pic.name = "aperçu";
            var row = Ui.Row(18, pic, side);
            row.style.alignItems = Align.FlexStart;
            w.Body.Put(row, more ? null : Ui.Para($"Vos terrains : {lots} sur {most}.", 14));
        }

        void LandBought(Obj def, string place)
        {
            var w = ShowWindow("Votre nouveau lieu", 460);
            w.Body.Put(Ui.Label(def.S("name") + " est à vous.", 18, 700), Ui.Para("Il apparaît dans YAM Explorer, onglet « Mes maisons »."), Ui.Row(10, Ui.Button("Y aller", () => Travel(place), true), Ui.Button("Plus tard", CloseWindow)));
        }

        void AlteredWindow()
        {
            var w = ShowWindow("Sauvegarde vérifiée", 520);
            w.Body.Put(Ui.Para("Le fichier de votre partie a été abîmé ou modifié en dehors du jeu. La dernière sauvegarde saine a été reprise quand elle existait.", 16, ""),
                Ui.Para("Le fichier d'origine est gardé à côté de vos sauvegardes. Vous n'êtes pas sanctionné : une trace est simplement enregistrée sur cet appareil."), Ui.Button("Continuer", CloseWindow, true));
        }
    }
}
