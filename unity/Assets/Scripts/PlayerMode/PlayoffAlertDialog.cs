using System;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 플레이오프 알림 (확정 시안 D04-20): 시작, 라운드 진출(컨퍼런스 준결승·결승, 파이널), 탈락, 우승. 내 선수 홈 위에 한 번씩 띄운다
    public static class PlayoffAlertDialog
    {
        private const float W = 1140f, H = 570f, BannerH = 230f, Pad = 44f;

        // 확정 시안 D04-20: 짙은 머리 띠(영문 작은 글 · 큰 제목 · 상대, 아래 강조색 줄), 단계 칸, 설명, 대진표 보기 · 확인
        public static void Draw(Transform parent, PlayerCareerSession p, PlayoffAlert alert, Theme t, Action confirm, Action bracket)
        {
            PlayoffBracket b = p.Season.Playoffs;
            Image shade = Ui.Rect(parent, "PlayoffShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0.13f, 0.11f, 0.09f, 0.62f));
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Transform d = Ui.Card(parent, "PlayoffDialog", (Ui.Reference.x - W) / 2f, (Ui.Reference.y - H) / 2f, W, H, t).transform;

            (string eyebrow, string title, string sub, string body, string go) = Texts(p, b, alert);
            bool out_ = alert.Kind == PlayoffAlertKind.Eliminated || alert.Kind == PlayoffAlertKind.PlayInOut;
            Color banner = out_ ? t.DarkCell : t.Dark;
            Transform top = Ui.Rect(d, "Banner", 0f, 0f, W, BannerH, banner, Kit.CardRadius).transform;
            Ui.Rect(top, "BannerSquare", 0f, BannerH - Kit.CardRadius, W, Kit.CardRadius, banner);
            Ui.Rect(d, "BannerEdge", 0f, BannerH, W, 8f, t.Accent);
            Ui.Label(top, "Eyebrow", eyebrow, Pad, 36f, W - Pad * 2f, 30f, 24, t.Me, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(top, "Title", title, Pad, 70f, W - Pad * 2f, 90f, 68, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(top, "Sub", sub, Pad, 168f, W - Pad * 2f, 30f, 21, t.SideText, TextAnchor.MiddleLeft);

            Steps(d, p, b, alert, t, out_);
            Ui.Label(d, "Body", body, Pad, BannerH + 150f, W - Pad * 2f, 60f, 19, t.Sub);
            float by = H - 36f - 68f, goW = Mathf.Max(220f, Kit.TextWidth(go, 23, FontStyle.Bold) + 80f);
            Kit.Primary(d, "PlayoffConfirm", go, W - Pad - goW, by, goW, 68f, t, () => confirm(), 23);
            Ui.Button(d, "PlayoffBracket", "대진표 보기", W - Pad - goW - 12f - 220f, by, 220f, 68f, t.Panel, t.Text, Kit.ButtonRadius, () => bracket(), t.Line2, 21);
        }

        // 단계 줄: 플레이인을 거치는 팀은 맨 앞에 "플레이인". 지금 단계는 강조색, 지난 단계는 좋음, 탈락한 단계는 나쁨
        private static void Steps(Transform d, PlayerCareerSession p, PlayoffBracket b, PlayoffAlert alert, Theme t, bool out_)
        {
            bool playIn = p.Season.PlayIn != null && p.Season.PlayIn.SeedOf(p.TeamId) > 0;
            int offset = playIn ? 1 : 0, rounds = TotalRounds(b), steps = rounds + offset;
            int current = alert.Kind == PlayoffAlertKind.PlayInWon ? offset : alert.Round + offset;
            bool going = alert.Kind != PlayoffAlertKind.Champion && !out_;
            float sw = (W - Pad * 2f - (steps - 1) * 10f) / steps;
            for (int r = 0; r < steps; r++)
            {
                bool passed = r < current || alert.Kind == PlayoffAlertKind.Champion;
                bool now = r == current && going;
                bool lost = r == current && out_;
                Color fill = lost ? t.BadBg : now ? t.Accent : passed ? t.GoodBg : t.Panel2;
                Color text = lost ? t.BadText : now ? t.OnAccent : passed ? t.GoodText : t.Text;
                Image step = Ui.Rect(d, $"Step {r}", Pad + r * (sw + 10f), BannerH + 36f, sw, 96f, fill, 14);
                if (now) Kit.Drop(step, t.AccentDeep, 5f);
                Transform s = step.transform;
                Ui.Label(s, "Head", $"{r + 1}단계", 18f, 12f, sw - 36f, 22f, 18, now ? t.Me : lost ? t.BadText : passed ? t.GoodText : t.AccentText, TextAnchor.MiddleLeft,
                    FontStyle.Bold, Ui.Num);
                Ui.Label(s, "Name", r < offset ? "플레이인" : RoundName(b, r - offset), 18f, 36f, sw - 36f, 30f, 21, text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(s, "State", lost ? "탈락" : passed ? "통과" : now ? "지금" : "", 18f, 68f, sw - 36f, 20f, 15, text);
            }
        }

        // 플레이인 중에는 1라운드 대진이 아직 없다 (플레이인은 컨퍼런스 8팀 플레이오프에서만 열린다: 1라운드 8개 시리즈)
        private const int PlayInFirstRoundSeries = 8;

        private static int TotalRounds(PlayoffBracket b) => b == null ? 4 : PlayerCareerSession.TotalRounds(b);

        private static string RoundName(PlayoffBracket b, int round)
        {
            int count = Math.Max(1, (b == null ? PlayInFirstRoundSeries : b.Rounds[0].Count) >> round);
            return Labels.RoundName(new PlayoffSeries[count], round);
        }

        // 플레이인 문구 (디자인 PlayInAlerts)
        private static (string eyebrow, string title, string sub, string body, string go) PlayInTexts(PlayerCareerSession p, PlayoffAlert a)
        {
            int team = p.TeamId;
            League league = p.League;
            PlayInTournament playIn = p.Season.PlayIn;
            PlayInGame next = p.MyPlayInGame, last = p.MyLastPlayInGame;
            string Name(int id) => league.Teams[id].Identity.KoreanName;
            string Vs(PlayInGame g) => $"{Labels.PlayInName(g.Kind)} {(g.HomeId == team ? "홈" : "원정")} {Name(g.HomeId == team ? g.AwayId : g.HomeId)} (단판)";
            string Score(PlayInGame g) => g.HomeId == team ? $"{g.HomeScore}-{g.AwayScore}" : $"{g.AwayScore}-{g.HomeScore}";
            string conf = Labels.ConferenceName(league.Teams[team].Identity.Conference);

            switch (a.Kind)
            {
                case PlayoffAlertKind.PlayInStart:
                    return ("PLAY-IN", "플레이인 토너먼트", $"{conf} {playIn.SeedOf(team)}위 · {Vs(next)}",
                        next.Kind == PlayInKind.SevenEight
                            ? "정규 시즌 7~10위는 단판 플레이인으로 마지막 두 자리를 다툽니다. 7·8위전에서 이기면 7번 시드, 지면 8번 시드 결정전으로 한 번 더 기회가 있습니다."
                            : "정규 시즌 7~10위는 단판 플레이인으로 마지막 두 자리를 다툽니다. 9·10위전에서 이기면 8번 시드 결정전, 지면 시즌이 끝납니다.",
                        $"{Labels.PlayInName(next.Kind)} 시작");
                case PlayoffAlertKind.PlayInNext:
                    return last.Kind == PlayInKind.SevenEight
                        ? ("ONE MORE CHANCE", "8번 시드 결정전으로", $"7·8위전 {Score(last)} 패배 · {Vs(next)}", "7·8위전에서 졌지만 끝이 아닙니다. 결정전에서 이기면 8번 시드로 1라운드에 갑니다.", "결정전 시작")
                        : ("PLAY-IN WIN", "8번 시드 결정전 진출", $"9·10위전 {Score(last)} 승리 · {Vs(next)}", "한 판만 더 이기면 8번 시드로 1라운드에 갑니다.", "결정전 시작");
                case PlayoffAlertKind.PlayInWon:
                {
                    int seed = last.Kind == PlayInKind.SevenEight ? 7 : 8;
                    int oppSeed = PlayInTournament.PlayoffSize + 1 - seed;
                    int opp = playIn.SeedHolder(last.Pool, oppSeed);
                    return ("PLAY-IN WIN", $"{seed}번 시드로 플레이오프 진출", $"{Labels.PlayInName(last.Kind)} {Score(last)} 승리 · 1라운드 상대 {oppSeed}번 시드 {Name(opp)}",
                        seed == 7 ? $"플레이인을 한 번에 통과했습니다. 1라운드는 {PlayoffSeries.WinsNeeded}승제 시리즈입니다." : $"마지막 자리를 잡았습니다. 1번 시드와의 {PlayoffSeries.WinsNeeded}승제 시리즈입니다.", "확인");
                }
                default:
                {
                    int opp = last.HomeId == team ? last.AwayId : last.HomeId;
                    return ("SEASON OVER", "플레이인 탈락", $"{Labels.PlayInName(last.Kind)}에서 {Name(opp)}에 {Score(last)} 패배",
                        SeasonOverBody, "확인");
                }
            }
        }

        // 탈락 · 플레이인 탈락 알림의 본문 (둘이 같다)
        public const string SeasonOverBody = "시즌이 끝났습니다. 남은 플레이오프는 \"시즌 끝까지 진행\"으로 한 번에 넘길 수 있습니다.";

        private static (string eyebrow, string title, string sub, string body, string go) Texts(PlayerCareerSession p, PlayoffBracket b, PlayoffAlert a)
        {
            if (a.Kind >= PlayoffAlertKind.PlayInStart) return PlayInTexts(p, a);
            int team = p.TeamId;
            League league = p.League;
            string Name(int id) => league.Teams[id].Identity.KoreanName;
            // 시리즈를 막 이겼으면 다음 라운드 대진이 아직 없을 수 있다 (상대 미정)
            PlayoffSeries mine = a.Round < b.Rounds.Count ? b.Rounds[a.Round].FirstOrDefault(s => s.HighId == team || s.LowId == team) : null;
            bool high = mine != null && mine.HighId == team;
            int opp = mine == null ? -1 : high ? mine.LowId : mine.HighId;
            int mySeed = mine == null ? 0 : high ? mine.HighSeed : mine.LowSeed, oppSeed = mine == null ? 0 : high ? mine.LowSeed : mine.HighSeed;
            string round = RoundName(b, a.Round);
            string conf = Labels.ConferenceName(league.Teams[team].Identity.Conference);

            switch (a.Kind)
            {
                case PlayoffAlertKind.Start:
                    return ("PLAYOFFS", "플레이오프 시작", $"{conf} {mySeed}번 시드 · 1라운드 상대 {oppSeed}번 시드 {Name(opp)} ({PlayoffSeries.WinsNeeded}승 먼저)",
                        $"정규 시즌이 끝났습니다. {PlayoffSeries.WinsNeeded}승제 시리즈로 우승을 다툽니다. 다음 경기 진행을 누르면 1라운드 1차전부터 시작합니다.", "1라운드 시작");
                case PlayoffAlertKind.Advanced:
                {
                    PlayoffSeries prev = b.Rounds[a.Round - 1].First(s => s.HighId == team || s.LowId == team);
                    int beaten = prev.HighId == team ? prev.LowId : prev.HighId;
                    (int w, int l) = Record(prev, team);
                    bool finals = a.Round == TotalRounds(b) - 1;
                    string nextOpp = mine == null ? "다음 상대는 다른 시리즈가 끝나면 정해집니다" : $"다음 상대 {(finals ? "" : $"{oppSeed}번 시드 ")}{Name(opp)}";
                    return (finals ? "THE FINALS" : $"ROUND {a.Round} CLEAR", $"{round} 진출",
                        $"{Josa.Of(Name(beaten), "을", "를")} {w}승 {l}패로 꺾었습니다 · {nextOpp}",
                        finals ? "컨퍼런스 우승. 이제 리그 우승까지 4승이 남았습니다." : $"{round}입니다. 시리즈 사이 쉬는 날에도 훈련 경험치가 쌓입니다.", "확인");
                }
                case PlayoffAlertKind.Eliminated:
                {
                    (int w, int l) = Record(mine, team);
                    return ("SEASON OVER", $"{round} 탈락", $"{Name(opp)}에 {w}승 {l}패",
                        SeasonOverBody, "확인");
                }
                default:
                {
                    (int w, int l) = Record(mine, team);
                    return ("CHAMPIONS", "리그 우승", $"파이널에서 {Josa.Of(Name(opp), "을", "를")} {w}승 {l}패로 꺾었습니다",
                        $"{Josa.Of(Name(team), "이", "가")} 우승했습니다. 커리어 기록에 우승이 남습니다.", "확인");
                }
            }
        }

        private static (int won, int lost) Record(PlayoffSeries s, int team) => s.HighId == team ? (s.HighWins, s.LowWins) : (s.LowWins, s.HighWins);
    }
}
