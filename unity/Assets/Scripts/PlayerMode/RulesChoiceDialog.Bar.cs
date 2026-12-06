using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 규칙 변경 선택 창의 시즌 막대 (시안 bar): 이번 시즌 막대(360) + 다음 시즌 칸(80, 늘 새 규칙).
    // 회색 = 옛 규칙, 흰색 = 새 규칙. 지금 위치(치른 경기 / 전체 경기)에 금색 눈금 + "지금 · 50경기".
    // 플레이인 · 플레이오프 중이면 정규 시즌을 다 치른 것으로 그리고 "정규 시즌 끝 · 플레이오프 중" (시안에 없음, 요청 세션 결정)
    public static partial class RulesChoiceDialog
    {
        internal const float BarW = 360f, NextW = 80f, BarH = 30f;
        internal static readonly Color OldColor = Theme.Hex("#6B6F78");
        internal static readonly Color NewColor = Color.white;
        private const int BarRadius = 6;

        // 이번 시즌 어디까지 왔나
        internal readonly struct SeasonSpot
        {
            private SeasonSpot(int played, int total, bool regularDone, string doneLabel)
            {
                Played = played;
                Total = total;
                RegularDone = regularDone;
                DoneLabel = doneLabel;
            }

            public int Played { get; }        // 소속 팀이 치른 정규 시즌 경기
            public int Total { get; }         // 팀당 정규 시즌 경기
            public bool RegularDone { get; }  // 정규 시즌이 끝났다 (플레이인 · 플레이오프 중이거나 시즌 끝)
            public string DoneLabel { get; }
            public int Rest => Total - Played;

            public static SeasonSpot Of(PlayerCareerSession p)
            {
                int total = Mathf.Max(1, p.Season.Options.GamesPerTeam);
                SeasonPhase phase = p.Season.Phase;
                bool done = phase == SeasonPhase.Playoffs || phase == SeasonPhase.Completed;
                int played = done ? total : Mathf.Clamp(p.MyTeamGamesPlayed, 0, total);
                return new SeasonSpot(played, total, done, phase == SeasonPhase.Completed ? "시즌 끝" : "정규 시즌 끝 · 플레이오프 중");
            }
        }

        // 줄마다 막대: 다음 시즌부터 = 전체 회색 / 지금부터 = 앞 회색 + 뒤 흰색 / 처음부터 = 전체 흰색 + 위에 "✕ 사라진다"
        private static void Bar(Transform r, PlayerCareerSession p, SeasonSpot spot, Pick key, float x, float y)
        {
            RectTransform bar = Ui.Box(r, "SeasonBar", x, y, BarW + 8f + NextW, BarH);
            float cut = Mathf.Round(BarW * spot.Played / spot.Total);
            switch (key)
            {
                case Pick.Next:
                    Segment(bar, "Old", 0f, BarW, false, $"시즌 {p.Year} 끝까지 옛 규칙", true);
                    break;
                case Pick.Now:
                    Segment(bar, "New", 0f, BarW, true, "", true);
                    if (cut > 0f) Segment(bar, "Old", 0f, cut, false, spot.RegularDone ? $"옛 규칙 · 정규 시즌 {spot.Total}경기" : $"옛 규칙 · {spot.Played}경기", cut >= BarW);
                    if (cut < BarW) Label(bar, "NewText", $"새 규칙 · {spot.Rest}경기", cut, BarW - cut, true);
                    break;
                default:
                    Segment(bar, "New", 0f, BarW, true, "새 규칙으로 1경기부터 다시", true);
                    string lost = spot.RegularDone ? $"✕ 지금까지의 {spot.Total}경기와 플레이오프는 사라집니다" : $"✕ 지금까지의 {spot.Played}경기는 사라집니다";
                    Text lostLabel = Ui.Label(bar, "Lost", lost, 0f, -22f, BarW, 18f, 13, Down, TextAnchor.MiddleLeft, FontStyle.Bold);
                    lostLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                    break;
            }
            Segment(bar, "NextSeason", BarW + 8f, NextW, true, $"시즌 {p.Year + 1}", true);

            float tick = Mathf.Clamp(cut - 1f, 0f, BarW - 2f);
            Ui.Rect(bar, "Tick", tick, BarH, 2f, 10f, FixedPalette.Gold).raycastTarget = false;
            if (spot.RegularDone)
                Ui.Label(bar, "NowText", spot.DoneLabel, BarW - 220f, BarH + 12f, 220f, 16f, 12, FixedPalette.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            else
                Ui.Label(bar, "NowText", $"지금 · {spot.Played}경기", Mathf.Max(0f, cut - 45f), BarH + 12f, 90f, 16f, 12, FixedPalette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 막대 한 조각 (왼쪽 모서리는 늘 둥글게). roundRight가 false면 오른쪽 끝을 각지게 덮는다 (뒤 조각과 붙는 자리)
        private static void Segment(Transform bar, string name, float x, float w, bool isNew, string text, bool roundRight)
        {
            Color fill = isNew ? NewColor : OldColor;
            Ui.Rect(bar, name, x, 0f, w, BarH, fill, BarRadius).raycastTarget = false;
            if (!roundRight && w > BarRadius * 2f) Ui.Rect(bar, name + " Square", x + w - BarRadius, 0f, BarRadius, BarH, fill).raycastTarget = false;
            if (text.Length > 0) Label(bar, name + " Text", text, x, w, isNew);
        }

        // 조각 안 가운데 글 (13 굵게). 들어가지 않으면 쓰지 않는다
        private static void Label(Transform bar, string name, string text, float x, float w, bool onNew)
        {
            if (Kit.TextWidth(text, 13, FontStyle.Bold) > w - 8f) return;
            Ui.Label(bar, name, text, x, 0f, w, BarH, 13, onNew ? FixedPalette.Ink : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
