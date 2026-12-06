using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Trade
{
    // 트레이드 (디자인 캔버스의 Trade.dc.html): 보내는 선수 · 검토(연봉 흐름·인원·상대 가치·규정·판정) · 받는 선수.
    // 판정은 시뮬의 TradeEngine 그대로이고, 규정 위반 사유만 한글로 다시 쓴다. 실행은 상대 AI가 수락할 때만
    public sealed class TradePage : IPage
    {
        private const float TopY = 140f;
        private const float BodyH = 860f;
        private const float ListW = 520f;
        private const float ReviewW = 500f;
        private const float RowH = 46f;
        private const float RowGap = 4f;

        private readonly HashSet<int> _give = new HashSet<int>();
        private readonly HashSet<int> _get = new HashSet<int>();
        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private int _opponentId = -1;
        private bool _picking;
        private string _done;

        private CareerSession Session => _shell.Session;
        private Season Season => Session.Season;
        private LeagueRules Rules => Session.League.Rules;

        public int OpponentId => _opponentId;
        public IReadOnlyCollection<int> Giving => _give;
        public IReadOnlyCollection<int> Getting => _get;

        // ── 조작 ──

        // 로스터 화면의 "트레이드 매물로": 그 선수를 보내는 목록에 넣고 트레이드 화면을 연다
        public void Offer(Shell shell, int playerId)
        {
            _shell = shell;
            _give.Clear();
            _get.Clear();
            _give.Add(playerId);
            _done = null;
            shell.Navigate(Page.Trade);
        }

        public void PickOpponent(int teamId)
        {
            _opponentId = teamId;
            _get.Clear();
            _picking = false;
            _done = null;
            _shell.Rebuild();
        }

        public void TogglePicker()
        {
            _picking = !_picking;
            _shell.Rebuild();
        }

        public void Toggle(int playerId, bool ours)
        {
            HashSet<int> set = ours ? _give : _get;
            if (!set.Remove(playerId)) set.Add(playerId);
            _done = null;
            _shell.Rebuild();
        }

        // 상대가 수락하는 합법 트레이드면 실행한다
        public bool Execute()
        {
            TradeEvaluation e = Evaluate();
            if (e == null || !e.AiAccepts(_opponentId)) return false;
            string summary = $"트레이드 완료: {Names(_give)} ↔ {Names(_get)}";
            Season.ExecuteTrade(e.Proposal);
            _done = summary;
            _give.Clear();
            _get.Clear();
            _shell.Rebuild();
            return true;
        }

        public TradeEvaluation Evaluate()
        {
            if (_give.Count + _get.Count == 0) return null;
            var proposal = new TradeProposal(Session.TeamId, _give.ToList(), _opponentId, _get.ToList());
            return Season.EvaluateTrade(proposal);
        }

        // ── 그리기 ──

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            if (_opponentId < 0 || _opponentId == Session.TeamId) _opponentId = (Session.TeamId + 1) % Session.League.Teams.Count;
            Team mine = Session.Team, opp = Session.League.Teams[_opponentId];
            _give.RemoveWhere(id => !mine.Has(id)); // 다른 화면에서 진행하는 사이 빠진 선수 정리
            _get.RemoveWhere(id => !opp.Has(id));

            Header(opp);
            TeamOutlook oppOutlook = TradeValue.OutlookOf(Session.League, opp);
            PlayerList(mine, true, "보내는 선수", Shell.Left, oppOutlook);
            PlayerList(opp, false, "받는 선수", Shell.Right - ListW, oppOutlook);
            Review(mine, opp);
            if (_picking) TeamPicker();
        }

        private void Header(Team opp)
        {
            Ui.Label(_content, "Sub", DeadlineLine(), Shell.Left, 32f, 900f, 22f, 15, Season.TradesAllowed ? _t.Muted : _t.Bad);
            Ui.Label(_content, "Title", "트레이드", Shell.Left, 58f, 600f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            string outlook = Outlook(TradeValue.OutlookOf(Session.League, opp));
            Ui.Label(_content, "OppLabel", "상대 팀", Shell.Right - 560f, 74f, 80f, 30f, 15, _t.Sub, TextAnchor.MiddleRight);
            Ui.Button(_content, "PickTeam", $"{opp.Identity.KoreanName} · {outlook}  ▾", Shell.Right - 470f, 64f, 470f, 50f,
                _t.Panel, _t.Text, 10, TogglePicker, _t.Line2, 16);
        }

        private string DeadlineLine()
        {
            if (!Season.TradesAllowed) return "트레이드 마감이 지났다. 시즌이 끝나면(오프시즌) 다시 할 수 있다";
            if (Season.Phase == SeasonPhase.Completed || Season.Phase == SeasonPhase.Preseason) return $"{Labels.Phase(Season.Phase)} · 트레이드 가능";
            int left = Season.TradeDeadlineDay - Season.Day;
            return left == 0 ? "트레이드 마감: 오늘" : $"트레이드 마감까지 {left}일";
        }

        private void PlayerList(Team team, bool ours, string title, float x, TeamOutlook oppOutlook)
        {
            Transform c = Ui.Card(_content, ours ? "Give" : "Get", x, TopY, ListW, BodyH, _t).transform;
            long payroll = CapMath.TeamSalary(Session.League.Contracts, team);
            Ui.Label(c, "Title", title, 18f, 14f, 200f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            Ui.Label(c, "Payroll", $"{team.Identity.Abbr} · 연봉 {Labels.Money(payroll)} · 캡 여유 {Labels.Money(CapMath.CapSpace(payroll, Rules))}",
                ListW - 320f, 20f, 300f, 22f, 13, _t.Muted, TextAnchor.UpperRight);

            List<Player> players = team.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
            for (int i = 0; i < players.Count; i++) PlayerRow(c, players[i], ours, 56f + i * (RowH + RowGap), oppOutlook);
        }

        private void PlayerRow(Transform c, Player p, bool ours, float y, TeamOutlook oppOutlook)
        {
            bool on = (ours ? _give : _get).Contains(p.Id);
            int id = p.Id;
            Button row = Ui.Button(c, $"{(ours ? "Give" : "Get")} {p.Id}", "", 10f, y, ListW - 20f, RowH, on ? _t.RowHi : _t.Panel2, _t.Text, 10,
                Season.TradesAllowed ? () => Toggle(id, ours) : (UnityEngine.Events.UnityAction)null);
            if (on) Ui.Border(row.targetGraphic, ours ? _t.Home : _t.Away, 2f);
            Transform r = row.transform;

            Image box = Ui.Rect(r, "Check", 12f, 12f, 22f, 22f, on ? (ours ? _t.Home : _t.Away) : _t.Panel, 6);
            if (!on) Ui.Border(box, _t.Line2);
            else Ui.Label(box.transform, "Mark", "✓", 0f, 0f, 22f, 22f, 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            Contract contract = Session.League.Contracts.Of(p.Id);
            long value = contract == null ? 0 : TradeValue.PlayerValue(p, contract, Rules, oppOutlook);
            int gamesOut = Season.InjuryGamesRemaining(p.Id);
            string meta = $"{p.PositionLabel} · {p.Age}세 · {(contract == null ? "-" : $"{contract.YearsRemaining}년")} · 상대 평가 {value}"
                          + (gamesOut > 0 ? $" · 부상 {gamesOut}경기" : "");
            Ui.Label(r, "Name", p.KoreanName, 46f, 3f, 260f, 22f, 16, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(r, "Meta", meta, 46f, 24f, 330f, 18f, 12, gamesOut > 0 ? _t.Bad : _t.Muted);
            Ui.Label(r, "Ovr", p.DisplayOvr.ToString(), ListW - 160f, 0f, 36f, RowH, 20, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Label(r, "Salary", contract == null ? "-" : Labels.Money(contract.CurrentSalary), ListW - 120f, 0f, 92f, RowH, 15, _t.Text, TextAnchor.MiddleRight);
        }

        // ── 가운데 검토 ──

        private void Review(Team mine, Team opp)
        {
            float x = Shell.Left + ListW + (Shell.Right - Shell.Left - ListW * 2f - ReviewW) / 2f;
            Transform c = Ui.Card(_content, "Review", x, TopY, ReviewW, BodyH, _t).transform;
            Ui.Label(c, "Title", "트레이드 검토", 24f, 18f, ReviewW - 48f, 22f, 15, _t.Muted);
            TradeEvaluation e = Evaluate();
            if (e == null)
            {
                Ui.Label(c, "Empty", _done ?? "보낼 선수와 받을 선수를 고른다.\n상대 평가는 상대 팀이 그 선수를 얼마로 보는지다.",
                    24f, 56f, ReviewW - 48f, 80f, 16, _done != null ? _t.Good : _t.Sub, TextAnchor.UpperLeft, _done != null ? FontStyle.Bold : FontStyle.Normal);
                return;
            }

            TradeSide ours = e.Side(mine.Id), theirs = e.Side(opp.Id);
            SummaryTable(c, mine, opp, ours, theirs);
            float y = 260f;
            foreach ((bool ok, string text) in Checks(mine, opp, ours, theirs))
            {
                Ui.Rect(c, $"Dot {y}", 24f, y + 6f, 10f, 10f, ok ? _t.Good : _t.Bad, 5);
                Ui.Label(c, $"Check {y}", text, 44f, y, ReviewW - 68f, 44f, 14, ok ? _t.Sub : _t.Bad, TextAnchor.UpperLeft, ok ? FontStyle.Normal : FontStyle.Bold);
                y += 46f;
            }
            Verdict(c, e, opp, theirs, y + 10f);
        }

        private void SummaryTable(Transform c, Team mine, Team opp, TradeSide ours, TradeSide theirs)
        {
            const float labelW = 200f, colW = 120f;
            float colA = ReviewW - 24f - colW * 2f, colB = ReviewW - 24f - colW;
            Ui.Label(c, "HeadA", mine.Identity.Abbr, colA, 52f, colW, 20f, 13, _t.Home, TextAnchor.UpperRight, FontStyle.Bold);
            Ui.Label(c, "HeadB", opp.Identity.Abbr, colB, 52f, colW, 20f, 13, _t.Away, TextAnchor.UpperRight, FontStyle.Bold);
            (string label, string a, string b)[] rows =
            {
                ("보내는 연봉", Labels.Money(ours.Salary.Outgoing), Labels.Money(theirs.Salary.Outgoing)),
                ("트레이드 후 연봉", Labels.Money(ours.Salary.After), Labels.Money(theirs.Salary.After)),
                ("트레이드 후 인원", $"{mine.Roster.Count - _give.Count + _get.Count}명", $"{opp.Roster.Count - _get.Count + _give.Count}명"),
                ("가치 변화 (각 팀 기준)", Signed(ours.Net), Signed(theirs.Net)),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 80f + i * 36f;
                Ui.Label(c, $"Row {rows[i].label}", rows[i].label, 24f, y, labelW, 24f, 15, _t.Sub);
                Ui.Label(c, $"A {rows[i].label}", rows[i].a, colA, y, colW, 24f, 15, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
                Ui.Label(c, $"B {rows[i].label}", rows[i].b, colB, y, colW, 24f, 15, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
            }
            Ui.Rect(c, "Line", 24f, 236f, ReviewW - 48f, 1f, _t.Line);
        }

        // 규정 체크 (마감이 지났으면 그 줄이 먼저)
        private List<(bool, string)> Checks(Team mine, Team opp, TradeSide ours, TradeSide theirs)
        {
            var lines = new List<(bool, string)>();
            if (!Season.TradesAllowed) lines.Add((false, "트레이드 마감이 지났다"));
            lines.Add(SalaryCheck(mine, ours.Salary));
            lines.Add(SalaryCheck(opp, theirs.Salary));
            int a = mine.Roster.Count - _give.Count + _get.Count, b = opp.Roster.Count - _get.Count + _give.Count;
            bool rosterOk = a >= Rules.MinRoster && a <= Rules.MaxRoster && b >= Rules.MinRoster && b <= Rules.MaxRoster;
            lines.Add((rosterOk, rosterOk ? $"두 팀 모두 {Rules.MinRoster}~{Rules.MaxRoster}명 유지"
                : $"로스터 인원이 {Rules.MinRoster}~{Rules.MaxRoster}명을 벗어난다 ({mine.Identity.Abbr} {a}명, {opp.Identity.Abbr} {b}명)"));
            return lines;
        }

        // 판정은 시뮬의 SalaryViolation, 문구는 같은 조건으로 한글
        private (bool, string) SalaryCheck(Team team, TradeSalaryFlow f)
        {
            string abbr = team.Identity.Abbr;
            if (TradeRules.SalaryViolation(f, Rules) == null)
            {
                string why = f.Incoming <= f.Outgoing ? "받는 연봉이 보내는 연봉 이하" : f.After <= Rules.SalaryCap ? "트레이드 후에도 캡 아래" : "연봉 매칭 범위 안";
                return (true, $"{abbr} 연봉 조건 충족 ({why})");
            }
            if (f.Incoming <= f.Outgoing) return (false, $"{abbr}: 2차 에이프런 초과 팀은 연봉을 합쳐 더 큰 계약을 받을 수 없다");
            if (f.After > Rules.SecondApron) return (false, $"{abbr}: 2차 에이프런 초과 팀은 보낸 연봉보다 많이 받을 수 없다");
            if (f.After > Rules.FirstApron)
            {
                return (false, $"{abbr}: 1차 에이프런 초과 팀은 최대 {Labels.Money(Bp.Apply(f.Outgoing, Rules.FirstApronMatchBp))}까지 받을 수 있다");
            }
            return (false, $"{abbr}: 연봉 매칭 — {Labels.Money(f.Outgoing)} 보내면 최대 {Labels.Money(CapMath.MaxIncomingOverCap(f.Outgoing, Rules))}까지 받을 수 있다");
        }

        private void Verdict(Transform c, TradeEvaluation e, Team opp, TradeSide theirs, float y)
        {
            bool accepts = e.AiAccepts(opp.Id);
            string title = !e.IsLegal ? "규정 위반" : accepts ? $"{opp.Identity.Abbr} 수락" : $"{opp.Identity.Abbr} 거절";
            string text = !e.IsLegal ? "빨간 항목부터 해결해야 한다."
                : accepts ? $"{Outlook(theirs.Outlook)} 팀 기준으로 가치 {Signed(theirs.Net)} 이득 ({Signed(theirs.RequiredGain)} 이상 필요)."
                : $"가치 {Signed(theirs.Net)}로는 부족하다 ({Signed(theirs.RequiredGain)} 이상 원함). 상대 평가가 높은 선수를 더하거나 받는 선수를 줄인다.";
            Color bg = accepts ? _t.GoodBg : _t.BadBg, fg = accepts ? _t.GoodText : _t.BadText;
            Transform box = Ui.Rect(c, "Verdict", 24f, y, ReviewW - 48f, 120f, bg, 12).transform;
            Ui.Label(box, "Title", title, 16f, 12f, ReviewW - 80f, 30f, 22, fg, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(box, "Text", text, 16f, 46f, ReviewW - 80f, 66f, 14, fg);
            Ui.Button(c, "Execute", "트레이드 확정", 24f, y + 136f, ReviewW - 48f, 54f, _t.Accent, _t.OnAccent, 12,
                accepts ? () => Execute() : (UnityEngine.Events.UnityAction)null, fontSize: 18);
        }

        // ── 상대 팀 고르기 ──

        private void TeamPicker()
        {
            Ui.Rect(_content, "Dim", Shell.SideWidth, 0f, Ui.Reference.x - Shell.SideWidth, Ui.Reference.y, new Color(0f, 0f, 0f, 0.35f));
            const float w = 1200f, h = 640f;
            float x = Shell.Left + (Shell.Right - Shell.Left - w) / 2f;
            Transform c = Ui.Card(_content, "Picker", x, 200f, w, h, _t).transform;
            Ui.Label(c, "Title", "상대 팀 고르기", 24f, 18f, 400f, 30f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Button(c, "Close", "닫기", w - 124f, 14f, 100f, 38f, _t.Panel2, _t.Text, 10, TogglePicker, fontSize: 15);

            List<Team> teams = Session.League.Teams.Where(t => t.Id != Session.TeamId).OrderBy(t => t.Identity.Conference).ThenBy(t => t.Identity.KoreanName).ToList();
            const int cols = 3;
            float cellW = (w - 48f - (cols - 1) * 10f) / cols;
            for (int i = 0; i < teams.Count; i++)
            {
                Team t = teams[i];
                int id = t.Id;
                bool on = id == _opponentId;
                string label = $"{t.Identity.KoreanName} · {Outlook(TradeValue.OutlookOf(Session.League, t))}";
                Ui.Button(c, $"Team {t.Identity.Abbr}", label, 24f + i % cols * (cellW + 10f), 66f + i / cols * 54f, cellW, 46f,
                    on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Text, 10, () => PickOpponent(id), fontSize: 14);
            }
        }

        private string Names(IEnumerable<int> ids)
        {
            var names = ids.Select(id => Session.League.TeamOf(id)?.Roster.First(p => p.Id == id).KoreanName ?? id.ToString()).ToList();
            return names.Count == 0 ? "없음" : string.Join(", ", names);
        }

        private static string Outlook(TeamOutlook o) => o == TeamOutlook.Contending ? "우승 도전" : "리빌딩";

        private static string Signed(long v) => v > 0 ? $"+{v}" : v.ToString();
    }
}
