using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Roster
{
    public enum RosterTab
    {
        Roster,
        FreeAgents,
    }

    // 로스터·훈련 (디자인 캔버스의 Roster.dc.html): 선수 표(계약·컨디션·사기), 주간 훈련 분야·강도, 고른 선수의 능력치 19종.
    // 시즌 중(프리시즌·정규 시즌) 방출(두 번 눌러 확인)과 FA 최저 연봉 영입
    public sealed class RosterPage : IPage
    {
        private const float TableX = Shell.Left;
        private const float TableW = 1060f;
        private const float TopY = 140f;
        private const float TableH = 860f;
        private const float SideX = TableX + TableW + 20f;
        private const float SideW = Shell.Right - SideX;
        private const float RowH = 50f;
        private const int RatingRowsPerColumn = 10;
        private const int AgentsShown = 16;

        // FA 표 열
        private static readonly (string head, float x, float w, bool right)[] AgentColumns =
        {
            ("#", 16f, 36f, false), ("선수", 56f, 260f, false), ("포지션", 320f, 64f, false), ("나이", 388f, 40f, true),
            ("종합", 440f, 46f, true), ("잠재력", 494f, 50f, true), ("경력", 556f, 50f, true), ("최저 연봉 1년", 630f, 120f, true),
        };

        // 표 열: (머리글, x, 너비, 오른쪽 정렬)
        private static readonly (string head, float x, float w, bool right)[] Columns =
        {
            ("#", 16f, 36f, false), ("선수", 56f, 220f, false), ("포지션", 280f, 64f, false), ("나이", 344f, 40f, true),
            ("종합", 388f, 46f, true), ("잠재력", 438f, 50f, true), ("출전(분)", 494f, 54f, true), ("컨디션", 572f, 124f, false),
            ("사기", 702f, 44f, true), ("올해 연봉", 752f, 76f, true), ("계약", 846f, 198f, false),
        };

        private static readonly TrainingFocus[] Focuses =
        {
            TrainingFocus.Balanced, TrainingFocus.Shooting, TrainingFocus.Defense,
            TrainingFocus.Conditioning, TrainingFocus.Playmaking, TrainingFocus.Rebounding,
        };

        private static readonly TrainingIntensity[] Intensities = { TrainingIntensity.Light, TrainingIntensity.Normal, TrainingIntensity.Hard };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        private int _armedWaive;   // 방출 확인을 기다리는 선수 (0 = 없음)
        private string _message;
        private bool _messageBad;

        public int SelectedPlayerId { get; private set; }
        public int SelectedAgentId { get; private set; }
        public RosterTab Tab { get; private set; }
        public string Message => _message;

        private CareerSession Session => _shell.Session;
        private Season Season => Session.Season;

        public void Select(int playerId)
        {
            SelectedPlayerId = playerId;
            _shell.Rebuild();
        }

        public void SelectTab(RosterTab tab)
        {
            UiSound.MarkSelect();
            Tab = tab;
            _armedWaive = 0;
            _message = null;
            _shell.Rebuild();
        }

        public void SelectAgent(int playerId)
        {
            SelectedAgentId = playerId;
            _shell.Rebuild();
        }

        // 첫 번째 누르면 확인을 묻고, 두 번째에 방출한다
        public void Waive(int playerId)
        {
            if (_armedWaive != playerId)
            {
                _armedWaive = playerId;
                Contract c = Session.League.Contracts.Of(playerId);
                string dead = c == null ? "" : $" 남은 연봉 {Labels.Money(c.TotalRemaining)}은 데드 머니로 계속 나간다.";
                Say($"{NameOf(playerId)} 방출?{dead} 한 번 더 누르면 방출한다.", bad: true);
                return;
            }
            _armedWaive = 0;
            string name = NameOf(playerId);
            Season.WaivePlayer(playerId);
            Say($"{name}을(를) 방출했다. FA 영입 탭에서 다시 데려올 수 있다.");
        }

        public void Sign(int playerId)
        {
            string name = NameOf(playerId);
            Season.SignFreeAgent(playerId);
            SelectedPlayerId = playerId;
            Say($"{name}을(를) 최저 연봉 1년 계약으로 영입했다.");
        }

        private string NameOf(int playerId) =>
            Session.Team.Roster.Concat(Session.League.FreeAgents).First(p => p.Id == playerId).KoreanName;

        private void Say(string message, bool bad = false)
        {
            _message = message;
            _messageBad = bad;
            _shell.Rebuild();
        }

        // 막는 이유 (한글). 가능하면 null
        public string BlockReason(RosterMoveBlock block)
        {
            LeagueRules r = Session.League.Rules;
            switch (block)
            {
                case RosterMoveBlock.None: return null;
                case RosterMoveBlock.NotNow: return "플레이오프·시즌이 끝난 뒤에는 방출·영입할 수 없다 (오프시즌 로스터 정리에서 한다).";
                case RosterMoveBlock.RosterAtMinimum: return $"최소 {r.MinRoster}명이라 더 방출할 수 없다. 먼저 FA를 영입한다.";
                case RosterMoveBlock.RosterFull: return $"로스터가 {r.MaxRoster}명으로 꽉 찼다. 먼저 방출한다.";
                default: return "지금은 할 수 없다.";
            }
        }

        public void SetTraining(TrainingFocus focus, TrainingIntensity intensity)
        {
            Season.SetTraining(Session.TeamId, new TrainingPlan(focus, intensity));
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            List<Player> players = Session.Team.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
            if (players.All(p => p.Id != SelectedPlayerId)) SelectedPlayerId = players[0].Id; // 트레이드 등으로 빠졌으면 첫 선수

            List<Player> agents = Session.League.FreeAgents.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).Take(AgentsShown).ToList();
            if (agents.All(p => p.Id != SelectedAgentId)) SelectedAgentId = agents.Count == 0 ? 0 : agents[0].Id;

            int injured = Season.InjuredPlayers(Session.TeamId).Count;
            Ui.Label(_content, "Sub", $"{players.Count}명 · 팀 연봉 {Labels.Money(Session.Payroll)} · 부상 {injured}명", Shell.Left, 32f, 900f, 22f, 15, _t.Muted);
            Ui.Label(_content, "Title", "로스터", Shell.Left, 58f, 600f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            Tabs();

            string note;
            if (Tab == RosterTab.Roster)
            {
                Player selected = players.First(p => p.Id == SelectedPlayerId);
                RosterActions(selected);
                Table(players);
                note = BlockReason(Season.CheckWaive(selected.Id))
                    ?? "사기: 리그에서 팀 내 순위가 같은 선수들보다 얼마나 더(덜) 뛰었는지 + 팀 성적. 25 미만이면 FA 때 팀을 떠나려 한다.";
                PlayerCard(selected);
            }
            else
            {
                Player agent = agents.FirstOrDefault(p => p.Id == SelectedAgentId);
                AgentTable(agents);
                note = agent == null ? "영입할 수 있는 FA가 없다." : BlockReason(Season.CheckSign(agent.Id))
                    ?? $"FA {Session.League.FreeAgents.Count}명 중 종합 상위 {agents.Count}명. 시즌 중 영입은 최저 연봉 1년 계약이다.";
                if (agent != null) PlayerCard(agent);
            }
            if (_message != null) note = _message;
            Ui.Label(_content, "Note", note, TableX, TopY + TableH + 12f, TableW, 20f, 13, _message == null ? _t.Muted : _messageBad ? _t.Bad : _t.Good,
                TextAnchor.UpperLeft, _message != null ? FontStyle.Bold : FontStyle.Normal);
            TrainingCard();
        }

        private void Tabs()
        {
            (string label, RosterTab tab)[] tabs = { ("로스터", RosterTab.Roster), ($"FA 영입 ({Session.League.FreeAgents.Count})", RosterTab.FreeAgents) };
            float w = (SideW - 8f) / 2f;
            for (int i = 0; i < tabs.Length; i++)
            {
                RosterTab tab = tabs[i].tab;
                bool on = tab == Tab;
                Ui.Button(_content, $"Tab {tab}", tabs[i].label, SideX + i * (w + 8f), 70f, w, 48f, on ? _t.Accent : _t.Panel, on ? _t.OnAccent : _t.Sub, 12,
                    () => SelectTab(tab), on ? (Color?)null : _t.Line2, 16);
            }
        }

        // 고른 선수: 방출(두 번 눌러 확인), 트레이드 매물로
        private void RosterActions(Player selected)
        {
            int id = selected.Id;
            bool armed = _armedWaive == id;
            bool canWaive = Season.CheckWaive(id) == RosterMoveBlock.None;
            Ui.Button(_content, "Waive", armed ? "방출 확인" : "방출", TableX + TableW - 470f, 70f, 160f, 48f, armed ? _t.Bad : _t.Panel, armed ? _t.OnAccent : _t.Bad, 12,
                canWaive ? () => Waive(id) : (UnityEngine.Events.UnityAction)null, armed ? (Color?)null : _t.Line2, 15);
            Ui.Button(_content, "OfferTrade", $"트레이드 매물로: {selected.KoreanName}", TableX + TableW - 300f, 70f, 300f, 48f, _t.Panel, _t.Text, 12,
                Season.TradesAllowed ? () => ((Trade.TradePage)_shell.PageOf(Page.Trade)).Offer(_shell, id) : (UnityEngine.Events.UnityAction)null,
                _t.Line2, 15);
        }

        // ── FA 표 ──

        private void AgentTable(List<Player> agents)
        {
            Transform c = Ui.Card(_content, "Agents", TableX, TopY, TableW, TableH, _t).transform;
            foreach (var col in AgentColumns)
            {
                Ui.Label(c, $"Head {col.head}", col.head, col.x, 14f, col.w, 22f, 13, _t.Muted, col.right ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            }
            Ui.Rect(c, "HeadLine", 12f, 42f, TableW - 24f, 1f, _t.Line);
            for (int i = 0; i < agents.Count; i++) AgentRow(c, agents[i], i + 1, 48f + i * RowH);
        }

        private void AgentRow(Transform c, Player p, int rank, float y)
        {
            bool selected = p.Id == SelectedAgentId;
            int id = p.Id;
            Button row = Ui.Button(c, $"Agent {p.Id}", "", 8f, y, TableW - 16f, RowH - 4f, selected ? _t.RowHi : _t.Panel, _t.Text, 8, () => SelectAgent(id));
            if (selected) Ui.Rect(row.transform, "Mark", 0f, 6f, 3f, RowH - 16f, _t.Accent);
            Transform r = row.transform;
            long min = Session.League.Rules == null ? 0 : CapMath.MinSalary(Session.League.Rules, p.YearsPro);
            string[] cells =
            {
                rank.ToString(), p.KoreanName, p.PositionLabel, p.Age.ToString(), p.DisplayOvr.ToString(), p.DisplayPotential.ToString(), $"{p.YearsPro}년", Labels.Money(min),
            };
            for (int k = 0; k < AgentColumns.Length; k++)
            {
                var col = AgentColumns[k];
                Ui.Label(r, $"Cell {col.head}", cells[k], col.x - 8f, 0f, col.w, RowH - 4f, k == 4 ? 18 : 15, k == 0 || k == 2 ? _t.Sub : _t.Text,
                    col.right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, k == 1 || k == 4 ? FontStyle.Bold : FontStyle.Normal);
            }
            bool canSign = Season.CheckSign(id) == RosterMoveBlock.None;
            Ui.Button(r, $"Sign {id}", "영입", TableW - 16f - 132f, 4f, 120f, RowH - 12f, _t.Accent, _t.OnAccent, 8,
                canSign ? () => Sign(id) : (UnityEngine.Events.UnityAction)null, fontSize: 14);
        }

        // ── 선수 표 ──

        private void Table(List<Player> players)
        {
            Transform c = Ui.Card(_content, "Table", TableX, TopY, TableW, TableH, _t).transform;
            foreach (var col in Columns)
            {
                Ui.Label(c, $"Head {col.head}", col.head, col.x, 14f, col.w, 22f, 13, _t.Muted, col.right ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            }
            Ui.Rect(c, "HeadLine", 12f, 42f, TableW - 24f, 1f, _t.Line);

            Dictionary<int, int> numbers = JerseyNumbers.Assign(Session.Team.Roster);
            for (int i = 0; i < players.Count; i++) Row(c, players[i], numbers[players[i].Id], 48f + i * RowH);
        }

        private void Row(Transform c, Player p, int number, float y)
        {
            bool selected = p.Id == SelectedPlayerId;
            int id = p.Id;
            Button row = Ui.Button(c, $"Row {p.Id}", "", 8f, y, TableW - 16f, RowH - 4f, selected ? _t.RowHi : _t.Panel, _t.Text, 8, () => Select(id));
            if (selected) Ui.Rect(row.transform, "Mark", 0f, 6f, 3f, RowH - 16f, _t.Accent);
            Transform r = row.transform;

            Contract contract = Session.League.Contracts.Of(p.Id);
            bool bird = Session.League.Rules != null && Session.League.Contracts.HasBirdRights(p.Id, Session.League.Rules);
            int morale = Morale.Of(Season, p.Id);
            string[] cells =
            {
                number.ToString(), p.KoreanName, p.PositionLabel, p.Age.ToString(), p.DisplayOvr.ToString(), p.DisplayPotential.ToString(), Mpg(p.Id),
                null, morale.ToString(), contract == null ? "-" : Labels.Money(contract.CurrentSalary), Labels.Contract(contract, bird),
            };
            int pain = Season.InjuryGamesRemaining(p.Id) > 0 ? 0 : Season.PainGamesLeft(p.Id);   // 판 35 통증 (확정 시안 P61Pain ① B안)
            for (int k = 0; k < Columns.Length; k++)
            {
                if (cells[k] == null) continue;
                var col = Columns[k];
                if (k == 4 && pain > 0)
                {
                    HomeAwayText.PainOvr(r, $"Cell {col.head}", PlayingHurt.DisplayOvr(p), p.DisplayOvr, col.x - 8f - 10f, 0f, col.w + 10f, RowH - 4f, 18, _t.Sub);
                    continue;
                }
                Color color = k == 8 ? MoraleColor(morale) : k == 0 || k == 2 || k == 5 || k == 10 ? _t.Sub : _t.Text;
                bool bold = k == 1 || k == 4;
                Ui.Label(r, $"Cell {col.head}", cells[k], col.x - 8f, 0f, col.w, RowH - 4f, k == 4 ? 18 : 15, color,
                    col.right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal);
            }
            ConditionCell(r, p, Columns[7].x - 8f);
        }

        private void ConditionCell(Transform r, Player p, float x)
        {
            int gamesOut = Season.InjuryGamesRemaining(p.Id);
            if (gamesOut > 0)
            {
                Ui.Label(r, "Injury", $"부상 {gamesOut}경기", x, 0f, 124f, RowH - 4f, 14, _t.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            int pain = Season.PainGamesLeft(p.Id);
            if (pain > 0)
            {
                // 판 35 통증: 결장 없이 뛴다 ("통증 2경기 · 뛴다")
                Text label = Ui.Label(r, "Pain", HomeAwayText.PainState(pain, _t.Sub), x, 0f, 124f, RowH - 4f, 14, HomeAwayText.Pain, TextAnchor.MiddleLeft);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                return;
            }
            int cond = Season.ConditionOf(p.Id) / 100;
            Ui.Bar(r, "Cond", x, (RowH - 4f) / 2f - 3f, 70f, 6f, cond / 100f, _t.Track, cond >= 90 ? _t.Good : cond >= 80 ? _t.WarnFill : _t.Bad);
            Ui.Label(r, "CondPct", $"{cond}%", x + 78f, 0f, 46f, RowH - 4f, 14, _t.Sub, TextAnchor.MiddleLeft);
        }

        private string Mpg(int playerId)
        {
            PlayerSeasonLine line = Season.RegularSeasonStats.Find(playerId);
            return line == null || line.Games == 0 ? "-" : (line.TimeDs / 600.0 / line.Games).ToString("0.0");
        }

        private Color MoraleColor(int morale) => morale < 25 ? _t.Bad : morale < 40 ? _t.Warn : _t.Text;

        // ── 주간 훈련 ──

        private void TrainingCard()
        {
            const float h = 400f;
            Transform c = Ui.Card(_content, "Training", SideX, TopY, SideW, h, _t).transform;
            TrainingPlan plan = Season.TrainingOf(Session.TeamId);
            Ui.Label(c, "Title", "주간 훈련", 24f, 20f, SideW - 48f, 20f, 14, _t.Muted);

            Ui.Label(c, "FocusTitle", "훈련 분야", 24f, 50f, SideW - 48f, 20f, 14, _t.Sub);
            float segW = (SideW - 48f - 16f) / 3f;
            for (int i = 0; i < Focuses.Length; i++)
            {
                TrainingFocus f = Focuses[i];
                Segment(c, $"Focus {Labels.Focus(f)}", Labels.Focus(f), 24f + i % 3 * (segW + 8f), 76f + i / 3 * 50f, segW,
                    f == plan.Focus, () => SetTraining(f, plan.Intensity));
            }
            Ui.Label(c, "IntensityTitle", "강도", 24f, 182f, SideW - 48f, 20f, 14, _t.Sub);
            for (int i = 0; i < Intensities.Length; i++)
            {
                TrainingIntensity n = Intensities[i];
                Segment(c, $"Intensity {Labels.Intensity(n)}", Labels.Intensity(n), 24f + i * (segW + 8f), 208f, segW,
                    n == plan.Intensity, () => SetTraining(plan.Focus, n));
            }

            Transform box = Ui.Rect(c, "Info", 24f, 266f, SideW - 48f, 112f, _t.Panel2, 12).transform;
            Ui.Label(box, "Focus", Labels.FocusDetail(plan.Focus), 16f, 12f, SideW - 80f, 22f, 15, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(box, "Intensity", Labels.IntensityDetail(plan.Intensity), 16f, 38f, SideW - 80f, 22f, 14,
                plan.Intensity == TrainingIntensity.Hard ? _t.Warn : _t.Sub);
            Ui.Label(box, "Rule", "주당 성장: 23세 이하 0.30점 · 24~27세 0.20 · 28세 이상 0.10. 나머지 능력치는 그 1/4만큼 내려간다.",
                16f, 64f, SideW - 80f, 40f, 13, _t.Muted);
        }

        private void Segment(Transform c, string name, string label, float x, float y, float w, bool on, UnityEngine.Events.UnityAction pick)
        {
            Ui.Button(c, name, label, x, y, w, 42f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Sub, 10, pick, on ? (Color?)null : _t.Line2, 15);
        }

        // ── 선수 상세 ──

        private void PlayerCard(Player p)
        {
            float y = TopY + 420f, h = TableH - 420f;
            Transform c = Ui.Card(_content, "Player", SideX, y, SideW, h, _t).transform;
            Contract contract = Session.League.Contracts.Of(p.Id);
            Ui.Label(c, "Name", p.KoreanName, 24f, 16f, SideW - 48f, 34f, 26, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            string pay = contract == null ? "" : $" · {Labels.Money(contract.CurrentSalary)} {contract.YearsRemaining}년";
            Ui.Label(c, "Meta", $"{p.PositionLabel} · {p.Age}세 · {p.HeightCm}cm · 종합 {p.DisplayOvr} · 잠재력 {p.DisplayPotential}{pay}", 24f, 52f, SideW - 48f, 20f, 14, _t.Muted);
            Ui.Label(c, "Season", SeasonLine(p.Id), 24f, 74f, SideW - 48f, 20f, 14, _t.Sub);

            TrainingFocus own = Season.PlayerTrainingOf(p.Id);
            bool ours = Session.Team.Roster.Any(r => r.Id == p.Id);
            TrainingFocus focus = own != TrainingFocus.Balanced ? own : Season.TrainingOf(Session.TeamId).Focus;
            IReadOnlyList<RatingId> trained = ours ? TrainingPlan.RatingsFor(focus, p.Primary) : new RatingId[0];
            RatingId[] all = (RatingId[])System.Enum.GetValues(typeof(RatingId));
            float colW = (SideW - 48f - 20f) / 2f;
            for (int i = 0; i < all.Length; i++)
            {
                float x = 24f + i / RatingRowsPerColumn * (colW + 20f);
                float ry = 100f + i % RatingRowsPerColumn * 28f;
                RatingRow(c, all[i], p.Ratings[all[i]], trained.Contains(all[i]), x, ry, colW);
            }
            if (ours) PlayerTraining(c, p, own);
        }

        // 개인 훈련 분야: "팀"이면 팀 훈련을 따른다. 굵게 표시된 능력치가 이 선수가 지금 올리는 능력치
        private void PlayerTraining(Transform c, Player p, TrainingFocus own)
        {
            float y = 100f + RatingRowsPerColumn * 28f + 8f;
            Ui.Label(c, "PlayerTrainingTitle", "개인 훈련", 24f, y, 80f, 36f, 14, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x = 108f, w = (SideW - 24f - x - 5 * 6f) / Focuses.Length;
            for (int i = 0; i < Focuses.Length; i++)
            {
                TrainingFocus f = Focuses[i];
                bool on = f == own;
                Ui.Button(c, $"PlayerFocus {f}", ShortFocus(f), x + i * (w + 6f), y, w, 36f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Sub, 8,
                    () => { Season.SetPlayerTraining(p.Id, f); _shell.Rebuild(); }, on ? (Color?)null : _t.Line2, 13);
            }
        }

        private static string ShortFocus(TrainingFocus f) => f switch
        {
            TrainingFocus.Balanced => "팀",
            TrainingFocus.Playmaking => "패스",
            TrainingFocus.Rebounding => "리바",
            _ => Labels.Focus(f),
        };

        private void RatingRow(Transform c, RatingId id, int value, bool trained, float x, float y, float w)
        {
            string label = Labels.Rating(id);
            Ui.Label(c, $"Rating {id}", label, x, y, 96f, 22f, 13, trained ? _t.AccentText : _t.Sub, TextAnchor.UpperLeft,
                trained ? FontStyle.Bold : FontStyle.Normal);
            Ui.Bar(c, $"RatingBar {id}", x + 98f, y + 7f, w - 98f - 34f, 7f, value / 99f, _t.Track, trained ? _t.Accent : _t.Home);
            Ui.Label(c, $"RatingValue {id}", value.ToString(), x + w - 30f, y, 30f, 22f, 14, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
        }

        private string SeasonLine(int playerId)
        {
            PlayerSeasonLine line = Season.RegularSeasonStats.Find(playerId);
            if (line == null || line.Games == 0) return "올 시즌 기록 없음";
            double g = line.Games;
            return $"올 시즌 {line.Games}경기 · 평균 {line.Points / g:0.0}점 {line.Reb / g:0.0}리바 {line.Ast / g:0.0}어시 · {line.TimeDs / 600.0 / g:0.0}분";
        }
    }
}
