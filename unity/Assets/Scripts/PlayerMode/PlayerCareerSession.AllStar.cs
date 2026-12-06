using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // NBA 올스타전 (2026-11-16 사용자: 동부 vs 서부 한 경기 · 내 선수가 못 뽑혀도 언제든 관전).
    // 시즌이 휴식기 가운데 날에 뽑아 두면(Season.AllStars) 내 선수 홈에 발표를 띄우고, 경기는 처음 볼 때 한 번 치러 세이브에 남긴다
    // (그 뒤 능력치가 바뀌어도 같은 경기를 다시 본다). 순위 · 시즌 기록 · 내 커리어 하이에는 넣지 않는다
    public sealed partial class PlayerCareerSession
    {
        public const string AllStarLabel = "올스타", AllStarMvpLabel = "올스타 MVP";

        public string AllStarKey => $"{Year}-allstar";

        // 아직 안 본 이번 시즌 올스타 발표 (없으면 null)
        public AllStarSelection PendingAllStars => Season.AllStars != null && !Data.SeenAlerts.Contains(AllStarKey) ? Season.AllStars : null;

        // 이번 시즌 올스타 (뽑기 전이면 null) · 내 선수가 뽑혔나
        public AllStarSelection AllStars => Season.AllStars;
        public bool MadeAllStar => Season.AllStars?.Contains(MyId) == true;

        // 올해 개최 팀: 커리어 시드로 섞은 팀 순서를 해마다 차례로 (한 바퀴 안에서는 겹치지 않는다)
        public int AllStarHostId => AllStarGame.HostTeamId(League, Seed, Year);

        // 위치 기록(trace)이 있는 이번 올스타전 결과. 보관본(GameArchive)에는 위치 기록이 없어 그대로 열면
        // 이벤트만으로 움직임을 흉내 내는 옛 재생이 된다 (순간이동 · 플레이 글자 없음, 2026-11-16 플레이 테스트)
        private GameResult _allStarLive;

        // 이번 시즌 올스타전 결과: 남겨 둔 것이 있으면 그 경기, 없으면 지금 한 번 치러 남긴다 (올스타를 아직 안 뽑았으면 null).
        // 남겨 둔 경기는 다시 시뮬해 보관본과 똑같으면 위치 기록이 있는 그 결과로 돌려준다 (선수 능력치가 그새 바뀌었으면 보관본)
        public GameResult AllStarResult()
        {
            if (Season.AllStars == null) return null;
            string when = AllStarWhen(Year);
            KeptGame kept = Data.AllStarGames.FirstOrDefault(g => g.When == when);
            if (kept == null)
            {
                _allStarLive = AllStarGame.Play(Season, Season.AllStars);
                Data.AllStarGames.Add(Describe(_allStarLive, when));
                return _allStarLive;
            }
            if (_allStarLive != null && KeptGames.IdOf(_allStarLive) == kept.Id) return _allStarLive;
            GameResult again = AllStarGame.Play(Season, Season.AllStars);
            if (KeptGames.IdOf(again) != kept.Id) return KeptGames.Open(kept);
            _allStarLive = again;
            return again;
        }

        // 이번 시즌 올스타 MVP (경기를 아직 안 치렀으면 치른다)
        public int AllStarMvpId()
        {
            GameResult r = AllStarResult();
            return r == null ? -1 : GameSummary.Build(r, MyId).Mvp?.Player.Id ?? -1;
        }

        // 발표를 봤다: 다시 띄우지 않고, 내 선수가 뽑혔으면 "시즌 N 올스타", 올스타 MVP면 "시즌 N 올스타 MVP"를 커리어 수상에 남긴다
        public void SeeAllStars()
        {
            if (Season.AllStars == null || Data.SeenAlerts.Contains(AllStarKey)) return;
            Data.SeenAlerts.Add(AllStarKey);
            if (!MadeAllStar) return;
            Data.Awards.Add($"시즌 {Year} {AllStarLabel}");
            if (AllStarMvpId() == MyId) Data.Awards.Add($"시즌 {Year} {AllStarMvpLabel}");
        }

        private static string AllStarWhen(int year) => $"시즌 {year} · 올스타전";

        private KeptGame Describe(GameResult r, string when)
        {
            GameSummary sum = GameSummary.Build(r, MyId);
            PlayerLine me = sum.MyLine;
            return new KeptGame
            {
                Id = KeptGames.IdOf(r),
                When = when,
                Stage = "올스타전",
                Match = $"{r.Home.Team.Identity.KoreanName} vs {r.Away.Team.Identity.KoreanName}",
                Score = $"{r.HomeScore} : {r.AwayScore}",
                Won = sum.MySide >= 0 && sum.WinnerSide == sum.MySide,
                Line = me == null || !me.Played ? "뛰지 않은 경기" : $"{me.Points}점 · {me.Reb}리바운드 · {me.Ast}어시스트",
                Game = GameArchive.Capture(r),
            };
        }
    }
}
