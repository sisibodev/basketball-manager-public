using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // FA 시장 "우리 팀" 칸 맨 위 "내 영입 요청" (규칙 판 37, 시안 P65FaResult · P65FaStates).
    // 계약은 시장이 열릴 때 다 정해지고 소식만 하루씩 공개하므로, 요청한 선수(또는 대신 온 선수)의 소식이 공개되는 날 전에는 "요청 중"
    public sealed partial class FreeAgencyDaysPage
    {
        private const float RequestBlockH = 112f;
        private const string Faded = "#8E9097";

        private static bool HasRequest(PlayerCareerSession p) => p.Data.LastFaOutcome != null && p.Data.LastFaRequest != null;

        // 그 선수의 계약 소식이 공개되는 날 (0부터, 소식이 없으면 -1)
        private static int DayOf(List<LeagueNewsItem>[] plan, int playerId)
        {
            for (int d = 0; d < plan.Length; d++)
            {
                if (plan[d].Any(n => n.ToTeam.Any(x => x.Id == playerId))) return d;
            }
            return -1;
        }

        // 결과를 보여도 되나: 데려온 선수와 요청한 선수의 소식이 오늘까지 다 공개됐다
        public bool RequestRevealed(PlayerCareerSession p, List<LeagueNewsItem>[] plan)
        {
            FaRequestOutcome o = p.Data.LastFaOutcome;
            if (o == null) return false;
            int day = Mathf.Max(o.SignedId >= 0 ? DayOf(plan, o.SignedId) : -1, o.TargetId >= 0 ? DayOf(plan, o.TargetId) : -1);
            return day < _day;
        }

        private void RequestBlock(Transform parent, PlayerCareerSession p, List<LeagueNewsItem>[] plan, float x, float y, float w)
        {
            FaRequest r = p.Data.LastFaRequest;
            FaRequestOutcome o = p.Data.LastFaOutcome;
            Transform c = Ui.Rect(parent, "Request", x, y, w, RequestBlockH, FixedPalette.InkCell, 12).transform;
            const float padX = 16f, padY = 14f;
            float iw = w - padX * 2f;
            string kind = r.Kind == FaRequestKind.Player ? "선수 지명" : $"조건 요청 ({FaRequestPage.ConditionName(r)})";
            Ui.Label(c, "Kind", $"내 영입 요청 · {kind}", padX, padY, iw - 150f, 22f, 14, FixedPalette.Disabled, TextAnchor.MiddleLeft);

            var d = Describe(p, r, o, RequestRevealed(p, plan));
            if (RequestRevealed(p, plan) && o.SalaryCut > 0)   // 판 39: 연봉 양보
                d.note += o.CutReturned ? $" 양보한 연봉 {Labels.Money(o.SalaryCut)}은 돌려받았습니다." : $" 다음 시즌 내 연봉 {Labels.Money(o.SalaryCut)}을 양보했습니다.";
            float tw = Kit.TextWidth(d.tag, 14, FontStyle.Bold) + 20f;
            UnityEngine.UI.Image tagBox = Ui.Rect(c, "StateTag", w - padX - tw, padY - 1f, tw, 24f, d.fill, 6);
            if (d.ring) Ui.Border(tagBox, FixedPalette.Gold, 1.5f);
            Ui.Label(tagBox.transform, "Text", d.tag, 0f, 0f, tw, 24f, 14, d.text, TextAnchor.MiddleCenter, FontStyle.Bold);

            // 이름 줄은 한 줄: "놓친 선수 → 데려온 선수"처럼 길면 글자를 줄인다 (색 태그는 폭에서 뺀다)
            float nameW = iw - 170f;
            string plain = System.Text.RegularExpressions.Regex.Replace(d.name, "<[^>]+>", "");
            Ui.Label(c, "Name", d.name, padX, padY + 26f, nameW, 30f, Kit.FitSize(plain, 22, 13, nameW, FontStyle.Bold), Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(c, "Right", d.right, w - padX - 170f, padY + 26f, 170f, 30f, 15, FixedPalette.Disabled, TextAnchor.MiddleRight);
            Ui.Label(c, "Note", d.note, padX, padY + 58f, iw, 36f, 14, FixedPalette.Disabled, TextAnchor.UpperLeft);
        }

        private static string NameOf(PlayerCareerSession p, int id) => id < 0 ? "-" : p.League.FindPlayer(id)?.KoreanName ?? "-";

        private static string Profile(PlayerCareerSession p, int id)
        {
            Player pl = id < 0 ? null : p.League.FindPlayer(id);
            return pl == null ? "" : $"{pl.Primary} · {FaRequestPage.TypeName(pl)} · 종합 {pl.DisplayOvr}";
        }

        // 상태별 꼬리표 · 둘째 줄 · 셋째 줄 (시안 P65FaStates 표)
        public static (string tag, Color fill, Color text, bool ring, string name, string right, string note) Describe(PlayerCareerSession p, FaRequest r, FaRequestOutcome o, bool revealed)
        {
            bool pick = r.Kind == FaRequestKind.Player;
            string target = o.TargetId >= 0 ? NameOf(p, o.TargetId) : FaRequestPage.ConditionName(r);
            if (!revealed)
            {
                return ("요청 중", FixedPalette.Ink, FixedPalette.Gold, true, target, Profile(p, o.TargetId), "아직 이 선수의 소식이 공개되지 않았습니다.");
            }
            string rival = o.RivalTeamId >= 0 ? NewsText.City(p.League, o.RivalTeamId) : null;
            switch (o.State)
            {
                case FaRequestState.Success:
                    return ("요청 성공", FixedPalette.Good, Color.white, false, $"{NameOf(p, o.SignedId)} 영입", $"{o.SignedYears}년 · 첫해 {Labels.Money(o.SignedFirstYear)}",
                        pick ? "요청한 선수가 우리 팀에 왔습니다." : "조건에 맞는 선수가 우리 팀에 왔습니다.");
                case FaRequestState.Similar:
                    string lost = rival == null ? $"{target} 선수를 놓쳤습니다." : $"{target} 선수는 {rival} 팀과 계약했습니다.";
                    return ("비슷한 선수 영입", FixedPalette.Gold, FixedPalette.OnGold, false, $"<color={Faded}>{target}</color> → {NameOf(p, o.SignedId)}", Profile(p, o.SignedId),
                        $"{lost} 같은 포지션 · 같은 유형의 선수를 대신 데려왔습니다.");
                case FaRequestState.Budget:
                    string offer = rival == null ? $"구단이 쓸 수 있는 돈 {Labels.Money(o.Budget)}으로는 모자랐습니다."
                        : $"{rival} 팀이 첫해 {Labels.Money(o.RivalFirstYear)}을 제시했습니다 — 구단이 쓸 수 있는 돈은 {Labels.Money(o.Budget)}이었습니다.";
                    return ("요청 실패", FixedPalette.Bad, Color.white, false, target, "예산 부족", $"{offer} 비슷한 선수도 예산에 맞지 않았습니다.");
                default:
                    string chose = o.TargetId < 0 ? "조건에 맞는 FA 선수가 없었습니다."
                        : rival == null ? $"{target} 선수와 계약하지 못했습니다. 비슷한 선수도 오지 않았습니다."
                        : $"{target} 선수는 {rival} 팀을 골랐습니다. 비슷한 선수도 다른 팀과 계약했습니다.";
                    return ("요청 실패", FixedPalette.Bad, Color.white, false, target, "다른 팀 선택", chose);
            }
        }

        // 소식 카드 꼬리표: 우리 팀이 데려온 요청 선수 "내가 요청한 선수", 다른 팀으로 간 요청 선수 "내가 요청했던 선수"
        public static string RequestTag(PlayerCareerSession p, LeagueNewsItem n)
        {
            if (!HasRequest(p) || n.ToTeam.Count == 0) return null;
            FaRequestOutcome o = p.Data.LastFaOutcome;
            int id = n.ToTeam[0].Id;
            if (n.TeamId == p.TeamId && (id == o.SignedId || id == o.TargetId)) return "내가 요청한 선수";
            if (id == o.TargetId) return "내가 요청했던 선수";
            return null;
        }
    }
}
