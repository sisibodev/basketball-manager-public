using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 플레이 스타일 (확정 시안 D01-06): 공격 · 수비 목록을 한 화면에 나란히(맞는 정도 높은 순), 오른쪽에 고른 스타일 설명.
    // 줄을 누르면 바로 그 스타일을 쓴다(예전과 같다). 수치는 PlayStyleCatalog와 맞춘다
    public sealed class PlayStylePage : IPage
    {
        private const float Top = Shell.PlayerTop;
        private const float Bottom = Shell.PlayerBottom;
        private const float RightW = 480f;
        private const float Gap = 18f;
        private const float CardY = Top + 42f;
        private const float RowH = 52f;
        private const float ListW = (Shell.PlayerRight - Shell.PlayerLeft - RightW - Gap * 2f) / 2f;
        private const float RightX = Shell.PlayerRight - RightW;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        public sealed class Entry
        {
            public Entry(string name, string about, string gain, string cost, params RatingId[] ratings)
            {
                Name = name;
                About = about;
                Gain = gain;
                Cost = cost;
                Ratings = ratings;
            }

            public string Name { get; }
            public string About { get; }
            public string Gain { get; }
            public string Cost { get; }
            public IReadOnlyList<RatingId> Ratings { get; }
        }

        public static readonly IReadOnlyDictionary<OffenseStyle, Entry> Offense = new Dictionary<OffenseStyle, Entry>
        {
            [OffenseStyle.Balanced] = new Entry("기본", "상황에 맞게 고르게 플레이합니다", "변화 없음", "-"),
            [OffenseStyle.CatchAndShoot] = new Entry("캐치 앤 슛", "패스를 받자마자 바로 던집니다", "패스 받고 바로 쏘는 슛 증가, 3점 시도 증가", "돌파 감소, 슛 기회 감소", RatingId.Three, RatingId.MidRange),
            [OffenseStyle.Driver] = new Entry("골밑 돌파", "드리블로 안쪽을 파고듭니다", "골밑 시도 크게 증가, 파울 유도 증가", "3점 시도 감소, 턴오버 증가", RatingId.Dribble, RatingId.Speed),
            [OffenseStyle.PullUp] = new Entry("풀업 점퍼", "멈춰 서서 미드레인지를 던집니다", "미드레인지 시도 크게 증가", "골밑 시도 감소, 패스 받고 쏘는 슛 감소", RatingId.MidRange),
            [OffenseStyle.ThreeShooter] = new Entry("3점 슈터", "직접 만들어 3점을 던집니다", "3점 시도 크게 증가", "골밑 시도 감소, 패스 받고 쏘는 슛 감소", RatingId.Three),
            [OffenseStyle.PostUp] = new Entry("포스트업", "골밑에서 등지고 공격합니다", "골밑 시도 증가", "3점 시도 크게 감소", RatingId.Inside, RatingId.Strength),
            [OffenseStyle.Playmaker] = new Entry("플레이메이커", "동료의 슛 기회를 먼저 만듭니다", "어시스트 기회 증가", "슛 기회 감소, 턴오버 증가", RatingId.Pass, RatingId.Dribble),
            [OffenseStyle.Isolation] = new Entry("아이솔레이션", "공을 쥐고 일대일로 해결합니다", "슛 기회 증가", "패스 받고 쏘는 슛 감소, 턴오버 증가", RatingId.Dribble, RatingId.Clutch),
            [OffenseStyle.OffBallCut] = new Entry("오프볼 컷", "공 없이 움직여 골밑에서 받습니다", "골밑 시도 증가, 패스 받고 쏘는 슛 증가", "슛 기회 감소, 체력 소모 증가", RatingId.Speed, RatingId.Inside),
        };

        public static readonly IReadOnlyDictionary<DefenseStyle, Entry> Defense = new Dictionary<DefenseStyle, Entry>
        {
            [DefenseStyle.Balanced] = new Entry("기본", "상황에 맞게 수비합니다", "변화 없음", "-"),
            [DefenseStyle.Lockdown] = new Entry("락다운", "맡은 상대를 끝까지 따라붙습니다", "맡은 상대 수비 강화", "체력 소모 증가, 슛 기회 감소", RatingId.PerimeterD, RatingId.Speed),
            [DefenseStyle.RimProtector] = new Entry("림 프로텍터", "골밑을 지키며 슛을 막습니다", "블록 기회 증가, 골밑 수비 강화", "슈팅 파울 증가, 외곽 수비 약화", RatingId.Block, RatingId.InsideD),
            [DefenseStyle.StealHunter] = new Entry("스틸 헌터", "패스 길을 노려 공을 뺏습니다", "스틸 기회 증가", "파울 증가, 맡은 상대 수비 약화", RatingId.Steal, RatingId.Speed),
            [DefenseStyle.HelpDefense] = new Entry("헬프 수비", "동료가 뚫리면 먼저 도와줍니다", "팀의 골밑 수비 강화", "맡은 상대의 3점 수비 약화", RatingId.IQ, RatingId.Speed),
            [DefenseStyle.Rebounder] = new Entry("리바운드 장악", "슛이 뜨면 먼저 자리를 잡습니다", "수비 리바운드 기회 증가", "체력 소모 증가, 슛 기회 감소", RatingId.DefReb, RatingId.Strength),
        };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        // 오른쪽 설명 칸이 수비 스타일을 보여 주나 (마지막으로 누른 쪽)
        public bool ShowingDefense { get; private set; }

        public void ShowDefense(bool on)
        {
            ShowingDefense = on;
            _shell.Rebuild();
        }

        public void PickOffense(OffenseStyle style)
        {
            UiSound.MarkSelect();
            ShowingDefense = false;
            _shell.Player.Season.SetMyPlayStyle(style, _shell.Player.Season.MyDefense);
            _shell.Rebuild();
        }

        public void PickDefense(DefenseStyle style)
        {
            UiSound.MarkSelect();
            ShowingDefense = true;
            _shell.Player.Season.SetMyPlayStyle(_shell.Player.Season.MyOffense, style);
            _shell.Rebuild();
        }

        // 내 능력과 맞는 정도: 어울리는 능력치의 평균 (기본은 없음)
        public static int? Fit(Player me, Entry e) => me == null || e.Ratings.Count == 0 ? (int?)null : (int)e.Ratings.Average(r => me.Ratings[r]);

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            OffenseStyle off = p.Season.MyOffense;
            DefenseStyle def = p.Season.MyDefense;
            StyleList("Offense", "공격 스타일", Shell.PlayerLeft, p.Me, Offense, off, PickOffense);
            StyleList("Defense", "수비 스타일", Shell.PlayerLeft + ListW + Gap, p.Me, Defense, def, PickDefense);
            Detail(p, ShowingDefense ? Defense[def] : Offense[off]);
        }

        // 한 목록: 맞는 정도 높은 순, 기본(맞는 정도 없음)은 맨 아래. 쓰는 중인 줄은 옅은 보조 강조 바탕 + 테두리 + "쓰는 중"
        private void StyleList<T>(string name, string title, float x, Player me, IReadOnlyDictionary<T, Entry> entries, T current, Action<T> pick)
        {
            Kit.Head(_content, name + "Head", title, "맞는 정도가 높은 순", x, Top, ListW, _t, 20);
            float h = Bottom - CardY;
            Transform c = Ui.Card(_content, name, x, CardY, ListW, h, _t).transform;
            var sorted = entries.OrderByDescending(kv => Fit(me, kv.Value) ?? -1).ToList();
            RectTransform list = Kit.Scroll(c, name + "List", 18f, 14f, ListW - 36f, h - 28f, sorted.Count * RowH, _t);
            float w = list.sizeDelta.x;
            for (int i = 0; i < sorted.Count; i++)
            {
                T style = sorted[i].Key;
                StyleRow(list, $"Style {style}", sorted[i].Value, me, i * RowH, w, EqualityComparer<T>.Default.Equals(style, current), () => pick(style));
            }
        }

        // 한 줄: 이름 · 쓰는 중 · 맞는 정도 막대 · 숫자
        private void StyleRow(Transform c, string name, Entry e, Player me, float y, float w, bool on, UnityAction click)
        {
            Kit.Divider(c, name + " Line", 0f, y, w, _t);
            Button row = Ui.Button(c, name, "", 0f, y + 2f, w, RowH - 4f, on ? _t.MeRow : Clear, _t.Text, 8, click);
            if (on) Ui.Border(row.targetGraphic, _t.Me, 2f);
            Transform r = row.transform;
            float rh = RowH - 4f;
            Ui.Label(r, "Name", e.Name, 12f, 0f, w - 230f, rh, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (on)
            {
                float tw = Kit.TextWidth("쓰는 중", 13, FontStyle.Bold) + 16f;
                Image tag = Ui.Rect(r, "Picked", w - 12f - 36f - 10f - 110f - 10f - tw, (rh - 24f) / 2f, tw, 24f, _t.Panel, 6);
                Ui.Border(tag, _t.Text, 2f);
                Ui.Label(tag.transform, "Text", "쓰는 중", 0f, 0f, tw, 24f, 13, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            int? fit = Fit(me, e);
            if (!fit.HasValue) return;
            Ui.Bar(r, "FitBar", w - 12f - 36f - 10f - 110f, rh / 2f - 5f, 110f, 10f, fit.Value / 99f, _t.Line2, _t.Accent);
            Ui.Label(r, "Fit", fit.Value.ToString(), w - 12f - 36f, 0f, 36f, rh, 20, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // 오른쪽: 마지막으로 누른 쪽(공격 또는 수비)의 쓰는 스타일 설명
        private void Detail(PlayerCareerSession p, Entry e)
        {
            Kit.Head(_content, "DetailHead", "고른 스타일", ShowingDefense ? "수비" : "공격", RightX, Top, RightW, _t, 20);
            float h = Bottom - CardY, w = RightW - 36f;
            Image card = Ui.Card(_content, "Detail", RightX, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            Ui.Label(c, "Name", e.Name, 18f, 14f, w, 44f, 34, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "About", e.About, 18f, 62f, w, 26f, 17, _t.Text, TextAnchor.MiddleLeft);
            int? fit = Fit(p.Me, e);
            float tw = (w - 8f) / 2f;
            Kit.Tile(c, "FitTile", "내 능력과 맞는 정도", fit.HasValue ? fit.Value.ToString() : "-", 18f, 100f, tw, 66f, _t, 26);
            string suits = e.Ratings.Count > 0 ? string.Join(" · ", e.Ratings.Select(Labels.Rating)) : "-";
            Kit.Tile(c, "Suits", "어울리는 능력", suits, 18f + tw + 8f, 100f, tw, 66f, _t, 26);
            float y = 180f;
            y = EffectRow(c, "Gain", "효과", e.Gain, y, w, _t.GoodText);
            y = EffectRow(c, "Cost", "단점", e.Cost, y, w, _t.BadText);

            string when = p.Season.Options.UsesPlayStyles ? "다음 경기부터" : "이 시즌은 옛 규칙이라 다음 시즌부터";
            // 설명은 짧게 (2026-11-16 사용자): 내 선수만 적용 · 팀 작전 위에 더해진다 · 언제부터
            Ui.Label(c, "StyleNote", $"내 선수만 적용 · 팀 작전 위에 더해집니다 · {when}", 18f, y + 10f, w, 110f, 14, _t.Sub);

            Image now = Ui.Rect(c, "Current", 18f, h - 18f - 76f, w, 76f, _t.Dark, 12);
            Ui.Label(now.transform, "Head", $"지금 쓰는 스타일 · {when}", 16f, 10f, w - 32f, 20f, 13, _t.SideText);
            Ui.Label(now.transform, "Value", $"공격 {Offense[p.Season.MyOffense].Name} · 수비 {Defense[p.Season.MyDefense].Name}", 16f, 32f, w - 32f, 32f, 20, _t.SideTitle,
                TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 효과 · 단점 한 줄: 왼쪽 이름, 오른쪽 굵은 내용 (쉼표는 · 로)
        private float EffectRow(Transform c, string name, string head, string text, float y, float w, Color headColor)
        {
            Kit.Divider(c, name + " Line", 18f, y, w, _t);
            Ui.Label(c, name + " Head", head, 18f, y, 60f, 56f, 16, headColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            string body = text.Replace(", ", " · ");
            Ui.Label(c, name, body, 78f, y, w - 60f, 56f, Kit.TextWidth(body, 16, FontStyle.Bold) > w - 60f ? 14 : 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            return y + 56f;
        }
    }
}
