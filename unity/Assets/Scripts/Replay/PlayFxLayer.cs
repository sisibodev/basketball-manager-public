using System;
using System.Collections.Generic;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 플레이 글자를 띄우고 지운다. 커서가 글자 자리(PlayFxCue.At)를 지나면 그 선수 머리 위에 툭 커지며 뜨고,
    // 잠깐 머문 뒤 위로 떠오르며 흐려진다. 한 선수에게는 한 장만: 새 글자는 앞 글자가 MinShow만큼 보인 뒤 그 자리를 잇는다.
    // 건너뛰기·쿼터 이동(Reset)은 지나친 글자를 띄우지 않는다. 나이는 실제 시간이라 배속을 올려도 읽을 만큼 머문다
    public sealed class PlayFxLayer
    {
        public const float PopSeconds = 0.15f;     // 툭 커지는 시간
        public const float FadeFrom = 0.85f;       // 이때부터 흐려진다
        public const float Life = 1.25f;           // 다 사라지는 시간
        public const float MinShow = 0.5f;         // 같은 선수의 다음 글자가 와도 앞 글자는 이만큼은 보인다 (덩크! → 앤드원!)
        public const float Rise = 1.2f;            // 흐려지며 떠오르는 높이
        public const float MaxWidth = 16f;         // 글자 그림 크기 (피트): 이 폭·높이 안에 맞춘다 (경기 화면 1080p에서 1ft ≈ 12.8px, 높이 6.5ft ≈ 83px)
        public const float MaxHeight = 6.5f;
        public const float PassScale = 0.7f;       // 패스는 자주 뜨니 작게 (다른 글자의 0.7배)

        // 낱말마다 크기 배율 (MaxWidth·MaxHeight에 맞춘 크기에 곱한다)
        public static float WordScale(PlayWord word) => word == PlayWord.Pass ? PassScale : 1f;
        public const float HeadGap = 3.7f;         // 토큰 가운데에서 글자 아래끝까지 ("나" 태그 위)
        public const float MaxLateFrames = 1.5f;   // 이보다 오래전에 지나친 글자는 (한 번에 많이 넘긴 경우) 띄우지 않는다
        public const float Tilt = 4f;              // 번갈아 살짝 기운다 (도)
        public const int Order = 200;              // 공·공중 선수·이름표보다 위
        public const int Bands = 16;               // 글자마다 층 3칸씩 (Order ~ Order + 47). 떠 있는 글자는 PoolMax를 넘지 않는다

        // 글자 오브젝트 풀: 처음에 PoolInitial장을 만들어 두고, 모자라면 PoolMax장까지 늘린다.
        // 그래도 모자라면(패스가 몰릴 때) 가장 오래 떠 있던 글자를 거둬 새 글자로 쓴다. 다 쓴 글자는 숨겨서 돌려놓는다 (만들고 지우지 않는다)
        public const int PoolInitial = 5;
        public const int PoolMax = 10;

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Vector2 ShadowOffset = new Vector2(0.06f, -0.08f);   // 그림 단위 (맞춘 크기를 곱하기 전)

        private readonly Transform _root;
        private readonly IReadOnlyList<PlayFxCue> _cues;
        private readonly Func<int, Color> _edgeOf;
        private readonly Dictionary<int, Popup> _active = new Dictionary<int, Popup>();
        private readonly Dictionary<int, PlayFxCue> _pending = new Dictionary<int, PlayFxCue>();
        private readonly List<int> _done = new List<int>();
        private readonly Stack<Popup> _free = new Stack<Popup>();
        private int _created;
        private int _next;
        private int _fired;

        // edgeOf(id): 그 선수 팀의 글자 테두리 색 (PlayFxColors). 없으면 검은 테두리
        public PlayFxLayer(Transform parent, IReadOnlyList<PlayFxCue> cues, Func<int, Color> edgeOf = null)
        {
            _cues = cues;
            _edgeOf = edgeOf ?? (_ => Color.black);
            Preload();
            _root = new GameObject("PlayFx").transform;
            _root.SetParent(parent, false);
            for (int i = 0; i < PoolInitial; i++) _free.Push(NewPopup());
        }

        public IReadOnlyList<PlayFxCue> Cues => _cues;
        public IEnumerable<Popup> Active => _active.Values;
        public int Fired => _fired;          // 지금까지 띄운 글자 수 (테스트)
        public int PoolSize => _created;     // 지금까지 만든 글자 오브젝트 수 (PoolMax를 넘지 않는다)
        public int FreeCount => _free.Count; // 쉬고 있는 글자 수

        private Popup NewPopup()
        {
            _created++;
            return new Popup(_root);
        }

        // 쉬는 글자를 꺼낸다. 없으면 PoolMax까지 새로 만들고, 그것도 차면 가장 오래 떠 있던 글자를 거둔다
        private Popup Take()
        {
            if (_free.Count > 0) return _free.Pop();
            if (_created < PoolMax) return NewPopup();
            int oldest = -1;
            float age = float.MinValue;
            foreach (KeyValuePair<int, Popup> pair in _active)
            {
                if (pair.Value.Age > age)
                {
                    age = pair.Value.Age;
                    oldest = pair.Key;
                }
            }
            Popup p = _active[oldest];
            _active.Remove(oldest);
            return p;
        }

        private void Release(Popup p)
        {
            p.Hide();
            _free.Push(p);
        }

        // 작전 타임·쿼터 사이·자유투처럼 경기가 멈출 때: 떠 있는 글자를 바로 지운다 (다음 글자는 그대로 뜬다)
        public void Clear()
        {
            foreach (Popup p in _active.Values) Release(p);
            _active.Clear();
            _pending.Clear();
        }

        // 자유투 대형으로 서기 시작하는 프레임 사이에 들어왔으면 지운다 (같은 자유투 사이에서는 한 번만: 그 안의 리바운드 글자는 남는다)
        public void ClearOnFreeThrow(int leg, bool freeThrow)
        {
            if (freeThrow && leg != _freeThrowLeg) Clear();
            _freeThrowLeg = freeThrow ? leg : -1;
        }

        private int _freeThrowLeg = -1;

        // 글자 그림을 처음 쓸 때 불러오면 그 순간 화면이 멈칫한다: 게임을 켤 때 다 불러 둔다 (경기 화면에서도 한 번 더 확인)
        private static bool _preloaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Preload()
        {
            if (_preloaded) return;
            foreach (PlayWord w in Enum.GetValues(typeof(PlayWord)))
            {
                SpriteOf(w);
                SpriteOf(w, edge: true);
            }
            _preloaded = true;
        }

        // 건너뛴 자리: 떠 있는 글자를 지우고, 이 자리 앞의 글자는 띄우지 않는다
        public void Reset(float cursor)
        {
            foreach (Popup p in _active.Values) Release(p);
            _active.Clear();
            _pending.Clear();
            _next = FirstAfter(cursor);
        }

        // 커서가 cursor까지 왔고 실제 시간이 seconds 흘렀다. where(id)는 그 선수 토큰이 보이는지와 자리,
        // crowd는 지금 코트에 보이는 선수들의 자리 (새 글자는 이들과 다른 글자를 덜 가리는 쪽에 뜬다)
        public void Advance(float cursor, float seconds, Func<int, (bool shown, Vector2 at)> where, IReadOnlyList<Vector2> crowd = null)
        {
            Age(seconds);
            for (; _next < _cues.Count && _cues[_next].At <= cursor; _next++)
            {
                PlayFxCue cue = _cues[_next];
                if (cursor - cue.At > MaxLateFrames) continue;
                _pending[cue.PlayerId] = cue;   // 앞 글자가 아직 MinShow를 못 채웠으면 기다린다 (가장 나중 글자만)
            }
            _done.Clear();
            foreach (KeyValuePair<int, PlayFxCue> pair in _pending)
            {
                if (_active.TryGetValue(pair.Key, out Popup old) && old.Age < MinShow) continue;
                if (old != null)
                {
                    _active.Remove(pair.Key);
                    Release(old);
                }
                // 글자마다 제 층 묶음(그림자·테두리·글자)을 쓴다: 겹치면 나중 글자가 통째로 위에 (같은 층이면 두 글자의 획이 뒤섞여 보였다)
                int layer = _fired % Bands;
                Popup popup = Take();
                popup.Bind(pair.Value, _edgeOf(pair.Key), _fired++ % 2 == 0 ? Tilt : -Tilt, layer);
                (bool shown, Vector2 at) = where(pair.Key);
                popup.Offset = PlayFxPlacement.Best(at, popup.Size, crowd, OtherRects());
                _active[pair.Key] = popup;
                _done.Add(pair.Key);
            }
            foreach (int id in _done) _pending.Remove(id);
            foreach (Popup p in _active.Values)
            {
                (bool shown, Vector2 at) = where(p.PlayerId);
                p.Show(shown, at);
            }
        }

        // 떠 있는 다른 글자들이 차지한 자리 (코트 좌표)
        private readonly List<Rect> _rects = new List<Rect>();

        private List<Rect> OtherRects()
        {
            _rects.Clear();
            foreach (Popup p in _active.Values) if (p.Visible) _rects.Add(p.Rect);
            return _rects;
        }

        public void Destroy()
        {
            if (_root == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(_root.gameObject);
            else UnityEngine.Object.DestroyImmediate(_root.gameObject);
        }

        private void Age(float seconds)
        {
            _done.Clear();
            foreach (KeyValuePair<int, Popup> pair in _active)
            {
                pair.Value.Age += Mathf.Max(0f, seconds);
                if (pair.Value.Age >= Life) _done.Add(pair.Key);
            }
            foreach (int id in _done)
            {
                Release(_active[id]);
                _active.Remove(id);
            }
        }

        private int FirstAfter(float cursor)
        {
            int lo = 0, hi = _cues.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (_cues[mid].At <= cursor) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // 나이에 따른 크기·투명도·떠오름 (0~Life)
        public static float ScaleAt(float age)
        {
            if (age >= PopSeconds) return 1f;
            float u = Mathf.Clamp01(age / PopSeconds);
            const float back = 1.9f;   // 살짝 넘쳤다 돌아온다 (ease-out-back)
            float v = u - 1f;
            return Mathf.LerpUnclamped(0.5f, 1f, 1f + (back + 1f) * v * v * v + back * v * v);
        }

        public static float AlphaAt(float age) => age <= FadeFrom ? 1f : Mathf.Clamp01(1f - (age - FadeFrom) / (Life - FadeFrom));

        public static float RiseAt(float age) => age <= FadeFrom ? 0f : Rise * Mathf.Clamp01((age - FadeFrom) / (Life - FadeFrom));

        // 글자 그림은 두 장: 흰 글자(<이름>)와 테두리 모양(<이름>_Edge, 흰색이라 팀 색으로 칠한다)
        public static Sprite SpriteOf(PlayWord word, bool edge = false)
        {
            string name = edge ? $"{word}_Edge" : word.ToString();
            if (Sprites.TryGetValue(name, out Sprite s)) return s;
            s = Resources.Load<Sprite>($"PlayFx/{name}");
            Sprites[name] = s;
            return s;
        }

        // 떠 있는 글자 한 장. 풀이 숨긴 채로 만들어 두고, 띄울 때 Bind로 글자를 바꿔 끼운다
        public sealed class Popup
        {
            private static readonly Vector2 DefaultOffset = new Vector2(0f, HeadGap + MaxHeight / 2f);
            private readonly GameObject _go;
            private readonly SpriteRenderer _sprite, _edge, _shadow;
            private TextMesh _text;   // 그림이 없는 글자에만 (처음 필요할 때 만든다)
            private Color _edgeColor;
            private float _fit;
            private bool _hasImage;
            private Vector2 _at;

            public Popup(Transform parent)
            {
                _go = new GameObject("PlayFx");
                _go.transform.SetParent(parent, false);
                _shadow = Layer("Shadow", ShadowOffset);
                _edge = Layer("Edge", Vector2.zero);
                _sprite = Layer("Fill", Vector2.zero);
                _go.SetActive(false);
            }

            private SpriteRenderer Layer(string name, Vector2 offset)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_go.transform, false);
                go.transform.localPosition = offset;
                return go.AddComponent<SpriteRenderer>();
            }

            // 이 글자로 띄운다 (나이 0, 자리는 기본 머리 위. 보이는지와 자리는 Show가 정한다)
            public void Bind(PlayFxCue cue, Color edge, float tilt, int layer = 0)
            {
                int order = Order + layer * 3;
                PlayerId = cue.PlayerId;
                Word = cue.Word;
                _edgeColor = edge;
                Age = 0f;
                Offset = DefaultOffset;
                _go.name = $"PlayFx {cue.Word}";
                _go.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                Sprite sprite = SpriteOf(cue.Word), outline = SpriteOf(cue.Word, edge: true);
                _hasImage = sprite != null && outline != null;
                _shadow.gameObject.SetActive(_hasImage);
                _edge.gameObject.SetActive(_hasImage);
                _sprite.gameObject.SetActive(_hasImage);
                if (_text != null) _text.gameObject.SetActive(!_hasImage);
                if (_hasImage)
                {
                    (_shadow.sprite, _shadow.sortingOrder) = (outline, order);
                    (_edge.sprite, _edge.sortingOrder) = (outline, order + 1);
                    (_sprite.sprite, _sprite.sortingOrder) = (sprite, order + 2);
                    Vector2 size = sprite.bounds.size;
                    _fit = Mathf.Min(MaxWidth / size.x, MaxHeight / size.y) * WordScale(cue.Word);
                    Size = size * _fit;
                }
                else
                {
                    // 그림이 없으면 글자로 (빠진 그림)
                    if (_text == null) _text = Shapes.Text(_go.transform, "Label", "", Vector2.zero, MaxHeight * 0.5f, Color.white, order);
                    _text.text = PlayFxCues.Label(cue.Word);
                    _text.GetComponent<MeshRenderer>().sortingOrder = order;
                    _fit = 1f;
                    Size = new Vector2(MaxWidth * 0.6f, MaxHeight * 0.5f);
                }
                _go.SetActive(true);
            }

            public void Hide() => _go.SetActive(false);

            public int PlayerId { get; private set; }
            public Color EdgeColor => _edgeColor;
            public PlayWord Word { get; private set; }
            public float Age { get; set; }
            public bool HasImage => _hasImage;
            public bool Visible => _go.activeSelf;
            public float Alpha => AlphaAt(Age);
            public Vector2 Position => _go.transform.localPosition;
            public Vector2 Size { get; private set; }            // 다 커졌을 때 크기 (피트)
            public Vector2 Offset { get; set; } = DefaultOffset;   // 선수 자리에서 글자 가운데까지 (뜰 때 정한다)
            public Rect Rect => new Rect(_at + Offset - Size / 2f, Size);   // 코트 위에서 차지하는 자리

            public void Show(bool shown, Vector2 at)
            {
                if (_go.activeSelf != shown) _go.SetActive(shown);
                if (!shown) return;
                float s = _fit * ScaleAt(Age);
                _go.transform.localScale = new Vector3(s, s, 1f);
                _at = at;
                Vector2 c = at + Offset;
                _go.transform.localPosition = new Vector3(c.x, c.y + RiseAt(Age), 0f);
                float a = AlphaAt(Age);
                if (_hasImage)
                {
                    _sprite.color = new Color(1f, 1f, 1f, a);
                    _edge.color = new Color(_edgeColor.r, _edgeColor.g, _edgeColor.b, a);
                    _shadow.color = new Color(ShadowColor.r, ShadowColor.g, ShadowColor.b, ShadowColor.a * a);
                }
                else _text.color = new Color(_edgeColor.r, _edgeColor.g, _edgeColor.b, a);
            }
        }
    }
}

namespace Basketball.Unity.Replay
{
    // 새 글자가 뜰 자리: 머리 위·대각선 위·옆·아래 가운데 코트 위 선수(동그라미와 이름표)와 다른 글자를 가장 덜 가리고 코트 밖으로 덜 나가는 쪽.
    // 같으면 머리 위를 먼저. 정한 자리는 글자가 사라질 때까지 선수를 따라간다 (흔들리지 않게)
    public static class PlayFxPlacement
    {
        public const float SideGap = 1.8f;      // 대각선 위: 선수 가운데에서 글자 옆끝까지 ("나" 태그 옆)
        public const float DiagLift = 1.6f;     // 대각선 위: 글자 아래끝 높이
        public const float FarSide = 2.4f;      // 옆
        public const float BelowGap = 3.2f;     // 아래: 이름표 밑
        public const float Preference = 0.6f;   // 뒤 순서 후보일수록 이만큼(제곱피트) 손해 (같으면 머리 위)
        private static readonly Vector2 TokenHalf = new Vector2(1.8f, 1.9f);        // 동그라미 (점프·자리 표시 포함)
        private static readonly Vector2 NameAt = new Vector2(0f, -2.3f);
        private static readonly Vector2 NameHalf = new Vector2(2.6f, 0.7f);
        private const float NameWeight = 0.6f;
        private const float PopupWeight = 1.5f;
        private const float OffCourtWeight = 2f;
        private const float Margin = 2f;          // 코트 선 밖으로 이만큼까지는 괜찮다

        public static IEnumerable<Vector2> Candidates(Vector2 size)
        {
            float w = size.x / 2f, h = size.y / 2f;
            yield return new Vector2(0f, PlayFxLayer.HeadGap + h);
            yield return new Vector2(w + SideGap, DiagLift + h);
            yield return new Vector2(-(w + SideGap), DiagLift + h);
            yield return new Vector2(w + FarSide, 0f);
            yield return new Vector2(-(w + FarSide), 0f);
            yield return new Vector2(0f, -(BelowGap + h));
        }

        public static Vector2 Best(Vector2 at, Vector2 size, IReadOnlyList<Vector2> crowd, IReadOnlyList<Rect> popups)
        {
            Vector2 best = default;
            float bestCost = float.MaxValue;
            int i = 0;
            foreach (Vector2 offset in Candidates(size))
            {
                float cost = Cost(new Rect(at + offset - size / 2f, size), crowd, popups) + Preference * i++;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = offset;
                }
            }
            return best;
        }

        public static float Cost(Rect r, IReadOnlyList<Vector2> crowd, IReadOnlyList<Rect> popups)
        {
            float cost = 0f;
            if (crowd != null)
            {
                foreach (Vector2 t in crowd)
                {
                    cost += Overlap(r, new Rect(t - TokenHalf, TokenHalf * 2f));
                    cost += NameWeight * Overlap(r, new Rect(t + NameAt - NameHalf, NameHalf * 2f));
                }
            }
            if (popups != null) foreach (Rect p in popups) cost += PopupWeight * Overlap(r, p);
            var court = new Rect(-CourtLayout.HalfLength - Margin, -CourtLayout.HalfWidth - Margin, (CourtLayout.HalfLength + Margin) * 2f, (CourtLayout.HalfWidth + Margin) * 2f);
            cost += OffCourtWeight * (r.width * r.height - Overlap(r, court));
            return cost;
        }

        private static float Overlap(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }

    // 플레이 글자 테두리의 팀 색: 팀 대표색 (흰 글자가 읽히게 너무 밝으면 어둡게). 두 팀 색이 비슷하면 원정은 보조색
    public static class PlayFxColors
    {
        public const float MaxLuminance = 0.4f;   // 이보다 밝은 팀 색은 이 밝기까지 어둡게
        public const float Similar = 0.3f;        // RGB 거리가 이보다 가까우면 같은 색으로 본다

        public static (Color home, Color away) For(Basketball.Sim.Model.TeamIdentity home, Basketball.Sim.Model.TeamIdentity away, Color homeFallback, Color awayFallback)
        {
            Color h = Edge(home.HasColors ? Hex(home.PrimaryColor) : homeFallback);
            Color a = Edge(away.HasColors ? Hex(away.PrimaryColor) : awayFallback);
            if (Distance(h, a) < Similar && away.HasColors) a = Edge(Hex(away.SecondaryColor));
            if (Distance(h, a) < Similar) a = Edge(awayFallback);
            return (h, a);
        }

        public static Color Edge(Color c)
        {
            float l = Luminance(c);
            return l <= MaxLuminance ? new Color(c.r, c.g, c.b, 1f) : Color.Lerp(Color.black, new Color(c.r, c.g, c.b, 1f), MaxLuminance / l);
        }

        public static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static float Distance(Color a, Color b) => Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.gray;
    }
}
