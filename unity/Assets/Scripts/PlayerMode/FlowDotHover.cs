using UnityEngine;
using UnityEngine.EventSystems;

namespace Basketball.Unity.PlayerMode
{
    // 경기 흐름 칸의 지나간 점: 마우스를 올리면 말풍선(Target)을 보이고, 내리면 숨긴다 (MyGameScreen.FlowStrip.cs).
    // 보일 때는 말풍선을 버튼 층 맨 위로 올려 옆 점 버튼에 가리지 않게 한다
    public sealed class FlowDotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GameObject Target;

        public bool Shown => Target != null && Target.activeSelf;

        public void OnPointerEnter(PointerEventData eventData) => Show(true);

        public void OnPointerExit(PointerEventData eventData) => Show(false);

        public void Show(bool on)
        {
            if (Target == null) return;
            Target.SetActive(on);
            if (on) Target.transform.SetAsLastSibling();
        }
    }
}
