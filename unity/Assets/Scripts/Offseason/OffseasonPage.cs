using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// 네임스페이스를 Offseason으로 하면 시뮬의 Offseason 타입을 가린다
namespace Basketball.Unity.OffseasonView
{
    // 오프시즌 (디자인 캔버스의 FreeAgency.dc.html): 옵션 결정 → 드래프트 → FA → 로스터 정리 → 성장·노화 → 다음 시즌.
    // 단계 진행·판정은 시뮬의 Offseason 그대로. 시뮬이 주는 영어 사유 문구는 화면에서 한글로 바꾼다
    public sealed class OffseasonPage : IPage
    {
        private const float TopY = 140f;
        private const float BodyH = 860f;
        private const float MainW = 1000f;
        private const float SideX = Shell.Left + MainW + 20f;
        private const float SideW = Shell.Right - SideX;
        private const float RowH = 40f;
        private const int ListedAgents = 18;
        private const long OfferStep = 500_000;
        private static readonly string[] Steps = { "옵션 결정", "드래프트", "FA", "로스터 정리", "성장·노화" };
        private static readonly string[] PositionFilters = { "전체", "PG", "SG", "SF", "PF", "C" };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private string _message;           // 마지막 조작 결과 (한글)
        private bool _messageBad;
        private int _selectedAgent = -1;
        private long _offer;
        private int _offerYears;
        private string _positionFilter = "전체";

        private CareerSession Session => _shell.Session;
        private Offseason Off => Session.Offseason;
        private LeagueRules Rules => Session.League.Rules;
        private Team Mine => Session.Team;

        public string Message => _message;

        // ── 조작 (테스트도 이 메서드를 부른다) ──

        // 홈에서도 부르므로 이 페이지가 아직 그려지지 않았어도 된다
        public void Begin(Shell shell)
        {
            _shell = shell;
            Session.BeginOffseason();
            Say(null);
        }

        public void Advance(bool decideForHuman)
        {
            OffseasonPhase before = Off.Phase;
            var rosterBefore = new HashSet<int>(Mine.Roster.Select(p => p.Id));
            AdvanceResult r = Off.Advance(decideForHuman);
            if (!r.Moved) Say(WaitingMessage(before), bad: true);
            else if (before == OffseasonPhase.FreeAgency) Say(SignedMessage(rosterBefore));
            else Say(null);
        }

        public void Decide(int playerId, bool exercise)
        {
            Off.DecideTeamOption(playerId, exercise);
            Say(null);
        }

        // 우리 차례면 지명하고, 다음 우리 차례(또는 드래프트 끝)까지 AI 지명을 진행한다
        public void Pick(int playerId)
        {
            UiSound.MarkSelect();
            Off.HumanPick(playerId);
            Off.Advance();
            Say(null);
        }

        public void SelectAgent(int playerId)
        {
            FreeAgentInfo a = Off.Market.Find(playerId);
            _selectedAgent = playerId;
            _offer = a == null ? 0 : Off.Market.Reservation(a);
            _offerYears = a?.AskingYears ?? 1;
            Say(null);
        }

        public void StepOffer(long delta)
        {
            _offer = System.Math.Max(CapMath.MinSalary(Rules, 0), _offer + delta);
            _shell.Rebuild();
        }

        public void SetOfferYears(int years)
        {
            _offerYears = years;
            _shell.Rebuild();
        }

        public bool SendOffer()
        {
            SigningCheck check = Off.Offer(_selectedAgent, _offer, _offerYears);
            Say(check.Ok ? $"제안 보냄 ({Method(check.Method.Value)}). 다음 라운드에 선수가 고른다." : SigningError(check.Error), bad: !check.Ok);
            return check.Ok;
        }

        public void Withdraw(int playerId)
        {
            Off.Market.Withdraw(Session.TeamId, playerId);
            Say(null);
        }

        public void Waive(int playerId)
        {
            string name = Mine.Roster.First(p => p.Id == playerId).KoreanName;
            Off.Waive(playerId);
            Say($"{name} 방출 (남은 연봉은 데드 머니)");
        }

        public void SignMinimum(int playerId)
        {
            string name = Session.League.FreeAgents.First(p => p.Id == playerId).KoreanName;
            Off.SignMinimum(playerId);
            Say($"{name} 최저 연봉 1년 영입");
        }

        public void StartNextSeason()
        {
            Session.StartNextSeason();
            _message = null;
            _selectedAgent = -1;
            _shell.Navigate(Page.Home);
        }

        private void Say(string message, bool bad = false)
        {
            _message = message;
            _messageBad = bad;
            _shell.Rebuild();
        }

        // ── 그리기 ──

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            if (Off == null)
            {
                NotYet();
                return;
            }
            Header();
            switch (Off.Phase)
            {
                case OffseasonPhase.TeamOptions: OptionsBody(); break;
                case OffseasonPhase.Draft: DraftBody(); break;
                case OffseasonPhase.FreeAgency: FreeAgencyBody(); break;
                case OffseasonPhase.RosterCuts: RosterCutsBody(); break;
                default: CompleteBody(); break;
            }
        }

        private void NotYet()
        {
            Ui.Label(_content, "Title", "오프시즌", Shell.Left, 58f, 900f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            string text = Session.Owner.Fired ? "구단주에게 경질되어 커리어가 끝났다."
                : Session.IsFinished ? "시즌이 끝났다. 오프시즌을 시작하면 옵션 결정 → 드래프트 → FA → 로스터 정리 순서로 진행한다."
                : "시즌이 끝나면 열린다. 옵션 결정 → 드래프트 → FA → 로스터 정리 → 성장·노화 순서로 진행한다.";
            Ui.Label(_content, "NotYet", text, Shell.Left, TopY, 1200f, 60f, 18, _t.Sub);
            if (Session.CanBeginOffseason)
            {
                Ui.Button(_content, "Begin", "오프시즌 시작", Shell.Left, TopY + 80f, 280f, 56f, _t.Accent, _t.OnAccent, 12, () => Begin(_shell), fontSize: 18);
            }
        }

        private void Header()
        {
            int current = (int)Off.Phase;
            string steps = string.Join("  →  ", Steps.Select((s, i) =>
                i == current ? $"<color=#{Hex(_t.AccentText)}><b>{s}</b></color>" : i < current ? $"<color=#{Hex(_t.Muted)}>{s} ✓</color>" : s));
            Ui.Label(_content, "Steps", steps, Shell.Left, 32f, 1000f, 24f, 15, _t.Sub);
            Ui.Label(_content, "Title", $"오프시즌 <size=28><color=#{Hex(_t.Muted)}>시즌 {Session.Year} → {Session.Year + 1}</color></size>",
                Shell.Left, 58f, 900f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));

            (string primary, UnityAction act, string secondary, UnityAction alt) = Actions();
            Ui.Button(_content, "Primary", primary, Shell.Right - 300f, 60f, 300f, 54f, _t.Accent, _t.OnAccent, 12, act, fontSize: 17);
            if (secondary != null) Ui.Button(_content, "Secondary", secondary, Shell.Right - 540f, 60f, 228f, 54f, _t.Panel, _t.Text, 12, alt, _t.Line2, 15);
            if (_message != null)
            {
                Ui.Label(_content, "Message", _message, Shell.Left, TopY + BodyH + 10f, 1500f, 24f, 15, _messageBad ? _t.Bad : _t.Good,
                    TextAnchor.UpperLeft, FontStyle.Bold);
            }
        }

        private (string, UnityAction, string, UnityAction) Actions()
        {
            switch (Off.Phase)
            {
                case OffseasonPhase.TeamOptions:
                    return ("결정 완료 → 드래프트", () => Advance(false), "남은 결정 AI에 맡기기", () => Advance(true));
                case OffseasonPhase.Draft:
                    return (Off.IsHumanOnTheClock ? "우리 차례: 아래에서 지명" : "드래프트 진행", Off.IsHumanOnTheClock ? (UnityAction)null : () => Advance(false),
                        "남은 지명 AI에 맡기기", () => Advance(true));
                case OffseasonPhase.FreeAgency:
                    return ($"다음 라운드 ({Off.Market.Round + 1}/{Off.Market.TotalRounds})", () => Advance(false), null, null);
                case OffseasonPhase.RosterCuts:
                    return ("로스터 확정 → 성장·노화", () => Advance(false), "AI에 맡기기", () => Advance(true));
                default:
                    return ("다음 시즌 시작", StartNextSeason, null, null);
            }
        }

        // ── 옵션 결정 ──

        private void OptionsBody()
        {
            Transform c = Ui.Card(_content, "Options", Shell.Left, TopY, MainW, BodyH, _t).transform;
            Ui.Label(c, "Title", "팀 옵션 결정", 24f, 18f, 400f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Help", "행사하면 마지막 해 연봉으로 1년 더 붙잡고, 거절하면 FA가 된다.", 24f, 52f, MainW - 48f, 20f, 14, _t.Muted);
            IReadOnlyList<OptionDecision> options = Off.HumanTeamOptions;
            if (options.Count == 0) Ui.Label(c, "None", "결정할 팀 옵션이 없다.", 24f, 92f, 600f, 24f, 16, _t.Sub);
            for (int i = 0; i < options.Count; i++)
            {
                OptionDecision d = options[i];
                float y = 92f + i * 56f;
                Player p = d.Player;
                int id = p.Id;
                Ui.Label(c, $"Name{i}", $"{p.KoreanName}  <size=13><color=#{Hex(_t.Muted)}>{p.PositionLabel} · {p.Age}세 · 종합 {p.DisplayOvr} · 잠재력 {p.DisplayPotential}</color></size>",
                    24f, y, 560f, 48f, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"Salary{i}", Labels.Money(d.OptionSalary), 590f, y, 110f, 48f, 15, _t.Text, TextAnchor.MiddleRight);
                Choice(c, $"Exercise {id}", "행사", 720f, y, d.Exercised == true, () => Decide(id, true));
                Choice(c, $"Decline {id}", "거절", 850f, y, d.Exercised == false, () => Decide(id, false));
            }
            ExpiringCard();
        }

        private void Choice(Transform c, string name, string label, float x, float y, bool on, UnityAction act)
        {
            Ui.Button(c, name, label, x, y + 4f, 120f, 40f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Sub, 10, act, on ? (Color?)null : _t.Line2, 15);
        }

        // 계약이 끝나 FA로 나가는 우리 선수 (옵션 없는 마지막 해)
        private void ExpiringCard()
        {
            Transform c = Ui.Card(_content, "Expiring", SideX, TopY, SideW, BodyH, _t).transform;
            Ui.Label(c, "Title", "계약 만료로 FA가 되는 선수", 24f, 18f, SideW - 48f, 26f, 18, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            var expiring = Mine.Roster.Where(p => Session.League.Contracts.Of(p.Id) is Contract k && k.YearsRemaining == 1 && k.FinalYearOption == ContractOption.None)
                .OrderByDescending(p => p.DisplayOvr).ToList();
            Ui.Label(c, "Help", "버드 권리가 있으면 FA 단계에서 캡을 넘겨도 재계약할 수 있다.", 24f, 50f, SideW - 48f, 40f, 13, _t.Muted);
            if (expiring.Count == 0) Ui.Label(c, "None", "없음", 24f, 96f, 300f, 22f, 15, _t.Sub);
            for (int i = 0; i < expiring.Count; i++)
            {
                Player p = expiring[i];
                bool bird = Session.League.Contracts.HasBirdRights(p.Id, Rules);
                Ui.Label(c, $"Exp{i}", $"{p.KoreanName} · {p.PositionLabel} · {p.Age}세 · 종합 {p.DisplayOvr}{(bird ? " · 버드" : "")}", 24f, 96f + i * 34f, SideW - 48f, 26f, 15, _t.Text);
            }
        }

        // ── 드래프트 ──

        private void DraftBody()
        {
            DraftBoard board = Off.Draft;
            Transform c = Ui.Card(_content, "Board", Shell.Left, TopY, MainW, BodyH, _t).transform;
            Ui.Label(c, "Title", "신인 후보", 24f, 18f, 300f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            string clock = Off.IsHumanOnTheClock ? $"우리 차례: 전체 {board.Current.Number}순위" : NextOurPick(board);
            Ui.Label(c, "Clock", clock, MainW - 524f, 22f, 500f, 24f, 15, Off.IsHumanOnTheClock ? _t.AccentText : _t.Muted, TextAnchor.UpperRight, FontStyle.Bold);
            Columns(c, 60f, ("이름", 24f, 300f), ("포지션", 330f, 80f), ("나이", 420f, 50f), ("종합", 480f, 50f), ("잠재력", 540f, 60f));

            List<Player> prospects = board.Available.Take(ListedAgents).ToList();
            for (int i = 0; i < prospects.Count; i++)
            {
                Player p = prospects[i];
                float y = 88f + i * (RowH + 2f);
                int id = p.Id;
                Ui.Label(c, $"Pros{i}", p.KoreanName, 24f, y, 300f, RowH, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"PosP{i}", p.PositionLabel, 330f, y, 80f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
                Ui.Label(c, $"AgeP{i}", p.Age.ToString(), 420f, y, 50f, RowH, 14, _t.Sub, TextAnchor.MiddleRight);
                Ui.Label(c, $"OvrP{i}", p.DisplayOvr.ToString(), 480f, y, 50f, RowH, 17, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
                Ui.Label(c, $"PotP{i}", p.DisplayPotential.ToString(), 540f, y, 60f, RowH, 17, _t.AccentText, TextAnchor.MiddleRight, FontStyle.Bold);
                Ui.Button(c, $"Pick {id}", "지명", MainW - 144f, y + 2f, 120f, RowH - 4f, _t.Accent, _t.OnAccent, 8,
                    Off.IsHumanOnTheClock ? () => Pick(id) : (UnityAction)null, fontSize: 14);
            }
            PickOrderCard(board);
        }

        private string NextOurPick(DraftBoard board)
        {
            DraftPick next = board.Picks.Skip(board.CurrentIndex).FirstOrDefault(p => p.TeamId == Session.TeamId);
            return next == null ? "남은 우리 지명 없음" : $"다음 우리 지명: 전체 {next.Number}순위 ({next.Round}라운드)";
        }

        private void PickOrderCard(DraftBoard board)
        {
            Transform c = Ui.Card(_content, "Order", SideX, TopY, SideW, BodyH, _t).transform;
            Ui.Label(c, "Title", "지명 순서", 24f, 18f, SideW - 48f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            int from = System.Math.Max(0, board.CurrentIndex - 6);
            List<DraftPick> window = board.Picks.Skip(from).Take(19).ToList();
            for (int i = 0; i < window.Count; i++)
            {
                DraftPick pick = window[i];
                bool ours = pick.TeamId == Session.TeamId;
                bool now = pick == board.Current;
                string who = pick.PlayerId.HasValue ? NameOf(pick.PlayerId.Value) : now ? "← 지명 중" : "";
                Color color = ours ? _t.Home : now ? _t.AccentText : pick.PlayerId.HasValue ? _t.Sub : _t.Muted;
                Ui.Label(c, $"Pick{i}", $"{pick.Number,2}. {Session.League.Teams[pick.TeamId].Identity.Abbr}   {who}", 24f, 60f + i * 40f, SideW - 48f, 34f, 15,
                    color, TextAnchor.MiddleLeft, ours || now ? FontStyle.Bold : FontStyle.Normal);
            }
        }

        private string NameOf(int playerId) =>
            Session.League.TeamOf(playerId)?.Roster.First(p => p.Id == playerId).KoreanName
            ?? Session.League.FreeAgents.FirstOrDefault(p => p.Id == playerId)?.KoreanName ?? $"#{playerId}";

        // ── FA ──

        private void FreeAgencyBody()
        {
            FreeAgencyMarket market = Off.Market;
            Transform c = Ui.Card(_content, "Agents", Shell.Left, TopY, MainW, BodyH, _t).transform;
            Ui.Label(c, "Title", $"FA 시장 · {market.Round + 1}/{market.TotalRounds}라운드", 24f, 18f, 400f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Help", "요구액은 라운드마다 내려간다. 마지막 라운드는 최저 연봉.", 24f, 50f, 500f, 20f, 13, _t.Muted);
            for (int i = 0; i < PositionFilters.Length; i++)
            {
                string pos = PositionFilters[i];
                bool on = pos == _positionFilter;
                Ui.Button(c, $"Pos {pos}", pos, MainW - 24f - (PositionFilters.Length - i) * 66f, 18f, 60f, 32f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Sub, 8,
                    () => { _positionFilter = pos; _shell.Rebuild(); }, fontSize: 13);
            }
            Columns(c, 78f, ("선수", 24f, 300f), ("포지션", 330f, 70f), ("나이", 400f, 44f), ("종합", 450f, 50f), ("잠재력", 506f, 56f), ("요구액", 570f, 90f),
                ("연수", 666f, 44f), ("전 소속", 720f, 120f));

            List<FreeAgentInfo> agents = market.Agents.Where(a => _positionFilter == "전체" || a.Player.Primary.ToString() == _positionFilter)
                .OrderByDescending(a => a.Player.DisplayOvr).ThenBy(a => a.Player.Id).Take(ListedAgents).ToList();
            for (int i = 0; i < agents.Count; i++) AgentRow(c, agents[i], 104f + i * (RowH + 2f));
            OfferCard(market);
        }

        private void Columns(Transform c, float y, params (string head, float x, float w)[] cols)
        {
            foreach (var col in cols) Ui.Label(c, $"Head {col.head}", col.head, col.x, y, col.w, 20f, 13, _t.Muted);
        }

        private void AgentRow(Transform c, FreeAgentInfo a, float y)
        {
            Player p = a.Player;
            int id = p.Id;
            bool on = id == _selectedAgent;
            Button row = Ui.Button(c, $"Agent {id}", "", 12f, y, MainW - 24f, RowH, on ? _t.RowHi : _t.Panel, _t.Text, 8, () => SelectAgent(id));
            if (on) Ui.Rect(row.transform, "Mark", 0f, 6f, 3f, RowH - 12f, _t.Accent);
            Transform r = row.transform;
            bool ours = a.PreviousTeamId == Session.TeamId;
            string from = a.PreviousTeamId < 0 ? "미지명" : Session.League.Teams[a.PreviousTeamId].Identity.Abbr;
            Ui.Label(r, "Name", ours ? $"{p.KoreanName}  <size=12><color=#{Hex(_t.AccentText)}>우리 팀 · 사기 {a.Morale}</color></size>" : p.KoreanName, 12f, 0f, 300f, RowH, 15, _t.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Pos", p.PositionLabel, 318f, 0f, 70f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(r, "Age", p.Age.ToString(), 388f, 0f, 44f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(r, "Ovr", p.DisplayOvr.ToString(), 438f, 0f, 50f, RowH, 17, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Pot", p.DisplayPotential.ToString(), 494f, 0f, 56f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(r, "Ask", Labels.Money(Off.Market.Reservation(a)), 558f, 0f, 90f, RowH, 15, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(r, "Years", $"{a.AskingYears}년", 654f, 0f, 44f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(r, "From", from, 708f, 0f, 120f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
        }

        private void OfferCard(FreeAgencyMarket market)
        {
            Transform c = Ui.Card(_content, "Offer", SideX, TopY, SideW, BodyH, _t).transform;
            long payroll = CapMath.TeamSalary(Session.League.Contracts, Mine);
            Ui.Label(c, "Cap", $"우리 연봉 {Labels.Money(payroll)} · 캡 여유 {Labels.Money(CapMath.CapSpace(payroll, Rules))} · 로스터 {Mine.Roster.Count}명",
                24f, 18f, SideW - 48f, 22f, 14, _t.Muted);

            FreeAgentInfo a = _selectedAgent < 0 ? null : market.Find(_selectedAgent);
            if (a == null) Ui.Label(c, "Pick", "왼쪽에서 선수를 고르면 제안을 만들 수 있다.", 24f, 56f, SideW - 48f, 24f, 16, _t.Sub);
            else OfferEditor(c, a);
            OurOffers(c, market, 430f);
        }

        private void OfferEditor(Transform c, FreeAgentInfo a)
        {
            Player p = a.Player;
            Ui.Label(c, "Name", p.KoreanName, 24f, 52f, SideW - 48f, 34f, 26, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Meta", $"{p.PositionLabel} · {p.Age}세 · 종합 {p.DisplayOvr} · 이번 라운드 요구액 {Labels.Money(Off.Market.Reservation(a))} · {a.AskingYears}년",
                24f, 90f, SideW - 48f, 20f, 14, _t.Muted);
            if (a.BirdTeamId == Session.TeamId) Ui.Label(c, "Bird", "버드 권리: 캡을 넘겨도 재계약할 수 있다", 24f, 112f, SideW - 48f, 20f, 13, _t.Good, TextAnchor.UpperLeft, FontStyle.Bold);

            Ui.Label(c, "SalaryTitle", "첫해 연봉", 24f, 144f, 200f, 20f, 14, _t.Sub);
            Ui.Button(c, "Down", "−", 24f, 170f, 56f, 52f, _t.Panel2, _t.Text, 10, () => StepOffer(-OfferStep), _t.Line2, 24);
            Ui.Label(c, "Amount", Labels.Money(_offer), 90f, 170f, SideW - 228f, 52f, 34, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Button(c, "Up", "+", SideW - 80f, 170f, 56f, 52f, _t.Panel2, _t.Text, 10, () => StepOffer(OfferStep), _t.Line2, 24);

            Ui.Label(c, "YearsTitle", "계약 연수", 24f, 236f, 200f, 20f, 14, _t.Sub);
            float w = (SideW - 48f - 32f) / 5f;
            for (int y = 1; y <= 5; y++)
            {
                int years = y;
                bool on = years == _offerYears;
                Ui.Button(c, $"Years {y}", $"{y}년", 24f + (y - 1) * (w + 8f), 262f, w, 44f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Sub, 8,
                    () => SetOfferYears(years), on ? (Color?)null : _t.Line2, 15);
            }
            Ui.Button(c, "Send", "제안 보내기", 24f, 324f, SideW - 48f, 54f, _t.Accent, _t.OnAccent, 12, () => SendOffer(), fontSize: 18);
            Ui.Label(c, "Rule", "다음 라운드에 선수가 받아들일 만한 제안 중 가장 좋은 것을 고른다 (금액 → 29세 이상은 연수 → 우승 도전 팀 → 원소속 팀).",
                24f, 384f, SideW - 48f, 40f, 12, _t.Muted);
        }

        private void OurOffers(Transform c, FreeAgencyMarket market, float y)
        {
            Ui.Label(c, "OffersTitle", "이번 라운드 우리 제안", 24f, y, SideW - 48f, 24f, 16, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            IReadOnlyList<ContractOffer> offers = market.OffersBy(Session.TeamId);
            if (offers.Count == 0) Ui.Label(c, "NoOffers", "아직 없음", 24f, y + 32f, 300f, 22f, 14, _t.Muted);
            for (int i = 0; i < offers.Count; i++)
            {
                ContractOffer o = offers[i];
                int id = o.PlayerId;
                float ry = y + 32f + i * 44f;
                Ui.Label(c, $"Offer{i}", $"{NameOf(id)} · {Labels.Money(o.FirstYear)} · {o.Years}년", 24f, ry, SideW - 170f, 38f, 15, _t.Text, TextAnchor.MiddleLeft);
                Ui.Button(c, $"Withdraw {id}", "취소", SideW - 124f, ry + 2f, 100f, 34f, _t.Panel2, _t.Text, 8, () => Withdraw(id), _t.Line2, 14);
            }
        }

        // ── 로스터 정리 ──

        private void RosterCutsBody()
        {
            Transform c = Ui.Card(_content, "Roster", Shell.Left, TopY, MainW, BodyH, _t).transform;
            int n = Mine.Roster.Count;
            bool ok = n >= Rules.MinRoster && n <= Rules.MaxRoster;
            Ui.Label(c, "Title", "우리 로스터", 24f, 18f, 300f, 28f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Count", $"{n}명 ({Rules.MinRoster}~{Rules.MaxRoster}명이어야 한다)", MainW - 424f, 22f, 400f, 24f, 15, ok ? _t.Good : _t.Bad,
                TextAnchor.UpperRight, FontStyle.Bold);
            List<Player> players = Mine.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                int id = p.Id;
                float y = 60f + i * (RowH + 4f);
                Contract k = Session.League.Contracts.Of(p.Id);
                string pay = k == null ? "-" : $"{Labels.Money(k.CurrentSalary)} · {k.YearsRemaining}년";
                Ui.Label(c, $"P{i}", $"{p.KoreanName}  <size=13><color=#{Hex(_t.Muted)}>{p.PositionLabel} · {p.Age}세 · 종합 {p.DisplayOvr}</color></size>", 24f, y, 520f, RowH, 15,
                    _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"Pay{i}", pay, 560f, y, 260f, RowH, 14, _t.Sub, TextAnchor.MiddleLeft);
                Ui.Button(c, $"Waive {id}", "방출", MainW - 144f, y + 2f, 120f, RowH - 4f, _t.Panel2, _t.Bad, 8, () => Waive(id), _t.Line2, 14);
            }
            FreePoolCard();
        }

        private void FreePoolCard()
        {
            Transform c = Ui.Card(_content, "Pool", SideX, TopY, SideW, BodyH, _t).transform;
            Ui.Label(c, "Title", "남은 FA · 최저 연봉 1년", 24f, 18f, SideW - 48f, 28f, 20, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            bool canSign = Mine.Roster.Count < Rules.MaxRoster;
            List<Player> pool = Session.League.FreeAgents.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).Take(ListedAgents).ToList();
            for (int i = 0; i < pool.Count; i++)
            {
                Player p = pool[i];
                int id = p.Id;
                float y = 60f + i * (RowH + 4f);
                Ui.Label(c, $"F{i}", $"{p.KoreanName}  <size=13><color=#{Hex(_t.Muted)}>{p.PositionLabel} · {p.Age}세 · 종합 {p.DisplayOvr}</color></size>", 24f, y, SideW - 180f, RowH, 15,
                    _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Button(c, $"Sign {id}", "영입", SideW - 124f, y + 2f, 100f, RowH - 4f, _t.Accent, _t.OnAccent, 8,
                    canSign ? () => SignMinimum(id) : (UnityAction)null, fontSize: 14);
            }
        }

        // ── 완료 ──

        private void CompleteBody()
        {
            Transform c = Ui.Card(_content, "Done", Shell.Left, TopY, MainW, BodyH, _t).transform;
            Ui.Label(c, "Title", $"시즌 {Session.Year + 1} 준비 완료", 24f, 18f, 600f, 34f, 26, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            Ui.Label(c, "Help", "모든 선수가 한 살 먹고 성장·노화했다. 다음 시즌을 시작하면 구단주가 새 목표를 정한다.", 24f, 60f, MainW - 48f, 22f, 15, _t.Sub);
            List<Player> players = Mine.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                Ui.Label(c, $"P{i}", $"{p.KoreanName}  <size=13><color=#{Hex(_t.Muted)}>{p.PositionLabel} · {p.Age}세 · 잠재력 {p.DisplayPotential}</color></size>", 24f, 100f + i * 48f, 600f, 40f,
                    16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"Ovr{i}", $"종합 {p.DisplayOvr}", MainW - 184f, 100f + i * 48f, 160f, 40f, 17, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }

        // ── 한글 문구 ──

        private string WaitingMessage(OffseasonPhase phase)
        {
            switch (phase)
            {
                case OffseasonPhase.TeamOptions:
                    return "결정하지 않은 팀 옵션이 있다: " + string.Join(", ", Off.HumanTeamOptions.Where(o => o.Exercised == null).Select(o => o.Player.KoreanName));
                case OffseasonPhase.Draft:
                    return "우리 차례다. 신인을 지명한다.";
                case OffseasonPhase.RosterCuts:
                    int n = Mine.Roster.Count;
                    return n > Rules.MaxRoster ? $"로스터가 {n}명이다. {Rules.MaxRoster}명까지 방출해야 한다."
                        : $"로스터가 {n}명이다. {Rules.MinRoster}명까지 영입하거나 AI에 맡긴다.";
                default:
                    return "진행할 수 없다";
            }
        }

        private string SignedMessage(HashSet<int> before)
        {
            var signed = Mine.Roster.Where(p => !before.Contains(p.Id)).Select(p => p.KoreanName).ToList();
            return signed.Count == 0 ? "이번 라운드에 영입한 선수가 없다." : $"영입: {string.Join(", ", signed)}";
        }

        private static string Method(SigningMethod m) => m switch
        {
            SigningMethod.BirdRights => "버드 권리",
            SigningMethod.CapRoom => "캡 여유",
            SigningMethod.NonTaxpayerMle => "논택스페이어 MLE",
            SigningMethod.TaxpayerMle => "택스페이어 MLE",
            SigningMethod.RoomException => "룸 예외",
            SigningMethod.Minimum => "최저 연봉",
            _ => m.ToString(),
        };

        // SigningRules·FreeAgencyMarket의 영어 사유 → 한글 (모르는 문구는 그대로)
        public static string SigningError(string error)
        {
            if (error == null) return "제안할 수 없다";
            Match m;
            if ((m = Regex.Match(error, @"contract length must be 1-(\d+) years")).Success) return $"계약 기간은 1~{m.Groups[1].Value}년이어야 한다";
            if ((m = Regex.Match(error, @"below the minimum salary \((.+)\)")).Success) return $"최저 연봉({m.Groups[1].Value})보다 적다";
            if ((m = Regex.Match(error, @"above the maximum salary \((.+)\)")).Success) return $"최고 연봉({m.Groups[1].Value})을 넘는다";
            if ((m = Regex.Match(error, @"roster is full \((\d+)\)")).Success) return $"로스터가 꽉 찼다 ({m.Groups[1].Value}명, 대기 중인 제안 포함)";
            if ((m = Regex.Match(error, @"^payroll (\S+): no cap space or exception covers (\S+) x (\d+)y")).Success)
                return $"연봉 총액 {m.Groups[1].Value}: {m.Groups[2].Value} × {m.Groups[3].Value}년을 받아 줄 캡 여유나 예외 조항이 없다";
            if (error == "free agency is over") return "FA 기간이 끝났다";
            return error;
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
