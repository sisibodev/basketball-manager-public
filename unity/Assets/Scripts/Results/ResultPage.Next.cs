using Basketball.Sim.Game;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Results
{
    // 경기 요약 · 육성 모드: 아래 줄 오른쪽의 다음 동선 (확정 시안 D11S01 · D11S05)과 능력치 알림창 (D11S04).
    // 방금 치른 경기면 "다음 경기 진행 ▶"(홈의 그 버튼과 같은 동작) + "내 선수 홈", 지난 경기 다시 보기 · 보관함에서 연 요약이면 예전처럼 "계속 ▶"
    public sealed partial class ResultPage
    {
        private const float GoldW = 280f, GoldH = 60f;

        // 아래 줄 · 알림창이 같이 쓰는 다음 동선
        private readonly struct NextStep
        {
            public NextStep(string name, string label, UnityAction act, bool home, string sub, string line, bool injury)
            {
                Name = name;
                Label = label;
                Act = act;
                Home = home;
                Sub = sub;
                Line = line;
                Injury = injury;
            }

            public string Name { get; }      // 버튼 이름 (홈으로 가는 버튼은 "Home")
            public string Label { get; }
            public UnityAction Act { get; }
            public bool Home { get; }        // 주 버튼이 홈으로 간다 (옆의 "내 선수 홈" 버튼을 뺀다)
            public string Sub { get; }       // 위 작은 글
            public string Line { get; }      // 아래 굵은 글 (부상이면 붉은 칩 글)
            public bool Injury { get; }
        }

        // 방금 치른 경기의 요약인가 (아니면 지난 경기 · 보관함에서 연 요약)
        private bool JustPlayed => _shell.IsPlayerMode && !_shell.ViewingPastResult && ReferenceEquals(_shell.Player.LastResult, _sum.Result);

        // 홈 "다음 경기" 판과 같은 규칙. 홈에서 먼저 볼 알림(시상식 등) · 시즌 끝 · 부상이면 홈으로 보낸다
        private NextStep Next()
        {
            PlayerCareerSession p = _shell.Player;
            UnityAction home = () => _shell.Navigate(_shell.HomePage);
            int hurt = NextGames.InjuryGames(p);
            if (hurt > 0 && !NextGames.Eliminated(p))
                return new NextStep("Home", "내 선수 홈으로 ▶", home, true, "부상 중에는 바로 다음 경기로 갈 수 없습니다", NextGames.InjuryChip(p, hurt), true);
            if (NextGames.HomeAlertPending(p)) return new NextStep("Home", "내 선수 홈으로 ▶", home, true, "내 선수 홈에서 볼 알림이 있습니다", null, false);
            if (p.IsFinished) return new NextStep("Home", "내 선수 홈으로 ▶", home, true, "시즌이 끝났습니다", "시즌 마무리는 내 선수 홈에서", false);
            if (p.AtWinterCamp)
                return new NextStep("PlayNext", "겨울 훈련 캠프 ▶", () => _shell.Navigate(Page.WinterCamp), false, "휴식기", $"겨울 훈련 캠프 · {p.CampDaysLeft}일", false);
            NextGameInfo info = NextGames.Of(p);
            string label = NextGames.Eliminated(p) ? "시즌 끝까지 진행 ▶" : "다음 경기 진행 ▶";
            return new NextStep("PlayNext", label, PlayNext, false, info.Title, info.OppLine, false);
        }

        // 홈의 "다음 경기 진행"과 같다. 경기가 열리지 않았으면(정규 시즌 끝 · 대진 발표 등) 홈으로
        private void PlayNext()
        {
            MyGameScreen game = _shell.PlayerPlayNextGame();
            if (game == null && _shell.Current == Page.Result) _shell.Navigate(_shell.HomePage);
        }

        // 아래 줄 오른쪽. 지난 경기 요약이면 "계속 ▶"
        private void FootNext(Transform c, float w, float h)
        {
            float gy = (h - GoldH) / 2f - 2f;
            if (!JustPlayed)
            {
                GoldButton(c, "Home", "계속 ▶", w - 16f - GoldW, gy, GoldW, _t, _shell.LeaveResult);   // 이 줄의 주 버튼 (금색은 하나뿐)
                return;
            }
            NextStep step = Next();
            float x = w - 16f - GoldW;
            GoldButton(c, step.Name, step.Label, x, gy, GoldW, _t, step.Act);
            if (!step.Home)
            {
                const string label = "내 선수 홈";
                float hw = Kit.TextWidth(label, 18, FontStyle.Bold) + 44f;
                x -= 14f + hw;
                InkButton(c, "Home", label, x, gy, hw, GoldH, () => _shell.Navigate(_shell.HomePage), 18);   // 흰 바탕 + 먹색 테두리 (3안)
            }
            NextInfo(c, step, x - 14f, h);
        }

        // 오른쪽 맞춤 두 줄: 작은 글 / 굵은 글 + "추천 N건" 칩 (부상이면 작은 글 / 붉은 칩)
        private void NextInfo(Transform c, NextStep step, float right, float h)
        {
            const float infoW = 560f, subH = 18f, rowH = 26f, gap = 3f;
            bool two = !string.IsNullOrEmpty(step.Line);
            float top = two ? (h - subH - gap - rowH) / 2f : (h - subH) / 2f;
            Ui.Label(c, "NextSub", step.Sub, right - infoW, top, infoW, subH, 13, _t.Sub, TextAnchor.MiddleRight);
            if (!two) return;
            float y = top + subH + gap;
            if (step.Injury)
            {
                Pill(c, "InjuryChip", step.Line, right, y, rowH, 14, _t.BadBg, _t.BadText);
                return;
            }
            float lineRight = right;
            int todo = NextGames.TodoCount(_shell.Player);
            if (todo > 0) lineRight -= Pill(c, "TodoChip", $"추천 {todo}건", right, y + 1f, 24f, 13, _t.MeRow, _t.Text) + 8f;
            Ui.Label(c, "NextOpp", step.Line, lineRight - infoW, y, infoW, rowH, 17, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // 오른쪽 끝을 맞춘 둥근 칩. 폭을 돌려준다
        private static float Pill(Transform c, string name, string text, float right, float y, float h, int size, Color fill, Color color)
        {
            float w = Kit.TextWidth(text, size, FontStyle.Bold) + 20f;
            Image chip = Ui.Rect(c, name, right - w, y, w, h, fill, Mathf.RoundToInt(h / 2f));
            Ui.Label(chip.transform, "Text", text, 0f, 0f, w, h, size, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            return w;
        }

        // 금색 주 버튼 (시안: 금색 바탕 · 갈색 글자 · 아래 5px 짙은 금색 그림자). 팀과 상관없는 고정 색 (FixedPalette)
        internal static Button GoldButton(Transform parent, string name, string label, float x, float y, float w, Theme t, UnityAction onClick)
        {
            Button b = Ui.Button(parent, name, label, x, y, w, GoldH, FixedPalette.Gold, FixedPalette.OnGold, Kit.ButtonRadius, onClick, fontSize: 20);
            Kit.Drop(b.targetGraphic, FixedPalette.GoldShadow, 5f);
            return b;
        }

        // ── 능력치 알림창: 방금 치른 경기에서 능력치가 1이라도 올랐으면 한 번 띄운다 (부상 알림 다음) ──

        private GameResult _growthSeen;

        private void Growth(GameResult r)
        {
            if (!JustPlayed || ReferenceEquals(_growthSeen, r)) return;
            GrowthNotice.Changes ch = GrowthNotice.Of(_shell.Player);
            if (ch == null) return;
            NextStep step = Next();
            GrowthNotice.Draw(_content, _t, ch, step.Label, step.Home,
                () => SeeGrowth(r, step.Act),
                () => SeeGrowth(r, () => _shell.Navigate(_shell.HomePage)),
                () => SeeGrowth(r, _shell.Rebuild));
        }

        public void SeeGrowth(GameResult r, UnityAction then)
        {
            _growthSeen = r;
            then();
        }
    }
}
