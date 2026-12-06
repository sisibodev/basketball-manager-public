using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 경기 화면 오른쪽 칸 탭과 쿼터별 건너뛰기 (확정 시안 D01-08 · 09).
    // 오른쪽 칸: '문자 중계' 또는 '양 팀 기록'(뛴 선수 모두, 선발 먼저, 팀마다 마크). 기록은 재생 중인 시점까지라 경기를 멈추지 않아도 함께 바뀐다.
    // 건너뛰기: 아직 오지 않은 2·3·4쿼터의 시작이나 경기 끝으로 바로 간다
    public sealed partial class MyGameScreen
    {
        private const float BoxTeamH = 26f, BoxHeadH = 30f, BoxTeamGap = 10f, BoxRowMaxH = 29f, BoxRowMinH = 18f;
        private const float BoxRowPad = 10f, BoxPosW = 34f, BoxNoteH = 22f;
        private const int LastRegularPeriod = 4;
        private const string TabFeed = "문자 중계", TabBox = "양 팀 기록", TabScenes = "내 장면";
        public const int SideTabFeed = 0, SideTabBox = 1, SideTabScenes = 2;   // 탭 순서 (확정 시안 P46: 내 장면이 맨 뒤)
        private static readonly string[] SideTabLabels = { TabFeed, TabBox, TabScenes };

        // 오른쪽 칸에 보이는 탭. BoxSide는 예전 팀 고르기 값 (두 팀을 함께 보여 주므로 지금은 화면에 쓰지 않는다)
        public int SideTab { get; private set; } = SideTabFeed;
        public bool BoxShown => SideTab == SideTabBox;
        public bool ScenesShown => SideTab == SideTabScenes;
        public int BoxSide { get; private set; } = -1;

        public void ShowBox(bool on) => ShowSideTab(on ? SideTabBox : SideTabFeed);

        public void ShowSideTab(int tab)
        {
            if (tab < SideTabFeed || tab > SideTabScenes) return;
            UiSound.MarkSelect();
            SideTab = tab;
            Refresh(force: true);
        }

        public void PickBoxSide(int side)
        {
            UiSound.MarkSelect();
            BoxSide = side;
            Refresh(force: true);
        }

        // ── 오른쪽 칸 탭 (버튼 층) ──

        // 내 장면 탭은 목록 칸을 탭보다 먼저 그린다 (탭이 그 위에 올라간다)
        private void SideTabs(Theme t)
        {
            if (ScenesShown) SceneListCard(t);
            string[] labels = Spectating ? SideTabLabels.Take(SideTabScenes).ToArray() : SideTabLabels;   // 올스타전 관전: 내 장면 탭 없음
            Kit.Tabs(_controls, "SideTabs", SideX + SidePad, CourtY + SideTop, labels, SideTab, t, ShowSideTab);
            Transform bar = _controls.Find("SideTabs");
            Renamed(bar, $"Tab {TabFeed}", "SideTab Mine");
            Renamed(bar, $"Tab {TabBox}", "SideTab Box");
            Renamed(bar, $"Tab {TabScenes}", "SideTab Scenes");
            if (BoxShown) BoxSortButtons();
        }

        // 탭 묶음이 차지하는 폭 (Kit.Tabs와 같은 계산)
        private static float SideTabsWidth()
        {
            float w = Kit.TabBarPad * 2f;
            for (int i = 0; i < SideTabLabels.Length; i++) w += Kit.TextWidth(SideTabLabels[i], 16, FontStyle.Bold) + 32f + (i > 0 ? 4f : 0f);
            return w;
        }

        // ── 양 팀 기록 (글자 층: 재생 시점마다 다시 그린다) ──

        // 정렬 번호 = 칸 번호. '선수'(0)는 원래 순서(선발 먼저)
        private static readonly (string head, float w)[] BoxColumns =
        {
            ("선수", 0f), ("종합", 40f), ("컨디션", 54f), ("분", 40f), ("득점", 40f), ("리바", 40f), ("어시", 40f), ("야투", 56f), ("+/−", 44f),
        };

        // 정렬: 제목을 누르면 그 칸 큰 순, 한 번 더 누르면 작은 순. '선수'는 원래 순서(선발 먼저). 두 팀에 같이 적용한다
        public int BoxSort { get; private set; }
        public bool BoxSortAsc { get; private set; }

        public void SortBox(int column)
        {
            UiSound.MarkSelect();
            if (column <= 0 || column >= BoxColumns.Length)
            {
                BoxSort = 0;
                BoxSortAsc = false;
            }
            else
            {
                BoxSortAsc = column == BoxSort && !BoxSortAsc;
                BoxSort = column;
            }
            Refresh(force: true);
        }

        private static float BoxInnerW => SideW - SidePad * 2f;
        private static float BoxNameW => BoxInnerW - BoxRowPad * 2f - BoxPosW - BoxColumns.Skip(1).Sum(col => col.w);

        // 칸의 x (오른쪽 칸 카드 왼쪽에서). 0번(선수)은 포지션 칸부터
        private static float BoxColumnX(int column)
        {
            float x = SidePad + BoxRowPad;
            if (column == 0) return x;
            x += BoxPosW + BoxNameW;
            for (int i = 1; i < column; i++) x += BoxColumns[i].w;
            return x;
        }

        private static float BoxColumnW(int column) => column == 0 ? BoxPosW + BoxNameW : BoxColumns[column].w;

        // 팀 칸 하나의 높이 (두 팀이 위아래로 반씩)
        private float BoxSectionH => (SideH - SideBodyY - SideTop - BoxNoteH - 6f - BoxTeamGap) / 2f;

        private float BoxSectionY(int order) => SideBodyY + order * (BoxSectionH + BoxTeamGap);

        // 표 제목 위의 투명 버튼 (글자는 BoxPanel이 그린다). 위 팀은 "BoxSort n", 아래 팀은 "BoxSort n B"
        private void BoxSortButtons()
        {
            for (int order = 0; order < 2; order++)
            {
                float y = CourtY + BoxSectionY(order) + BoxTeamH;
                for (int i = 0; i < BoxColumns.Length; i++)
                {
                    int column = i;
                    string name = order == 0 ? $"BoxSort {i}" : $"BoxSort {i} B";
                    Ui.Button(_controls, name, "", SideX + BoxColumnX(i), y, BoxColumnW(i), BoxHeadH, Color.clear, Color.clear, 0, () => SortBox(column));
                }
            }
        }

        // 지금 정렬대로 줄 세우기 (같으면 원래 순서)
        public IReadOnlyList<PlayerLine> SortedBoxLines(int side, Dictionary<int, LiveLine> live)
        {
            List<PlayerLine> lines = Result.Box(side).Lines.ToList();
            if (BoxSort == 0) return lines;
            double Key(PlayerLine line)
            {
                live.TryGetValue(line.Player.Id, out LiveLine l);
                l ??= new LiveLine();
                return BoxSort switch
                {
                    1 => line.Player.DisplayOvr,
                    2 => line.HasCondition ? line.ConditionBeforeBp : double.MinValue,
                    3 => l.TimeDs,
                    4 => l.Points,
                    5 => l.Reb,
                    6 => l.Ast,
                    7 => l.Fgm,
                    _ => l.PlusMinus,
                };
            }
            return (BoxSortAsc ? lines.OrderBy(Key) : lines.OrderByDescending(Key)).ToList();
        }

        private void BoxPanel(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            float h = SideH;
            Transform c = Ui.Card(_panels, "LiveBox", SideX, CourtY, SideW, h, t).transform;
            float tabsW = SideTabsWidth() + 14f;
            Ui.Label(c, "BoxLead", BoxSort == 0 ? "뛴 선수 모두 · 선발 먼저" : "뛴 선수 모두 · 제목을 눌러 정렬", SidePad + tabsW, SideTop, BoxInnerW - tabsW, SideTabsH, 14, t.Sub,
                TextAnchor.MiddleRight);
            int[] sides = { _mySide, 1 - _mySide };
            for (int order = 0; order < 2; order++) BoxSection(c, t, f, live, sides[order], BoxSectionY(order));
            Ui.Label(c, "BoxNote", "● 코트 위 · 기록은 지금 장면까지 · 경기는 멈추지 않습니다", SidePad, h - SideTop - BoxNoteH, BoxInnerW, BoxNoteH, 13, t.Sub, TextAnchor.MiddleLeft);
        }

        // 한 팀: 마크 + 팀 이름, 표 제목 줄, 뛴 선수 줄 (칸 높이에 맞춰 줄 높이를 줄인다)
        private void BoxSection(Transform c, Theme t, ReplayFrame f, Dictionary<int, LiveLine> live, int side, float y)
        {
            TeamIdentity team = Result.Box(side).Team.Identity;
            Kit.TeamName(c, $"BoxTeamName {side}", team, team.KoreanName, SidePad, y, BoxTeamH - 4f, 15, t.Text, FontStyle.Bold, 22f, BoxInnerW - 30f);
            float headY = y + BoxTeamH;
            for (int i = 0; i < BoxColumns.Length; i++)
            {
                bool sorted = i == BoxSort && i > 0;
                string head = sorted ? $"{BoxColumns[i].head}{(BoxSortAsc ? "▲" : "▼")}" : BoxColumns[i].head;
                float x = i == 0 ? BoxColumnX(0) + BoxPosW : BoxColumnX(i);
                float w = i == 0 ? BoxNameW : BoxColumns[i].w - 4f;
                Ui.Label(c, $"BoxHead {i}", head, x, headY, w, BoxHeadH, 13, sorted ? t.AccentText : t.Sub, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight,
                    FontStyle.Bold);
            }
            Ui.Rect(c, "BoxHeadLine", SidePad, headY + BoxHeadH - 2f, BoxInnerW, 2f, t.Line2);

            var onCourt = new HashSet<int>(f.OnCourt(side));
            List<PlayerLine> played = SortedBoxLines(side, live).Where(l => onCourt.Contains(l.Player.Id) || Played(live, l.Player.Id) || l.Player.Id == _player.MyId).ToList();   // 내 줄은 벤치에 있어도 늘
            float room = BoxSectionH - BoxTeamH - BoxHeadH - 2f;
            float rowH = played.Count == 0 ? BoxRowMaxH : Mathf.Clamp(Mathf.Floor(room / played.Count), BoxRowMinH, BoxRowMaxH);
            int shown = Mathf.Min(played.Count, (int)(room / rowH));
            for (int i = 0; i < shown; i++)
            {
                PlayerLine line = played[i];
                BoxRow(c, t, line, live, onCourt.Contains(line.Player.Id), headY + BoxHeadH + 2f + i * rowH, rowH, i);
            }
        }

        private static bool Played(Dictionary<int, LiveLine> live, int id) => live.TryGetValue(id, out LiveLine l) && l.TimeDs > 0;

        private void BoxRow(Transform c, Theme t, PlayerLine line, Dictionary<int, LiveLine> live, bool on, float y, float rowH, int index)
        {
            Player p = line.Player;
            bool me = p.Id == MyId;
            live.TryGetValue(p.Id, out LiveLine l);
            l ??= new LiveLine();
            float h = rowH - 1f;
            int size = rowH < 24f ? 13 : 14;
            Transform r = Kit.Row(c, $"BoxRow {p.Id}", SidePad, y, BoxInnerW, h, index, me, t).transform;
            if (on) Ui.Circle(r, "OnCourt", 3f, h / 2f - 3f, 6f, t.Good, "", 1);
            float x = BoxRowPad;
            Ui.Label(r, "Pos", p.Primary.ToString(), x, 0f, BoxPosW, h, size, t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(r, "Name", me ? $"{p.ShortKoreanName} (나)" : p.ShortKoreanName, x + BoxPosW, 0f, BoxNameW - 4f, h, size, t.Text, TextAnchor.MiddleLeft,
                me ? FontStyle.Bold : FontStyle.Normal);
            x += BoxPosW + BoxNameW;
            Cell(r, t, "Ovr", p.DisplayOvr.ToString(), ref x, BoxColumns[1].w, h, size, true);
            if (line.HasCondition)
            {
                ConditionTier tier = Condition.TierOf(line.ConditionBeforeBp);
                ConditionIcon.Draw(r, "Condition", x + BoxColumns[2].w - 50f, (h - 14f) / 2f, 14f, line.ConditionBeforeBp);
                Ui.Label(r, "ConditionName", ConditionIcon.NameOf(tier), x + BoxColumns[2].w - 34f, 0f, 30f, h, 12, ConditionIcon.ColorOf(tier), TextAnchor.MiddleRight,
                    FontStyle.Bold);
            }
            x += BoxColumns[2].w;
            Cell(r, t, "Min", l.TimeDs > 0 ? l.Minutes : "-", ref x, BoxColumns[3].w, h, size, false);
            Cell(r, t, "Pts", l.Points.ToString(), ref x, BoxColumns[4].w, h, size, true);
            Cell(r, t, "Reb", l.Reb.ToString(), ref x, BoxColumns[5].w, h, size, false);
            Cell(r, t, "Ast", l.Ast.ToString(), ref x, BoxColumns[6].w, h, size, false);
            Cell(r, t, "Fg", $"{l.Fgm}/{l.Fga}", ref x, BoxColumns[7].w, h, size, false);
            Color pm = l.PlusMinus > 0 ? t.GoodText : l.PlusMinus < 0 ? t.BadText : t.Sub;
            Ui.Label(r, "PlusMinus", PlusMinusText(l.PlusMinus), x, 0f, BoxColumns[8].w - 4f, h, size, pm, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private static void Cell(Transform r, Theme t, string name, string value, ref float x, float w, float h, int size, bool bold)
        {
            Ui.Label(r, name, value, x, 0f, w - 4f, h, size, t.Text, TextAnchor.MiddleRight, bold ? FontStyle.Bold : FontStyle.Normal);
            x += w;
        }

        // ── 쿼터별 건너뛰기 ──

        // 지금 재생 중인 쿼터
        public int CurrentPeriod
        {
            get
            {
                int period = 1;
                for (int p = 2; p <= _timeline.Periods; p++)
                {
                    if (_timeline.PeriodStartDs(p) <= View.TimeDs) period = p;
                }
                return period;
            }
        }

        // 그 쿼터가 시작하는 순간으로 간다 (앞으로도 뒤로도). 코트·벤치·내 플레이 넘기기는 그 순간에 맞게 바뀐다
        public void SkipToPeriod(int period)
        {
            if (period < 1 || period > _timeline.Periods) return;
            UiSound.MarkSelect();
            _endHold = 0f;
            CancelReplay();   // 쿼터를 직접 고르면 다시 보던 장면은 접는다 (그 쿼터가 새 경기 진행 자리)
            View.Seek(_timeline.PeriodStartDs(period));
            CheckMode();
            Refresh(force: true);
        }

        // 아래 조작 줄의 [넘기기 | 1쿼터 … 경기 끝]은 MyGameScreen.Footer.cs
    }
}
