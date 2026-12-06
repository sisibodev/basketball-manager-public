using System;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 처음 시작 안내 (확정 시안 D06-01~04, 1안): 새 커리어로 내 선수 홈에 처음 들어오면 네 군데를 차례로 짚는다(건너뛰기 가능).
    // 단계마다 "도움말에서 자세히" 줄 → 도움말 창(1 경기 팁, 2 능력치, 3 훈련과 성장, 4 스킬), "안내로 돌아가기"로 하던 단계로.
    // 봤는지는 세이브(PlayerSaveData.FirstRunGuidePending)에 남는다. 짚는 자리는 시안 D01-03(새 내 선수 홈) 좌표
    public static class FirstRunGuide
    {
        public const string RootName = "FirstRunGuide";
        private const float CardW = 460f, CardH = 330f, Pad = 24f, Frame = 4f;
        private static readonly Color Dim = new Color(0.09f, 0.05f, 0.02f, 0.76f);

        private readonly struct Step
        {
            public Step(Rect spot, Vector2 card, string title, string body, HelpPage.Tab tab)
            {
                Spot = spot;
                Card = card;
                Title = title;
                Body = body;
                Tab = tab;
            }

            public Rect Spot { get; }      // 짚는 자리 (1920×1080, 왼쪽 위 기준)
            public Vector2 Card { get; }   // 설명 칸 왼쪽 위
            public string Title { get; }
            public string Body { get; }
            public HelpPage.Tab Tab { get; }
        }

        private static readonly Step[] Steps =
        {
            new Step(new Rect(238f, 58f, 576f, 456f), new Vector2(836f, 130f), "여기서 날짜를 넘깁니다",
                "\"다음 경기 진행\"을 누르면 다음 경기까지 넘어가고, 내가 코트에 들어가면 경기 화면으로 바뀝니다. \"하루 진행\"은 하루씩 넘깁니다.", HelpPage.Tab.Tips),
            new Step(new Rect(818f, 484f, 544f, 580f), new Vector2(340f, 560f), "내 능력치 읽는 법",
                "막대는 다음 +1까지 쌓인 경험치입니다. \"훈련 중 · 팀 기조\" 꼬리표가 붙은 능력치가 지금 오르고 있고, \"▼ 감소 중\"은 내려가는 능력치입니다.", HelpPage.Tab.Ratings),
            new Step(new Rect(1366f, 58f, 536f, 344f), new Vector2(884f, 130f), "훈련 3칸을 고르세요",
                "고른 훈련은 경기가 없는 날에도 매일 쌓입니다. \"훈련 바꾸기\"에서 언제든 바꿀 수 있습니다.", HelpPage.Tab.Growth),
            new Step(new Rect(238f, 510f, 576f, 212f), new Vector2(836f, 470f), "추천을 확인하세요",
                "집 구하기, 무료 스킬 칸처럼 지금 해야 할 일이 여기에 뜹니다. 더 궁금하면 왼쪽 메뉴의 \"도움말\"을 여세요.", HelpPage.Tab.Skills),
        };

        // 화면이 다시 그려져도 하던 단계를 이어 간다 (같은 커리어일 때만)
        private static PlayerCareerSession _session;
        private static int _step;
        private static HelpPage.Tab? _help;

        public static int StepCount => Steps.Length;
        public static int CurrentStep => _step;

        // 에디터 화면 캡처처럼 안내 없이 화면만 봐야 할 때 끈다
        public static bool Suppressed { get; set; }

        // 내 선수 홈 Render 끝에서 부른다. 새 커리어에서 아직 안 봤으면 안내를 띄운다
        public static void ShowIfNeeded(Shell shell, RectTransform content)
        {
            PlayerCareerSession p = shell?.Player;
            if (Suppressed || p == null || content == null || !p.Data.FirstRunGuidePending) return;
            if (!ReferenceEquals(_session, p))
            {
                _session = p;
                _step = 0;
                _help = null;
            }
            Draw(shell, content);
        }

        private static void Draw(Shell shell, RectTransform content)
        {
            Remove(content);
            RectTransform root = Ui.Box(content, RootName, 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            Theme t = shell.T;
            Step step = Steps[_step];
            Spotlight(root, step.Spot, t);
            Card(shell, content, root, step, t);
            if (!_help.HasValue) return;
            HelpWindow.Draw(root, t, _help.Value, true, "처음 시작 안내에서 열었습니다 · 왼쪽 메뉴의 도움말과 같은 내용", "◀ 안내로 돌아가기",
                tab => Go(shell, content, () => _help = tab), () => Go(shell, content, () => _help = null));
        }

        // 짚는 자리만 밝게: 둘레 네 칸을 어둡게 덮고 보조 강조색 테두리
        private static void Spotlight(Transform root, Rect r, Theme t)
        {
            float right = r.xMax, bottom = r.yMax, w = Ui.Reference.x, h = Ui.Reference.y;
            Block(root, "DimTop", 0f, 0f, w, r.y);
            Block(root, "DimBottom", 0f, bottom, w, h - bottom);
            Block(root, "DimLeft", 0f, r.y, r.x, r.height);
            Block(root, "DimRight", right, r.y, w - right, r.height);
            Ui.Rect(root, "SpotTop", r.x, r.y, r.width, Frame, t.Me);
            Ui.Rect(root, "SpotBottom", r.x, bottom - Frame, r.width, Frame, t.Me);
            Ui.Rect(root, "SpotLeft", r.x, r.y, Frame, r.height, t.Me);
            Ui.Rect(root, "SpotRight", right - Frame, r.y, Frame, r.height, t.Me);
        }

        private static void Block(Transform root, string name, float x, float y, float w, float h)
        {
            if (w <= 0f || h <= 0f) return;
            Ui.Rect(root, name, x, y, w, h, Dim).raycastTarget = true;   // 안내 중에는 뒤 화면을 누를 수 없다
        }

        // 설명 칸: 단계 · 제목 · 설명 · "도움말에서 자세히" · 점 · 건너뛰기 · 다음
        private static void Card(Shell shell, RectTransform content, Transform root, Step step, Theme t)
        {
            float x = Mathf.Clamp(step.Card.x, 16f, Ui.Reference.x - CardW - 16f), y = Mathf.Clamp(step.Card.y, 16f, Ui.Reference.y - CardH - 16f);
            Image card = Ui.Rect(root, "GuideCard", x, y, CardW, CardH, t.Panel, 18);
            Kit.Drop(card, new Color(0f, 0f, 0f, 0.45f), 10f);
            Transform c = card.transform;
            float w = CardW - Pad * 2f;
            Ui.Label(c, "GuideStep", $"처음 시작 안내 · {_step + 1} / {Steps.Length}", Pad, 22f, w, 20f, 14, t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "GuideTitle", step.Title, Pad, 48f, w, 40f, 28, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "GuideBody", step.Body, Pad, 96f, w, 104f, 17, t.Sub);

            string more = $"도움말에서 자세히 · {HelpContent.TabName(step.Tab)} ▸";
            float mw = Kit.TextWidth(more, 16, FontStyle.Bold) + 4f;
            Button link = Ui.Button(c, "GuideHelp", "", Pad, 206f, mw, 28f, new Color(0f, 0f, 0f, 0f), t.AccentText, 0, () => Go(shell, content, () => _help = step.Tab));
            Ui.Label(link.transform, "Label", more, 0f, 0f, mw, 26f, 16, t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(link.transform, "Underline", 0f, 26f, mw, 2f, t.AccentText);

            float by = CardH - Pad - 50f, dx = Pad;
            for (int i = 0; i < Steps.Length; i++)
            {
                bool now = i == _step;
                Ui.Rect(c, $"GuideDot {i}", dx, by + 20f, now ? 26f : 10f, 10f, now ? t.AccentText : t.Line2, 5);
                dx += (now ? 26f : 10f) + 6f;
            }
            bool last = _step == Steps.Length - 1;
            Kit.Primary(c, "GuideNext", last ? "시작하기 ▶" : "다음 ▶", CardW - Pad - 130f, by, 130f, 50f, t, () => Next(shell, content), 18);
            if (!last) Kit.Secondary(c, "GuideSkip", "건너뛰기", CardW - Pad - 130f - 10f - 120f, by, 120f, 50f, t, () => Finish(shell, content), 18);
        }

        public static void Next(Shell shell, RectTransform content)
        {
            if (_step >= Steps.Length - 1)
            {
                Finish(shell, content);
                return;
            }
            Go(shell, content, () => _step++);
        }

        // 건너뛰기 · 마지막 단계: 본 것으로 남기고 안내를 걷는다 (다음 저장 때 세이브에 남는다)
        public static void Finish(Shell shell, RectTransform content)
        {
            UiSound.MarkSelect();
            if (shell?.Player != null) shell.Player.Data.FirstRunGuidePending = false;
            _session = null;
            _help = null;
            Remove(content);
        }

        private static void Go(Shell shell, RectTransform content, Action change)
        {
            UiSound.MarkSelect();
            change();
            Draw(shell, content);
        }

        // 이전에 그린 안내를 지운다 (재생 중에는 프레임 끝에 지워지므로 이름을 바꿔 다시 찾지 않게)
        private static void Remove(RectTransform content)
        {
            Transform old = content.Find(RootName);
            if (old == null) return;
            old.name = RootName + " (old)";
            HelpWindow.Remove(old.gameObject);
        }
    }
}
