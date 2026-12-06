using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UImage = UnityEngine.UI.Image;

namespace Basketball.Unity.Results
{
    // 올스타 결과 (인계 문서 allstar-ui-handover 3장 · 시안 P60Summary): 육성 모드 경기 요약을 그대로 쓰고 바뀌는 것만.
    // 바탕은 고정 먹색 · 흰 칸 위 줄은 금색, 머리띠는 동부 파랑 / 서부 빨강 + 가운데 "동부 승"/"서부 승" 칩, 순위 · 다음 경기 없이 금색 "내 선수 홈으로".
    // 지난 결과 보기(Shell.ShowPastResult)로 열려 Player.LastResult · 최근 경기 · 시즌 기록은 건드리지 않는다
    public sealed partial class ResultPage
    {
        public const string AllStarFootLine = "올스타 MVP는 커리어 기록에 남습니다 · 겨울 휴식이 끝나면 정규 시즌이 이어집니다";
        private const string AllStarHomeLabel = "내 선수 홈으로";

        private bool _allStar;   // 지금 그리는 결과가 올스타전인가 (육성 모드만)

        // 이 화면만 쓰는 테마: 바탕 먹색, 흰 칸 위 줄 금색 (전역 테마는 그대로)
        public static Theme AllStarTheme(Theme baseline)
        {
            Theme t = baseline.Copy();
            t.Bg = AllStarStyle.Ink;
            t.Edge = AllStarStyle.Gold;
            t.BgText = Color.white;
            t.BgSub = new Color(1f, 1f, 1f, 0.75f);
            return t;
        }

        private void BeginAllStar()
        {
            _t = AllStarTheme(_t);
            Ui.Rect(_content, "AllStarBackground", 0f, 0f, Ui.Reference.x, Ui.Reference.y, AllStarStyle.Ink);
        }

        // 머리띠: 양쪽 "동부 올스타" · "서부 올스타" + 아랫줄 "올스타전 · 개최 OO", 가운데 이긴 컨퍼런스 칩 + "올스타전 종료"
        private void AllStarBand(GameResult r)
        {
            // 왼쪽 = 내 선수 쪽 (관전이면 동부)
            TeamBox left = r.Box(_ours), right = r.Box(1 - _ours);
            bool leftWon = left.Points > right.Points;
            string sub = AllStarSubline(_shell.Player, r);
            UImage band = ScoreBand.Draw(_content, PX, PTop, PW, AllStarSide(left, sub), AllStarSide(right, sub), "", "올스타전 종료", _t, bandMinW: SummaryBandW);
            ScoreColor(band.transform, "LeftScore", leftWon);
            ScoreColor(band.transform, "RightScore", !leftWon);
            WinnerBadge(band.transform, (leftWon ? left : right).Team.Identity.Conference, PW / 2f, 14f);
        }

        internal static ScoreBand.Side AllStarSide(TeamBox box, string sub) => new ScoreBand.Side
        {
            Team = box.Team.Identity, Name = AllStarStyle.Name(box.Team.Identity.Conference), Record = sub, Score = box.Points.ToString(),
        };

        // 판정 칩: 내 선수 쪽 승패가 아니라 이긴 컨퍼런스 ("동부 승"), 그 컨퍼런스 색 채움 + 흰 글자
        internal static void WinnerBadge(Transform parent, Conference winner, float centerX, float y)
        {
            const int size = 20;
            const float h = 32f, padX = 18f;
            string text = WinnerText(winner);
            float w = Kit.TextWidth(text, size, FontStyle.Bold) + padX * 2f;
            UImage chip = Ui.Rect(parent, "OutcomeBox", centerX - w / 2f, y, w, h, AllStarStyle.Of(winner), 8);
            Ui.Label(chip.transform, "Outcome", text, 0f, 0f, w, h, size, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        public static string WinnerText(Conference winner) => winner == Conference.East ? "동부 승" : "서부 승";

        // 머리띠 아랫줄 "올스타전 · 개최 마이애미 히트" (개최 팀을 모르면 "올스타전")
        internal static string AllStarSubline(PlayerCareerSession p, GameResult r)
        {
            string host = HostName(p, r);
            return host == null ? "올스타전" : $"올스타전 · 개최 {host}";
        }

        // 그 올스타전이 열린 시즌의 개최 팀: 남겨 둔 올스타전 기록("시즌 N · 올스타전")에서 시즌을 찾고, 없으면 이번 시즌
        public static string HostName(PlayerCareerSession p, GameResult r)
        {
            if (p == null || r == null) return null;
            string id = KeptGames.IdOf(r);
            KeptGame kept = p.Data.AllStarGames.FirstOrDefault(g => g.Id == id);
            int season = kept == null ? 0 : CareerEvaluation.ParseAward(kept.When).season;
            int hostId = AllStarGame.HostTeamId(p.League, p.Seed, season > 0 ? season : p.Year);
            return p.League.Teams.FirstOrDefault(t => t.Id == hostId)?.Identity.KoreanName;
        }

        // 쿼터 표 · 점수 차 칸의 짧은 팀 이름 (올스타전은 "동부" / "서부", 그 밖에는 약자)
        private string ShortName(TeamBox box) => _allStar ? box.Team.Identity.CityKo : box.Team.Identity.Abbr;

        // 올스타 MVP의 소속 팀 (FA면 null)
        private TeamIdentity ClubOf(int playerId) => _shell.Player.League.TeamOf(playerId)?.Identity;

        // 내 활약 칸 제목 옆: "동부 올스타 · 선발로 출전" / "… 후보로 출전"
        private string AllStarMineSub(PlayerLine mine)
        {
            Conference c = _sum.Result.Box(_sum.MySide).Team.Identity.Conference;
            return $"{AllStarStyle.Name(c)} · {(mine.Started ? "선발" : "후보")}로 출전";
        }

        // 내 활약 칸에 기록이 없을 때의 한 줄
        private string DnpLine(PlayerLine mine)
        {
            if (_allStar && mine == null) return "내 선수는 이번 올스타전에 없었습니다";
            return mine == null ? "오늘 명단에 없었습니다 (부상 등)" : "오늘은 출전하지 못했습니다";
        }

        // 아래 줄 오른쪽: 안내 한 줄 + 금색 "내 선수 홈으로" (지난 결과 보기를 닫고 홈으로)
        private void AllStarFoot(Transform c, float w, float h)
        {
            float gy = (h - GoldH) / 2f - 2f, x = w - 16f - GoldW;
            GoldButton(c, "Home", AllStarHomeLabel, x, gy, GoldW, _t, GoHome);
            const float infoW = 760f;
            Ui.Label(c, "AllStarNote", AllStarFootLine, x - 14f - infoW, 0f, infoW, h, 14, _t.Sub, TextAnchor.MiddleRight);
        }

        private void GoHome()
        {
            _shell.LeaveResult();   // 지난 결과 보기 표시를 지운다
            if (_shell.Current != _shell.HomePage) _shell.Navigate(_shell.HomePage);
        }
    }
}
