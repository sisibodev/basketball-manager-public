using UnityEngine;
using UnityEngine.EventSystems;

namespace Basketball.Unity.UI
{
    // 마우스를 올리면 말풍선(Target)을 보이고, 내리면 숨긴다 (못 누르는 버튼의 "$1.00M 부족", 시안 P55House · Kit.Tip).
    // 못 누르는 버튼(interactable false)도 그림이 레이캐스트를 받으므로 들어오고 나가는 신호는 그대로 온다
    public sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GameObject Target;

        public bool Shown => Target != null && Target.activeSelf;

        public void OnPointerEnter(PointerEventData eventData) => Show(true);

        public void OnPointerExit(PointerEventData eventData) => Show(false);

        public void Show(bool on)
        {
            if (Target != null) Target.SetActive(on);
        }

        private void OnDisable() => Show(false);
    }
}
