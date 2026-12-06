using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 스타팅 배치 7종 (확정 시안 D07-01~04, D08-01~03). 우리 팀은 항상 왼쪽 또는 위
    // 좌우 · 위아래 · 대각선 · 가로 대각선 · 코트 포메이션 · 쐐기 · 포지션 맞대결 줄
    public enum IntroPattern
    {
        Mirror,
        Stack,
        Diagonal,
        Slant,
        Formation,
        Wedge,
        Matchup,
    }

    // 선수 칸이 나오는 연출 7종: 가운데에서 · 위아래에서 · 양옆에서 · 호명 뒤집기 · 맞대결 차례로 · 사선 쓸기 · 떨어져 튀기
    public enum IntroMotion
    {
        FromCenter,
        FromAbove,
        FromSides,
        RollCall,
        Faceoff,
        Sweep,
        Bounce,
    }

    // 경기 시작 전 양 팀 스타팅 (확정 시안 D07 · D08): 경기마다 배치와 연출을 따로 무작위로 고른다.
    // 순서: 바탕과 팀 머리 → 선수 칸 → VS 도장 → 내 칸 번쩍 → 시작 버튼. 5초 뒤 또는 누르면 경기를 시작한다. 지난 경기 다시 보기에는 없다
    // 선수 칸 그리기는 MyGameScreen.IntroCells.cs, 움직임은 MyGameScreen.IntroMotion.cs
    public sealed partial class MyGameScreen
    {
        public const float IntroSeconds = 5f;
        private const float IntroArenaAlpha = 0.75f;   // 홈 구장 바닥이 색 층 사이로 비친다 (페이즈 55 A안, 0.30 → 0.75)
        private const int IntroGradientSize = 128;
        private const float VsW = 190f, VsH = 116f;
        private const float IntroMarkRing = 4f;   // 팀 마크 둘레 보조 색 테두리

        // 소개 창은 어두운 경기장 위 연출이라 테마와 상관없이 같은 어두운 색을 쓴다 (시안 #1A120D · rgba(20,13,9,.8) · #E9D9C2)
        private static readonly Color IntroWindowColor = new Color32(0x1A, 0x12, 0x0D, 0xFF);
        private static readonly Color IntroRowColor = new Color(20f / 255f, 13f / 255f, 9f / 255f, 0.8f);
        private static readonly Color IntroRowLine = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color IntroChipFill = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color IntroNote = new Color32(0xE9, 0xD9, 0xC2, 0xFF);
        private const int IntroGradientCache = 24;           // 맞대결마다 한 장. 이보다 많아지면 비우고 다시 만든다
        private const float IntroColorAlpha = 0.58f;          // 색 층 불투명도 (페이즈 55 A안, 0.92 → 0.58: 뒤의 코트가 비친다)
        private const float StackVsScale = 0.83f;             // 위아래 · 가로 대각선 배치는 VS 판이 위아래 선수 칸에 닿지 않게 줄인다
        private const float IntroSecondAt = 0.48f, IntroDarkAt = 0.94f;   // 보조 색 · 어두운 색이 되는 자리
        private static readonly Color IntroDark = new Color32(0x20, 0x1B, 0x22, 0xFF);   // 시안 #201B22
        private static readonly Dictionary<(int, int, int, int, int), Sprite> IntroGradients = new Dictionary<(int, int, int, int, int), Sprite>();

        private RectTransform _intro;
        private float _introLeft, _introElapsed;

        public bool IntroShown => _intro != null;
        public IntroPattern ShownPattern { get; private set; }
        public IntroMotion ShownMotion { get; private set; }

        public static readonly int IntroPatternCount = System.Enum.GetValues(typeof(IntroPattern)).Length;
        public static readonly int IntroMotionCount = System.Enum.GetValues(typeof(IntroMotion)).Length;

        private void ShowIntro() => ShowIntro((IntroPattern)Random.Range(0, IntroPatternCount), (IntroMotion)Random.Range(0, IntroMotionCount));

        public void ShowIntro(IntroPattern pattern, IntroMotion motion)
        {
            if (_intro != null) Clear(_intro);
            ResetIntroMotion();
            ShownPattern = pattern;
            ShownMotion = motion;
            _introLeft = IntroSeconds;
            _introElapsed = 0f;
            Theme t = ScreenTheme(ThemeSettings.Current);
            _intro = Ui.Stage(_hud.transform, "Intro");
            OverCourt(_intro);

            Image back = Ui.Rect(_intro, "IntroBackdrop", 0f, 0f, Ui.Reference.x, Ui.Reference.y, IntroWindowColor);
            var skip = back.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(DismissIntro);
            HomeWindow(pattern, t);

            TeamBox home = Result.Home;
            Ui.Label(_intro, "IntroWhere", $"시즌 {_player.Year} · {home.Team.Identity.KoreanName} 홈", 0f, 22f, Ui.Reference.x, 24f, 17, IntroNote, TextAnchor.MiddleCenter);
            Ui.Label(_intro, "IntroTitle", "오늘의 스타팅", 0f, 46f, Ui.Reference.x, 56f, 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Display(t));

            float vsY = LayOut(pattern, motion, t);
            if (motion == IntroMotion.Sweep) SweepBeam(t);
            IntroVsPlate(t, vsY, pattern == IntroPattern.Stack || pattern == IntroPattern.Slant ? StackVsScale : 1f);
            IntroFoot(t);
            MoveEntrants();
        }

        // 소개 창은 코트의 공(ReplayView.BallOrder 70)·점프한 선수·연출 글자(PlayFxLayer.Order 200~)보다 위에 그린다.
        // HUD 캔버스(30)에 그대로 두면 점프볼을 기다리는 공과 선수가 창을 뚫고 보인다
        public const int IntroSortingOrder = PlayFxLayer.Order + 100;

        private static void OverCourt(RectTransform intro)
        {
            var canvas = intro.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = IntroSortingOrder;
            intro.gameObject.AddComponent<GraphicRaycaster>();
        }

        // 하나의 창: 홈 구장 바닥을 비치게 깔고, 그 위에 두 팀 색 배경 한 장 (확정 시안 P51SoftIntro · P51SoftStack)
        private void HomeWindow(IntroPattern pattern, Theme t)
        {
            TeamIdentity home = Result.Home.Team.Identity;
            Sprite floor = CourtRenderer.FloorSprite(home.Abbr);
            if (floor != null)
            {
                Image image = Ui.Rect(_intro, "IntroArena", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(1f, 1f, 1f, IntroArenaAlpha));
                image.sprite = floor;
                image.raycastTarget = false;
            }
            Image shade = Ui.Rect(_intro, "IntroTeamColor", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Color.white);
            shade.sprite = GradientOf(pattern, IntroColors(_mySide, t), IntroColors(1 - _mySide, t));
            shade.raycastTarget = false;
        }

        // 배경에 쓰는 그 팀의 주 색 · 보조 색. 팀 색이 없는 팀은 지금처럼 테마의 홈 · 원정 색 한 가지
        private (Color main, Color second) IntroColors(int side, Theme t)
        {
            TeamIdentity team = Result.Box(side).Team.Identity;
            if (team.HasColors) return TeamAccents.Pair(team, t);
            Color fill = TeamUniforms.Club(team, side == GameResult.HomeSide ? t.Home : t.Away).Fill;
            return (fill, fill);
        }

        // 그라데이션 방향: 0 = 좌우, 1 = 위아래, 2 = 대각선
        private static int GradientDirection(IntroPattern pattern) => pattern switch
        {
            IntroPattern.Stack => 1,
            IntroPattern.Diagonal => 2,
            IntroPattern.Slant => 2,
            _ => 0,
        };

        // 두 팀이 맞닿는 자리 (첫 팀 끝에서 잰 비율). 위아래 배치는 시안의 546 / 1080
        private static float GradientMid(int direction) => direction == 1 ? 546f / 1080f : 0.5f;

        // 두 팀 배경 한 장 (시안 값, 한 팀이 차지하는 절반 길이를 100%로):
        //   색 층: 0% 주 색 → 48% 보조 색 → 94% 어두운 색, 불투명도 .92 (구장 바닥이 조금 비친다)
        //   그 위를 덮는 어두운 막: 0%에서 .10 → 42%에서 .32 → 80%에서 .92 → 94% 이후 1
        // 가운데는 두 팀 모두 어두운 색이라 맞닿는 선이 보이지 않는다. first = 내 팀 (왼쪽 · 위 · 왼쪽 위 구석), second = 상대 팀
        public static Sprite GradientOf(IntroPattern pattern, (Color main, Color second) first, (Color main, Color second) second)
        {
            int direction = GradientDirection(pattern);
            var key = (direction, Pack(first.main), Pack(first.second), Pack(second.main), Pack(second.second));
            if (IntroGradients.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            if (IntroGradients.Count >= IntroGradientCache) ClearIntroGradients();

            float mid = GradientMid(direction);
            var pixels = new Color32[IntroGradientSize * IntroGradientSize];
            for (int y = 0; y < IntroGradientSize; y++)
            {
                for (int x = 0; x < IntroGradientSize; x++)
                {
                    float u = x / (IntroGradientSize - 1f), v = y / (IntroGradientSize - 1f);   // v = 1이 위
                    float along = direction == 0 ? u : direction == 1 ? 1f - v : (u + (1f - v)) / 2f;   // 0 = 내 팀 끝 (대각선은 왼쪽 위 구석)
                    bool mine = along < mid;
                    float p = mine ? along / mid : (1f - along) / (1f - mid);
                    (Color main, Color sec) = mine ? first : second;
                    pixels[y * IntroGradientSize + x] = IntroBackPixel(main, sec, p);
                }
            }
            var tex = new Texture2D(IntroGradientSize, IntroGradientSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(pixels);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, IntroGradientSize, IntroGradientSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            IntroGradients[key] = sprite;
            return sprite;
        }

        // 한 점의 색 (p = 그 팀 끝 0 → 가운데 1): 색 층 위에 어두운 막을 덮은 결과
        private static Color32 IntroBackPixel(Color main, Color sec, float p)
        {
            Color layer = p < IntroSecondAt ? Color.Lerp(main, sec, p / IntroSecondAt)
                : Color.Lerp(sec, IntroDark, (p - IntroSecondAt) / (IntroDarkAt - IntroSecondAt));
            float a = IntroShadeAlpha(p);
            float outA = a + IntroColorAlpha * (1f - a);
            Color rgb = (IntroDark * a + layer * (IntroColorAlpha * (1f - a))) / outA;
            rgb.a = outA;
            return rgb;
        }

        private static float IntroShadeAlpha(float p)
        {
            // 어두운 막 (페이즈 55 A안): 팀 끝 .04 → 42% .16 → 80% .46 → 가운데 .58 (가운데도 코트 로고가 비친다)
            if (p < 0.42f) return Mathf.Lerp(0.04f, 0.16f, p / 0.42f);
            if (p < 0.80f) return Mathf.Lerp(0.16f, 0.46f, (p - 0.42f) / 0.38f);
            return Mathf.Lerp(0.46f, 0.58f, Mathf.Clamp01((p - 0.80f) / (IntroDarkAt - 0.80f)));
        }

        private static int Pack(Color c)
        {
            Color32 k = c;
            return (k.r << 24) | (k.g << 16) | (k.b << 8) | k.a;
        }

        private static void ClearIntroGradients()
        {
            foreach (Sprite s in IntroGradients.Values)
            {
                if (s == null) continue;
                Texture2D tex = s.texture;
                DestroyAsset(s);
                DestroyAsset(tex);
            }
            IntroGradients.Clear();
        }

        private static void DestroyAsset(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        // ── 배치 (좌표는 시안 값 그대로). VS 판의 y를 돌려준다 ──

        private float LayOut(IntroPattern pattern, IntroMotion motion, Theme t)
        {
            switch (pattern)
            {
                case IntroPattern.Stack: return LayOutStack(t, motion);
                case IntroPattern.Diagonal: return LayOutDiagonal(t, motion);
                case IntroPattern.Slant: return LayOutSlant(t, motion);
                case IntroPattern.Formation: return LayOutFormation(t, motion);
                case IntroPattern.Wedge: return LayOutWedge(t, motion);
                case IntroPattern.Matchup: return LayOutMatchup(t, motion);
                default: return LayOutMirror(t, motion);
            }
        }

        private float LayOutMirror(Theme t, IntroMotion motion)
        {
            const float w = 670f, h = 104f, leftX = 90f, rightX = 1160f, topY = 306f, step = 118f;   // 폭 760 → 670: VS 사선 줄이 SF 줄 종합 숫자를 덮지 않게
            Heads(90f, 188f, 90f, 188f);
            Five(t, _mySide, motion, 0, i => new Rect(leftX, topY + i * step, w, h), IntroCell.Line, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(rightX, topY + i * step, w, h), IntroCell.Line, true);
            return 532f;
        }

        private float LayOutStack(Theme t, IntroMotion motion)
        {
            const float w = 326f, h = 200f, left = 80f, gap = (1920f - left * 2f - w * 5f) / 4f, topY = 284f, bottomY = 606f;
            Heads(left, 172f, left, 826f);
            Five(t, _mySide, motion, 0, i => new Rect(left + i * (w + gap), topY, w, h), IntroCell.Card, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(left + i * (w + gap), bottomY, w, h), IntroCell.Card, false);
            return 497f;   // VS 0.83배 (판 96 높이)를 위아래 칸 사이 가운데에
        }

        // 위 팀의 2~5번째 줄과 아래 팀의 1~4번째 줄이 같은 높이에 온다 (시안의 아래 팀 y 372 대신 374로 높이를 맞춘다)
        private float LayOutDiagonal(Theme t, IntroMotion motion)
        {
            const float w = 590f, h = 86f, step = 96f,   // 폭 620 → 590: 넷째 줄 칸 모서리가 VS에 닿지 않게
 shift = 40f, topX = 70f, topY = 278f, bottomX = 1090f, bottomY = topY + step;
            Heads(70f, 172f, 70f, 866f);
            Five(t, _mySide, motion, 0, i => new Rect(topX + i * shift, topY + i * step, w, h), IntroCell.Line, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(bottomX + i * shift, bottomY + i * step, w, h), IntroCell.Line, false);
            return 532f;
        }

        private float LayOutSlant(Theme t, IntroMotion motion)
        {
            const float w = 250f, h = 196f, step = 264f, topX = 70f, topY = 296f, bottomX = 544f, bottomY = 606f;
            Heads(70f, 188f, 70f, 822f);
            Five(t, _mySide, motion, 0, i => new Rect(topX + i * step, topY, w, h), IntroCell.Card, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(bottomX + i * step, bottomY, w, h), IntroCell.Card, false);
            return 501f;   // VS 0.83배
        }

        // 코트 위 자기 자리 (PG~C 가운데 좌표). 상대는 x를 1920에서 뺀 자리
        private static readonly Vector2[] FormationSpots =
        {
            new Vector2(700f, 590f), new Vector2(520f, 370f), new Vector2(520f, 810f), new Vector2(300f, 470f), new Vector2(300f, 720f),
        };

        private float LayOutFormation(Theme t, IntroMotion motion)
        {
            Heads(90f, 150f, 90f, 150f);
            Five(t, _mySide, motion, 0, i => TokenRect(FormationSpots[i].x, FormationSpots[i].y), IntroCell.Token, false);
            Five(t, 1 - _mySide, motion, 1, i => TokenRect(Ui.Reference.x - FormationSpots[i].x, FormationSpots[i].y), IntroCell.Token, true);
            return 532f;
        }

        // 좌우 배치에서 줄을 안쪽으로 밀어 가운데 줄(SF)이 가장 앞에 나온다
        private static readonly float[] WedgePush = { 0f, 32f, 64f, 32f, 0f };

        private float LayOutWedge(Theme t, IntroMotion motion)
        {
            const float w = 600f, h = 100f, edge = 90f, topY = 306f, step = 116f;
            Heads(90f, 188f, 90f, 188f);
            Five(t, _mySide, motion, 0, i => new Rect(edge + WedgePush[i], topY + i * step, w, h), IntroCell.Line, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(Ui.Reference.x - edge - w - WedgePush[i], topY + i * step, w, h), IntroCell.Line, true);
            return 530f;
        }

        // 같은 포지션끼리 한 줄, 가운데 금색 포지션 동그라미. VS는 팀 이름 사이로 올린다
        private float LayOutMatchup(Theme t, IntroMotion motion)
        {
            const float w = 740f, h = 100f, leftX = 90f, rightX = 1090f, topY = 306f, step = 116f, dot = 88f;
            Heads(90f, 188f, 90f, 188f);
            Five(t, _mySide, motion, 0, i => new Rect(leftX, topY + i * step, w, h), IntroCell.Line, false);
            Five(t, 1 - _mySide, motion, 1, i => new Rect(rightX, topY + i * step, w, h), IntroCell.Line, true);
            for (int i = 0; i < 5; i++)
            {
                var r = new Rect((Ui.Reference.x - dot) / 2f, topY + i * step + (h - dot) / 2f, dot, dot);
                Image pos = Ui.Circle(_intro, $"IntroPos {i}", r.x, r.y, dot, t.Gold, ((Position)i).ToString(), 30, t.OnGold);
                pos.raycastTarget = false;
                Kit.Drop(pos, new Color(0f, 0f, 0f, 0.4f), 6f);
                FadeIn(pos.rectTransform, r, CellDelay(motion, 0, i, r));
            }
            return 174f;
        }

        // ── 팀 머리: 마크 88 · 이름 36 · 칩 세 개 (전적 · 선발 평균 종합 · 평균 컨디션) ──

        private void Heads(float leftEdge, float leftY, float rightEdge, float rightY)
        {
            TeamHead(_mySide, leftEdge, leftY, false, 0);
            TeamHead(1 - _mySide, Ui.Reference.x - rightEdge, rightY, true, 1);
        }

        // right면 edge는 오른쪽 끝 x
        private void TeamHead(int side, float edge, float y, bool right, int order)
        {
            const float mark = 88f, gap = 16f, nameW = 760f;
            TeamBox box = Result.Box(side);
            RectTransform head = Ui.Box(_intro, $"IntroTeam {side}", 0f, y, Ui.Reference.x, mark);
            float markX = right ? edge - mark : edge;
            Color? ring = TeamAccents.Secondary(box.Team.Identity);
            if (ring.HasValue)
            {
                // 팀 마크 둘레 보조 색 4px (확정 시안 P51SoftIntro)
                Image badgeRing = Ui.Rect(head, "BadgeRing", markX - IntroMarkRing, -IntroMarkRing, mark + IntroMarkRing * 2f, mark + IntroMarkRing * 2f, ring.Value);
                badgeRing.sprite = Replay.Shapes.Circle;
                badgeRing.raycastTarget = false;
            }
            Kit.Mark(head, "Badge", box.Team.Identity, markX, 0f, mark);
            float textEdge = right ? edge - mark - gap : edge + mark + gap;
            Ui.Label(head, "Name", box.Team.Identity.KoreanName, right ? textEdge - nameW : textEdge, 2f, nameW, 46f, 36, Color.white,
                right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            HeadChipRow(head, HeadChips(box, side), textEdge, 56f, right, IntroEffectChip(side));
            RiseIn(head, order * 0.1f);
        }

        private List<string> HeadChips(TeamBox box, int side)
        {
            List<Player> five = IntroStarters(side);
            int average = five.Count == 0 ? 0 : Mathf.RoundToInt((float)five.Average(p => IntroOvr(p)));   // 통증 선수는 낮아진 종합으로
            string record = IntroRecord(side).TrimEnd(' ', '·');
            bool home = side == GameResult.HomeSide;
            var chips = new List<string>();
            string first = home ? (record.Length > 0 ? $"{record} · 홈" : "홈") : record;
            if (first.Length > 0) chips.Add(first);
            chips.Add($"선발 평균 종합 {average}");
            string condition = AverageCondition(box, five);
            if (condition != null) chips.Add(condition);
            return chips;
        }

        // effect: 판 35 홈·원정 강세 칩 (끝에 하나 더, 유리하면 초록 · 불리하면 빨강 채움. 확정 시안 P61IntroA). 없으면 지금 그대로
        private static void HeadChipRow(Transform parent, List<string> chips, float edge, float y, bool right, (string text, bool up)? effect = null)
        {
            const int size = 15;
            const float h = 26f, gap = 6f;
            var all = chips.Select(c => (text: c, fill: IntroChipFill)).ToList();
            if (effect.HasValue) all.Add((effect.Value.text, effect.Value.up ? FixedPalette.Good : FixedPalette.Bad));
            float total = all.Sum(c => Kit.TextWidth(c.text, size, FontStyle.Bold) + 16f) + gap * (all.Count - 1);
            float x = right ? edge - total : edge;
            for (int i = 0; i < all.Count; i++)
            {
                x += Kit.Tag(parent, i < chips.Count ? $"Chip {i}" : "EffectChip", all[i].text, x, y, all[i].fill, Color.white, size, h) + gap;
            }
        }

        // 판 35 홈·원정 강세 칩: "홈 강세 · 컨디션 +3%" 등. 효과가 없으면 null.
        // 쌓인 컨디션(평균 컨디션 칩 · 선수 칸 %)은 효과가 들어가기 전 값이라 이 칩이 그 차이를 알려 준다
        public (string text, bool up)? IntroEffectChip(int side)
        {
            bool home = side == GameResult.HomeSide;
            HomeAwayStrength s = IntroStrength(side);
            string text = HomeAwayText.IntroChip(s, home);
            return text == null ? ((string, bool)?)null : (text, HomeAwayText.DeltaPct(s, home) > 0);
        }

        // 경기 전 강세. 오늘 경기가 이미 순위에 들어갔으면(정규 시즌) 그 경기를 빼고 다시 잰다. 올스타전 · 규칙이 꺼진 시즌은 None
        private HomeAwayStrength IntroStrength(int side)
        {
            Season season = _player.Season;
            if (AllStar || !season.Options.UsesHomeAwayForm) return HomeAwayStrength.None;
            TeamBox box = Result.Box(side);
            if (DayPending || season.Phase != SeasonPhase.RegularSeason) return season.StrengthOf(box.Team.Id);
            TeamRecord r = season.Standings.Of(box.Team.Id);
            bool home = side == GameResult.HomeSide, won = box.Points > Result.Box(1 - side).Points;
            int hw = r.HomeWins - (home && won ? 1 : 0), hl = r.HomeLosses - (home && !won ? 1 : 0);
            int aw = r.AwayWins - (!home && won ? 1 : 0), al = r.AwayLosses - (!home && !won ? 1 : 0);
            return HomeAwayText.Of(Mathf.Max(0, hw), Mathf.Max(0, hl), Mathf.Max(0, aw), Mathf.Max(0, al));
        }

        // 판 35 통증: 이 경기에 통증을 안고 뛴 선수면 남은 경기 수 (아니면 0).
        // 경기 전 상태를 알 수 있는 것은 그날이 아직 반영되기 전뿐이다 (반영 뒤에는 통증이 한 경기 줄었거나 새로 생겼다)
        private int IntroPain(Player p) => DayPending && !AllStar ? _player.Season.PainGamesLeft(p.Id) : 0;

        // 소개 화면 종합: 통증이면 낮아진 값
        private int IntroOvr(Player p) => IntroPain(p) > 0 ? PlayingHurt.DisplayOvr(p) : p.DisplayOvr;

        // "평균 컨디션 84%" (선발 다섯의 경기 전 값). 기록이 없으면 null
        private static string AverageCondition(TeamBox box, List<Player> five)
        {
            List<PlayerLine> lines = five.Select(p => IntroLineOf(box, p.Id)).ToList();
            if (lines.Count == 0 || lines.Any(l => l == null || !l.HasCondition)) return null;
            int bp = (int)lines.Average(l => l.ConditionBeforeBp);
            return $"평균 컨디션 {Condition.Percent(bp)}%";
        }

        private List<Player> IntroStarters(int side) => _timeline.Frames[0].OnCourt(side).Select(_timeline.PlayerOf).ToList();

        private static PlayerLine IntroLineOf(TeamBox box, int playerId) => box.Lines.FirstOrDefault(l => l.Player.Id == playerId);

        // ── VS: 금색 사선 판 + 양옆 팀마다 사선 줄 두 개 (바깥쪽 주 색, 판 쪽 보조 색. 기울기는 점수판 머리띠와 같게) ──
        // 팀 색이 없는 팀은 지금처럼 주 색 한 줄

        private void IntroVsPlate(Theme t, float y, float scale)
        {
            // 판 · 사선 줄 · 글자 모두 scale배 (위아래 · 가로 대각선 배치 0.83, 나머지 1)
            float vsW = VsW * scale, vsH = VsH * scale, stripeW = 14f * scale, inner = 34f * scale, step = 22f * scale;
            float slant = vsH * ScoreBand.Slant / ScoreBand.Height;
            var r = new Rect((Ui.Reference.x - vsW) / 2f, y, vsW, vsH);
            RectTransform vs = Ui.Box(_intro, "IntroVs", r.x, r.y, vsW, vsH);
            TeamIdentity mineTeam = Result.Box(_mySide).Team.Identity, theirTeam = Result.Box(1 - _mySide).Team.Identity;
            Color mine = ScoreBand.TeamColors(mineTeam, t).main;
            Color theirs = ScoreBand.TeamColors(theirTeam, t).main;
            Color? mineRing = TeamAccents.Secondary(mineTeam), theirRing = TeamAccents.Secondary(theirTeam);
            float leftX = -inner - slant / 2f, rightX = vsW + inner - stripeW - slant / 2f;
            StripeGraphic.Add(vs, "LeftStripe", leftX, 0f, stripeW, vsH, slant, mineRing ?? mine, false);
            if (mineRing.HasValue) StripeGraphic.Add(vs, "LeftStripeOuter", leftX - step, 0f, stripeW, vsH, slant, mine, false);
            StripeGraphic.Add(vs, "RightStripe", rightX, 0f, stripeW, vsH, slant, theirRing ?? theirs, false);
            if (theirRing.HasValue) StripeGraphic.Add(vs, "RightStripeOuter", rightX + step, 0f, stripeW, vsH, slant, theirs, false);
            StripeGraphic plate = StripeGraphic.Add(vs, "Plate", -slant / 2f, 0f, vsW, vsH, slant, t.Gold, false);   // VS 판 · 시작 버튼 · 5초 동그라미 · 포지션 글자는 금색 그대로 (두 팀이 함께 나오는 화면)
            Kit.Drop(plate, new Color(0f, 0f, 0f, 0.4f), 8f);
            Text label = Ui.Label(vs, "Text", "VS", 0f, 0f, vsW, vsH, Mathf.RoundToInt(84 * scale), t.OnGold, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);   // 84 → 0.83배 70
            Ui.CenterOnGlyphs(label);
            StampIn(vs, r);
        }

        // ── 시작 버튼 + 5초 동안 줄어드는 동그라미 + 안내 ──

        private void IntroFoot(Theme t)
        {
            RectTransform foot = Ui.Box(_intro, "IntroFoot", 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            Button start = Ui.Button(foot, "IntroStart", "경기 시작 ▶", 810f, 990f, 300f, 64f, t.Gold, t.OnGold, 14, DismissIntro, fontSize: 24);
            Kit.Drop(start.targetGraphic, new Color(0f, 0f, 0f, 0.45f), 6f);
            RectTransform ring = Ui.Box(foot, "IntroCountdown", 742f, 994f, 56f, 56f);
            if (ring.gameObject.GetComponent<CanvasRenderer>() == null) ring.gameObject.AddComponent<CanvasRenderer>();
            _ring = ring.gameObject.AddComponent<IntroRing>();
            _ring.Bar = t.Gold;
            _ring.raycastTarget = false;
            Ui.Label(foot, "IntroHint", $"{(int)IntroSeconds}초 뒤 자동으로 시작 · 아무 곳이나 누르면 바로", Ui.Reference.x - 40f - 460f, 1012f, 460f, 24f, 15, IntroNote, TextAnchor.MiddleRight);
            FootIn(foot);
        }

        // "6승 6패 · " 오늘 경기를 뺀 정규 시즌 전적 (경기는 이미 계산돼 있어 그대로 쓰면 결과가 드러난다). 정규 시즌이 아니면 비운다
        public string IntroRecord(int side)
        {
            Season season = _player.Season;
            if (season.Phase != SeasonPhase.RegularSeason || AllStar) return "";   // 올스타 팀은 순위에 없다
            TeamBox box = Result.Box(side);
            TeamRecord r = season.Standings.Of(box.Team.Id);
            if (DayPending) return $"{r.Wins}승 {r.Losses}패 · ";   // 오늘 경기는 아직 순위에 없다
            bool won = box.Points > Result.Box(1 - side).Points;
            int wins = Mathf.Max(0, r.Wins - (won ? 1 : 0)), losses = Mathf.Max(0, r.Losses - (won ? 0 : 1));
            return $"{wins}승 {losses}패 · ";
        }

        public void DismissIntro()
        {
            if (_intro == null) return;
            Clear(_intro);
            _intro = null;
            ResetIntroMotion();
        }

        // 실제 시간이 흐르는 Update 전용. 소개가 끝날 때까지 경기 시간을 멈춘다 (true = 소개 중)
        private bool IntroTick(float seconds)
        {
            if (_intro == null) return false;
            _introElapsed += seconds;
            _introLeft -= seconds;
            MoveEntrants();
            if (_introLeft > 0f) return true;
            DismissIntro();
            return false;
        }
    }
}
