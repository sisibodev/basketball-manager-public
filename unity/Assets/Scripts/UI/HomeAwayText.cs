using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 규칙 판 35 홈·원정 강세 · 통증 표시 (확정 시안 "페이즈 53", homeaway-pain-ui-handover-2026-11-16.md).
    // 순위표 · 내 선수 홈 · 경기 소개 · 선수 명단 · 부상 소식이 같은 말과 색을 쓴다
    public static class HomeAwayText
    {
        public const string Minus = "−";

        // 어두운 바탕 위 +3% · −3% (흰 바탕 위는 FixedPalette.Good · Bad)
        public static readonly Color UpOnDark = Theme.Hex("#6FD6AE");
        public static readonly Color DownOnDark = Theme.Hex("#FF9A8F");
        public static readonly Color EffectTagFill = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.78f);   // 팀 띠 위 꼬리표 바탕 rgba(14,15,18,.78)

        // 통증: 주황 (결장 부상의 빨강 · 고른 줄의 금색과 구분)
        public static readonly Color Pain = Theme.Hex("#A85A00");          // 흰 바탕 글자
        public static readonly Color PainOnDark = Theme.Hex("#F2A24A");    // 어두운 바탕 글자 · 홈 띠 바탕
        public static readonly Color PainBandText = Theme.Hex("#2A1A05");  // 홈 주황 띠 위 글자

        public static int ConditionPct => HomeAwayForm.ConditionBp / 100;   // 3
        public static int PainPct => PlayingHurt.PenaltyBp / 100;            // 5

        // 그 팀이 이번 경기(atHome)에서 받는 컨디션 변화 (%): +3 / −3 / 0
        public static int DeltaPct(HomeAwayStrength s, bool atHome) => HomeAwayForm.ConditionDeltaBp(s, atHome) / 100;

        // "홈 강세" · "원정 강세" (유리) / "원정 약세" · "홈 약세" (불리). 효과가 없으면 null
        public static string EffectName(HomeAwayStrength s, bool atHome)
        {
            int d = DeltaPct(s, atHome);
            if (d == 0) return null;
            return $"{(atHome ? "홈" : "원정")} {(d > 0 ? "강세" : "약세")}";
        }

        // "+3%" / "−3%"
        public static string Signed(int pct) => pct > 0 ? $"+{pct}%" : $"{Minus}{-pct}%";

        // 다음 경기 카드 꼬리표: "강세 +3%" / "약세 −3%" (효과가 없으면 null)
        public static string ShortTag(HomeAwayStrength s, bool atHome)
        {
            int d = DeltaPct(s, atHome);
            return d == 0 ? null : $"{(d > 0 ? "강세" : "약세")} {Signed(d)}";
        }

        // 경기 소개 칩: "홈 강세 · 컨디션 +3%" / "원정 약세 · 컨디션 −3%" (효과가 없으면 null)
        public static string IntroChip(HomeAwayStrength s, bool atHome)
        {
            string name = EffectName(s, atHome);
            return name == null ? null : $"{name} · 컨디션 {Signed(DeltaPct(s, atHome))}";
        }

        // 승률 3자리: ".850" (1이면 "1.000")
        public static string Pct(int permille) => permille >= 1000 ? "1.000" : $".{Mathf.Max(0, permille):000}";

        // 순위표 홈 · 원정 칸 (B안): 강한 쪽 "▲ 17-3"(굵게, 초록 ▲), 약한 쪽 "▼ 13-8"(빨강 ▼). 강세가 아니면 "17-3"
        public static string RecordCell(TeamRecord r, HomeAwayStrength s, bool home)
        {
            string rec = home ? $"{r.HomeWins}-{r.HomeLosses}" : $"{r.AwayWins}-{r.AwayLosses}";
            if (s == HomeAwayStrength.None) return rec;
            bool strong = (s == HomeAwayStrength.Home) == home;
            return strong
                ? $"<size=11><color={Html(FixedPalette.Good)}>▲</color></size> <b>{rec}</b>"
                : $"<size=11><color={Html(FixedPalette.Bad)}>▼</color></size> {rec}";
        }

        // 순위표 아래 안내 줄에 덧붙이는 말
        public const string Legend = "강세 = 21번째 경기부터, 홈 승률이 원정보다 .250 이상 높으면 홈 강세, 원정 승률이 홈 이상이면 원정 강세. ▲ 그곳에서 컨디션 +3% · ▼ 그곳에서 −3%.";

        // 홈 · 원정 전적으로 강세를 잰다 (이미 반영된 오늘 경기를 뺀 전적처럼 TeamRecord가 없는 곳). 기준은 시뮬과 같은 HomeAwayForm.Of
        public static HomeAwayStrength Of(int homeWins, int homeLosses, int awayWins, int awayLosses) =>
            HomeAwayForm.Of(homeWins, homeLosses, awayWins, awayLosses);

        // 선수 명단 상태 칸 (B안): "통증 2경기"(주황 굵게) + 작은 회색 "· 뛴다"
        public static string PainState(int games, Color sub) => $"<color={Html(Pain)}><b>통증 {games}경기</b></color> <size=12><color={Html(sub)}>· 뛴다</color></size>";

        // 종합 칸 (B안): 낮아진 값(주황 굵게) + 작은 회색 원래 값에 취소선. right면 칸 오른쪽 끝에 맞춘다
        public static void PainOvr(Transform parent, string name, int lowered, int original, float x, float y, float w, float h, int size, Color sub, bool right = true)
        {
            int small = Mathf.Max(11, size - 3);
            string orig = original.ToString(), low = lowered.ToString();
            float ow = Kit.TextWidth(orig, small), lw = Kit.TextWidth(low, size, FontStyle.Bold), gap = 4f;
            float total = lw + gap + ow;
            float lx = right ? x + w - total : x;
            Text l = Ui.Label(parent, name, low, lx, y, lw + 2f, h, size, Pain, TextAnchor.MiddleLeft, FontStyle.Bold);
            l.horizontalOverflow = HorizontalWrapMode.Overflow;
            float ox = lx + lw + gap;
            Text o = Ui.Label(parent, name + " Was", orig, ox, y, ow + 2f, h, small, sub, TextAnchor.MiddleLeft);
            o.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Rect(parent, name + " Strike", ox - 1f, y + h / 2f + 1f, ow + 2f, 1f, sub).raycastTarget = false;   // UGUI Text는 취소선이 없어 선을 긋는다
        }

        private static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
