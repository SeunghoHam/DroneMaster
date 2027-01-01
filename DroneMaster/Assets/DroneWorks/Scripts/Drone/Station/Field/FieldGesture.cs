using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    // EventSystem counts consecutive clicks on the same object. Buttons nested under a
    // row (e.g. the star) handle their own clicks and do not bubble through to the row.
    internal sealed class FieldGesture : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private Action select, activate;
        private Action<bool> over;

        internal static void Bind(Graphic graphic, Action single, Action twice, Action<bool> hover = null)
        {
            graphic.raycastTarget = true;
            var target = graphic.gameObject.AddComponent<FieldGesture>();
            target.select = single;
            target.activate = twice;
            target.over = hover;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || e.dragging) return;
            if (e.clickCount == 2) activate?.Invoke();
            else if (e.clickCount == 1) select?.Invoke();
        }

        public void OnPointerEnter(PointerEventData e) => over?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => over?.Invoke(false);
    }
}
