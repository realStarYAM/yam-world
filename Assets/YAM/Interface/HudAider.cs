using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// « Aider » : proposer, accepter, et arrêter à tout moment.
    public partial class Hud
    {
        Verre _helpBar;
        VisualElement _helpHold;
        Button _helpDrive;
        readonly Label _helpText = Ui.Label("", 16, 700);

        static bool Seated(Personne p) => p.Look.S("chair") != "";

        /// Bouton de la fiche d'une personne, selon qui est debout et le type de fauteuil.
        IEnumerable<Button> HelpButton(string pid, Personne p)
        {
            var me = World.Me;
            if (me == null || p.Look == null || Seated(me) == Seated(p) || me.Mate != null || p.Mate != null) yield break;
            string text = Seated(me) ? "Demander de l'aide" : Monde.Pushable(p.Look.S("chair")) ? "Aider : pousser le fauteuil" : "Aider : marcher à côté";
            yield return Picture("aider", text, () => { CloseWindow(); World.Help(pid); });
        }

        void HelpWindow_(Obj d)
        {
            string pid = d.S("id"), who = Langue.Brut(d.S("name"));
            string ask = !d.B("helper") ? d.B("push") ? " vous demande de pousser son fauteuil" : " vous demande de marcher à ses côtés" : d.B("push") ? " vous propose de pousser votre fauteuil" : " vous propose de marcher à côté de vous";
            if (Window != null) { Toast(who + ask + "."); return; }
            var w = ShowWindow(who + ask, 520);
            void No() { CloseWindow(); _ = Partie.Act("duo_no", new Obj { ["id"] = pid }, true); }
            w.Body.Put(Ui.Row(10, Picture("aider", "Accepter", () => { CloseWindow(); World.Help(pid); }, true), Ui.Button("Non merci", No)),
                Ui.Para(d.B("push") ? "Chacun peut diriger, et chacun peut arrêter à tout moment." : "La personne en fauteuil conduit. Chacun peut arrêter à tout moment.", 15, ""),
                Partie.Offline ? null : Ui.Para("Si vous refusez, cette personne ne pourra plus vous inviter pendant 5 minutes.", 14),
                Partie.Offline ? null : Ui.Flow(8, Ui.Button("Bloquer", () => BlockPerson(pid, who)), Ui.Button("Signaler", () => ReportWindow(pid, who))));
        }

        /// L'accompagnateur propose de conduire le fauteuil électrique : rien ne change sans un oui.
        void DriveWindow(Obj d)
        {
            var who = Langue.Brut(d.S("name"));
            const string ask = " vous propose de conduire votre fauteuil";
            if (Window != null) { Toast(who + ask + "."); return; }
            var w = ShowWindow(who + ask, 520);
            void Say(int on) { CloseWindow(); Mode(on); }
            w.Body.Put(Ui.Row(10, Picture("aider", "Accepter", () => Say(1), true), Ui.Button("Non merci", () => Say(0))),
                Ui.Para("Votre main quitte le joystick. Vous reprenez le contrôle à tout moment, avec le bouton ou en choisissant vous-même où aller.", 15, ""));
        }

        static void Mode(int on) => _ = Partie.Act("aide_mode", new Obj { ["on"] = on });

        /// Bandeau affiché tant que l'aide dure.
        void HelpBar()
        {
            var me = World.Me;
            var o = me != null ? me.Mate : null;
            if (_helpBar == null)
            {
                if (o == null) return;
                _helpHold = Pin(new VisualElement().Ghost(), 0, 0, bottom: 88);
                _helpHold.style.alignItems = Align.Center;
                _helpDrive = Ui.Button("Proposer de conduire", () => Mode(World.Me?.Mate != null && World.Me.Drives ? 0 : 1));
                _helpBar = new Verre(Ui.Row(12, new Icone("aider", 24), _helpText, _helpDrive, Ui.Button("Arrêter", () => _ = Partie.Act("aide_stop", new Obj()), true)), 28, 10) { name = "aide en cours" };
                _helpHold.Add(_helpBar);
            }
            _helpBar.Show(o != null);
            if (o == null) return;
            var who = Langue.Brut(o.Name);
            _helpDrive.Show(!me.Pushes);
            _helpDrive.Words(me.Helper ? me.Drives ? "Rendre le contrôle" : "Proposer de conduire" : me.Drives ? "Reprendre le contrôle" : "Laisser conduire");
            if (me.Drives) { _helpText.Words(me.Helper ? "Vous conduisez le fauteuil de " + who : who + " conduit votre fauteuil"); return; }
            _helpText.Words(me.Helper ? me.Pushes ? "Vous poussez le fauteuil de " + who : "Vous marchez à côté de " + who : me.Pushes ? who + " pousse votre fauteuil" : who + " marche à côté de vous");
        }

        /// Studio de mode, ouvert sur l'étape du handicap et des équipements.
        public void AccessWindow() { WardrobeWindow(); Window?.Q<StudioMode>()?.ShowSection("Accessibilité"); }
    }
}
