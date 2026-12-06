using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 글자 칸에 적는 중이면 테두리를 켠다 (선수 검색 칸의 금색 테두리 3). 포커스는 매 프레임 바뀔 수 있어 화면을 다시 그리지 않고 테두리만 켜고 끈다
    public sealed class SearchFocus : MonoBehaviour
    {
        private InputField _field;
        private Graphic _ring;

        public void Bind(InputField field, Graphic ring)
        {
            _field = field;
            _ring = ring;
            _ring.enabled = false;
        }

        private void Update()
        {
            if (_field != null && _ring != null && _ring.enabled != _field.isFocused) _ring.enabled = _field.isFocused;
        }
    }
}
