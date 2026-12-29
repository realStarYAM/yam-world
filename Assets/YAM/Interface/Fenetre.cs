using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Fenêtre modale : voile léger, panneau de verre, titre et fermeture (bouton, Échap ou clic dehors).
    public class Fenetre : VisualElement
    {
        public event Action Closed;
        public readonly Pile Body = Ui.Col(14);
        public readonly bool CanClose;
        public readonly string Title;
        /// Téléphone : l'écran est bas, on garde la hauteur pour le contenu.
        public static bool Low => Hud.View.y < 480;
        readonly float _width;
        readonly ScrollView _area = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 90 };
        readonly Verre _panel;
        float _t;

        public Fenetre(string title, float width, bool closable)
        {
            CanClose = closable;
            Title = Langue.Strip(title);
            _width = width;
            this.Stretch();
            // Le voile couvre tout l'écran, encoches comprises.
            var m = Hud.Marge;
            (style.left, style.right) = (-m.x, -m.y);
            (style.top, style.bottom) = (-m.z, -m.w);
            (style.paddingLeft, style.paddingRight) = (m.x, m.y);
            (style.paddingTop, style.paddingBottom) = (m.z, m.w);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.backgroundColor = Ui.Veil(0.3f);
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this && CanClose) Close(); });
            var head = Ui.Row(10, Ui.Label(title, 24, 700).OneLine(), Ui.Spacer());
            if (closable) head.Put(Ui.IconButton("close", "Fermer", Close, "", 20));
            head.style.flexShrink = 0;
            _area.Class("defile");
            _area.style.flexShrink = 1;
            _area.Add(Body);
            // L'ascenseur n'apparaît que si le contenu dépasse vraiment.
            void Bar(GeometryChangedEvent _) => _area.verticalScrollerVisibility = Body.layout.height > _area.contentViewport.layout.height + 2 ? ScrollerVisibility.AlwaysVisible : ScrollerVisibility.Hidden;
            _area.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            Body.RegisterCallback<GeometryChangedEvent>(Bar);
            _area.contentViewport.RegisterCallback<GeometryChangedEvent>(Bar);
            var all = Ui.Col(Low ? 8 : 14, head, _area);
            all.style.flexShrink = 1;
            _panel = new Verre(all, 32, Low ? 14 : 24, 0.7f);
            _panel.style.flexShrink = 1;
            Add(_panel);
            Fit();
            if (Reglages.Calm) return;
            _t = 0;
            float start = Time.unscaledTime;
            style.opacity = 0;
            IVisualElementScheduledItem job = null;
            job = schedule.Execute(() =>
            {
                _t = Time.unscaledTime - start;
                style.opacity = Mathf.Clamp01(_t / 0.14f);
                // Léger dépassement à la fin, comme un ressort.
                float k = Mathf.Clamp01(_t / 0.26f) - 1, back = 1 + 2.70158f * k * k * k + 1.70158f * k * k;
                _panel.style.scale = new Scale(Vector2.one * Mathf.LerpUnclamped(0.94f, 1, back));
                if (_t > 0.26f) job.Pause();
            }).Every(0);
        }

        /// Ne dépasse jamais l'écran.
        public void Fit()
        {
            _panel.style.maxHeight = Hud.View.y - (Low ? 12 : 32);
            _panel.style.width = Mathf.Min(_width + 48 + 14, Hud.View.x - 24);
        }

        public void ToEnd() => schedule.Execute(() => _area.scrollOffset = new Vector2(0, 9999)).StartingIn(50);

        public void Close()
        {
            Closed?.Invoke();
            RemoveFromHierarchy();
        }
    }
}
