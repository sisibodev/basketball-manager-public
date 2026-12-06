using System;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 경기 후 부상 알림 (디자인 InjuryNotice): 경기 요약 위에 몇 쿼터 몇 분에 다쳤는지, 부상 정도, 결장 경기 수를 띄운다
    public static class InjuryNotice
    {
        private const float W = 1000f, H = 480f, HeadH = 150f;
        private const int QuarterDs = 7200, OvertimeDs = 3000, Quarters = 4;

        // 결장 경기 수로 정한 부상 정도 (시뮬의 부상 구간 1~3 / 4~10 / 11~30 / 31~)
        public static string Severity(int gamesOut, bool seasonOut = false) =>
            seasonOut ? "시즌 아웃" : gamesOut <= 3 ? "가벼운 부상" : gamesOut <= 10 ? "부상" : gamesOut <= 30 ? "중상" : "장기 부상";

        private static string Note(int gamesOut, bool seasonOut) =>
            seasonOut ? "남은 정규 시즌 경기보다 오래 쉬어 이번 시즌에는 복귀가 어렵습니다. 훈련 3칸 경험치는 그대로 쌓입니다."
            : gamesOut <= 3 ? "며칠 쉬면 돌아옵니다. 그동안 내 경기는 진행 막대로 지나갑니다."
            : gamesOut <= 10 ? "몇 주 쉽니다. 결장한 경기에서는 팀 기조 경험치를 받지 못하지만 훈련 3칸 경험치는 매일 쌓입니다."
            : gamesOut <= 30 ? "한 달 넘게 빠집니다. 훈련 3칸 경험치는 그대로 쌓이고, 겨울 훈련 캠프와 겹치면 캠프 훈련도 받습니다."
            : "오랫동안 뛰지 못합니다. 플레이오프에 맞춰 돌아올 수도 있습니다.";

        // 경기 시작부터 지난 시간 → "4쿼터 3:12" (그 쿼터 남은 시간)
        public static string When(int timeDs)
        {
            int period = 1, start = 0;
            while (timeDs >= start + Length(period))
            {
                start += Length(period);
                period++;
            }
            int left = Length(period) - (timeDs - start);
            return $"{ReplayTimeline.PeriodLabel(period)} {left / 600}:{left / 10 % 60:00}";
        }

        private static int Length(int period) => period <= Quarters ? QuarterDs : OvertimeDs;

        // 확정 시안 D04-17: 빨간 머리 띠(! · 언제 · 이름 부상 · 결장 n경기), 숫자 칸 3개, 설명, 경기 요약 보기 · 내 선수 홈으로
        public static void Draw(Transform parent, Theme t, string name, InjuryReport report, Action summary, Action home, bool seasonOut = false)
        {
            RectTransform body = Kit.Dialog(parent, "InjuryShade", W, H, "", t, HeadH);
            Transform window = body.parent;
            window.name = "InjuryDialog";
            Transform head = window.Find("Head");
            Color red = t.BadText, soft = new Color(1f, 1f, 1f, 0.8f);
            head.GetComponent<Image>().color = red;
            head.Find("HeadSquare").GetComponent<Image>().color = red;
            Ui.Circle(head, "Mark", 40f, (HeadH - 84f) / 2f, 84f, Color.white, "!", 56, red);
            Ui.Label(head, "When", $"경기 중 부상 · {When(report.TimeDs)}", 150f, 34f, 520f, 24f, 17, soft);
            Ui.Label(head, "Title", $"{name} 부상", 150f, 60f, 560f, 56f, 42, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(head, "OutHead", "결장", W - 340f, 22f, 300f, 22f, 17, soft, TextAnchor.UpperRight);
            Ui.Label(head, "Out", $"{report.GamesOut}<size=34>경기</size>", W - 440f, 40f, 400f, 100f, 96, Color.white, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);

            const float pad = 40f;
            float tw = (W - pad * 2f - 2 * 14f) / 3f;
            (string head, string value, Color color)[] tiles =
            {
                ("부상 정도", Severity(report.GamesOut, seasonOut), red),
                ("복귀 예정", seasonOut ? "다음 시즌" : $"소속 팀 {report.GamesOut}경기 뒤", t.Text),
                ("결장 중 훈련", "훈련 경험치 그대로", t.Text),
            };
            for (int i = 0; i < tiles.Length; i++)
            {
                Transform tile = Ui.Rect(body, $"Tile {i}", pad + i * (tw + 14f), 28f, tw, 96f, t.Panel2, 14).transform;
                Ui.Label(tile, "Head", tiles[i].head, 20f, 14f, tw - 40f, 22f, 16, t.Sub);
                Ui.Label(tile, "Value", tiles[i].value, 20f, 42f, tw - 40f, 40f, 26, tiles[i].color, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Label(body, "Note", Note(report.GamesOut, seasonOut), pad, 146f, W - pad * 2f, 60f, 18, t.Sub);
            float by = H - HeadH - 34f - 64f, homeW = 250f, sumW = 230f;
            Kit.Primary(body, "InjuryHome", "내 선수 홈으로", W - pad - homeW, by, homeW, 64f, t, () => home(), 21);
            Ui.Button(body, "InjurySummary", "경기 요약 보기", W - pad - homeW - 12f - sumW, by, sumW, 64f, t.Panel, t.Text, Kit.ButtonRadius, () => summary(), t.Dark, 21);
        }
    }
}
