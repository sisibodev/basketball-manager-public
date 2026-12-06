using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 작전 안내: 감독이 쓸 수 있는 작전 전부. 화면은 확정 시안 D01-16(우리 팀 기조 크게 + 작전 표),
    // 작전 카드(Card)는 경기 중 작전 변경 팝업이 쓴다
    public sealed class TacticBookPage : IPage
    {
        public const float CardH = 208f;
        private const float Pad = 14f;
        private const float HeaderH = 42f;
        private const float ChipH = 24f, ChipGap = 4f, ChipPad = 8f;
        private const float BadgeW = 72f, BadgeH = 24f;

        private static readonly Color OffenseColor = new Color32(0xB2, 0x3A, 0x10, 0xFF);
        private static readonly Color DefenseColor = new Color32(0x0C, 0x4A, 0x6E, 0xFF);
        private static readonly Color OperationColor = new Color32(0x0B, 0x5E, 0x47, 0xFF);

        // 카드 설명 (수치는 시뮬의 TacticCatalog와 Docs/tactic-cards.md를 따른다. 카드 수치를 바꾸면 같이 고친다)
        public sealed class Entry
        {
            public Entry(TacticCardId id, string about, string[] gain, string[] cost)
            {
                Id = id;
                About = about;
                Gain = gain;
                Cost = cost;
            }

            public TacticCardId Id { get; }
            public string About { get; }
            public IReadOnlyList<string> Gain { get; }
            public IReadOnlyList<string> Cost { get; }
        }

        public static readonly IReadOnlyList<Entry> Entries = new[]
        {
            new Entry(TacticCardId.ThreePointFocus, "외곽에서 공간을 넓혀 3점을 많이 던집니다", new[] { "3점 시도 +30%", "3점 성공률 +1.2%p" }, new[] { "골밑 시도 -15%", "공격 리바운드 -3%p" }),
            new Entry(TacticCardId.RunAndGun, "공을 잡으면 바로 달립니다", new[] { "공격 시간 -12%", "속공 +20%p" }, new[] { "턴오버 +3%", "체력 소모 +20%" }),
            new Entry(TacticCardId.AceIsolation, "에이스에게 공을 주고 나머지는 비켜 줍니다", new[] { "에이스 점유 +60%" }, new[] { "받아 쏘기 -20%p", "체력 소모 +10%" }),
            new Entry(TacticCardId.TwoManGame, "두 핵심 선수가 픽앤롤로 이끕니다", new[] { "상위 2명 점유 +25%", "받아 쏘기 +8%p" }, new[] { "나머지 3명 점유 감소", "턴오버 +3%" }),
            new Entry(TacticCardId.PostUpFocus, "빅맨이 골밑에서 등지고 공격합니다", new[] { "골밑 시도 +20%" }, new[] { "3점 시도 -12%", "공격 시간 +6%" }),
            new Entry(TacticCardId.ReboundFocus, "슛이 뜨면 여럿이 골밑으로 들어갑니다", new[] { "공격 리바운드 +2%p" }, new[] { "상대 속공 +15%p", "체력 소모 +5%" }),
            new Entry(TacticCardId.ZoneDefense, "자리를 나눠 골밑을 먼저 막습니다", new[] { "상대 골밑 성공률 -4.3%p" }, new[] { "상대 3점 시도 +12%", "상대 3점 +0.6%p" }),
            new Entry(TacticCardId.FullCourtPress, "코트 전체에서 공을 압박합니다", new[] { "상대 턴오버 +19%" }, new[] { "우리 파울 +30%", "체력 소모 +30%" }),
            new Entry(TacticCardId.BoxAndOne, "한 명이 상대 에이스만 따라붙습니다", new[] { "상대 에이스 점유 -35%", "상대 턴오버 +5%" }, new[] { "상대 3점 +0.6%p" }),
            new Entry(TacticCardId.SwitchDefense, "스크린이 오면 마크할 선수를 바꿉니다", new[] { "받아 쏘기 -15%p", "상대 턴오버 +6%" }, new[] { "상대 골밑 +1.5%p" }),
            new Entry(TacticCardId.RotationExpansion, "벤치를 더 쓰며 체력을 아낍니다", new[] { "체력 소모 -25%" }, new[] { "주전 출전 -4분" }),
            new Entry(TacticCardId.TempoDown, "공격 시간을 길게 쓰며 실수를 줄입니다", new[] { "턴오버 -5%", "체력 소모 -5%" }, new[] { "공격 시간 +15%", "속공 -15%p" }),
        };

        public static Color KindColor(CardKind kind) => kind == CardKind.Offense ? OffenseColor : kind == CardKind.Defense ? DefenseColor : OperationColor;

        // 상성 줄은 좁아서 카드 이름을 줄인다: "존 디펜스" → "존"
        public static string ShortName(TacticCardId id)
        {
            string name = TacticCatalog.Get(id).Name;
            foreach (string tail in new[] { " 디펜스", " 집중", " 확대" }) name = name.Replace(tail, "");
            return name.Replace("풀코트 ", "").Replace("에이스 ", "");
        }

        // ── 작전 안내 화면 (확정 시안 D01-16): 왼쪽 우리 팀 기조 크게, 오른쪽 작전 전부 표 ──
        private const float PageL = Shell.PlayerLeft, PageR = Shell.PlayerRight, BodyY = 108f, StyleW = 440f, BodyGap = 18f;
        private const float TableRowH = 54f, TableStep = 55f, InfoRowH = 44f;
        private static readonly string[] TableHeads = { "분류", "작전", "효과", "단점", "강함", "약함" };
        private static readonly float[] TableShares = { 0f, 1.1f, 1.6f, 1.6f, 1f, 1.3f };   // 분류는 46 고정

        public void Render(Shell shell, RectTransform content)
        {
            Theme t = shell.T;
            TacticCardId? style = shell.Player?.Season.MyTeamStyle;
            Ui.Label(content, "Sub", "감독이 쓸 수 있는 작전 전부", PageL, Shell.PlayerTop, 800f, 22f, 15, t.Sub);
            Ui.Label(content, "Title", "작전 안내", PageL, Shell.PlayerTop + 22f, 800f, 48f, 40, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Secondary(content, "BackToTeam", "◀ 소속 팀으로", PageR - 170f, 42f, 170f, 48f, t, () => shell.Navigate(Page.TeamRoster), 16);

            float h = Shell.PlayerBottom - BodyY;
            StyleCard(content, t, style, PageL, BodyY, StyleW, h);
            float x = PageL + StyleW + BodyGap;
            Table(content, t, style, x, BodyY, PageR - x, h);
        }

        // 우리 팀 기조: 이름 크게, 설명, 효과 · 단점 · 강함 · 약함 줄, 나에게는
        private static void StyleCard(Transform content, Theme t, TacticCardId? style, float x, float y, float w, float h)
        {
            Image card = Ui.Card(content, "CurrentTactic", x, y, w, h, t);
            Ui.Border(card, t.Accent, 3f);
            Transform c = card.transform;
            float iw = w - 36f;
            Kit.Head(c, "Head", "우리 팀 기조", null, 18f, 14f, iw, t, 18);
            if (!style.HasValue)
            {
                Ui.Label(c, "Name", "기본 작전", 18f, 50f, iw, 46f, 34, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "About", "감독이 따로 정한 기조가 없습니다.", 18f, 100f, iw, 24f, 16, t.Text);
                return;
            }
            Entry e = EntryOf(style.Value);
            TacticCardInfo info = TacticCardInfo.Get(e.Id);
            Ui.Label(c, "Name", TacticCatalog.Get(e.Id).Name, 18f, 50f, iw, 46f, 34, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "About", e.About, 18f, 100f, iw, 24f, 16, t.Text);
            (string k, string v)[] rows =
            {
                ("효과", Joined(e.Gain)), ("단점", Joined(e.Cost)),
                ("강함", Joined(info.StrongAgainst.Select(id => TacticCatalog.Get(id).Name).ToList())),
                ("약함", Joined(info.WeakAgainst.Select(id => TacticCatalog.Get(id).Name).ToList())),
            };
            float ry = 134f;
            foreach ((string k, string v) in rows)
            {
                Ui.Rect(c, $"InfoLine {k}", 18f, ry, iw, 1f, t.Line);
                Ui.Label(c, $"InfoKey {k}", k, 18f, ry, 80f, InfoRowH, 16, t.Text, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Info {k}", v, 98f, ry, iw - 80f, InfoRowH, 16, t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
                ry += InfoRowH;
            }
            Kit.Head(c, "MineHead", "나에게는", null, 18f, ry + 10f, iw, t, 18);
            string growth = PlayerLabels.Ratings(Basketball.Sim.Seasons.TrainingPlan.StyleRatingsFor(e.Id));
            Ui.Label(c, "Mine", $"이 기조에서 뛰면 {Basketball.Sim.Core.Josa.Of(growth, "이", "가")} 경기마다 조금씩 오릅니다. 감독이 경기 중에 작전을 바꾸면 경기 화면의 작전 칸에 표시됩니다.",
                18f, ry + 48f, iw, 80f, 14, t.Sub);
        }

        // 작전 전부: 분류별, 한 줄에 하나. 우리 팀 기조 줄은 보조 강조
        private static void Table(Transform content, Theme t, TacticCardId? style, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "TacticTable", x, y, w, h, t).transform;
            Kit.Head(c, "Head", "작전 전부", "분류별 · 한 줄에 하나", 18f, 14f, w - 36f, t, 18);
            float tableW = w - 36f;
            float[] xs = TableXs(tableW, out float[] ws);
            for (int k = 0; k < TableHeads.Length; k++)
            {
                Ui.Label(c, $"Col {TableHeads[k]}", TableHeads[k], 18f + xs[k], 50f, ws[k], 30f, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, "HeadLine", 18f, 80f, tableW, 2f, t.Line2);
            List<Entry> ordered = new[] { CardKind.Offense, CardKind.Defense, CardKind.Operation }
                .SelectMany(kind => Entries.Where(e => TacticCardInfo.Get(e.Id).Kind == kind)).ToList();
            RectTransform list = Kit.Scroll(c, "TacticList", 18f, 84f, tableW, h - 84f - 14f, ordered.Count * TableStep, t);
            for (int i = 0; i < ordered.Count; i++) TableRow(list, t, ordered[i], i, ordered[i].Id == style, xs, ws, tableW);
        }

        private static void TableRow(Transform list, Theme t, Entry e, int index, bool current, float[] xs, float[] ws, float rowW)
        {
            float ry = index * TableStep;
            TacticCardInfo info = TacticCardInfo.Get(e.Id);
            Kit.Row(list, $"Card {e.Id}", 0f, ry, rowW, TableRowH, index, current, t);   // 이름은 예전 카드와 같게 (테스트가 찾는다)
            string[] cells =
            {
                TacticCardInfo.KindLabel(info.Kind), TacticCatalog.Get(e.Id).Name, Joined(e.Gain), Joined(e.Cost),
                Joined(info.StrongAgainst.Select(ShortName).ToList()), Joined(info.WeakAgainst.Select(ShortName).ToList()),
            };
            for (int k = 0; k < cells.Length; k++)
            {
                bool bold = k == 1 || current;
                Ui.Label(list, $"Cell {e.Id} {TableHeads[k]}", cells[k], xs[k], ry, ws[k], TableRowH, 14, k == 0 ? t.Sub : t.Text, TextAnchor.MiddleLeft,
                    bold ? FontStyle.Bold : FontStyle.Normal);
            }
        }

        private static float[] TableXs(float rowW, out float[] ws)
        {
            const float gap = 8f, pad = 10f, kindW = 46f;
            float unit = (rowW - pad * 2f - gap * (TableHeads.Length - 1) - kindW) / TableShares.Sum();
            ws = new float[TableHeads.Length];
            float[] xs = new float[TableHeads.Length];
            float cx = pad;
            for (int k = 0; k < TableHeads.Length; k++)
            {
                ws[k] = k == 0 ? kindW : unit * TableShares[k];
                xs[k] = cx;
                cx += ws[k] + gap;
            }
            return xs;
        }

        private static string Joined(IReadOnlyList<string> items) => items.Count == 0 ? "-" : string.Join(" · ", items);

        public static Entry EntryOf(TacticCardId id) => Entries.First(e => e.Id == id);

        // 작전 카드 한 장. 경기 중 작전 변경 팝업에도 같은 카드를 쓴다 (current: 우리 팀 기조 표시)
        public static void Card(Transform content, Theme t, Entry e, float x, float y, float w, bool current)
        {
            CardKind kind = TacticCardInfo.Get(e.Id).Kind;
            Image card = Ui.Card(content, $"Card {e.Id}", x, y, w, CardH, t);
            Transform c = card.transform;

            // 머리띠: 위쪽 모서리만 둥글게 보이도록 둥근 띠 아래에 네모를 겹친다
            Ui.Rect(c, "Header", 0f, 0f, w, HeaderH, KindColor(kind), t.Radius);
            Ui.Rect(c, "HeaderBottom", 0f, HeaderH / 2f, w, HeaderH / 2f, KindColor(kind));
            Ui.Label(c, "Name", TacticCatalog.Get(e.Id).Name, Pad, 0f, w - Pad * 2f - BadgeW, HeaderH, 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (current)
            {
                Ui.Border(card, t.Me, 3f);
                Ui.Rect(c, "NowBadge", w - Pad - BadgeW, (HeaderH - BadgeH) / 2f, BadgeW, BadgeH, t.Me, 6);
                Ui.Label(c, "NowText", "팀 기조", w - Pad - BadgeW, (HeaderH - BadgeH) / 2f, BadgeW, BadgeH, 12, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Ui.Label(c, "About", e.About, Pad, HeaderH + 6f, w - Pad * 2f, 22f, 14, t.Sub);
            float cy = HeaderH + 32f;
            cy = Chips(c, "Gain", e.Gain, cy, w, t.GoodBg, t.GoodText);
            cy = Chips(c, "Cost", e.Cost, cy, w, t.BadBg, t.BadText);
            Ui.Rect(c, "MatchLine", Pad, cy + 2f, w - Pad * 2f, 1f, t.Line);
            Matchups(c, t, e, cy + 6f, w);
        }

        // 내용에 맞는 폭의 칩을 줄 바꿈하며 놓는다. 다음 줄의 y를 돌려준다
        private static float Chips(Transform c, string name, IReadOnlyList<string> items, float y, float w, Color fill, Color ink)
        {
            float x = Pad;
            for (int i = 0; i < items.Count; i++)
            {
                Image chip = Ui.Rect(c, $"{name} {i}", x, y, 10f, ChipH, fill, 6);
                Text text = Ui.Label(chip.transform, "Text", items[i], ChipPad, 0f, w, ChipH, 13, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                float cw = text.preferredWidth + ChipPad * 2f;
                if (x > Pad && x + cw > w - Pad)
                {
                    x = Pad;
                    y += ChipH + ChipGap;
                    chip.rectTransform.anchoredPosition = new Vector2(x, -y);
                }
                chip.rectTransform.sizeDelta = new Vector2(cw, ChipH);
                x += cw + ChipGap;
            }
            return y + ChipH + ChipGap;
        }

        private static void Matchups(Transform c, Theme t, Entry e, float y, float w)
        {
            TacticCardInfo info = TacticCardInfo.Get(e.Id);
            string good = ColorUtility.ToHtmlStringRGB(t.GoodText), bad = ColorUtility.ToHtmlStringRGB(t.BadText);
            string strong = string.Join(" · ", info.StrongAgainst.Select(ShortName)), weak = string.Join(" · ", info.WeakAgainst.Select(ShortName));
            if (strong.Length == 0 && weak.Length == 0)
            {
                Ui.Label(c, "NoMatchup", "뚜렷한 상성 없음", Pad, y, w - Pad * 2f, 22f, 13, t.Muted);
                return;
            }
            if (strong.Length > 0)
            {
                Ui.Label(c, "Strong", $"<b><color=#{good}>강함</color></b>  {strong}", Pad, y, w - Pad * 2f, 22f, 13, t.Text);
                y += 22f;
            }
            if (weak.Length > 0) Ui.Label(c, "Weak", $"<b><color=#{bad}>약함</color></b>  {weak}", Pad, y, w - Pad * 2f, 22f, 13, t.Text);
        }
    }
}
