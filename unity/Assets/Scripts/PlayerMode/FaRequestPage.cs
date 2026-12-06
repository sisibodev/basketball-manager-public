using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Trades;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 감독 면담 · FA 영입 요청 (규칙 판 37, 확정 시안 페이즈 57 A안 · 인계 문서 fa-request-ui-handover-2026-11-17).
    // 면담 · 선수 지명 · 조건 요청 · 확정 뒤 네 화면이 같은 틀: 왼쪽 메뉴 없는 전체 화면, 위 먹색 머리 판, 왼쪽 감독 칸(고정) + 안내 칸,
    // 오른쪽 본문 + 아래 줄만 바뀐다. 면담을 마치면 Shell.PlayerFinishFaMeeting으로 오프시즌을 이어 간다
    public sealed partial class FaRequestPage : IPage
    {
        private enum Step { Talk, Pick, Cond, Done }

        private const float X = 40f, HeadY = 24f, HeadW = 1840f, HeadH = 100f;
        private const float SideW = 500f, CoachY = 150f, CoachH = 452f, GuideY = 628f, GuideH = 320f;
        private const float BodyX = 560f, BodyY = 150f, BodyW = 1320f, BodyH = 798f, FootY = 966f, FootH = 84f;
        private static readonly Color Mint = Theme.Hex("#6FD6AE");   // 짙은 칸 위 가산점 글자

        private Shell _shell;
        private Theme _t;
        private Step _step = Step.Talk;
        private int _year = -1;
        private FaRequest _request;   // 확정 뒤 화면에 보일 요청 (면담을 마칠 때 전한다)

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            if (p == null)
            {
                Ui.Label(content, "Empty", "육성 모드에서만 열리는 화면입니다.", X, 140f, 900f, 30f, 20, _t.Sub);
                return;
            }
            if (_year != p.Year) Reset(p.Year);
            if (p.Team == null || !p.CanFinishSeason)
            {
                Ui.Label(content, "Empty", "지금은 감독 면담을 할 수 없습니다.", X, 140f, 900f, 30f, 20, _t.Sub);
                return;
            }
            Header(content, p);
            CoachCard(content, p);
            TeamCard(content, p);   // 2026-11-19 사용자: 우리 팀 상황(부족한 포지션)을 보며 고른다 (안내는 칸 아래 한 줄로)
            Transform body = Ui.Card(content, "Body", BodyX, BodyY, BodyW, BodyH, _t).transform;
            Transform foot = Ui.Card(content, "Foot", BodyX, FootY, BodyW, FootH, _t).transform;
            switch (_step)
            {
                case Step.Pick: PickBody(body, foot, p); break;
                case Step.Cond: CondBody(body, foot, p); break;
                case Step.Done: DoneBody(body, foot, p); break;
                default: TalkBody(body, foot, p); break;
            }
        }

        private void Reset(int year)
        {
            _year = year;
            _step = Step.Talk;
            _request = null;
            _pickId = -1;
            _pickPos = null;
            _condPos = null;
            _condType = -1;
            _condRating = null;
        }

        // 화면 이동 (테스트 · 버튼)
        public void ShowTalk() => Go(Step.Talk);
        public void ShowPick() => Go(Step.Pick);
        public void ShowCond() => Go(Step.Cond);
        public bool IsDone => _step == Step.Done;
        public string StepName => _step.ToString();

        private void Go(Step step)
        {
            UiSound.MarkSelect();
            _step = step;
            _shell?.Rebuild();
        }

        // 면담을 마친다 (확정한 요청이 있으면 전하고, 없으면 요청 없이)
        public void FinishMeeting() => _shell.PlayerFinishFaMeeting(_step == Step.Done ? _request : null);

        public void FinishWithoutRequest() => _shell.PlayerFinishFaMeeting(null);

        private static string Title(Step step) => step switch
        {
            Step.Pick => "감독 면담 · 선수 지명",
            Step.Cond => "감독 면담 · 조건 요청",
            _ => "감독 면담 · FA 영입 요청",
        };

        // 머리 판: 먹색 + 금색 아래 띠, 작은 글 · 제목, 오른쪽 팀 마크 · 이름 · 전적
        private void Header(Transform content, PlayerCareerSession p)
        {
            Ui.Rect(content, "HeadEdge", X, HeadY, HeadW, HeadH, FixedPalette.Gold, 18);
            Transform h = Ui.Rect(content, "Head", X, HeadY, HeadW, HeadH - 6f, FixedPalette.Ink, 18).transform;
            Ui.Label(h, "Lead", $"시즌 {p.Year} 종료 · 오프시즌 시작 전 · 당신은 팀의 중심입니다", 32f, 12f, 1100f, 22f, 15, FixedPalette.Disabled, TextAnchor.MiddleLeft);
            Ui.Label(h, "Title", Title(_step), 32f, 34f, 1100f, 54f, 44, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);

            Team team = p.Team;
            var rec = p.Season.Standings.Of(team.Id);
            int rank = p.Season.Standings.Ranked(team.Identity.Conference).ToList().FindIndex(r => r.TeamId == team.Id) + 1;
            string sub = $"{rec.Wins}승 {rec.Losses}패 · {Labels.ConferenceName(team.Identity.Conference)} {rank}위";
            const float infoW = 420f;
            float ix = HeadW - 32f - infoW;
            Kit.Mark(h, "Mark", team.Identity, ix, (HeadH - 6f - 48f) / 2f, 48f);
            Ui.Label(h, "Team", team.Identity.KoreanName, ix + 60f, 16f, infoW - 60f, 32f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(h, "Record", sub, ix + 60f, 48f, infoW - 60f, 26f, 16, FixedPalette.Disabled, TextAnchor.MiddleLeft);
        }

        // 감독 칸 (네 화면 내내 그대로): 감독 · 팀 방향, 말풍선, 중심 점수와 근거
        private void CoachCard(Transform content, PlayerCareerSession p)
        {
            Transform c = Ui.Rect(content, "Coach", X, CoachY, SideW, CoachH, FixedPalette.Ink, 18).transform;
            const float pad = 24f;
            Image face = Ui.Rect(c, "Face", pad, pad, 64f, 64f, FixedPalette.InkCell2, 32);
            Ui.Label(face.transform, "Text", "감독", 0f, 0f, 64f, 64f, 16, FixedPalette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            string coach = p.Season.League.CoachOf(p.TeamId)?.KoreanName;
            Ui.Label(c, "Name", string.IsNullOrEmpty(coach) ? "감독" : $"{coach} 감독", pad + 80f, pad - 2f, SideW - pad * 2f - 80f, 38f, 30, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            TeamDirection direction = p.League.DirectionOf(p.TeamId) ?? TeamDirection.Balanced;
            Ui.Label(c, "DirLabel", "팀 방향", pad + 80f, pad + 38f, 64f, 26f, 15, FixedPalette.Disabled, TextAnchor.MiddleLeft);
            AllStarStyle.GoldTag(c, "Direction", DirectionName(direction), pad + 80f + 64f, pad + 39f, 14, 24f);

            string say = _step == Step.Done
                ? "알겠습니다. 구단에 그대로 전하겠습니다. 다만 약속은 드릴 수 없습니다 — 결과는 FA 시장에서 확인하시죠."
                : "올 시즌 우리 팀의 중심은 당신이었습니다. FA 시장이 열리기 전에, 함께 뛰고 싶은 선수가 있으면 말씀해 주세요.";
            Transform bubble = Ui.Rect(c, "Bubble", pad, 112f, SideW - pad * 2f, 124f, Color.white, 14).transform;
            Ui.Label(bubble, "Say", say, 18f, 14f, SideW - pad * 2f - 36f, 100f, 18, FixedPalette.Text, TextAnchor.UpperLeft);

            CoreCell(c, p, direction, pad, 252f, SideW - pad * 2f, CoachH - 252f - pad);
        }

        private static string DirectionName(TeamDirection d) => d == TeamDirection.WinNow ? "윈나우" : d == TeamDirection.Rebuild ? "리빌딩" : "균형";

        // 중심 점수 칸: 큰 숫자 · 근거 한 줄 · 방향 규칙 · 다음 순위 둘
        private void CoreCell(Transform parent, PlayerCareerSession p, TeamDirection direction, float x, float y, float w, float h)
        {
            Transform c = Ui.Rect(parent, "Core", x, y, w, h, FixedPalette.InkCell, 12).transform;
            List<(Player player, int scoreTenths)> ranking = p.CoreRanking();
            int myIndex = ranking.FindIndex(r => r.player.Id == p.MyId);
            int score = myIndex >= 0 ? ranking[myIndex].scoreTenths : 0;
            Ui.Label(c, "Label", $"중심 점수 · 팀 {myIndex + 1}위", 18f, 14f, w - 160f, 22f, 15, FixedPalette.Disabled, TextAnchor.MiddleLeft);
            Ui.Label(c, "Score", (score / 10f).ToString("0.0"), w - 18f - 150f, 6f, 150f, 52f, 44, FixedPalette.Gold, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Reason", ReasonLine(p, p.Me, direction), 18f, 58f, w - 36f, 28f, 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Rule", RuleLine(direction), 18f, 92f, w - 36f, 22f, 14, FixedPalette.Disabled, TextAnchor.MiddleLeft);
            var others = new List<string>();
            for (int i = 0; i < ranking.Count && others.Count < 2; i++)
            {
                if (ranking[i].player.Id != p.MyId) others.Add($"{i + 1}위 {ranking[i].player.KoreanName} {ranking[i].scoreTenths / 10f:0.0}");
            }
            Ui.Label(c, "Others", string.Join(" · ", others), 18f, 116f, w - 36f, 22f, 14, FixedPalette.Disabled, TextAnchor.MiddleLeft);
        }

        // "종합 82 + 이 팀 5시즌 +6.0" (리빌딩은 "종합 82")
        public static string ReasonLine(PlayerCareerSession p, Player me, TeamDirection direction)
        {
            if (me == null) return "";
            if (direction == TeamDirection.Rebuild) return $"종합 {me.DisplayOvr}";
            int bonus = FaRequests.TenureBonusTenths(p.League, p.TeamId, me);
            int seasons = FaRequests.SeasonsWith(p.League, me.Id);
            return $"종합 {me.DisplayOvr} + 이 팀 {seasons}시즌 <color=#{ColorUtility.ToHtmlStringRGB(Mint)}>+{bonus / 10f:0.0}</color>";
        }

        public static string RuleLine(TeamDirection direction) => direction switch
        {
            TeamDirection.WinNow => "윈나우 팀은 함께한 시즌마다 +1.5 (최대 +6)",
            TeamDirection.Rebuild => "리빌딩 팀은 종합만 봅니다",
            _ => "균형 팀은 함께한 시즌마다 +1.0 (최대 +4)",
        };

        // 왼쪽 아래 안내 칸
        private void GuideCard(Transform content)
        {
            Transform c = Ui.Card(content, "Guide", X, GuideY, SideW, GuideH, _t).transform;
            Ui.Label(c, "Head", "요청은 보장이 아닙니다", 24f, 20f, SideW - 48f, 30f, 20, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] lines =
            {
                "구단은 FA 라운드마다 요청한 선수를 먼저 살핍니다",
                "샐러리 캡과 예외 조항 안에서만 움직입니다",
                "놓치면 같은 포지션 · 같은 유형의 비슷한 선수를 찾습니다",
                "면담은 오프시즌마다 한 번입니다",
            };
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 70f + i * 58f;
                Ui.Rect(c, $"Dot {i}", 24f, y + 9f, 8f, 8f, FixedPalette.Gold, 4);
                Ui.Label(c, $"Line {i}", lines[i], 44f, y, SideW - 68f, 50f, 16, _t.Sub, TextAnchor.UpperLeft);
            }
        }

        // 아래 줄 왼쪽 한 줄 요약 (오른쪽 버튼 폭을 뺀 자리)
        private void FootText(Transform foot, string text, float buttonsW) =>
            Ui.Label(foot, "Summary", text, 28f, 0f, BodyW - 28f - buttonsW - 24f, FootH, 17, _t.Text, TextAnchor.MiddleLeft);
    }
}
