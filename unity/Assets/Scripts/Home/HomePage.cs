using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Records;
using Basketball.Unity.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Basketball.Unity.Home
{
    // 홈 (디자인 캔버스의 Main.dc.html): 성적, 다음 경기, 구단주, 팀 연봉, 순위, 몸 상태, 최근 경기
    public sealed class HomePage : IPage
    {
        private const float Row1Y = 150f;
        private const float Row1H = 400f;
        private const float Row2Y = 570f;
        private const float Row2H = 478f;
        private const float Gap = 20f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        private CareerSession Session => _shell.Session;
        private int PlayoffSpots => Session.Season.Options.PlayoffTeamsPerConference;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            Header();
            float w1 = (Shell.Right - Shell.Left - Gap * 2f) * 1.45f / 3.45f;
            float w2 = (Shell.Right - Shell.Left - Gap * 2f - w1) / 2f;
            float x2 = Shell.Left + w1 + Gap, x3 = x2 + w2 + Gap;
            NextGameCard(Shell.Left, w1);
            OwnerCard(x2, w2);
            PayrollCard(x3, w2);
            StandingsCard(Shell.Left, w1);
            RosterCard(x2, w2);
            RecentCard(x3, w2);
            IReadOnlyList<SeasonAward> awards = PendingAwards();
            if (awards.Count > 0) OpenAwards(content, awards);
            else if (PendingTeamChanges() is { Count: > 0 } changes)
                TeamChangesDialog.Draw(content, Session.League, NbaRecords.SeasonLabel(Session.League.SeasonNumber, Session.League.StartYear), changes, _t, () =>
                {
                    PlayerPrefs.SetInt(TeamChangesKey, 1);
                    PlayerPrefs.Save();
                    _shell.Rebuild();
                });
        }

        // ── 새 시즌 팀 변화 (시작 연도 실제 리그): 확인 여부는 커리어 시드·시즌별로 PlayerPrefs에 남긴다 ──

        private string TeamChangesKey => $"teams.{Session.Season.Seed}.{Session.League.SeasonNumber}";

        private IReadOnlyList<TeamChange> PendingTeamChanges() => PlayerPrefs.GetInt(TeamChangesKey, 0) == 1
            ? (IReadOnlyList<TeamChange>)System.Array.Empty<TeamChange>()
            : Session.League.TeamChanges.Where(c => c.SeasonNumber == Session.League.SeasonNumber).ToList();

        // ── 시즌 시상식 (감독 모드): 확인 여부는 커리어 시드·연차별로 PlayerPrefs에 남긴다 ──

        public AwardsCeremony Ceremony { get; private set; }

        private string AwardsKey(bool playoffMvp) => $"awards.{Session.Season.Seed}.{Session.Year}.{(playoffMvp ? "pomvp" : "regular")}";

        private IReadOnlyList<SeasonAward> PendingAwards()
        {
            Season s = Session.Season;
            if (s.Phase < SeasonPhase.Playoffs) return System.Array.Empty<SeasonAward>();
            if (PlayerPrefs.GetInt(AwardsKey(false), 0) == 0) return SeasonAwards.Ceremony(s);   // 다섯 상 + 올루키 팀
            if (PlayerPrefs.GetInt(AwardsKey(true), 0) == 1) return System.Array.Empty<SeasonAward>();
            SeasonAward playoffMvp = SeasonAwards.PlayoffMvp(s);
            return playoffMvp == null ? System.Array.Empty<SeasonAward>() : new[] { playoffMvp };
        }

        private void OpenAwards(RectTransform content, IReadOnlyList<SeasonAward> awards)
        {
            bool playoffMvp = awards[0].Kind == AwardKind.PlayoffMvp;
            string sub = playoffMvp ? "플레이오프 종료 · 우승 팀에서" : $"정규 시즌 종료 · {Session.Season.Options.GamesPerTeam}경기 기준";
            Ceremony = AwardsCeremony.Open(content, Session.Season, awards, -1, $"시즌 {Session.Year} 시상식", sub, "확인", () =>
            {
                PlayerPrefs.SetInt(AwardsKey(playoffMvp), 1);
                PlayerPrefs.Save();
                Ceremony = null;
                _shell.Rebuild();
            });
        }

        // ── 머리말: 성적과 진행 버튼 ──

        private void Header()
        {
            string conf = Labels.ConferenceName(Session.Team.Identity.Conference);
            Ui.Label(_content, "Phase", PhaseLine(), Shell.Left, 32f, 900f, 22f, 15, _t.Muted);
            Ui.Label(_content, "Record", $"{Labels.Record(Session.Record)}  <size=30><color=#{Hex(_t.Muted)}>{conf} {Session.ConferenceRank()}위</color></size>",
                Shell.Left, 58f, 900f, 70f, 52, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));

            bool done = Session.IsFinished;
            Ui.Button(_content, "SimDay", "하루 진행", Shell.Right - 664f, 54f, 200f, 52f, _t.Panel, _t.Text, 12,
                done ? null : (UnityAction)_shell.SimulateDay, _t.Line2);
            Ui.Button(_content, "QuickPlay", "결과만 보기", Shell.Right - 452f, 54f, 200f, 52f, _t.Panel, _t.Text, 12,
                done ? null : (UnityAction)_shell.PlayNextGame, _t.Line2);
            (string label, UnityAction act) = done ? AfterSeason() : (NextGameButtonLabel(), () => _shell.Navigate(Page.GamePlan));
            Ui.Button(_content, "NextGame", label, Shell.Right - 240f, 54f, 240f, 52f, _t.Accent, _t.OnAccent, 12, act);
        }

        // 시즌이 끝난 뒤의 큰 버튼: 오프시즌 시작/계속, 경질이면 막힘
        private (string, UnityAction) AfterSeason()
        {
            if (Session.Owner.Fired) return ("경질 · 커리어 종료", null);
            if (Session.Offseason != null) return ("오프시즌 계속", () => _shell.Navigate(Page.Offseason));
            return ("오프시즌 시작", () =>
            {
                ((OffseasonView.OffseasonPage)_shell.PageOf(Page.Offseason)).Begin(_shell);
                _shell.Navigate(Page.Offseason);
            });
        }

        private string PhaseLine()
        {
            Season s = Session.Season;
            if (s.Phase != SeasonPhase.RegularSeason) return Labels.Phase(s.Phase);
            int left = s.TradeDeadlineDay - s.Day;
            string deadline = left > 0 ? $"트레이드 마감까지 {left}일" : left == 0 ? "오늘 트레이드 마감" : "트레이드 마감 지남";
            return $"정규 시즌 · {Session.Record.Games}/{s.Options.GamesPerTeam}경기 · {deadline}";
        }

        private string NextGameButtonLabel()
        {
            Team opp = Session.NextOpponent();
            return opp == null ? "경기 시작" : $"경기 시작: {opp.Identity.Abbr}전";
        }

        // ── 1행 ──

        private void NextGameCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "NextGame", x, Row1Y, w, Row1H, _t).transform;
            ScheduledGame? next = Session.NextScheduledGame();
            if (next == null)
            {
                Ui.Label(c, "Title", Session.IsFinished ? "시즌 결과" : "플레이오프", 24f, 24f, w - 48f, 20f, 14, _t.Muted);
                Ui.Label(c, "Body", NoScheduledGameText(), 24f, 64f, w - 48f, 200f, 20, _t.Text);
                return;
            }

            ScheduledGame g = next.Value;
            bool home = g.HomeId == Session.TeamId;
            int oppId = home ? g.AwayId : g.HomeId;
            Standings st = Session.Season.Standings;
            Ui.Label(c, "Title", $"다음 경기 · {g.Day + 1}일차 · {(home ? "홈" : "원정")}", 24f, 24f, 360f, 20f, 14, _t.Muted);
            Ui.Label(c, "HeadToHead", $"시즌 상대 전적 {st.HeadToHeadWins(Session.TeamId, oppId)}승 {st.HeadToHeadWins(oppId, Session.TeamId)}패",
                w - 324f, 24f, 300f, 20f, 14, _t.Muted, TextAnchor.UpperRight);

            TeamSide(c, Session.Team, 24f, false);
            Ui.Label(c, "Vs", "VS", w / 2f - 40f, 92f, 80f, 40f, 26, _t.Dim, TextAnchor.MiddleCenter, FontStyle.Bold);
            TeamSide(c, Session.League.Teams[oppId], w - 24f - 72f, true);

            float boxW = (w - 48f - 12f) / 2f;
            TacticCardId? style = Session.Style;
            PlanBox(c, "Style", "팀 기조", style.HasValue ? TacticCatalog.Get(style.Value).Name : null, 24f, boxW);
            string lead = Session.Team.Roster.First(p => p.Id == Session.Lineup()[0]).ShortKoreanName;
            PlanBox(c, "Starters", Session.HasChosenStarters ? "선발 (감독 선택)" : "선발 (자동)", $"{lead} 외 4명", 24f + boxW + 12f, boxW);
            Ui.Label(c, "Note", "작전 카드는 경기 준비 화면에서 고른다. 고른 작전은 바꿀 때까지 매 경기 쓴다.", 24f, 268f, w - 48f, 40f, 15, _t.Sub);

            // 경기 시작 → 경기 준비(작전 확인) → 경기 진행·경기 보기 → 결과. 결과만 보기는 바로 결과 화면
            float btnW = (w - 48f - 12f) / 2f;
            Ui.Button(c, "Play", "결과만 보기", 24f, Row1H - 72f, btnW, 48f, _t.Panel, _t.Text, 12, _shell.PlayNextGame, _t.Line2, 16);
            Ui.Button(c, "Start", "경기 시작", 36f + btnW, Row1H - 72f, btnW, 48f, _t.Accent, _t.OnAccent, 12, () => _shell.Navigate(Page.GamePlan), fontSize: 16);
        }

        private void TeamSide(Transform c, Team team, float badgeX, bool mirrored)
        {
            TeamRecord r = Session.Season.Standings.Of(team.Id);
            Color color = team.Id == Session.TeamId ? _t.Home : _t.Away;
            Ui.TeamBadge(c, $"Badge {team.Identity.Abbr}", badgeX, 76f, 72f, new TeamUniform(color, color, Color.white), team.Identity.Abbr, 24);
            float textX = mirrored ? badgeX - 16f - 220f : badgeX + 72f + 16f;
            TextAnchor align = mirrored ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            Ui.Label(c, $"Name {team.Identity.Abbr}", (team.Identity.NicknameKo.Length > 0 ? team.Identity.NicknameKo : team.Identity.Nickname), textX, 78f, 220f, 36f, 28, _t.Text, align, FontStyle.Bold);
            Ui.Label(c, $"Rec {team.Identity.Abbr}", $"{Labels.Record(r)} · {Labels.Streak(r.Streak)}", textX, 118f, 220f, 22f, 15, _t.Muted, align);
        }

        private void PlanBox(Transform c, string name, string title, string value, float x, float w)
        {
            Transform box = Ui.Rect(c, name, x, 176f, w, 76f, _t.Panel2, 12).transform;
            Ui.Label(box, "Title", title, 16f, 12f, w - 32f, 20f, 13, _t.Muted);
            Ui.Label(box, "Card", value ?? "없음", 16f, 36f, w - 32f, 28f, 18, value == null ? _t.Muted : _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
        }

        private string NoScheduledGameText()
        {
            if (!Session.IsFinished) return "정규 시즌이 끝났다. 플레이오프는 하루씩 진행한다.";
            Season s = Session.Season;
            string champion = s.ChampionId.HasValue ? s.League.Teams[s.ChampionId.Value].Identity.KoreanName : "-";
            return $"우승: {champion}";
        }

        private void OwnerCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Owner", x, Row1Y, w, Row1H, _t).transform;
            OwnerReview owner = Session.Owner;
            Ui.Label(c, "Title", "구단주", 24f, 24f, w - 48f, 20f, 14, _t.Muted);
            Ui.Label(c, "GoalTitle", "시즌 목표", 24f, 62f, w - 48f, 20f, 14, _t.Muted);
            Ui.Label(c, "Goal", Labels.Goal(owner.Goal), 24f, 84f, w - 48f, 44f, 30, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            Ui.Label(c, "GoalDetail", Labels.GoalDetail(owner.Goal), 24f, 130f, w - 48f, 20f, 14, _t.Sub);

            Ui.Label(c, "SecTitle", "신뢰도", 24f, 176f, 200f, 22f, 15, _t.Text);
            Ui.Label(c, "SecValue", $"{owner.Security} / 100", w - 224f, 176f, 200f, 22f, 15, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
            float barW = w - 48f;
            Color fill = owner.Security < 40 ? _t.Bad : owner.Security < 60 ? _t.WarnFill : _t.Good;
            Ui.Bar(c, "Security", 24f, 206f, barW, 12f, owner.Security / 100f, _t.Track, fill);
            Ui.Rect(c, "FireLine", 24f + barW * OwnerReview.FireBelow / 100f, 202f, 2f, 20f, _t.Bad);
            Ui.Label(c, "FireNote", $"{OwnerReview.FireBelow} 미만이면 경질", 24f, 228f, w - 48f, 20f, 13, _t.Muted);

            Transform box = Ui.Rect(c, "Outlook", 24f, Row1H - 24f - 96f, w - 48f, 96f, _t.Panel2, 12).transform;
            Ui.Label(box, "Text", OwnerOutlook(), 16f, 14f, w - 80f, 70f, 15, _t.Sub);
        }

        private string OwnerOutlook()
        {
            OwnerVerdict v = Session.Verdict;
            if (v != null)
            {
                string change = v.Change >= 0 ? $"+{v.Change}" : v.Change.ToString();
                return $"{(v.Met ? "목표 달성" : "목표 실패")} · 신뢰도 {change}{(v.Fired ? " · 경질" : "")}";
            }
            int rank = Session.ConferenceRank();
            return rank <= PlayoffSpots
                ? $"지금 순위({rank}위)면 플레이오프에 나간다."
                : $"지금 순위({rank}위)면 플레이오프에 못 나간다. {PlayoffSpots}위까지 진출.";
        }

        private void PayrollCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Payroll", x, Row1Y, w, Row1H, _t).transform;
            LeagueRules r = Session.League.Rules;
            long pay = Session.Payroll;
            Ui.Label(c, "Title", $"팀 연봉 · {r.Season} 규정", 24f, 24f, w - 48f, 20f, 14, _t.Muted);
            Ui.Label(c, "Payroll", Labels.Money(pay), 24f, 56f, w - 48f, 52f, 44, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);

            float barW = w - 48f;
            float scale = r.SecondApron * 1.05f;
            Ui.Bar(c, "Bar", 24f, 124f, barW, 14f, pay / scale, _t.Track, _t.Home);
            Ui.Rect(c, "CapLine", 24f + barW * r.SalaryCap / scale, 118f, 2f, 26f, _t.Text);
            Ui.Rect(c, "TaxLine", 24f + barW * r.TaxLine / scale, 118f, 2f, 26f, _t.Warn);

            long room = CapMath.CapSpace(pay, r);
            long tax = CapMath.LuxuryTax(pay, r);
            PayRow(c, 0, "샐러리캡", Labels.Money(r.SalaryCap), _t.Text, w);
            PayRow(c, 1, "캡 여유", room > 0 ? Labels.Money(room) : "캡 초과", room > 0 ? _t.Good : _t.Warn, w);
            PayRow(c, 2, "사치세 라인", Labels.Money(r.TaxLine), _t.Text, w);
            PayRow(c, 3, "예상 사치세", tax > 0 ? Labels.Money(tax) : "없음", tax > 0 ? _t.Bad : _t.Text, w);
            Ui.Button(c, "TradeLink", "트레이드 하러 가기 →", 24f, Row1H - 56f, 200f, 36f, _t.Panel, _t.AccentText, 8, () => _shell.Navigate(Page.Trade), fontSize: 15);
        }

        private void PayRow(Transform c, int i, string label, string value, Color valueColor, float w)
        {
            float y = 166f + i * 34f;
            Ui.Label(c, $"Pay {label}", label, 24f, y, 200f, 24f, 15, _t.Muted);
            Ui.Label(c, $"PayValue {label}", value, w - 224f, y, 200f, 24f, 15, valueColor, TextAnchor.UpperRight, FontStyle.Bold);
        }

        // ── 2행 ──

        private void StandingsCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Standings", x, Row2Y, w, Row2H, _t).transform;
            Conference conf = Session.Team.Identity.Conference;
            IReadOnlyList<TeamRecord> rows = Session.Season.Standings.Ranked(conf);
            Ui.Label(c, "Title", $"{Labels.ConferenceName(conf)} 순위", 24f, 20f, 300f, 20f, 14, _t.Muted);
            Ui.Label(c, "Cut", $"{PlayoffSpots}위까지 플레이오프", w - 464f, 20f, 300f, 20f, 13, _t.Muted, TextAnchor.UpperRight);
            Ui.Button(c, "StandingsLink", "전체 순위 →", w - 144f, 14f, 120f, 30f, _t.Panel, _t.AccentText, 8, () => _shell.Navigate(Page.Standings), fontSize: 14);

            float[] colX = { 24f, 64f, w - 284f, w - 224f, w - 164f, w - 104f };
            string[] heads = { "#", "팀", "승", "패", "승차", "연속" };
            for (int i = 0; i < heads.Length; i++) StandingsCell(c, $"Head {heads[i]}", heads[i], colX, i, 50f, 13, _t.Muted);
            Ui.Rect(c, "HeadLine", 24f, 72f, w - 48f, 1f, _t.Line);

            TeamRecord leader = rows[0];
            for (int i = 0; i < rows.Count; i++)
            {
                TeamRecord r = rows[i];
                float y = 78f + i * 25.5f;
                bool ours = r.TeamId == Session.TeamId;
                if (ours) Ui.Rect(c, "Ours", 16f, y - 2f, w - 32f, 25f, _t.RowHi, 6);
                Color color = ours ? _t.Text : _t.Sub;
                string[] cells = { (i + 1).ToString(), r.Team.Identity.KoreanName, r.Wins.ToString(), r.Losses.ToString(),
                    Labels.GamesBehind(Standings.HalfGamesBehind(leader, r)), Labels.Streak(r.Streak) };
                for (int col = 0; col < cells.Length; col++) StandingsCell(c, $"Row{i} {col}", cells[col], colX, col, y, 15, color, ours);
                if (i == PlayoffSpots - 1) Ui.Rect(c, "PlayoffLine", 24f, y + 24f, w - 48f, 2f, _t.Line2);
            }
        }

        private static void StandingsCell(Transform c, string name, string text, float[] colX, int col, float y, int size, Color color, bool bold = false)
        {
            bool left = col <= 1;
            float width = col == 1 ? colX[2] - colX[1] - 8f : 80f;
            float x = left ? colX[col] : colX[col] + 50f - width;
            Ui.Label(c, name, text, x, y, width, 22f, size, color, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight,
                bold ? FontStyle.Bold : FontStyle.Normal);
        }

        private void RosterCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Roster", x, Row2Y, w, Row2H, _t).transform;
            Season s = Session.Season;
            TrainingPlan plan = s.TrainingOf(Session.TeamId);
            Ui.Label(c, "Title", "로스터 · 몸 상태", 24f, 20f, w - 48f, 20f, 14, _t.Muted);
            Ui.Button(c, "RosterLink", "로스터 보기 →", w - 144f, 14f, 120f, 30f, _t.Panel, _t.AccentText, 8, () => _shell.Navigate(Page.Roster), fontSize: 14);
            Ui.Label(c, "Training", $"훈련: {Labels.Focus(plan.Focus)} · {Labels.Intensity(plan.Intensity)}", 24f, 46f, w - 48f, 24f, 17, _t.Text,
                TextAnchor.UpperLeft, FontStyle.Bold);

            List<Player> players = Session.Team.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).Take(11).ToList();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                float y = 86f + i * 34f;
                Ui.Label(c, $"Name{i}", p.KoreanName, 24f, y, w - 250f, 24f, 15, _t.Text);
                Ui.Label(c, $"Pos{i}", p.Primary.ToString(), w - 220f, y, 40f, 24f, 14, _t.Muted);
                Ui.Label(c, $"Ovr{i}", p.DisplayOvr.ToString(), w - 180f, y, 32f, 24f, 15, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
                int gamesOut = s.InjuryGamesRemaining(p.Id);
                if (gamesOut > 0)
                {
                    Ui.Label(c, $"Inj{i}", $"부상 {gamesOut}경기", w - 136f, y, 112f, 24f, 14, _t.Bad, TextAnchor.UpperRight, FontStyle.Bold);
                    continue;
                }
                int cond = s.ConditionOf(p.Id) / 100;
                Ui.Bar(c, $"Cond{i}", w - 136f, y + 7f, 64f, 8f, cond / 100f, _t.Track, cond >= 90 ? _t.Good : cond >= 80 ? _t.WarnFill : _t.Bad);
                Ui.Label(c, $"CondPct{i}", $"{cond}%", w - 66f, y, 42f, 24f, 14, _t.Sub, TextAnchor.UpperRight);
            }
        }

        private void RecentCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Recent", x, Row2Y, w, Row2H, _t).transform;
            Ui.Label(c, "Title", "최근 경기", 24f, 20f, w - 48f, 20f, 14, _t.Muted);
            IReadOnlyList<GameResult> games = Session.RecentGames;
            if (games.Count == 0)
            {
                Ui.Label(c, "Empty", "아직 치른 경기가 없다.\n다음 경기 진행을 누르면 시즌이 시작된다.", 24f, 56f, w - 48f, 60f, 15, _t.Sub);
                return;
            }
            for (int i = 0; i < games.Count; i++)
            {
                GameResult g = games[i];
                float y = 54f + i * 40f;
                bool won = CareerSession.Won(g, Session.TeamId);
                bool home = g.Home.Team.Id == Session.TeamId;
                Team opp = home ? g.Away.Team : g.Home.Team;
                int ours = home ? g.HomeScore : g.AwayScore, theirs = home ? g.AwayScore : g.HomeScore;
                Transform tag = Ui.Rect(c, $"Tag{i}", 24f, y, 40f, 28f, won ? _t.GoodBg : _t.BadBg, 6).transform;
                Ui.Label(tag, "Text", won ? "승" : "패", 0f, 0f, 40f, 28f, 15, won ? _t.GoodText : _t.BadText, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Label(c, $"Opp{i}", $"{(home ? "vs" : "@")} {opp.Identity.KoreanName}", 76f, y, w - 200f, 28f, 15, _t.Text, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Score{i}", $"{ours}-{theirs}", w - 124f, y, 100f, 28f, 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
