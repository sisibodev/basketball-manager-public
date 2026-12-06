using System;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;

namespace Basketball.Unity.Editor
{
    // 작업 84 감독 교체 소식 촬영 (-player CoachFired | CoachAdapted | CoachNews | CoachCard):
    // 패러디 리그 8경기 뒤 내 팀(감독 교체 또는 기조만 변경)과 다른 두 팀의 이번 시즌 기록을 넣고 찍는다.
    // 기록 값은 촬영용 예시다 (새 감독 = 지금 감독, 떠난 감독 = 다른 팀 선수 이름, 지난 기조 = 투맨 게임)
    public static partial class PlayerModeShots
    {
        private static bool CaptureCoach(HomeBootstrap bootstrap, string kind)
        {
            if (!kind.StartsWith("coach", StringComparison.Ordinal)) return false;
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
            if (kind == "coachnews")
            {
                while (p.Season.Day < p.Season.TradeDeadlineDay - 6 || p.Season.News.Count == 0)
                {
                    if (p.AtWinterCamp) p.RunWinterCamp();
                    else p.SimulateDay();
                }
                p.SeeNews();
            }
            else
            {
                for (int i = 0; i < 8; i++) p.PlayNextGame();
            }

            int n = p.League.Teams.Count;
            AddShotChange(p, p.TeamId, kind == "coachadapted" ? CoachChangeKind.Adapted : CoachChangeKind.Fired);
            AddShotChange(p, (p.TeamId + 5) % n, CoachChangeKind.Fired);
            AddShotChange(p, (p.TeamId + 9) % n, CoachChangeKind.Adapted);
            if (kind == "coachnews" || kind == "coachcard") p.SeeCoachChange();

            bootstrap.ShowPlayerCreate(ShotPack, 1);
            bootstrap.StartPlayerCareer(p);
            bootstrap.View.Navigate(kind == "coachnews" ? Page.LeagueNews : Page.PlayerHome);
            return true;
        }

        private static void AddShotChange(PlayerCareerSession p, int teamId, CoachChangeKind kind)
        {
            TacticCardId now = p.Season.TeamStyle(teamId);
            Coach coach = p.League.CoachOf(teamId);
            Player former = p.League.Teams[(teamId + 3) % p.League.Teams.Count].Roster.OrderBy(x => x.Id).First();
            p.League.CoachChanges.Add(new CoachChange
            {
                SeasonNumber = p.League.SeasonNumber, TeamId = teamId, Kind = kind,
                OldCoach = kind == CoachChangeKind.Fired ? former.Name : coach.Name, NewCoach = coach.Name, OldTenure = 2,
                OldStyle = now == TacticCardId.TwoManGame ? TacticCardId.TempoDown : TacticCardId.TwoManGame, NewStyle = now,
                Reason = kind == CoachChangeKind.Fired ? CoachFireReason.WinNowMissedPlayoffs : CoachFireReason.None,
            });
        }
    }
}
