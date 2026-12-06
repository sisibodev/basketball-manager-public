using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 선수 하나: 팀 색 동그라미 + 등번호, 아래에 이름
    public sealed class PlayerToken
    {
        public const float Diameter = 2.8f;
        public const float MeGlowDiameter = Diameter + 1.6f;              // 내 선수 금색 고리 둘레의 빈 자리 (다른 이름표가 피해 간다. 고리 MeGoldDiameter보다 조금 넓다)
        public static readonly Vector2 MeTagSize = new Vector2(1.7f, 1.05f);
        public static readonly Vector2 MeTagAt = new Vector2(0f, Diameter / 2f + 1.05f);   // "나" 태그 (토큰 위)
        public const float MePlatePad = 0.4f;                              // 금색 이름표는 글자보다 이만큼 넓다
        private static readonly Color NameColor = new Color(0.08f, 0.09f, 0.14f);

        // 이름 글씨를 바닥 색과 상관없이 읽히게 하는 방식. 경기 화면은 반투명 이름표(Plate)로 고정이다.
        // Outline(얇은 테두리)·Plain(바닥 밝기로 고른 한 가지 색, 예전 방식)은 비교 캡처용으로만 남긴다
        public enum NameStyle { Plain, Outline, Plate }
        public static NameStyle? StyleOverride { get; set; }   // 캡처 도구가 바꿔 볼 때
        public static NameStyle Style => StyleOverride ?? NameStyle.Plate;
        private const float OutlineStep = 0.05f;                             // 테두리 두께 (화면에서 1px 안팎)
        private static readonly Color OutlineInk = new Color(0.06f, 0.07f, 0.1f, 0.92f);
        private static readonly Color PlateFill = new Color(0.06f, 0.07f, 0.1f, 0.55f);
        private static readonly Vector2 PlatePad = new Vector2(0.45f, 0.12f);

        public const float RingWidth = 0.5f;   // 유니폼 테두리 (지름에 더하는 폭)
        public const float JumpScale = 0.22f;  // 점프 꼭대기에서 토큰이 이만큼 커진다
        public const float JumpRise = 0.7f;    // 점프 꼭대기에서 화면 위로 이만큼 뜬다 (그림자는 바닥에 남는다)
        private const float ShadowAlpha = 0.35f;

        public PlayerToken(Transform parent, Player player, int number, TeamUniform uniform, bool whiteName = false)
        {
            PlayerId = player.Id;
            Root = new GameObject($"Player {player.Id} {player.Name}");
            Root.transform.SetParent(parent, false);
            _shadow = Shapes.Sprite(Root.transform, "Shadow", Shapes.Circle, new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.one * Diameter, 7);
            _figure = new GameObject("Figure").transform;   // 점프하면 뜨고 커지는 부분 (원·번호·내 선수 표시)
            _figure.SetParent(Root.transform, false);
            Shapes.Sprite(_figure, "Outline", Shapes.Circle, uniform.Ring, Vector2.zero, Vector2.one * (Diameter + RingWidth), 10);
            Shapes.Sprite(_figure, "Body", Shapes.Circle, uniform.Fill, Vector2.zero, Vector2.one * (Diameter - RingWidth), 11);
            Shapes.Text(_figure, "Number", number.ToString(), Vector2.zero, 1.25f, uniform.Text, 12);
            NameWidth = NameLayout.WidthOf(ShortName(player));
            bool white = whiteName || Style != NameStyle.Plain;
            _name = Shapes.Text(Root.transform, "Name", ShortName(player), NameLayout.Offset(0, NameWidth), NameLayout.NameHeight, white ? Color.white : NameColor, 12).transform;
            AddNameBacking(ShortName(player));
        }

        // 테두리: 같은 크기의 진한 글씨를 8방향으로 살짝씩 비켜 깐다. 이름표: 반투명 띠를 깐다. 둘 다 이름을 따라 움직이도록 이름의 자식으로 둔다
        private void AddNameBacking(string text)
        {
            if (Style == NameStyle.Outline)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (dx != 0 || dy != 0)
                            Shapes.Text(_name, "NameEdge", text, new Vector2(dx, dy) * OutlineStep, NameLayout.NameHeight, OutlineInk, 11);
            }
            else if (Style == NameStyle.Plate)
                Shapes.Sprite(_name, "NamePlate", Shapes.Square, PlateFill, Vector2.zero, new Vector2(NameWidth, NameLayout.NameHeight) + PlatePad, 11);
        }

        private void RemoveNameBacking()
        {
            for (int i = _name.childCount - 1; i >= 0; i--) DestroyNow(_name.GetChild(i).gameObject);
        }

        private readonly Transform _name;
        private readonly Transform _figure;
        private readonly SpriteRenderer _shadow;
        private float _lift;
        private int _nameSlot;
        private Transform _nameBack;   // 내 선수 이름표 배경 (MarkAsMe 뒤에만)
        private Transform _tagBack, _tagText;
        private (Color back, Color ink) _meColors;
        private static readonly Color PositionBack = new Color(0.1f, 0.08f, 0.06f, 0.82f);
        private const float TagCharWidth = 0.82f;

        public bool IsMe { get; private set; }

        // 지금 맡은 자리 (PG~C). 내 선수는 "나 · C"로 함께 쓴다
        public string PositionLabel { get; private set; }

        public void ShowPosition(string position)
        {
            if (position == PositionLabel) return;
            PositionLabel = position;
            RemovePositionTag();
            if (IsMe) MakeTag($"나 · {position}", _meColors.back, _meColors.ink);
            else MakeTag(position, PositionBack, Color.white);
        }

        private void MakeTag(string text, Color back, Color ink)
        {
            Vector2 at = TagAt();
            Vector2 size = new Vector2(Mathf.Max(MeTagSize.x, text.Length * TagCharWidth), MeTagSize.y);
            _tagBack = Layer(Shapes.Sprite(_figure, "PositionTag", Shapes.Square, back, at, size, 13), 13).transform;
            _tagText = Layer(Shapes.Text(_figure, "PositionText", text, at, 0.75f, ink, 14), 14).transform;
        }

        // 원·번호 쪽(점프하면 뜨는 부분)에 새로 붙인 그림의 원래 층을 기록하고, 지금 점프 순위만큼 올려 둔다.
        // (공중에서 태그를 다시 만들면 순위가 이미 올라간 층을 원래 층으로 잘못 기록해, 땅에 내려오면 바닥 아래로 숨었다)
        private T Layer<T>(T part, int baseOrder) where T : Component
        {
            Renderer r = part.GetComponent<Renderer>();
            _baseOrders[r] = baseOrder;
            r.sortingOrder = baseOrder + _jumpRank * JumpBand;
            return part;
        }

        private void RemovePositionTag()
        {
            if (_tagBack == null) return;
            _baseOrders.Remove(_tagBack.GetComponent<Renderer>());
            _baseOrders.Remove(_tagText.GetComponent<Renderer>());
            DestroyNow(_tagBack.gameObject);
            DestroyNow(_tagText.gameObject);
            _tagBack = _tagText = null;
        }

        private static void DestroyNow(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        // 이름표가 위에 있으면 그 위로 비켜 앉는다
        private Vector2 TagAt() => _nameSlot == 1 ? MeTagAt + new Vector2(0f, NameLayout.NameHeight + 0.2f) : MeTagAt;

        // 내 선수 고리 (확정 시안 P55Badge · P53Gold): 시안의 44px 원(유니폼 테두리 바깥 지름)을 기준으로 px를 코트 단위로 옮긴다.
        // 유니폼 테두리 바깥으로 어두운 선 3px, 그 바깥 금색 4px
        public const float MePx = (Diameter + RingWidth) / 44f;
        public const float MeDarkDiameter = Diameter + RingWidth + 2f * FixedPalette.MeRingDarkWidth * MePx;
        public const float MeGoldDiameter = MeDarkDiameter + 2f * FixedPalette.MeRingGoldWidth * MePx;

        // 육성 모드 내 선수: 유니폼 원 바깥 어두운 선 + 금색 고리, 위에 "나" 태그, 금색 이름표.
        // 어두운 선은 팀과 상관없는 고정 색(FixedPalette.MeRingDark)이고, 금색 · 금색 위 글자는 받은 색을 쓴다 (경기 화면은 FixedPalette 금색)
        public void MarkAsMe(Color gold, Color onGold)
        {
            if (IsMe) return;
            IsMe = true;
            Layer(Shapes.Sprite(_figure, "MeRing", Shapes.Circle, gold, Vector2.zero, Vector2.one * MeGoldDiameter, 8), 8);
            Layer(Shapes.Sprite(_figure, "MeRingDark", Shapes.Circle, FixedPalette.MeRingDark, Vector2.zero, Vector2.one * MeDarkDiameter, 9), 9);   // 유니폼 테두리(10층) 바로 바깥
            _meColors = (gold, onGold);
            RemovePositionTag();
            MakeTag(PositionLabel == null ? "나" : $"나 · {PositionLabel}", gold, onGold);
            RemoveNameBacking();   // 내 선수는 금색 이름표만
            _nameBack = Shapes.Sprite(Root.transform, "NameBack", Shapes.Square, gold, _name.localPosition, new Vector2(NameWidth + MePlatePad, NameLayout.NameHeight + 0.2f), 11).transform;
            _name.GetComponent<TextMesh>().color = onGold;
            _name.GetComponent<MeshRenderer>().sortingOrder = 12;
        }

        public int PlayerId { get; }

        // 점프 그리기 순서: 공중에 뜬 선수는 높이 순으로 한 칸(JumpBand)씩 위 층에 그린다.
        // 원·번호 부분(8~14층)이 선수마다 같은 층이라, 겹치면 남의 몸통이 내 테두리 위에 그려져 뒤섞였다.
        // 가장 높은 선수(리바운드를 잡는 순간의 선수)가 맨 위. 공(BallOrder 70)보다는 늘 아래다
        public const int JumpBand = 8;
        public const int MaxJumpRank = 6;
        private readonly System.Collections.Generic.Dictionary<Renderer, int> _baseOrders = new System.Collections.Generic.Dictionary<Renderer, int>();
        private int _jumpRank;

        public int JumpRank
        {
            get => _jumpRank;
            set
            {
                int rank = Mathf.Clamp(value, 0, MaxJumpRank);
                if (rank == _jumpRank) return;
                _figure.GetComponentsInChildren(true, Renderers);   // 나중에 붙은 부분도 찾는다 (목록은 다시 쓴다)
                foreach (Renderer r in Renderers)
                {
                    if (!_baseOrders.TryGetValue(r, out int baseOrder))
                    {
                        // 처음 보는 부분(나중에 붙은 내 선수 표시 등)은 지금 층이 원래 층이다 (지금 순위만큼 빼서 기록한다)
                        baseOrder = r.sortingOrder - _jumpRank * JumpBand;
                        _baseOrders[r] = baseOrder;
                    }
                    r.sortingOrder = baseOrder + rank * JumpBand;
                }
                Renderers.Clear();
                _jumpRank = rank;
            }
        }

        // 뜬 높이(Lift)로 순위를 매긴다: 바닥 선수는 0, 뜬 선수는 낮은 쪽부터 1, 2, … (같은 높이는 선수 id 순)
        public static void RankJumpers(System.Collections.Generic.IEnumerable<PlayerToken> tokens)
        {
            Airborne.Clear();
            foreach (PlayerToken t in tokens) Sort(t);
            RankAirborne();
        }

        // 화면이 매 프레임 부르는 판: 사전 값 목록은 구조체 열거자라 할당이 없다
        public static void RankJumpers(System.Collections.Generic.Dictionary<int, PlayerToken>.ValueCollection tokens)
        {
            Airborne.Clear();
            foreach (PlayerToken t in tokens) Sort(t);
            RankAirborne();
        }

        // 메인 스레드에서만 쓰는 재사용 목록 · 정렬 기준 (매 프레임 새 목록과 람다를 만들지 않는다)
        private static readonly System.Collections.Generic.List<PlayerToken> Airborne = new System.Collections.Generic.List<PlayerToken>();
        private static readonly System.Collections.Generic.List<Renderer> Renderers = new System.Collections.Generic.List<Renderer>();
        private static readonly System.Comparison<PlayerToken> ByLift = (a, b) => a.Lift != b.Lift ? a.Lift.CompareTo(b.Lift) : a.PlayerId.CompareTo(b.PlayerId);

        private static void Sort(PlayerToken t)
        {
            if (t.Visible && t.Lift > 0f) Airborne.Add(t);
            else t.JumpRank = 0;
        }

        private static void RankAirborne()
        {
            Airborne.Sort(ByLift);
            int skip = Mathf.Max(0, Airborne.Count - MaxJumpRank);   // 너무 많으면 낮은 쪽은 한 층에 둔다
            for (int i = 0; i < Airborne.Count; i++) Airborne[i].JumpRank = Mathf.Max(1, i - skip + 1);
            Airborne.Clear();   // 지워진 토큰을 붙잡고 있지 않게
        }

        // 점프 높이 0~1: 원·번호가 위로 뜨며 커지고, 바닥에 그림자가 남는다
        public float Lift
        {
            get => _lift;
            set
            {
                _lift = Mathf.Clamp01(value);
                float s = 1f + JumpScale * _lift;
                _figure.localScale = new Vector3(s, s, 1f);
                _figure.localPosition = new Vector3(0f, JumpRise * _lift, 0f);
                _shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * _lift);
            }
        }
        public GameObject Root { get; }
        public float NameWidth { get; }
        public float LabelWidth => IsMe ? NameWidth + MePlatePad : NameWidth;   // 자리 잡을 때 쓰는 폭 (금색 이름표 포함)
        public Vector2 NameOffset => _name.localPosition;

        // 이름표 자리 (NameLayout 슬롯: 0 아래, 1 위, 2 오른쪽, 3 왼쪽)
        public int NameSlot
        {
            get => _nameSlot;
            set
            {
                _nameSlot = value;
                Vector2 o = NameLayout.Offset(value, NameWidth);
                _name.localPosition = new Vector3(o.x, o.y, 0f);
                if (_nameBack != null) _nameBack.localPosition = new Vector3(o.x, o.y, 0f);
                if (_tagBack != null)
                {
                    Vector2 at = TagAt();
                    _tagBack.localPosition = new Vector3(at.x, at.y, _tagBack.localPosition.z);
                    _tagText.localPosition = new Vector3(at.x, at.y, _tagText.localPosition.z);
                }
            }
        }

        public Vector2 Position
        {
            get => Root.transform.localPosition;
            set => Root.transform.localPosition = new Vector3(value.x, value.y, 0f);
        }

        public bool Visible
        {
            get => Root.activeSelf;
            set => Root.SetActive(value);
        }

        // "Alex Brooks" → "A. Brooks"
        public static string ShortName(Player p) => p.ShortKoreanName;
    }
}
