using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 만들기 3/3 드래프트 결과 (확정 시안 D04-03): 짙은 머리 띠(단계 · 제목), 가운데 결과 칸은 지명 팀 색.
    // 왼쪽 큰 지명 순위, 오른쪽 팀 마크 · 팀 이름 · 내 선수, 숫자 칸 3개, "이제 할 일" 세 단계, 내 선수 홈으로
    public sealed partial class PlayerCreateScreen
    {
        private const float RvX = 260f, RvY = 296f, RvW = 1400f, RvH = 640f, RvLeftW = 360f, RvHeadH = 176f;

        private void Reveal()
        {
            PlayerCareerSession s = Session;
            Team team = s.Team;
            RevealHeader();
            Theme tt = ThemeSettings.ForTeam(team.Identity);
            Image card = Ui.Rect(_content, "Pick", RvX, RvY, RvW, RvH, tt.Dark, 18);
            Ui.Border(card, tt.Me, 4f);
            Kit.Drop(card, tt.ShadowColor, 8f);
            Transform c = card.transform;
            PickColumn(c, s, tt);
            TeamColumn(c, s, team, tt);
            if (NeedsNewJersey) JerseyPicker.Draw(_content, s, tt, _pickedJersey, PickNewJersey, ConfirmNewJersey, "{n}번으로 입단");
        }

        // 머리 띠: 단계 알약(앞 두 단계는 ✓) + 큰 제목, 오른쪽 아래 설명
        private void RevealHeader()
        {
            Ui.Rect(_content, "RevealHead", 0f, 0f, Ui.Reference.x, RvHeadH, _t.Side);
            Ui.Rect(_content, "RevealHeadEdge", 0f, RvHeadH, Ui.Reference.x, 8f, _t.Accent);
            Ui.Label(_content, "Step", "육성 모드 · 새 커리어", 56f, 22f, 200f, 36f, 15, _t.SideText, TextAnchor.MiddleLeft);
            string[] names = { "선수 만들기", "시작 스킬", "드래프트" };
            float x = 56f + Kit.TextWidth("육성 모드 · 새 커리어", 15) + 16f;
            for (int i = 0; i < names.Length; i++)
            {
                bool now = i == names.Length - 1;
                float w = Kit.TextWidth(names[i], 15, FontStyle.Bold) + 54f;
                Image pill = Ui.Rect(_content, $"StepPill {i}", x, 22f, w, 36f, now ? _t.Me : _t.SideActive, 18);
                Ui.Circle(pill.transform, "Dot", 5f, 5f, 26f, now ? _t.Side : _t.SideGood, now ? "3" : "✓", 15, now ? _t.Me : _t.Side);
                Ui.Label(pill.transform, "Name", names[i], 38f, 0f, w - 42f, 36f, 15, now ? _t.MeOn : _t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
                x += w;
                if (now) break;
                Ui.Rect(_content, $"StepLink {i}", x + 8f, 39f, 28f, 2f, _t.SideActive);
                x += 44f;
            }
            Ui.Label(_content, "Title", "드래프트 결과", 56f, 72f, 1000f, 76f, 56, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(_content, "Lede", "지명 순번과 소속 팀은 추첨으로 정해집니다", 1920f - 56f - 600f, 112f, 600f, 30f, 18, _t.SideText, TextAnchor.MiddleRight);
        }

        // 왼쪽 짙은 칸: "n라운드 지명", 큰 순위 숫자
        private void PickColumn(Transform c, PlayerCareerSession s, Theme tt)
        {
            Color dark = Color.Lerp(tt.Dark, Color.black, 0.35f);
            Transform l = Ui.Rect(c, "PickColumn", 0f, 0f, RvLeftW, RvH, dark, 18).transform;
            Ui.Rect(l, "PickColumnSquare", RvLeftW - 18f, 0f, 18f, RvH, dark);
            string round = $"{s.Data.Round}라운드 지명";
            float rw = Kit.TextWidth(round, 20, FontStyle.Bold) + 16f;
            Kit.Tag(l, "Round", round, (RvLeftW - rw) / 2f, 150f, tt.Me, tt.MeOn, 20, 38f);
            Ui.Label(l, "PickNumber", s.Data.PickNumber.ToString(), 0f, 196f, RvLeftW, 210f, 200, tt.Me, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            Ui.Label(l, "PickUnit", "순위", 0f, 404f, RvLeftW, 64f, 48, tt.Me, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(l, "PickLine", $"{s.Data.PickNumber}순위 · {s.Team.Identity.KoreanName}", 20f, 478f, RvLeftW - 40f, 26f, 17, tt.SideText, TextAnchor.MiddleCenter);
        }

        // 오른쪽: 팀 · 내 선수, 숫자 칸 3개, 이제 할 일, 내 선수 홈으로
        private void TeamColumn(Transform c, PlayerCareerSession s, Team team, Theme tt)
        {
            Player me = s.Me;
            float x = RvLeftW + 44f, w = RvW - x - 44f;
            Kit.Mark(c, "TeamBadge", team.Identity, x, 30f, 168f);
            float tx = x + 168f + 28f;
            Ui.Label(c, "TeamHead", "소속 팀", tx, 44f, w - 196f, 24f, 18, tt.SideText);
            Text name = Ui.Label(c, "TeamName", team.Identity.KoreanName, tx, 70f, w - 196f, 76f, 60, tt.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(c, "Me", $"{me.KoreanName} · {PlayerLabels.PositionName(me.Primary)} · <color=#{PlayerUi.Hex(tt.Me)}>#{s.Jersey}</color>", tx, 150f, w - 196f, 34f, 24,
                tt.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);

            TacticCardId style = s.Season.TeamStyle(team.Id);
            string styleRatings = PlayerLabels.Ratings(TrainingPlan.StyleRatingsFor(style));
            int rank = team.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList().FindIndex(p => p.Id == me.Id) + 1;
            float unit = (w - 24f) / 3.6f, ty = 230f;
            RevealTile(c, "Ovr", x, ty, unit, "종합", me.DisplayOvr.ToString(), null, tt);
            RevealTile(c, "Style", x + unit + 12f, ty, unit * 1.4f, "팀 기조", PlayerLabels.StyleName(style), styleRatings, tt);
            RevealTile(c, "Rank", x + unit * 2.4f + 24f, ty, unit * 1.2f, "팀 내 종합 순위",
                $"{rank}위 <size=28><color=#{PlayerUi.Hex(tt.SideText)}>/ {team.Roster.Count}명</color></size>", null, tt);

            NextSteps(c, x, 374f, w, styleRatings, tt);
            Kit.Primary(c, "ToHome", "내 선수 홈으로  ▶", RvW - 44f - 420f, RvH - 30f - 76f, 420f, 76f, tt, Finish, 26);
        }

        private static void RevealTile(Transform c, string name, float x, float y, float w, string head, string value, string foot, Theme tt)
        {
            Transform box = Ui.Rect(c, name, x, y, w, 120f, tt.DarkCell, 14).transform;
            Ui.Label(box, "Head", head, 18f, 12f, w - 36f, 20f, 15, tt.SideText);
            bool words = foot != null;
            Text v = Ui.Label(box, "Value", value, 18f, words ? 36f : 32f, w - 36f, words ? 40f : 76f, words ? 30 : 64, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold,
                words ? null : Ui.Num);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (words) Ui.Label(box, "Foot", foot, 18f, 80f, w - 36f, 24f, 16, tt.SideAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // "이제 할 일" 세 단계 (기존 안내 문구: 훈련은 매일, 다음 경기 진행, 팀 기조 능력치는 경기에 뛸 때)
        private static void NextSteps(Transform c, float x, float y, float w, string styleRatings, Theme tt)
        {
            Ui.Label(c, "NextHead", "이제 할 일", x, y, w, 26f, 18, tt.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            (string title, string sub)[] steps =
            {
                ("내 선수 홈에서 훈련 3칸을 고르세요", "고른 훈련은 매일 쌓입니다 · 홈의 '훈련 바꾸기'"),
                ("다음 경기 진행을 누르세요", "코트에 들어가면 경기 화면으로 바뀝니다"),
                ("경기에 뛰면 팀 기조 능력치도 오릅니다", styleRatings),
            };
            float sw = (w - 20f) / steps.Length;
            for (int i = 0; i < steps.Length; i++)
            {
                // 칸 폭이 좁아 제목이 두 줄이 될 수 있다: 제목 두 줄 자리 + 설명 두 줄 자리
                Transform box = Ui.Rect(c, $"NextStep {i}", x + i * (sw + 10f), y + 34f, sw, 104f, tt.DarkCell, 12).transform;
                Ui.Circle(box, "No", 14f, 35f, 34f, tt.Me, (i + 1).ToString(), 20, tt.MeOn);
                Ui.Label(box, "Title", steps[i].title, 58f, 10f, sw - 70f, 44f, 15, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
                Ui.Label(box, "Sub", steps[i].sub, 58f, 58f, sw - 70f, 38f, 12, tt.SideText, TextAnchor.UpperLeft);
            }
        }
    }
}
