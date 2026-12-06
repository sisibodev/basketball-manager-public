using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 감독 면담 본문: ① 면담 진입 (선택 카드 셋, 시안 P65TalkA) · ④ 확정 뒤 (P65Done)
    public sealed partial class FaRequestPage
    {
        private const float ChoiceW = 404f, ChoiceH = 640f, ChoiceGap = 20f;

        private void TalkBody(Transform body, Transform foot, PlayerCareerSession p)
        {
            Ui.Label(body, "Ask", "무엇을 요청하시겠습니까?", 34f, 26f, BodyW - 68f, 32f, 24, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(body, "AskSub", "하나만 전할 수 있습니다. 정한 뒤에도 면담을 마치기 전까지는 바꿀 수 있습니다.", 34f, 60f, BodyW - 68f, 24f, 16, _t.Sub, TextAnchor.MiddleLeft);
            int expected = p.ExpectedFreeAgents().Count;
            float x0 = (BodyW - ChoiceW * 3f - ChoiceGap * 2f) / 2f, y = 110f;
            Choice(body, "ChoicePick", "선수 지명", "FA가 되는 선수 가운데 한 명을 콕 집어 요청합니다.",
                $"함께 뛰고 싶은 선수가 이미 정해져 있을 때\nFA 예정 선수 {expected}명", "선수 고르기 ▶", true, x0, y, ShowPick);
            Choice(body, "ChoiceCond", "조건 요청", "이름 대신 포지션과 유형, 또는 능력치를 정해 요청합니다.",
                "자리나 역할만 채우면 될 때\n예: 3점 좋은 PG · 패스 좋은 센터", "조건 정하기 ▶", true, x0 + ChoiceW + ChoiceGap, y, ShowCond);
            Choice(body, "ChoiceNone", "요청 안 함", "이번 오프시즌은 구단에 맡깁니다.",
                "요청하지 않아도 불이익은 없습니다", "요청 없이 마치기", false, x0 + (ChoiceW + ChoiceGap) * 2f, y, FinishWithoutRequest);
            FootText(foot, "면담을 마치면 오프시즌이 시작됩니다. 결과는 FA 시장 화면의 \"우리 팀\" 칸에 나옵니다.", 0f);
        }

        // 선택 카드: 제목 · 설명 · "이럴 때" 칸 · 아래 버튼 (gold = 금색 주 버튼, 아니면 테두리 버튼)
        private void Choice(Transform body, string name, string title, string desc, string when, string button, bool gold, float x, float y, UnityAction onClick)
        {
            Image card = Ui.Rect(body, name, x, y, ChoiceW, ChoiceH, Color.white, 16);
            Ui.Border(card, FixedPalette.SoftLine, 2f);
            Transform c = card.transform;
            const float pad = 28f;
            float w = ChoiceW - pad * 2f;
            Ui.Label(c, "Title", title, pad, 30f, w, 42f, 32, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Desc", desc, pad, 86f, w, 80f, 17, FixedPalette.SubText, TextAnchor.UpperLeft);
            Transform box = Ui.Rect(c, "When", pad, 190f, w, 150f, FixedPalette.Soft, 12).transform;
            Ui.Label(box, "Head", "이럴 때", 18f, 14f, w - 36f, 22f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "Text", when, 18f, 44f, w - 36f, 96f, 16, FixedPalette.Text, TextAnchor.UpperLeft);
            const float bw = 348f, bh = 64f;
            float bx = (ChoiceW - bw) / 2f, by = ChoiceH - 28f - bh;
            if (gold) FixedButtons.Gold(c, "Go", button, bx, by, bw, bh, onClick, 20);
            else FixedButtons.Outline(c, "Go", button, bx, by, bw, bh, onClick, Color.white, FixedPalette.Text, FixedPalette.Text, 2f, 20);
        }

        // 확정 뒤: 꼬리표 + "요청을 전달했습니다", 금색 테두리 칸(선수 또는 조건), 놓쳤을 때 · 결과 안내
        private void DoneBody(Transform body, Transform foot, PlayerCareerSession p)
        {
            FaRequest r = _request;
            if (r == null)
            {
                TalkBody(body, foot, p);
                return;
            }
            bool pick = r.Kind == FaRequestKind.Player;
            Kit.Tag(body, "Kind", pick ? "선수 지명" : "조건 요청", 40f, 34f, FixedPalette.Ink, FixedPalette.Gold, 15, 28f);
            Ui.Label(body, "Title", "요청을 전달했습니다", 40f, 72f, BodyW - 80f, 52f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            Image box = Ui.Rect(body, "Target", 40f, 150f, BodyW - 80f, 180f, FixedPalette.PickedRow, 16);
            Ui.Border(box, FixedPalette.Gold, 3f);
            Transform c = box.transform;
            List<Player> pool = p.ExpectedFreeAgents();
            Player similar;
            string fallback;
            if (pick)
            {
                Player target = p.League.FindPlayer(r.TargetId);
                Team club = target == null ? null : p.League.TeamOf(target.Id);
                float tx = 32f;
                if (club != null)
                {
                    Kit.Mark(c, "Mark", club.Identity, 32f, 42f, 96f);
                    tx = 32f + 96f + 28f;
                }
                Ui.Label(c, "Name", target?.KoreanName ?? "-", tx, 38f, 800f, 50f, 40, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (target != null)
                {
                    string info = $"{target.Primary} · {target.Age}세 · {TypeName(target)} · 지금 팀 {club?.Identity.CityKo ?? "FA"} · 예상 {Labels.Money(p.ExpectedAsking(target))} / 년";
                    Ui.Label(c, "Info", info, tx, 96f, 900f, 28f, 18, FixedPalette.SubText, TextAnchor.MiddleLeft);
                    OvrBlock(c, target.DisplayOvr, BodyW - 80f);
                }
                similar = target == null ? null : FaRequests.Similar(pool, target).FirstOrDefault();
                fallback = similar == null
                    ? "<b>이 선수를 놓치면</b> 같은 포지션 · 같은 유형의 선수로 넘어갑니다 — 지금은 비슷한 FA 예정 선수가 없습니다."
                    : $"<b>이 선수를 놓치면</b> 같은 포지션 · 같은 유형의 선수로 넘어갑니다 — 지금은 <b>{similar.KoreanName}</b>({similar.Primary} · {TypeName(similar)} · 종합 {similar.DisplayOvr})이 가장 가깝습니다.";
            }
            else
            {
                List<Player> matches = FaRequests.Matching(pool, r);
                Ui.Label(c, "Name", ConditionName(r), 32f, 38f, 900f, 50f, 40, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "Info", $"맞는 FA 예정 선수 {matches.Count}명 · 구단은 이 가운데 예산에 맞는 선수를 차례로 살핍니다", 32f, 96f, 1000f, 28f, 18, FixedPalette.SubText, TextAnchor.MiddleLeft);
                if (matches.Count > 0) OvrBlock(c, matches[0].DisplayOvr, BodyW - 80f);
                fallback = "<b>맞는 선수를 놓치면</b> 다음으로 맞는 선수를 살핍니다. 아무도 오지 않으면 요청은 실패로 남습니다.";
            }

            Ui.Label(body, "Fallback", fallback, 40f, 360f, BodyW - 80f, 56f, 18, _t.Text, TextAnchor.UpperLeft);
            Ui.Label(body, "Where", "<b>결과</b>는 FA 시장 화면의 \"우리 팀\" 칸에서 확인합니다.", 40f, 424f, BodyW - 80f, 30f, 18, _t.Text, TextAnchor.UpperLeft);
            Ui.Label(body, "Note", pick ? "조건 요청으로 바꾸면 이 지명은 지워집니다. 마지막에 확정한 한 가지만 전달됩니다."
                : "선수 지명으로 바꾸면 이 조건은 지워집니다. 마지막에 확정한 한 가지만 전달됩니다.", 40f, 470f, BodyW - 80f, 24f, 15, _t.Sub, TextAnchor.UpperLeft);

            if (p.FaBoostOn) BoostBlock(body, p, r, 520f);   // 판 39: 내 연봉 양보 · 우승 도전 할인

            const float changeW = 180f, finishW = 220f, bh = 56f;
            float by = (FootH - bh) / 2f;
            FixedButtons.Outline(foot, "Change", "요청 바꾸기", BodyW - 20f - finishW - 12f - changeW, by, changeW, bh, ShowTalk, Color.white, FixedPalette.Text, FixedPalette.Text, 2f, 18);
            FixedButtons.Gold(foot, "Finish", "면담 마치기 ▶", BodyW - 20f - finishW, by, finishW, bh, FinishMeeting, 19);
            FootText(foot, "면담을 마치면 오프시즌이 시작되고, 그 뒤로는 요청을 바꿀 수 없습니다.", changeW + finishW + 32f);
        }

        // 판 39 (2026-11-19 사용자): 영입을 위해 다음 시즌 내 연봉을 양보하면 팀 연봉이 내려가 쓸 수 있는 돈이 는다 (영입 실패면 돌려받는다).
        // 윈나우 팀 + 내 선수 리그 상위 10명이면 30세 이상 요청 선수는 우승을 노려 요구 연봉의 65%까지 받는다
        private void BoostBlock(Transform body, PlayerCareerSession p, FaRequest r, float y)
        {
            float w = BodyW - 80f;
            Transform box = Ui.Rect(body, "Boost", 40f, y, w, 150f, FixedPalette.Soft, 14).transform;
            Ui.Label(box, "Head", "영입을 위해 내 연봉 양보", 20f, 12f, 400f, 26f, 19, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "Sub", "다음 시즌 내 연봉을 깎아 구단이 쓸 돈을 늘립니다 · 영입에 실패하면 돌려받습니다", 20f, 40f, w - 40f, 20f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft);
            if (p.SalaryCutAmount(FaRequests.SalaryCuts[FaRequests.SalaryCuts.Count - 1]) <= 0)
            {
                Ui.Label(box, "NoCut", "지금 연봉이 최저 연봉이라 양보할 수 없습니다", 20f, 76f, w - 40f, 30f, 16, FixedPalette.SubText, TextAnchor.MiddleLeft);
                return;
            }
            for (int i = 0; i < FaRequests.SalaryCuts.Count; i++)
            {
                int pct = FaRequests.SalaryCuts[i];
                string label = pct == 0 ? "양보 안 함" : $"{pct}% · {Labels.Money(p.SalaryCutAmount(pct))}";
                Pill(box, $"Cut {pct}", label, 20f + i * 190f, 70f, 180f, r.SalaryCutPct == pct, () => PickCut(pct));
            }
            long before = p.FaBudgetWith(0), after = p.FaBudgetWith(r.SalaryCutPct);
            string money = r.SalaryCutPct == 0 ? $"구단이 쓸 수 있는 돈 {Labels.Money(before)} · {p.FaBudgetHowWith(0)}"
                : $"구단이 쓸 수 있는 돈 {Labels.Money(before)} → <b>{Labels.Money(after)}</b> · {p.FaBudgetHowWith(r.SalaryCutPct)}";
            Ui.Label(box, "Money", money, 20f, 116f, w - 40f, 24f, 15, FixedPalette.Text, TextAnchor.MiddleLeft);
            if (p.RingChase)
                Ui.Label(body, "RingChase", $"<b>우승 도전 할인</b> · 우리 팀은 우승 후보이고 당신은 리그 정상급입니다 — {FaRequests.RingChaseAge}세 이상 선수는 요구 연봉의 {FaRequests.RingChasePct}%까지 받아들입니다",
                    40f, y + 162f, w, 24f, 15, _t.Text, TextAnchor.MiddleLeft);
        }

        public void PickCut(int pct)
        {
            if (_request == null || !FaRequests.SalaryCuts.Contains(pct)) return;
            UiSound.MarkSelect();
            _request.SalaryCutPct = pct;
            _shell?.Rebuild();
        }

        // 오른쪽 큰 종합
        private static void OvrBlock(Transform c, int ovr, float w)
        {
            Ui.Label(c, "OvrHead", "종합", w - 32f - 140f, 28f, 140f, 22f, 15, FixedPalette.SubText, TextAnchor.MiddleRight);
            Ui.Label(c, "Ovr", ovr.ToString(), w - 32f - 140f, 50f, 140f, 90f, 72, FixedPalette.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        public static string TypeName(Player p) => FaRequests.ArchetypeNames[FaRequests.ArchetypeOf(p)];

        // "SF · 슈터" / "포지션 상관없음 · 3점 상위"
        public static string ConditionName(FaRequest r)
        {
            string pos = r.Position.HasValue ? r.Position.Value.ToString() : "포지션 상관없음";
            string what = r.Rating is RatingId rating ? $"{Labels.Rating(rating)} 상위" : r.Archetype >= 0 ? FaRequests.ArchetypeNames[r.Archetype] : "-";
            return $"{pos} · {what}";
        }
    }
}
