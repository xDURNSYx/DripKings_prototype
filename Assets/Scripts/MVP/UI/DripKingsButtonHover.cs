using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DripKings.MVP
{
    /// <summary>
    /// Recolours a button's caption on hover. UGUI's ColorBlock only tints the graphic it is
    /// pointed at, so the label needs its own listener; without this the secondary buttons
    /// would keep a flat caption while their plate lightens.
    /// </summary>
    internal sealed class DripKingsButtonHover : MonoBehaviour, IPointerEnterHandler,
        IPointerExitHandler
    {
        private TMP_Text label;
        private Color resting = Color.white;
        private Color highlighted = Color.white;

        public void Configure(TMP_Text target, Color normal, Color hover)
        {
            label = target;
            resting = normal;
            highlighted = hover;
        }

        public void OnPointerEnter(PointerEventData eventData) => Apply(highlighted);

        public void OnPointerExit(PointerEventData eventData) => Apply(resting);

        private void Apply(Color tint)
        {
            if (label != null) label.color = tint;
        }

        private void OnDisable()
        {
            // A hovered button that gets rebuilt must not leave its caption on the hover tint.
            Apply(resting);
        }
    }
}
