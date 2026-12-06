using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Results
{
    // 경기 요약 (디자인 GameSummary.dc.html, 감독·육성 모드 공용, 화면 전체): 최종 점수와 쿼터별 점수, 승패·순위 변화, MVP,
    // 내 활약(육성) 또는 우리 팀 주요 선수(감독), 양 팀 상위 3명, 경기 흐름. "세부 정보"로 박스 스코어, "계속"으로 홈.
    // 육성 모드는 확정 시안 D01-11 배치 (ResultPage.Player*.cs), 감독 모드는 이 파일의 예전 배치
    public sealed partial class ResultPage : IPage
    {
        private const float Pad = 40f;
        private const float HeadY = 28f, HeadH = 150f;
        private const float BodyY = HeadY + HeadH + 20f;
        private const float LeftW = 620f;
        private const float RightX = Pad + LeftW + 20f;
        private const float RightW = 1920f - Pad - RightX;
        private const float Bottom = 1052f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private GameSummary _sum;
        private int _ours;   // 우리(감독 팀 또는 내 선수 팀) 쪽

        public GameSummary Summary => _sum;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            GameResult r = shell.LastResult;
            if (r == null)
            {
                Ui.Label(_content, "Empty", "아직 치른 경기가 없습니다.", Pad, 140f, 900f, 30f, 20, _t.Sub);
                Ui.Button(_content, "Home", "계속", 1920f - Pad - 220f, 60f, 220f, 56f, _t.Accent, _t.OnAccent, 12, () => _shell.Navigate(_shell.HomePage));
                return;
            }
            int myId = shell.IsPlayerMode ? shell.Player.MyId : -1;
            _sum = GameSummary.Build(r, myId);
            _ours = OurSide(shell, r, _sum);
            _allStar = shell.IsPlayerMode && AllStarStyle.IsAllStar(r);
            if (_allStar) BeginAllStar();   // 올스타전 결과: 먹색 바탕 · 금색 칸 줄 (ResultPage.AllStar.cs)

            if (shell.IsPlayerMode) RenderPlayer(r);
            else RenderManager(r);
            // 육성 모드 알림창은 한 번에 하나: 내 부상 → 동료 부상 → 능력치 변화 (올스타전은 부상 · 성장이 없다)
            if (shell.IsPlayerMode && !_allStar && !MyInjury(r, myId) && !TeamInjury(r, myId)) Growth(r);
            if (_choosingDrop) ReplayBoxPage.DrawFullDialog(_content, shell.Player, _t, DropAndKeep, () =>
            {
                _choosingDrop = false;
                _shell.Rebuild();
            });
        }

        // 감독 모드: 예전 배치 그대로
        private void RenderManager(GameResult r)
        {
            Header(r);
            float mvpH = 380f;
            MvpCard(Pad, BodyY, LeftW, mvpH);
            TeamCard(Pad, BodyY + mvpH + 20f, LeftW, Bottom - BodyY - mvpH - 20f);
            float topH = 300f;
            TopCard(RightX, BodyY, RightW, topH);
            FlowCard(RightX, BodyY + topH + 20f, RightW, Bottom - BodyY - topH - 20f);
        }

        // 육성 모드: 이 경기에서 내 선수가 다쳤으면 한 번 알린다 (알렸으면 true)
        private GameResult _injurySeen;

        private bool MyInjury(GameResult r, int myId)
        {
            if (ReferenceEquals(_injurySeen, r)) return false;
            InjuryReport? mine = r.Injuries.Where(i => i.PlayerId == myId).Select(i => (InjuryReport?)i).FirstOrDefault();
            if (!mine.HasValue) return false;
            string name = _shell.Player.Me?.KoreanName ?? "내 선수";
            int left = Labels.GamesLeft(_shell.Player.Season, _shell.Player.TeamId);
            InjuryNotice.Draw(_content, _t, name, mine.Value, () => DismissInjury(r, false), () => DismissInjury(r, true), Labels.SeasonOut(mine.Value.GamesOut, left));
            return true;
        }

        // 육성 모드: 우리 팀 동료가 다쳤으면 (내 부상 알림 다음에) 한 번 알린다 (알렸으면 true)
        private GameResult _teamInjurySeen;

        private bool TeamInjury(GameResult r, int myId)
        {
            if (ReferenceEquals(_teamInjurySeen, r)) return false;
            List<TeamInjury> rows = TeamInjuryNotice.ThisGame(r, _ours, myId);
            if (ReferenceEquals(_shell.Player.RecentGames.FirstOrDefault(), r))   // 통증은 시즌의 지금 상태로만 알 수 있어 방금 경기에만
                rows.AddRange(TeamInjuryNotice.PainsThisGame(r, _ours, myId, _shell.Player.Season));
            if (rows.Count == 0) return false;
            TeamBox ours = _ours == GameResult.HomeSide ? r.Home : r.Away;
            string chance = TeamInjuryNotice.StartChance(rows, ours.Lines.FirstOrDefault(l => l.Player.Id == myId), _shell.Player.Me);
            int left = Labels.GamesLeft(_shell.Player.Season, _shell.Player.TeamId);
            TeamInjuryNotice.Draw(_content, _t, ours.Team.Identity.KoreanName, rows, chance, () => DismissTeamInjury(r), gamesOut => Labels.SeasonOut(gamesOut, left), team: ours.Team.Identity);
            return true;
        }

        public void DismissTeamInjury(GameResult r)
        {
            _teamInjurySeen = r;
            _shell.Rebuild();
        }

        public void DismissInjury(GameResult r, bool home)
        {
            _injurySeen = r;
            if (home) _shell.Navigate(_shell.HomePage);
            else _shell.Rebuild();
        }

        public static int OurSide(Shell shell, GameResult r, GameSummary sum)
        {
            if (sum.MySide >= 0) return sum.MySide;   // 올스타전도 내 선수 쪽이 왼쪽 (경기 화면과 같게, 2026-11-17 사용자)
            if (AllStarStyle.IsAllStar(r)) return GameResult.HomeSide;   // 올스타전 관전: 동부(홈)가 왼쪽
            int team = shell.IsPlayerMode ? shell.Player.TeamId : shell.Session.TeamId;
            return r.Away.Team.Id == team ? GameResult.AwaySide : GameResult.HomeSide;
        }

        // ── 점수판: 우리 왼쪽, 상대 오른쪽, 가운데 승패·쿼터별 점수 ──

        private void Header(GameResult r)
        {
            Transform h = PlayerUi.Hero(_content, "Score", Pad, HeadY, 1920f - Pad * 2f, HeadH, _t);
            float w = 1920f - Pad * 2f;
            TeamBox us = r.Box(_ours), them = r.Box(1 - _ours);
            bool won = us.Points > them.Points;
            TeamSide(h, us, false, w, won);
            TeamSide(h, them, true, w, !won);

            Ui.Label(h, "Outcome", won ? "승리" : "패배", w / 2f - 150f, 10f, 300f, 34f, 26, won ? _t.SideGood : _t.SideAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            string final = r.Periods > 4 ? $"경기 종료 · {r.Periods - 4}차 연장" : "경기 종료";
            Ui.Label(h, "Final", final, w / 2f - 150f, 42f, 300f, 20f, 14, _t.SideMuted, TextAnchor.MiddleCenter);
            QuarterTable(h, r, w / 2f - 230f, 66f, 460f);
        }

        // 그 경기에서 그 팀이 입은 유니폼 (팀 색이 없으면 우리 t.Home, 상대 t.Away)
        private TeamUniform SideUniform(TeamBox box) =>
            TeamUniforms.Game(box.Team.Identity, box == _sum.Result.Home, box == _sum.Result.Box(_ours) ? _t.Home : _t.Away);

        private void TeamSide(Transform h, TeamBox box, bool right, float w, bool winner)
        {
            Team team = box.Team;
            string abbr = team.Identity.Abbr;
            float badgeX = right ? w - 32f - 64f : 32f;
            Ui.TeamBadge(h, $"Badge {abbr}", badgeX, (HeadH - 64f) / 2f, 64f, SideUniform(box), abbr, 22);
            float nameX = right ? badgeX - 18f - 360f : badgeX + 64f + 18f;
            TextAnchor align = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            Ui.Label(h, $"Name {abbr}", team.Identity.KoreanName, nameX, 40f, 360f, 34f, 26, _t.SideTitle, align, FontStyle.Bold);
            Ui.Label(h, $"Record {abbr}", RecordLine(team.Id), nameX, 80f, 360f, 22f, 14, _t.SideMuted, align);
            float scoreX = right ? w / 2f + 250f : w / 2f - 250f - 200f;
            Ui.Label(h, $"Points {abbr}", box.Points.ToString(), scoreX, 0f, 200f, HeadH, 84, winner ? _t.SideTitle : _t.SideMuted,
                right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, FontStyle.Bold, Ui.Display(_t));
        }

        // 팀 성적. 감독 모드 우리 팀은 컨퍼런스 순위 변화도
        private string RecordLine(int teamId)
        {
            if (teamId == AllStarGame.EastTeamId || teamId == AllStarGame.WestTeamId) return "";   // 올스타 팀은 순위표에 없다
            CareerSession s = _shell.Session;
            string rec = Labels.Record(s.Season.Standings.Of(teamId));
            if (_shell.IsPlayerMode || teamId != s.TeamId) return rec;
            int rank = s.ConferenceRank(), before = _shell.RankBeforeLastGame;
            string move = before == 0 || before == rank ? "" : before > rank ? $" (▲{before - rank})" : $" (▼{rank - before})";
            return $"{rec} · {Labels.ConferenceName(s.Team.Identity.Conference)} {rank}위{move}";
        }

        private void QuarterTable(Transform h, GameResult r, float x, float y, float w)
        {
            int periods = r.Periods;
            float nameW = 70f, col = (w - nameW) / (periods + 1);
            for (int p = 1; p <= periods; p++)
            {
                Ui.Label(h, $"QHead {p}", p <= 4 ? $"{p}Q" : $"OT{p - 4}", x + nameW + (p - 1) * col, y, col, 20f, 13, _t.SideMuted, TextAnchor.MiddleCenter);
            }
            Ui.Label(h, "QHead T", "합계", x + nameW + periods * col, y, col, 20f, 13, _t.SideMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            TeamBox[] rows = { r.Box(_ours), r.Box(1 - _ours) };
            for (int i = 0; i < rows.Length; i++)
            {
                float ry = y + 22f + i * 26f;
                Ui.Label(h, $"QTeam {i}", rows[i].Team.Identity.Abbr, x, ry, nameW, 24f, 15, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                IReadOnlyList<int> pts = rows[i].PeriodPoints;
                for (int p = 0; p < pts.Count; p++)
                {
                    Ui.Label(h, $"Q{p + 1} {i}", pts[p].ToString(), x + nameW + p * col, ry, col, 24f, 15, _t.SideTitle, TextAnchor.MiddleCenter);
                }
                Ui.Label(h, $"QTotal {i}", $"<b>{rows[i].Points}</b>", x + nameW + pts.Count * col, ry, col, 24f, 15, _t.SideTitle, TextAnchor.MiddleCenter);
            }
        }

        // ── MVP ──

        private void MvpCard(float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Mvp", x, y, w, h, _t).transform;
            PlayerLine mvp = _sum.Mvp;
            TeamBox box = _sum.Result.Box(_sum.MvpSide);
            bool me = _shell.IsPlayerMode && mvp.Player.Id == _shell.Player.MyId;
            Transform badge = Ui.Rect(c, "MvpBadge", 28f, 24f, 100f, 30f, _t.Accent, 6).transform;
            Ui.Label(badge, "Text", "경기 MVP", 0f, 0f, 100f, 30f, 14, _t.OnAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "MvpScore", $"공헌도 {GameSummary.GameScoreTenths(mvp) / 10.0:0.0} · 이긴 팀 1위", 140f, 24f, w - 170f, 30f, 14, _t.Muted, TextAnchor.MiddleLeft);

            Dictionary<int, int> numbers = JerseyNumbers.Assign(box.Lines.Select(l => l.Player));
            PlayerUi.Number(c, "MvpNumber", 28f, 76f, 104f, SideUniform(box), numbers[mvp.Player.Id].ToString(), 44, _t, me);
            // 이름은 한 줄: 긴 이름은 칸에 맞을 때까지 글자를 줄인다 (두 줄이 되면 아래 팀 · 포지션 줄에 겹친다)
            string name = mvp.Player.KoreanName;
            Font display = Ui.Display(_t);
            int nameSize = Kit.FitSize(name, 38, 22, me ? w - 260f : w - 190f, FontStyle.Bold, display);
            var nameLabel = Ui.Label(c, "MvpName", name, 156f, 82f, w - 190f, 52f, nameSize, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, display);
            nameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (me) PlayerUi.MeTag(c, "MvpMe", 156f + Mathf.Min(w - 260f, Kit.TextWidth(name, nameSize, FontStyle.Bold, display) + 8f), 92f, _t);
            Ui.Label(c, "MvpLine", $"{box.Team.Identity.Abbr} · {PlayerLabels.PositionName(mvp.Player.Primary)} · {mvp.TimeDs / 600}분", 156f, 140f, w - 190f, 24f, 16, _t.Sub);

            (string k, string v) third = mvp.Ast >= mvp.Blk && mvp.Ast >= mvp.Stl ? ("어시스트", mvp.Ast.ToString())
                : mvp.Blk >= mvp.Stl ? ("블록", mvp.Blk.ToString()) : ("스틸", mvp.Stl.ToString());
            (string k, string v)[] tiles = { ("득점", mvp.Points.ToString()), ("리바운드", mvp.Reb.ToString()), third, ("야투", $"{mvp.Fgm}/{mvp.Fga}") };
            float tw = (w - 56f - 30f) / 4f;
            for (int i = 0; i < tiles.Length; i++)
            {
                PlayerUi.Stat(c, $"MvpTile {tiles[i].k}", 28f + i * (tw + 10f), 190f, tw, 90f, tiles[i].k, tiles[i].v, _t.Muted, _t.Text, _t.Panel2, 38);
            }
            string note = me ? "오늘 경기 최고의 선수는 나였습니다." : $"{mvp.Points}점 {mvp.Reb}리바운드 {mvp.Ast}어시스트로 {box.Team.Identity.KoreanName}의 승리를 이끌었습니다.";
            Ui.Label(c, "MvpNote", note, 28f, 296f, w - 56f, 60f, 16, _t.Sub);
        }

        private bool _choosingDrop;

        private void DropAndKeep(string id)
        {
            PlayerCareerSession p = _shell.Player;
            KeptGames.Forget(p, id);
            KeptGames.Keep(p, _shell.LastResult);
            _choosingDrop = false;
            _shell.SaveNow();
            _shell.Rebuild();
        }

        // 고정 4칸 밖의 오늘 기록: 리바운드가 있으면 공격·수비 나눠서 맨 앞에, 슛은 시도가 있을 때,
        // 스틸·블록은 1 이상일 때만, 턴오버·파울은 뛰었으면 항상
        public static IReadOnlyList<(string k, string v)> TodayExtras(PlayerLine l)
        {
            var extras = new List<(string k, string v)>();
            if (l.Reb > 0)
            {
                extras.Add(("공격 리바", l.Orb.ToString()));
                extras.Add(("수비 리바", l.Drb.ToString()));
            }
            if (l.Fga > 0) extras.Add(("야투", $"{l.Fgm}/{l.Fga}"));
            if (l.Tpa > 0) extras.Add(("3점", $"{l.Tpm}/{l.Tpa}"));
            if (l.Fta > 0) extras.Add(("자유투", $"{l.Ftm}/{l.Fta}"));
            if (l.Stl > 0) extras.Add(("스틸", l.Stl.ToString()));
            if (l.Blk > 0) extras.Add(("블록", l.Blk.ToString()));
            if (l.Played) extras.Add(("턴오버", l.Tov.ToString()));
            if (l.Played) extras.Add(("파울", l.Pf.ToString()));   // 출전 시간이 짧았던 이유가 파울 트러블일 수 있다
            return extras;
        }

        // ── 우리 팀 주요 선수 (감독 모드) ──

        private void TeamCard(float x, float y, float w, float h)
        {
            Transform c = PlayerUi.Hero(_content, "OurTeam", x, y, w, h, _t);
            TeamBox box = _sum.Result.Box(_ours);
            Ui.Label(c, "Title", $"우리 팀 주요 선수 · {box.Team.Identity.KoreanName}", 28f, 24f, w - 56f, 36f, 24, _t.SideTitle, TextAnchor.UpperLeft, FontStyle.Bold,
                Ui.Display(_t));
            List<PlayerLine> top = Ranked(box).Where(l => l.Played).Take(5).ToList();
            for (int i = 0; i < top.Count; i++)
            {
                PlayerLine l = top[i];
                float ry = 76f + i * 66f;
                Ui.Rect(c, $"Row {i}", 28f, ry, w - 56f, 58f, _t.SideHover, 10);
                Ui.Label(c, $"RowName {i}", $"{i + 1}. {l.Player.KoreanName}", 44f, ry, 260f, 58f, 17, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"RowLine {i}", $"{l.Points}점 · {l.Reb}리바 · {l.Ast}어시 · {l.TimeDs / 600}분", 300f, ry, w - 344f, 58f, 15, _t.SideMuted, TextAnchor.MiddleRight);
            }
        }

        private static List<PlayerLine> Ranked(TeamBox box) =>
            box.Lines.OrderByDescending(GameSummary.GameScoreTenths).ThenByDescending(l => l.Points).ThenBy(l => l.Player.Id).ToList();

        // ── 양 팀 주요 선수 ──

        private void TopCard(float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Top", x, y, w, h, _t).transform;
            Ui.Label(c, "Head", "양 팀 주요 선수", 24f, 20f, 400f, 20f, 15, _t.Muted);
            float colW = (w - 48f - 28f) / 2f;
            int[] sides = { _ours, 1 - _ours };
            for (int s = 0; s < 2; s++)
            {
                TeamBox box = _sum.Result.Box(sides[s]);
                float cx = 24f + s * (colW + 28f);
                Ui.Label(c, $"TopTeam {s}", $"{box.Team.Identity.Abbr} {box.Team.Identity.KoreanName}", cx, 52f, colW, 24f, 16, s == 0 ? _t.Home : _t.Away,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                IReadOnlyList<PlayerLine> top = _sum.TopPerformers(sides[s]);
                for (int i = 0; i < top.Count; i++)
                {
                    PlayerLine l = top[i];
                    bool me = _shell.IsPlayerMode && l.Player.Id == _shell.Player.MyId;
                    float ry = 86f + i * 64f;
                    UnityEngine.UI.Image row = Ui.Rect(c, $"TopRow {s}-{i}", cx, ry, colW, 54f, me ? _t.MeRow : _t.Panel2, 10);
                    if (me) Ui.Border(row, _t.Me, 2f);
                    Ui.Label(row.transform, "Name", me ? $"{l.Player.KoreanName} (나)" : l.Player.KoreanName, 14f, 0f, colW * 0.45f, 54f, 16, _t.Text, TextAnchor.MiddleLeft,
                        FontStyle.Bold);
                    Ui.Label(row.transform, "Line", TopLine(l), colW * 0.4f, 0f, colW * 0.6f - 14f, 54f, 15, _t.Sub, TextAnchor.MiddleRight);
                }
            }
        }

        private static string TopLine(PlayerLine l)
        {
            var parts = new List<string> { $"{l.Points}점" };
            if (l.Reb >= 5) parts.Add($"{l.Reb}리바");
            if (l.Ast >= 4) parts.Add($"{l.Ast}어시");
            if (l.Blk >= 2) parts.Add($"{l.Blk}블록");
            if (parts.Count < 3) parts.Add($"야투 {l.Fgm}/{l.Fga}");
            return string.Join(" · ", parts);
        }

        // ── 경기 흐름 + 버튼 ──

        private void FlowCard(float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Flow", x, y, w, h, _t).transform;
            Ui.Label(c, "Head", "경기 흐름", 24f, 20f, 400f, 20f, 15, _t.Muted);
            GameResult r = _sum.Result;
            string us = r.Box(_ours).Team.Identity.Abbr, them = r.Box(1 - _ours).Team.Identity.Abbr;
            float tw = (w - 48f - 24f) / 3f;
            PlayerUi.Stat(c, "Lead", 24f, 52f, tw, 84f, "최대 점수 차", $"{us} +{_sum.BiggestLead(_ours)} · {them} +{_sum.BiggestLead(1 - _ours)}", _t.Muted, _t.Text, _t.Panel2, 26);
            PlayerUi.Stat(c, "LeadChanges", 24f + tw + 12f, 52f, tw, 84f, "역전", $"{_sum.LeadChanges}번", _t.Muted, _t.Text, _t.Panel2, 26);
            PlayerUi.Stat(c, "Ties", 24f + (tw + 12f) * 2f, 52f, tw, 84f, "동점", $"{_sum.Ties}번", _t.Muted, _t.Text, _t.Panel2, 26);

            float my = 152f;
            int myId = _shell.IsPlayerMode ? _shell.Player.MyId : -1;
            foreach (KeyMoment m in _sum.Moments)
            {
                bool me = m.PlayerId == myId;
                Ui.Rect(c, $"Moment {m.Kind}", 24f, my, w - 48f, 50f, me ? _t.MeRow : _t.Panel2, 10);
                Ui.Label(c, $"MomentText {m.Kind}", m.Text, 40f, my, w - 80f, 50f, 16, _t.Text, TextAnchor.MiddleLeft, me ? FontStyle.Bold : FontStyle.Normal);
                my += 58f;
            }
            if (_sum.Moments.Count == 0) Ui.Label(c, "NoMoment", "큰 흐름 없이 끝난 경기", 24f, my, w - 48f, 30f, 16, _t.Sub);

            float by = h - 80f;
            Ui.Button(c, "Details", "세부 정보", w - 24f - 220f - 12f - 200f - 12f - 160f, by, 160f, 58f, _t.Panel, _t.Text, 12, () => _shell.Navigate(Page.Details), _t.Line2, 18);
            Ui.Button(c, "Standings", "순위 보기", w - 24f - 220f - 12f - 200f, by, 200f, 58f, _t.Panel, _t.Text, 12, () => _shell.Navigate(Page.Standings), _t.Line2, 18);
            Ui.Button(c, "Home", "계속", w - 24f - 220f, by, 220f, 58f, _t.Accent, _t.OnAccent, 12, _shell.LeaveResult, fontSize: 19);
        }
    }
}
