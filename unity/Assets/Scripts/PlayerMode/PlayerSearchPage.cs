using System.Collections.Generic;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 검색 (작업 목록 73, 확정 시안 P73 A안): 왼쪽 메뉴 "리그 소식" 아래. 한글 이름 일부를 적는 대로 찾고(한 글자부터, 엔터 없이),
    // 포지션 · 종합 조건만으로도 찾는다. 결과는 종합 높은 순, 줄을 누르면 선수 정보. "은퇴 선수도 보기"를 켜면 이름이 맞는 은퇴 선수가 아래에 묶여 나온다
    // (포지션 · 종합 조건을 고르면 은퇴 선수 묶음은 숨긴다 — 은퇴 선수는 능력치가 남지 않는다).
    // 글자 칸은 처음 그릴 때 한 번만 만들고, 적을 때마다 나머지(거르기 줄 · 결과)만 다시 그린다 (화면 전체를 다시 그리면 글자 칸 포커스가 풀린다)
    public sealed partial class PlayerSearchPage : IPage
    {
        private const float L = Shell.PlayerLeft, R = Shell.PlayerRight, W = R - L;
        private const float SearchY = 110f, SearchH = 76f, FilterY = 202f, PillH = 40f, ScopeY = 252f;
        private const float ResultsY = 306f, ResultsBottom = 1050f, GuideY = 262f, GuideH = 330f;
        private const int QueryLimit = 20;
        private static readonly string[] PosLabels = { "전체", "PG", "SG", "SF", "PF", "C" };
        private static readonly Position?[] PosValues = { null, Position.PG, Position.SG, Position.SF, Position.PF, Position.C };

        private Shell _shell;
        private Theme _t;
        private InputField _field;
        private RectTransform _content, _dyn, _extras;
        private Transform _searchCard;
        private string _query = "";
        private Position? _pos;
        private int _minOvr;
        private bool _showRetired;

        public string Query => _query;
        public Position? PositionFilter => _pos;
        public int MinOvr => _minOvr;
        public bool ShowRetired => _showRetired;
        public bool HasCondition => _pos != null || _minOvr > 0;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            _content = content;
            Ui.Label(content, "Help", "리그의 모든 선수 · 이름 일부만 적어도 찾을 수 있습니다", L, Shell.PlayerTop + 4f, 900f, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "선수 검색", L, Shell.PlayerTop + 24f, 900f, 48f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            SearchBox(content);
            Redraw();
            Focus();
        }

        // ── 고르기 (화면 · 테스트 · 캡처가 함께 쓴다) ──

        public void SetQuery(string text)
        {
            text ??= "";
            if (_field != null && _field.text != text)
            {
                _field.text = text;   // onValueChanged → OnQuery
                return;
            }
            OnQuery(text);
        }

        public void PickPosition(Position? pos)
        {
            UiSound.MarkSelect();
            _pos = pos;
            Redraw();
        }

        public void PickOvr(int minOvr)
        {
            UiSound.MarkSelect();
            _minOvr = minOvr;
            Redraw();
        }

        public void ClearConditions()
        {
            _pos = null;
            _minOvr = 0;
            Redraw();
        }

        public void ToggleRetired()
        {
            UiSound.MarkSelect();
            _showRetired = !_showRetired;
            Redraw();
        }

        private void OnQuery(string text)
        {
            _query = text ?? "";
            Redraw();
        }

        // ── 검색 칸 (흰 카드, 적는 중이면 금색 테두리 3) ──

        private void SearchBox(RectTransform content)
        {
            Image card = Ui.Card(content, "SearchBox", L, SearchY, W, SearchH, _t, edge: false);
            _searchCard = card.transform;
            Graphic ring = Ring(_searchCard, "FocusRing", _t.Me, 3f, _t.Radius);
            Magnifier(_searchCard, 26f, 22f);

            const float textX = 70f, rightW = 260f;
            Text text = Ui.Label(_searchCard, "Text", "", textX, 0f, W - textX - rightW, SearchH, 28, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            text.supportRichText = false;
            text.raycastTarget = true;
            Text hint = Ui.Label(_searchCard, "Placeholder", "선수 이름의 일부를 적어 주세요 — 예: 조던", textX, 0f, W - textX - rightW, SearchH, 26, _t.Muted, TextAnchor.MiddleLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            _field = card.gameObject.AddComponent<InputField>();
            _field.textComponent = text;
            _field.placeholder = hint;
            _field.characterLimit = QueryLimit;
            _field.targetGraphic = card;
            _field.caretColor = _t.Text;
            _field.customCaretColor = true;
            _field.SetTextWithoutNotify(_query);
            _field.onValueChanged.AddListener(OnQuery);
            card.gameObject.AddComponent<SearchFocus>().Bind(_field, ring);
        }

        // 화면을 열면 바로 적을 수 있게 (플레이 중일 때만: 편집기 테스트에는 이벤트 시스템이 없다)
        private void Focus()
        {
            if (!Application.isPlaying || _field == null) return;
            Ui.EnsureEventSystem();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_field.gameObject);
            _field.ActivateInputField();
        }

        // 돋보기: 동그라미 테두리 + 비스듬한 손잡이 (글꼴에 ⌕가 없을 수 있어 그린다)
        private void Magnifier(Transform parent, float x, float y)
        {
            RectTransform box = Ui.Box(parent, "Magnifier", x, y, 32f, 32f);
            Ring(box, "Lens", _t.Sub, 3.5f, 11f, 0f, 0f, 22f, 22f);
            Image handle = Ui.Rect(box, "Handle", 17f, 22f, 13f, 4f, _t.Sub, 2);
            handle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            handle.raycastTarget = false;
        }

        // 테두리만 그리는 도형 (RingGraphic). 크기를 주지 않으면 부모를 가득 채운다
        private static Graphic Ring(Transform parent, string name, Color color, float width, float radius, float x = 0f, float y = 0f, float w = 0f, float h = 0f)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            if (w <= 0f)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            rt.gameObject.AddComponent<CanvasRenderer>();
            var ring = rt.gameObject.AddComponent<RingGraphic>();
            ring.color = color;
            ring.Thickness = width;
            ring.Radius = radius;
            ring.raycastTarget = false;
            return ring;
        }

        // ── 다시 그리기: 검색 칸 오른쪽(결과 수 · 지우기)과 거르기 줄 · 범위 줄 · 결과 ──

        private void Redraw()
        {
            if (_content == null) return;
            Remove(_dyn);
            Remove(_extras);
            _extras = Ui.Box(_searchCard, "Extras", 0f, 0f, W, SearchH);
            _dyn = Ui.Box(_content, "SearchBody", 0f, 0f, Ui.Reference.x, Ui.Reference.y);

            League league = _shell.Player.League;
            bool blank = PlayerSearch.IsBlank(_query, _pos, _minOvr);
            IReadOnlyList<Player> active = PlayerSearch.Active(league, _query, _pos, _minOvr);
            IReadOnlyList<FoundRetired> retired = _showRetired && !HasCondition
                ? PlayerSearch.Retired(league, _shell.Player.Data.Retirements, _query)
                : System.Array.Empty<FoundRetired>();

            Extras(blank ? -1 : active.Count + retired.Count);
            Filters(_dyn);
            if (blank)
            {
                Guide(_dyn);
                return;
            }
            Scope(_dyn, active.Count, retired.Count);
            if (active.Count + retired.Count == 0) Empty(_dyn);
            else Results(_dyn, active, retired);
        }

        private static void Remove(Component c)
        {
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c.gameObject);
            else Object.DestroyImmediate(c.gameObject);
        }

        // 검색 칸 오른쪽: "10명"(17 회색) + [지우기 ✕](적은 글이 있을 때만)
        private void Extras(int count)
        {
            float right = W - 22f;
            if (_query.Length > 0)
            {
                const float clearW = 104f;
                right -= clearW;
                Ui.Button(_extras, "ClearQuery", "지우기 ✕", right, (SearchH - 40f) / 2f, clearW, 40f, _t.Panel, _t.Text, 8, () => SetQuery(""), _t.Line2, 15);
                right -= 16f;
            }
            if (count < 0) return;
            Ui.Label(_extras, "Count", $"{count}명", right - 120f, 0f, 120f, SearchH, 17, _t.Sub, TextAnchor.MiddleRight);
        }
    }
}
