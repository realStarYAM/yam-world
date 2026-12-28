using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Essai du jeu en ligne, contre un serveur local : --ui=enligne --serveur=http://localhost:8787
    public partial class EssaiInterface
    {
        IEnumerator Done(Task t, string label, float most = 20) { yield return Until(() => t.IsCompleted, label, most); }

        IEnumerator OnServer()
        {
            var alive = Compte.Alive();
            yield return Done(alive, "réponse du serveur");
            _check(alive.Result, "serveur trouvé : " + Compte.Server);
            _check(Partie.Offline, "départ hors ligne");
            H.OnlineWindow();
            yield return _shot("compte");
            var made = Compte.Create();
            yield return Done(made, "compte créé");
            _check(made.Result.B("ok") && Compte.Has && made.Result.S("cle").Length == 27, "jeton et clé de secours reçus");
            var on = Partie.GoOnline();
            yield return Done(on, "liaison ouverte");
            _check(on.Result && !Partie.Offline && Partie.Me == Compte.Id && P.S("name") == "", "partie en ligne neuve");

            var born = Partie.Act("create_profile", new Obj { ["name"] = "Zouk", ["look"] = Catalogue.DefaultLook() });
            yield return Done(born, "personnage créé");
            _check(born.Result.B("ok") && P.I("coins") == 150 && P.I("iams") == 2500, $"cadeau de bienvenue : {P.I("coins")}, {P.I("iams")}");
            H.CloseWindow();
            yield return Until(() => W.Me != null && W.Me.Avatar != null && W.Me.Avatar.Ready, "avatar en ligne", 40);

            var buy = Partie.Act("shop_buy", new Obj { ["item"] = "chaise", ["cur"] = "", ["price"] = 25, ["order"] = System.Guid.NewGuid().ToString("N") });
            yield return Done(buy, "achat");
            _check(buy.Result.B("ok") && P.I("coins") == 125 && P.O("furniture").I("chaise") == 3, "achat vérifié par le serveur");
            var bad = Partie.Act("shop_buy", new Obj { ["item"] = "chaise", ["cur"] = "", ["price"] = 1, ["order"] = System.Guid.NewGuid().ToString("N") }, true);
            yield return Done(bad, "faux prix");
            _check(bad.Result.S("error") == "price_changed" && P.I("coins") == 125, "faux prix refusé");

            var from = W.Me.Pos;
            for (int i = 0; i < 8 && !W.Me.Walking; i++)
            {
                var d = Pas.Dirs[i % 4] * (1 + i / 4);
                yield return Done(Partie.Act("move", new Obj { ["x"] = Mathf.FloorToInt(from.x) + d.x, ["y"] = Mathf.FloorToInt(from.y) + d.y }, true), "marche");
                yield return new Pause(0.1f);
            }
            yield return Until(() => Vector2.Distance(W.Me.Pos, from) > 0.5f, "l'avatar marche", 6);

            foreach (var id in new[] { "cafe", "garden", "city", "home" })
            {
                H.Travel(id);
                yield return Until(() => Partie.Room.S("id") == (id == "home" ? "home:" + Partie.Me : id) && W.Me != null, "voyage : " + id, 20);
                yield return new Pause(0.8f);
                if (id == "city") _check(W.Cars.ContainsKey(Partie.Me), "véhicule présent");
            }
            yield return Done(Partie.Act("home_style", new Obj { ["floor"] = 2, ["wall"] = 1 }), "style de la maison");
            yield return Until(() => P.O("home").I("floor") == 2 && Partie.Room.O("home").I("floor") == 2, "sol changé", 10);
            _check(Partie.AtHome, "chez soi");
            yield return _shot("maison-en-ligne");

            var start = Partie.Act("game_start", new Obj { ["game"] = "fusion" });
            yield return Done(start, "partie de fusion");
            var token = start.Result.O("data").S("token");
            var f = new Fusion(token);
            string moves = "";
            float until = Time.realtimeSinceStartup + 5;
            for (int i = 0; i < 20; i++) { char c = JoueurFusion.Next(f); f.Push(c); moves += c; yield return null; }
            yield return Until(() => Time.realtimeSinceStartup > until, "temps de jeu", 8);
            var end = Partie.Act("fusion_finish", new Obj { ["token"] = token, ["moves"] = moves }, true);
            yield return Done(end, "fin de fusion");
            _check(end.Result.B("ok") && end.Result.O("data").I("score") == f.Score, $"même partie rejouée par le serveur : {end.Result.S("error")} {end.Result.O("data").I("score")} / {f.Score}");

            var link = (LienEnLigne)Partie.Link;
            link.Cut();
            yield return Until(() => link.State == "coupé", "coupure vue", 5);
            yield return Until(() => link.State == "ouvert" && Partie.Room.S("id") == "plaza", "reconnexion", 15);
            _check(P.I("coins") == 125 && P.O("home").I("floor") == 2, "partie retrouvée après la coupure");

            var code = Compte.Ask("code");
            yield return Done(code, "code demandé");
            _check(code.Result.S("code").Length == 9, "code de liaison : 9 caractères");
            var other = new LienEnLigne(Compte.Server, Compte.Token);
            for (float t = Time.realtimeSinceStartup + 10; link.State != "ailleurs" && Time.realtimeSinceStartup < t;) { other.Tick(0); yield return null; }
            _check(link.State == "ailleurs" && H.Window?.Title == "Ouvert sur un autre appareil", "autre appareil : fenêtre affichée");
            yield return _shot("ailleurs");
            other.Stop();
            H.Online();
            yield return Until(() => H.Window == null && Partie.Link != link && ((LienEnLigne)Partie.Link).State == "ouvert", "reprise ici", 15);

            H.SettingsWindow(5);
            yield return _shot("reglages-compte");
            var gone = Compte.Ask("supprimer", new Obj { ["confirmer"] = "SUPPRIMER" });
            yield return Done(gone, "suppression");
            _check(gone.Result.B("ok"), "compte supprimé");
            Compte.Forget();
            yield return Done(Partie.GoLocal(), "retour hors ligne");
            _check(Partie.Offline && P.S("name") == "Essai" && P.I("coins") == 150, "partie hors ligne intacte");
            H.CloseWindow();
        }
    }
}
