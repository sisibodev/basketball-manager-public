using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Replay;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 시즌 시상식 (확정 시안 D04-04 · 05, 플레이오프 MVP 시상식도 같은 모양): 상을 한 장씩 발표하고 마지막에 모아 보기.
    // 상마다 발표 연출(2026-11-16 확정 페이즈 51)이 먼저 나오고, 끝나면 수상 카드(왼쪽) · 투표 결과(오른쪽)가 양쪽에서 미끄러져 들어온다.
    //   신인상 · 식스맨상 · 기량발전상 · 올해의 수비수: 4초 스포트라이트 (AwardsCeremony.Lineup.cs)
    //   MVP: 약 14초 시즌 최고의 한 경기 → 기록 표 → 5 · 4 · 3위 지움 → 암전 (AwardsCeremony.MvpShow.cs)
    //   올루키 팀: 연출 없이 화면 폭 카드 한 장이 바로 올라온다 (AwardsCeremony.AllRookie.cs)
    //   플레이오프 MVP: 10초 라운드마다 바뀌는 다섯 칸 → MVP 띠, 오른쪽은 우승 팀과 우승까지의 길 (AwardsCeremony.FinalsShow.cs)
    // 연출은 아무 곳이나 누르거나 [건너뛰기 ▶▶]로 바로 끝낸다. 무대는 테마와 상관없이 시상식 색(밤색·금색), 투표 결과 칸은 지금 테마(소속 팀 색)
    public sealed partial class AwardsCeremony : MonoBehaviour
    {
        // 시상식 무대 색 (테마와 상관없이 밤색 · 금색). 투표 결과 칸만 지금 테마의 옅은 칸
        private static readonly Color Night = Rgb(0x1A, 0x12, 0x0D), CardBg = Rgb(0x43, 0x30, 0x1E), Cell = Rgb(0x51, 0x34, 0x20), HeroBg = Rgb(0x4A, 0x35, 0x22);
        private static readonly Color Gold = Rgb(0xF2, 0xC1, 0x4E), GoldDeep = Rgb(0xA9, 0x81, 0x1F), Pale = Rgb(0xFF, 0xE0, 0x8A), Muted = Rgb(0xCD, 0xBB, 0xA0);
        private static readonly Color Edge = Rgb(0x8A, 0x60, 0x42), Ring = Rgb(0x72, 0x49, 0x2C), StatCell = new Color(0.1f, 0.07f, 0.05f, 0.45f);

        private const float CardX = 80f, CardY = 218f, CardW = 1120f, CardH = 790f, VotesX = 1224f, VotesW = 616f;
        public const float MvpShowSeconds = 14.3f;   // MVP 연출이 끝나고 MVP 창이 다 들어온 시각
        private const float CheerVolume = 0.9f;
        private const float SlideCard = 120f, SlideList = 160f;   // 끝에 수상 카드 · 목록이 들어오는 거리
        private const float PlainRise = 0.6f;                     // 연출이 없을 때(수상자 없음) 카드가 올라오는 시간

        private Season _season;
        private IReadOnlyList<SeasonAward> _awards;
        private int _myId;
        private string _title, _sub, _doneLabel;
        private Action _done;
        private float _time;
        private bool _cheered;
        private AudioSource _audio;
        private Theme _t;

        // 연출 대상
        private RectTransform _card, _votes;
        private CanvasGroup _cardGroup, _votesGroup, _show;
        private Text _name;
        private Outline _glow;
        private Action<float> _showAnim;     // 발표 연출 층을 시각에 맞춰 놓는다
        private float _slideAt, _showEnd, _cheerAt;

        // 발표 연출이 끝나는 시각 (그 뒤로는 수상 카드 · 목록이 다 보인다)
        public float ShowEnd => _showEnd;
        public bool InShow => !Summary && _show != null && _time < _showEnd;

        public int Step { get; private set; }
        public bool Summary => Step >= _awards.Count;
        public SeasonAward Current => Summary ? null : _awards[Step];
        public bool MvpShow => Current?.Kind == AwardKind.Mvp;

        public static AwardsCeremony Open(Transform parent, Season season, IReadOnlyList<SeasonAward> awards, int myId,
            string title, string sub, string doneLabel, Action done)
        {
            RectTransform stage = Ui.Stage(parent, "AwardsCeremony");
            var c = stage.gameObject.AddComponent<AwardsCeremony>();
            c._season = season;
            c._awards = awards;
            c._myId = myId;
            c._title = title;
            c._sub = sub;
            c._doneLabel = doneLabel;
            c._done = done;
            c.Go(0);
            return c;
        }

        private void Update()
        {
            if (Application.isPlaying) Advance(Time.unscaledDeltaTime);
        }

        // 연출 시계를 seconds만큼 진행 (테스트는 이걸로 끝까지 돌린다)
        public void Advance(float seconds)
        {
            _time += seconds;
            Animate();
        }

        public void Go(int step)
        {
            Step = Mathf.Clamp(step, 0, _awards.Count);
            _time = 0f;
            _cheered = false;
            Draw();
            Animate();
        }

        public void Next() => Go(Step + 1);
        public void ShowAll() => Go(_awards.Count);
        public void Replay() => Go(Step);
        public void Close() => _done?.Invoke();

        // 발표 연출을 건너뛴다 (아무 곳이나 누르거나 [건너뛰기 ▶▶])
        public void SkipShow()
        {
            if (!InShow) return;
            _time = _showEnd;
            Animate();
        }

        // ── 그리기 (확정 시안 D04-04 한 장씩 · D04-05 모아 보기) ──

        private void Draw()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _card = _votes = null;
            _show = null;
            _showAnim = null;
            _name = null;
            _glow = null;
            _slideAt = 0f;
            _showEnd = PlainRise;
            _cheerAt = 0f;
            _t = ThemeSettings.Current;

            Image shade = Ui.Rect(transform, "Shade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Night);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Ui.Label(transform, "Eyebrow", _title.Replace("시즌 ", "SEASON ").Replace(" 시상식", " AWARDS"), 80f, 34f, 600f, 30f, 24, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(transform, "Title", "시즌 시상식", 80f, 64f, 800f, 64f, 50, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(transform, "Sub", _sub, 1040f, 84f, 800f, 26f, 17, Muted, TextAnchor.MiddleRight);
            Tabs();
            if (Summary)
            {
                SummaryGrid();
                return;
            }
            SeasonAward award = _awards[Step];
            if (award.Kind == AwardKind.AllRookie)
            {
                AllRookieCard(award);
                return;
            }
            AwardCard(award);
            if (award.Kind == AwardKind.PlayoffMvp && ShowsChampion) ChampionSide();
            else Votes(award);
            if (award.Winner != null) BuildShow(award);
        }

        // 상마다 발표 연출 층 (카드 · 목록 위). 끝나는 시각과 박수 시각을 정한다
        private void BuildShow(SeasonAward award)
        {
            _show = CeremonyMotion.Layer(transform, "AwardShow");
            _show.blocksRaycasts = true;   // 연출 중에는 뒤를 누를 수 없다 (누르면 건너뛴다)
            _show.interactable = true;
            Ui.Button(_show.transform, "ShowSkipArea", "", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0f, 0f, 0f, 0f), Color.white, 0, SkipShow);
            RectTransform body = Ui.Box(_show.transform, "ShowBody", 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            switch (award.Kind)
            {
                case AwardKind.Mvp:
                    MvpShowBuild(body, award);
                    break;
                case AwardKind.PlayoffMvp:
                    FinalsShowBuild(body, award);
                    break;
                default:
                    LineupBuild(body, award);
                    break;
            }
            foreach (Graphic g in body.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // 그림 위를 눌러도 건너뛰기
            const string skip = "건너뛰기 ▶▶";
            float skipW = Kit.TextWidth(skip, 17, FontStyle.Bold) + 40f;
            Button b = Ui.Button(_show.transform, "ShowSkip", skip, Ui.Reference.x - 48f - skipW, Ui.Reference.y - 34f - 48f, skipW, 48f,
                new Color(0f, 0f, 0f, 0.2f), Color.white, 12, SkipShow, fontSize: 17);
            Ui.Border(b.targetGraphic, new Color(1f, 1f, 1f, 0.85f), 2f);
        }

        // 상 알약 줄: 번호 동그라미 + 이름, 사이에 짧은 선. 오른쪽 끝 "모아 보기"
        private void Tabs()
        {
            float x = 80f;
            for (int i = 0; i < _awards.Count; i++)
            {
                int step = i;
                string name = SeasonAwards.Name(_awards[i].Kind);
                float w = Kit.TextWidth(name, 17, FontStyle.Bold) + 64f;
                bool on = !Summary && i == Step;
                Button b = Ui.Button(transform, $"AwardTab {i}", "", x, 142f, w, 50f, on ? Gold : Cell, on ? CardBg : Color.white, 25, () => Go(step), on ? (Color?)null : Edge);
                Ui.Circle(b.transform, "No", 12f, 12f, 26f, on ? CardBg : Ring, (i + 1).ToString(), 17, Gold);
                Ui.Label(b.transform, "Name", name, 46f, 0f, w - 54f, 50f, 17, on ? CardBg : Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                x += w;
                if (i == _awards.Count - 1) break;
                Ui.Rect(transform, $"AwardLink {i}", x + 8f, 166f, 18f, 2f, Edge);
                x += 34f;
            }
            if (SkipsSummary) return;   // 상 하나 + 우승 팀 칸은 발표 화면이 이미 다 보여 준다: 모아 보기 없음
            float allW = Kit.TextWidth("모아 보기", 17, FontStyle.Bold) + 52f;
            Ui.Button(transform, "AwardTab All", "모아 보기", 1840f - allW, 142f, allW, 50f, Summary ? Gold : Night, Summary ? CardBg : Color.white, 25, ShowAll,
                Summary ? (Color?)null : Gold, 17);
        }

        // 굵은 한 줄 글: 폭에 맞을 때까지 max에서 min까지 줄이고, 줄바꿈하지 않는다 (상 이름 · 수상자 이름이 두 줄로 넘어가 다른 글에 겹치지 않게)
        private static Text OneLine(Transform parent, string name, string text, float x, float y, float w, float h, int max, int min, Color color, Font font = null)
        {
            int size = Kit.FitSize(text, max, min, w, FontStyle.Bold, font);
            Text label = Ui.Label(parent, name, text, x, y, w, h, size, color, TextAnchor.MiddleLeft, FontStyle.Bold, font);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        private void AwardCard(SeasonAward award)
        {
            Image card = Ui.Rect(transform, "AwardCard", CardX, CardY, CardW, CardH, CardBg, 22);
            _glow = card.gameObject.AddComponent<Outline>();
            _glow.effectColor = Gold;
            _glow.effectDistance = new Vector2(3f, -3f);
            _card = card.rectTransform;
            _cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            Transform c = card.transform;
            const float pad = 44f;
            Ui.Label(c, "Eyebrow", Eyebrow(award.Kind), pad, 40f, CardW - pad * 2f, 30f, 24, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            bool mvpWord = award.Kind == AwardKind.Mvp;
            // 상 이름은 한 줄: "플레이오프 MVP"처럼 긴 이름은 카드 폭에 맞을 때까지 글자를 줄인다 (두 줄이 되면 위 영문 작은 글에 겹친다)
            OneLine(c, "Name", mvpWord ? "MVP" : SeasonAwards.Name(award.Kind), pad, 72f, CardW - pad * 2f, 120f, mvpWord ? 120 : 72, 36, Color.white, mvpWord ? Ui.Num : null);

            AwardVote win = award.Winner;
            if (win == null)
            {
                bool noPrior = award.Kind == AwardKind.MostImproved && _season.PriorImpact.Count == 0;
                Ui.Label(c, "Nobody", noPrior ? "비교할 지난 시즌 기록이 없어 올해는 수상자가 없습니다" : "올해는 자격을 채운 선수가 없습니다", pad, 240f, CardW - pad * 2f, 40f, 28, Muted);
            }
            else Winner(c, award, win, pad);

            float by = CardH - pad - 64f;
            if (award.Winner != null) Ui.Button(c, "AwardReplay", "연출 다시 보기", pad, by, 200f, 64f, new Color(0f, 0f, 0f, 0f), Muted, 12, Replay, Ring, 19);
            // 플레이오프 MVP 하나 + 우승 팀 칸(SkipsSummary): 모아 보기도 배치만 다르고 같은 정보라 "확인"으로 바로 닫는다 (사용자 2026-11-17)
            if (!SkipsSummary) Ui.Button(c, "AwardAll", "모두 보기", CardW - pad - 240f - 12f - 160f, by, 160f, 64f, new Color(0f, 0f, 0f, 0f), Color.white, 12, ShowAll, Ring, 19);
            string next = SkipsSummary ? "확인" : Step + 1 >= _awards.Count ? "모아 보기" : "다음 상";
            Button go = Ui.Button(c, "AwardNext", next, CardW - pad - 240f, by, 240f, 64f, Gold, CardBg, 12, SkipsSummary ? (UnityEngine.Events.UnityAction)Close : Next, fontSize: 22);
            Kit.Drop(go.targetGraphic, GoldDeep, 5f);
        }

        // 수상자: 팀 마크(금색 고리) · 이름 · 팀과 성적 · 숫자 칸 4개 · 이유
        private void Winner(Transform c, SeasonAward award, AwardVote win, float pad)
        {
            Team team = _season.League.Teams[win.Line.TeamId];
            bool mine = win.Player.Id == _myId;
            Ui.Circle(c, "BadgeRing", pad - 8f, 210f, 172f, new Color(Gold.r, Gold.g, Gold.b, 0.25f), "", 1);
            Ui.Circle(c, "BadgeGold", pad - 2f, 216f, 160f, Gold, "", 1);
            Kit.Mark(c, "Badge", team.Identity, pad, 218f, 156f);
            float tx = pad + 156f + 30f, tw = CardW - tx - pad;
            _name = OneLine(c, "Winner", win.Player.KoreanName, tx, 222f, tw, 84f, 68, 34, Pale);
            if (mine)
            {
                float mx = tx + Mathf.Min(tw - 110f, _name.preferredWidth) + 16f;
                Kit.Tag(c, "MineTag", "내 선수", mx, 246f, Gold, CardBg, 18, 36f);
            }
            Ui.Label(c, "Team", $"{team.Identity.KoreanName} · {Labels.Record(_season.Standings.Of(team.Id))}", tx, 308f, tw, 30f, 22, Muted, TextAnchor.MiddleLeft);
            (string k, string v)[] stats = Stats(award.Kind, win);
            float cw = (CardW - pad * 2f - 12f * (stats.Length - 1)) / stats.Length;
            int valueSize = stats.Length > 4 ? 56 : 64;
            for (int i = 0; i < stats.Length; i++)
            {
                Image cell = Ui.Rect(c, $"Stat {i}", pad + i * (cw + 12f), 404f, cw, 124f, StatCell, 14);
                Ui.Border(cell, new Color(Gold.r, Gold.g, Gold.b, 0.25f));
                Ui.Label(cell.transform, "Key", stats[i].k, 20f, 14f, cw - 40f, 22f, 16, Muted);
                Text v = Ui.Label(cell.transform, "Value", stats[i].v, 20f, 38f, cw - 40f, 76f, valueSize, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                v.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            Ui.Label(c, "Why", Why(award.Kind, win), pad, 550f, CardW - pad * 2f, 60f, 19, Muted);
        }

        // 투표 결과 (지금 테마의 옅은 칸): 1위는 옅은 금색 + 금색 테두리, 줄 아래 점수 막대
        private void Votes(SeasonAward award)
        {
            Image panel = Ui.Rect(transform, "Votes", VotesX, CardY, VotesW, CardH, _t.Panel, 22);
            _votes = panel.rectTransform;
            _votesGroup = panel.gameObject.AddComponent<CanvasGroup>();
            Transform v = panel.transform;
            const float pad = 30f;
            float w = VotesW - pad * 2f;
            Ui.Label(v, "Head", $"투표 결과 · 상위 {SeasonAwards.Ballot}명", pad, 30f, w, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            int top = award.Top.Count == 0 ? 1 : Mathf.Max(1, award.Top[0].Score);
            string sub = ColorUtility.ToHtmlStringRGB(_t.Sub);
            for (int i = 0; i < award.Top.Count; i++)
            {
                AwardVote vote = award.Top[i];
                bool mine = vote.Player.Id == _myId, first = i == 0;
                Image row = Ui.Rect(v, $"Vote {i}", pad, 76f + i * 102f, w, 92f, first || mine ? _t.MeRow : _t.Panel2, 14);
                if (first || mine) Ui.Border(row, _t.Me, 2f);
                Transform r = row.transform;
                Ui.Label(r, "Rank", (i + 1).ToString(), 18f, 0f, 44f, 92f, first ? 52 : 40, first ? _t.AccentText : _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                Ui.Label(r, "Name", vote.Player.KoreanName, 80f, 16f, w - 240f, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(r, "Line", VoteLine(award.Kind, vote), 80f, 48f, w - 240f, 24f, 16, _t.Sub);
                Ui.Label(r, "Points", $"{vote.Score}<size=16><color=#{sub}> 점</color></size>", w - 170f, 0f, 150f, 92f, 40, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
                Ui.Rect(r, "Bar", 0f, 87f, w * Mathf.Clamp01(vote.Score / (float)top), 5f, first ? _t.Accent : _t.Line2);
            }
            Ui.Label(v, "Rule", Rule(award.Kind), pad, CardH - 96f, w, 70f, 15, _t.Sub);
        }

        // 모아 보기: MVP(없으면 플레이오프 MVP)는 왼쪽 두 칸 높이로 크게, 나머지는 오른쪽 2열
        private void SummaryGrid()
        {
            const float top = 218f, height = 700f, gap = 18f, left = 80f, width = 1760f;
            if (ShowsChampion)
            {
                // 상이 하나(플레이오프 MVP)일 때 B안 P53AwardsChampion: 왼쪽 상 카드, 오른쪽 우승 팀과 플레이오프 길
                const float heroW = 574f;
                SummaryCard(0, left, top, heroW, height, true);
                ChampionCard(left + heroW + gap, top, width - heroW - gap, height);
                DoneButton();
                return;
            }
            float cw = (width - gap * 2f) / 3f, ch = (height - gap) / 2f;
            int hero = -1;
            for (int i = 0; i < _awards.Count; i++)
            {
                if (_awards[i].Kind == AwardKind.Mvp || (_awards[i].Kind == AwardKind.PlayoffMvp && hero < 0)) hero = i;
            }
            if (SummaryWithRookies(hero)) return;   // 올루키 열이 있는 A안 (AwardsCeremony.AllRookie.cs)
            int slot = 0;
            for (int i = 0; i < _awards.Count; i++)
            {
                if (i == hero)
                {
                    SummaryCard(i, left, top, cw, height, true);
                    continue;
                }
                int cell = hero >= 0 ? slot + slot / 2 + 1 : slot;   // 큰 칸이 있으면 왼쪽 열을 비운다
                SummaryCard(i, left + cell % 3 * (cw + gap), top + cell / 3 * (ch + gap), cw, ch, false);
                slot++;
            }
            DoneButton();
        }

        private void DoneButton()
        {
            Button done = Ui.Button(transform, "AwardsDone", _doneLabel, 1840f - 260f, 944f, 260f, 64f, Gold, CardBg, 12, Close, fontSize: 22);
            Kit.Drop(done.targetGraphic, GoldDeep, 5f);
        }

        // 모아 보기를 건너뛰는가: 상 하나 + 우승 팀 칸이면 발표 화면에 이미 같은 정보가 있다
        public bool SkipsSummary => ShowsChampion;

        // 모아 보기에 우승 팀 칸을 함께 그리는가: 상이 하나뿐이고 이 시즌 플레이오프 우승 팀이 정해졌다
        public bool ShowsChampion => _awards.Count == 1 && _season.Playoffs?.ChampionId is int champ && champ >= 0 && champ < _season.League.Teams.Count;

        // 우승 팀 칸: 팀 마크 · "시즌 n 우승" · 팀 이름 · 정규 시즌 성적과 시드, 파이널 결과 띠, 우승까지 라운드마다 상대와 시리즈 승패
        private Image ChampionCard(float x, float y, float w, float h)
        {
            int champ = _season.Playoffs.ChampionId.Value;
            TeamIdentity team = _season.League.Teams[champ].Identity;
            IReadOnlyList<ChampionRound> path = ChampionPath.Of(_season.Playoffs, _season.League);
            Image card = Ui.Rect(transform, "ChampionCard", x, y, w, h, CardBg, 20);
            Ui.Border(card, new Color(1f, 1f, 1f, 0.1f));
            Transform c = card.transform;
            const float padX = 40f;
            float iw = w - padX * 2f;
            Ui.Label(c, "Eyebrow", _title.Replace("시즌 ", "SEASON ").Replace(" 시상식", " CHAMPION"), padX, 28f, iw, 24f, 19, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);

            const float markSize = 150f, headY = 66f;
            Kit.Mark(c, "ChampionMark", team, padX, headY, markSize);
            float tx = padX + markSize + 28f, tw = w - tx - padX;
            Ui.Label(c, "Won", _title.Replace(" 시상식", " 우승"), tx, headY + 2f, tw, 28f, 22, Muted, TextAnchor.MiddleLeft);
            OneLine(c, "Champion", team.KoreanName, tx, headY + 30f, tw, 86f, 72, 40, Color.white);
            int seed = ChampionPath.SeedOf(_season.Playoffs);
            string conf = team.Conference == Conference.West ? "서부" : "동부";
            string record = $"정규 시즌 {Labels.Record(_season.Standings.Of(champ))}" + (seed > 0 ? $" · {conf} {seed}번 시드" : "");
            Ui.Label(c, "Record", record, tx, headY + 118f, tw, 28f, Kit.FitSize(record, 22, 15, tw, FontStyle.Normal), Muted, TextAnchor.MiddleLeft);

            float fy = headY + markSize + 22f;
            ChampionRound final = path.LastOrDefault(r => r.Final);
            if (final != null) FinalBand(c, team, final, padX, fy, iw);
            float ry = fy + (final != null ? 96f + 18f : 0f);
            Ui.Label(c, "PathHead", "우승까지", padX, ry, iw, 22f, 16, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            ry += 26f;
            float rowH = path.Count == 0 ? 62f : Mathf.Min(62f, (h - 20f - ry) / path.Count);
            for (int i = 0; i < path.Count; i++) RoundRow(c, path[i], i, padX, ry + i * rowH, iw, rowH);
            return card;
        }

        // 플레이오프 MVP 한 장 보기의 오른쪽: 투표 결과 대신 우승 팀과 우승까지의 길 (페이즈 51 · 확정 B안)
        private void ChampionSide()
        {
            Image card = ChampionCard(VotesX, CardY, VotesW, CardH);
            _votes = card.rectTransform;
            _votesGroup = card.gameObject.AddComponent<CanvasGroup>();
        }

        // 파이널 띠: "파이널" · 우승 팀 마크와 이름 · 큰 시리즈 승패 · 상대 이름과 마크
        private void FinalBand(Transform c, TeamIdentity team, ChampionRound final, float x, float y, float w)
        {
            Transform band = Ui.Rect(c, "FinalBand", x, y, w, 96f, new Color(0f, 0f, 0f, 0.28f), 14).transform;
            TeamIdentity opp = _season.League.Teams[final.OpponentId].Identity;
            float cx = 22f;
            string mine = ChampionPath.ShortName(team), theirs = ChampionPath.ShortName(opp), score = $"{final.Wins} – {final.Losses}";
            // 좁은 칸(한 장 보기 오른쪽)에서는 마크를 빼고 승패 글자를 줄인다
            float names = Kit.TextWidth("파이널", 20, FontStyle.Bold) + Kit.TextWidth(mine, 22, FontStyle.Bold) + Kit.TextWidth(theirs, 22, FontStyle.Bold) + 22f + 18f * 4f;
            bool marks = names + Kit.TextWidth(score, 64, FontStyle.Bold, Ui.Num) + (44f + 18f) * 2f <= w;
            int scoreSize = marks || names + Kit.TextWidth(score, 64, FontStyle.Bold, Ui.Num) <= w ? 64 : 44;
            Ui.Label(band, "Label", "파이널", cx, 0f, 80f, 96f, 20, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            cx += Kit.TextWidth("파이널", 20, FontStyle.Bold) + 18f;
            if (marks)
            {
                Kit.Mark(band, "WinnerMark", team, cx, 26f, 44f);
                cx += 44f + 18f;
            }
            Ui.Label(band, "Winner", mine, cx, 0f, 300f, 96f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            cx += Kit.TextWidth(mine, 22, FontStyle.Bold) + 18f;
            Ui.Label(band, "Score", score, cx, 0f, 220f, 96f, scoreSize, Pale, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num).horizontalOverflow = HorizontalWrapMode.Overflow;
            cx += Kit.TextWidth(score, scoreSize, FontStyle.Bold, Ui.Num) + 18f;
            Ui.Label(band, "Loser", theirs, cx, 0f, 300f, 96f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            cx += Kit.TextWidth(theirs, 22, FontStyle.Bold) + 18f;
            if (marks) Kit.Mark(band, "LoserMark", opp, cx, 26f, 44f);
        }

        // 우승까지 한 줄: 라운드 이름 · 시리즈 승패 · vs 상대 마크와 이름 (파이널 줄은 금색으로 굵게)
        private void RoundRow(Transform c, ChampionRound r, int i, float x, float y, float w, float h)
        {
            RectTransform row = Ui.Box(c, $"PathRound {i}", x, y, w, h);
            Ui.Rect(row, "Line", 0f, 0f, w, 1f, new Color(1f, 1f, 1f, 0.1f));
            TeamIdentity opp = _season.League.Teams[r.OpponentId].Identity;
            FontStyle style = r.Final ? FontStyle.Bold : FontStyle.Normal;
            Ui.Label(row, "Round", r.Name, 0f, 0f, 150f, h, 20, r.Final ? Gold : Muted, TextAnchor.MiddleLeft, style);
            Ui.Label(row, "Series", $"{r.Wins} – {r.Losses}", 164f, 0f, 90f, h, 34, r.Final ? Pale : Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(row, "Vs", "vs", 268f, 0f, 30f, h, 20, Muted, TextAnchor.MiddleLeft);
            Kit.Mark(row, "OppMark", opp, 312f, (h - 36f) / 2f, 36f);
            Ui.Label(row, "Opp", opp.KoreanName, 362f, 0f, w - 362f, h, Kit.FitSize(opp.KoreanName, 20, 14, w - 362f, style), Color.white, TextAnchor.MiddleLeft, style);
        }

        private void SummaryCard(int i, float x, float y, float w, float h, bool hero)
        {
            SeasonAward a = _awards[i];
            AwardVote win = a.Winner;
            bool mine = win != null && win.Player.Id == _myId;
            int myRank = a.Top.ToList().FindIndex(v => v.Player.Id == _myId);
            Image box = Ui.Rect(transform, $"Summary {i}", x, y, w, h, hero ? HeroBg : Cell, 20);
            Ui.Border(box, mine ? Gold : Edge, mine ? 2f : 1f);
            Transform b = box.transform;
            Ui.Label(b, "Big", (i + 1).ToString(), w - 140f, -10f, 120f, 170f, 150, new Color(Gold.r, Gold.g, Gold.b, 0.1f), TextAnchor.UpperRight, FontStyle.Bold, Ui.Num);
            bool narrow = w < NarrowSummaryW;   // 올루키 열이 있는 A안: 칸이 좁아 영문 줄 · 마크 · 글자를 줄인다 (시안 P68SummaryA)
            Ui.Label(b, "Eyebrow", Eyebrow(a.Kind), 32f, 28f, w - 64f, 24f, narrow && !hero ? 16 : 19, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            bool mvpWord = a.Kind == AwardKind.Mvp;
            string awardName = mvpWord ? "MVP" : SeasonAwards.Name(a.Kind);
            OneLine(b, "Name", awardName, 32f, 58f, w - 64f, hero ? 90f : 44f, hero ? 72 : 32, hero ? 36 : 20, Color.white, mvpWord ? Ui.Num : null);
            // 아래 묶음 (페이즈 55 A안): 아래에서부터 기록 → 선수 이름 → 팀 이름 → 팀 마크 순으로 쌓는다
            SummaryStack s = hero ? (narrow ? HeroNarrowStack : HeroStack) : narrow ? NarrowStack : SmallStack;
            float recordY = h - s.Bottom - s.RecordH, nameY = recordY - s.NameH, teamY = nameY - s.TeamH, markY = teamY - s.MarkGap - s.Mark;
            if (win == null) Ui.Label(b, "Winner", "수상자 없음", 32f, nameY, w - 64f, s.NameH, hero ? 34 : 28, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            else
            {
                TeamIdentity club = _season.League.Teams[win.Line.TeamId].Identity;
                Kit.Mark(b, "WinnerMark", club, 32f, markY, s.Mark);
                OneLine(b, "WinnerTeam", club.KoreanName, 32f, teamY, w - 64f, s.TeamH, s.TeamSize, s.TeamSize - 6, Muted);
                OneLine(b, "Winner", win.Player.KoreanName, 32f, nameY, w - 64f, s.NameH, hero ? 68 : narrow ? 36 : 40, hero ? 34 : 22, hero ? Pale : Color.white);
                Ui.Label(b, "Line", VoteLine(a.Kind, win), 32f, recordY, w - 64f, s.RecordH, s.RecordSize, Muted, TextAnchor.MiddleLeft);   // 팀 이름은 위 줄에 있으니 기록만
            }
            string tag = mine ? "내 선수 수상" : myRank > 0 ? $"내 선수 {myRank + 1}위" : null;
            if (tag == null) return;
            // 큰 칸은 상 이름 아래 그대로, 작은 칸은 팀 마크 오른쪽 옆 (아래쪽은 기록 줄 자리)
            const float tagH = 34f;
            float tagX = hero || win == null ? 32f : 32f + s.Mark + 16f;
            float tagY = hero ? 180f : win == null ? h - 28f - tagH : markY + (s.Mark - tagH) / 2f;
            Kit.Tag(b, "MineTag", tag, tagX, tagY, mine ? Gold : Ring, mine ? CardBg : Gold, 16, tagH);
        }

        // 모아 보기 칸 아래 묶음 크기 (시안 gen_p63.py acard): 아래 여백 · 기록 · 선수 이름 · 팀 이름 칸 높이, 마크와 팀 이름 사이, 마크 크기, 글자 크기
        private readonly struct SummaryStack
        {
            public readonly float Bottom, RecordH, NameH, TeamH, MarkGap, Mark;
            public readonly int RecordSize, TeamSize;

            public SummaryStack(float bottom, float recordH, float nameH, float teamH, float markGap, float mark, int recordSize, int teamSize)
            {
                Bottom = bottom; RecordH = recordH; NameH = nameH; TeamH = teamH; MarkGap = markGap; Mark = mark; RecordSize = recordSize; TeamSize = teamSize;
            }
        }

        private static readonly SummaryStack HeroStack = new SummaryStack(36f, 30f, 84f, 34f, 14f, 220f, 22, 26);
        private static readonly SummaryStack SmallStack = new SummaryStack(24f, 26f, 50f, 26f, 8f, 84f, 18, 18);
        // 올루키 열이 있는 모아 보기 (시안 P68SummaryA): MVP 칸 폭 440 · 마크 200, 작은 칸 폭 402 · 마크 76, 팀 이름 17, 이름 36, 기록 16
        private const float NarrowSummaryW = 450f;
        private static readonly SummaryStack HeroNarrowStack = new SummaryStack(36f, 30f, 84f, 34f, 14f, 200f, 22, 26);
        private static readonly SummaryStack NarrowStack = new SummaryStack(22f, 24f, 46f, 24f, 8f, 76f, 16, 17);

        private static Image Plain(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            Image img = Ui.Rect(parent, name, x, y, w, h, color);
            img.raycastTarget = false;
            return img;
        }

        // 시각 _time에 맞춰 연출 요소를 놓는다: 발표 연출 층 → (끝날 때) 수상 카드는 왼쪽에서, 목록은 오른쪽에서 미끄러져 들어온다
        private void Animate()
        {
            if (Summary || _card == null) return;
            if (!_cheered && _show != null && _time >= _cheerAt)
            {
                _cheered = true;
                Cheer();
            }
            _showAnim?.Invoke(_time);
            if (_show != null)
            {
                CeremonyMotion.Alpha(_show, CeremonyMotion.At(_time, _slideAt, 1f, _showEnd, 0f));
                _show.blocksRaycasts = InShow;
            }

            float p = _show == null ? Ease(_time / PlainRise) : CeremonyMotion.Smooth(_time, _slideAt, _showEnd);
            _cardGroup.alpha = p;
            _card.anchoredPosition = new Vector2(CardX - SlideCard * (1f - p), -CardY);
            if (_votes != null)   // 올루키 팀 단계는 카드 한 장뿐
            {
                _votesGroup.alpha = p;
                _votes.anchoredPosition = new Vector2(VotesX + SlideList * (1f - p), -CardY);
            }
            if (!MvpShow || _glow == null) return;

            // MVP 카드 테두리는 은은하게 빛난다
            float pulse = _time > _showEnd ? 0.5f + 0.5f * Mathf.Sin((_time - _showEnd) * Mathf.PI / 1.2f) : 0f;
            _glow.effectColor = Color.Lerp(Gold, Pale, pulse);
            _glow.effectDistance = new Vector2(2f + pulse * 2f, -2f - pulse * 2f);
        }

        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        // 박수 (소리 설정에서 박수를 껐으면 내지 않는다)
        private void Cheer()
        {
            if (!Application.isPlaying || !SoundSettings.Audible(SoundKind.Applause)) return;
            AudioClip clip = Resources.Load<AudioClip>("Audio/applause");
            if (clip == null) return;
            if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
            // 탭을 넘길 때마다 겹쳐 커지지 않게: 앞 박수를 끊고 처음부터 다시
            _audio.Stop();
            _audio.clip = clip;
            _audio.volume = CheerVolume * SoundSettings.Gain;
            _audio.Play();
        }

        // ── 문구 ──

        private static string Eyebrow(AwardKind k) => k switch
        {
            AwardKind.Mvp => "MOST VALUABLE PLAYER",
            AwardKind.DefensivePlayer => "DEFENSIVE PLAYER OF THE YEAR",
            AwardKind.Rookie => "ROOKIE OF THE YEAR",
            AwardKind.SixthMan => "SIXTH MAN OF THE YEAR",
            AwardKind.MostImproved => "MOST IMPROVED PLAYER",
            AwardKind.AllRookie => "ALL-ROOKIE TEAM",
            _ => "PLAYOFF MVP",
        };

        private static string PerGame(int total, int games) => games == 0 ? "-" : (total * 10 / games / 10f).ToString("0.0");

        private static string Pct(int made, int tried) => tried == 0 ? "-" : $"{made * 1000 / tried / 10f:0.0}%";

        private (string, string)[] Stats(AwardKind k, AwardVote v)
        {
            PlayerSeasonLine l = v.Line;
            string minutes = l.Games == 0 ? "-" : $"{l.TimeDs / 600 / l.Games}분";
            switch (k)
            {
                case AwardKind.DefensivePlayer:
                    return new[] { ("스틸", PerGame(l.Stl, l.Games)), ("블록", PerGame(l.Blk, l.Games)), ("수비 리바", PerGame(l.Drb, l.Games)), ("출전", minutes) };
                case AwardKind.SixthMan:
                    return new[] { ("득점", PerGame(l.Points, l.Games)), ("선발", $"{l.Starts}경기"), ("리바", PerGame(l.Reb, l.Games)), ("출전", minutes) };
                case AwardKind.MostImproved:
                {
                    int now = SeasonAwards.Impact(l);
                    return new[] { ("작년 종합 성적", Tenths(now - v.ImpactGain)), ("올해 종합 성적", Tenths(now)), ("득점", PerGame(l.Points, l.Games)), ("출전", minutes) };
                }
                case AwardKind.PlayoffMvp:
                    return new[] { ("득점", PerGame(l.Points, l.Games)), ("리바", PerGame(l.Reb, l.Games)), ("어시", PerGame(l.Ast, l.Games)), ("경기", $"{l.Games}") };
                case AwardKind.Rookie:
                    return new[] { ("득점", PerGame(l.Points, l.Games)), ("리바", PerGame(l.Reb, l.Games)), ("어시", PerGame(l.Ast, l.Games)), ("출전", minutes) };
                default:
                    // MVP (페이즈 51): 득점 · 리바 · 경기 MVP · 더블더블 · 트리플더블 횟수
                    return new[] { ("득점", PerGame(l.Points, l.Games)), ("리바", PerGame(l.Reb, l.Games)), ("경기 MVP", $"{l.GameMvps}회"),
                        ("더블더블", $"{l.DoubleDoubles}회"), ("트리플더블", $"{l.TripleDoubles}회") };
            }
        }

        private string Why(AwardKind k, AwardVote v)
        {
            PlayerSeasonLine l = v.Line;
            string record = Labels.Record(_season.Standings.Of(l.TeamId));
            switch (k)
            {
                case AwardKind.Mvp: return $"경기당 {PerGame(l.Points, l.Games)}점으로 팀을 {record}로 이끌었습니다.";
                case AwardKind.DefensivePlayer:
                    return $"스틸·블록과 수비 능력치(대인 {v.Player.Ratings[RatingId.PerimeterD]} · 골밑 {v.Player.Ratings[RatingId.InsideD]})로 상대를 막았습니다.";
                case AwardKind.Rookie: return $"데뷔 시즌 {l.Games}경기에서 경기당 {PerGame(l.Points, l.Games)}점을 올렸습니다.";
                case AwardKind.SixthMan: return $"벤치에서 나와 경기당 {PerGame(l.Points, l.Games)}점을 보탰습니다.";
                case AwardKind.MostImproved: return $"지난 시즌보다 경기당 종합 성적이 {Tenths(v.ImpactGain)} 올랐습니다.";
                default: return $"플레이오프 {l.Games}경기에서 경기당 {PerGame(l.Points, l.Games)}점으로 우승을 이끌었습니다.";
            }
        }

        private string VoteLine(AwardKind k, AwardVote v)
        {
            PlayerSeasonLine l = v.Line;
            switch (k)
            {
                case AwardKind.DefensivePlayer: return $"{PerGame(l.Stl, l.Games)}스틸 {PerGame(l.Blk, l.Games)}블록";
                case AwardKind.MostImproved: return $"종합 +{Tenths(v.ImpactGain)} · {PerGame(l.Points, l.Games)}점";
                case AwardKind.SixthMan: return $"{PerGame(l.Points, l.Games)}점 · 선발 {l.Starts}/{l.Games}경기";
                default: return $"{PerGame(l.Points, l.Games)}점 {PerGame(l.Reb, l.Games)}리바 {PerGame(l.Ast, l.Games)}어시";
            }
        }

        // 활약 점수(×10)를 화면 단위로
        private static string Tenths(int impact) => (impact / 10f).ToString("0.0");

        private static string Rule(AwardKind k) => k switch
        {
            AwardKind.Mvp => "활약 점수(득점·리바·어시·스틸·블록 − 턴오버)와 팀 승률로 뽑습니다. 팀 경기의 65% 이상 출전.",
            AwardKind.DefensivePlayer => "스틸·블록·수비 리바운드와 수비 능력치(대인·골밑 수비)로 뽑습니다. 팀 경기의 절반 이상 출전.",
            AwardKind.Rookie => "이 리그에서 처음 뛰는 시즌인 선수 중 활약 점수로 뽑습니다 (나이와 상관없습니다. 지난 기록이 없는 첫 시즌은 19세 이하).",
            AwardKind.SixthMan => "선발보다 교체로 더 많이 나온 선수 중 활약 점수로 뽑습니다.",
            AwardKind.MostImproved => "지난 시즌 대비 경기당 종합 성적(득점·리바·어시·스틸·블록 − 턴오버) 상승폭으로 뽑습니다. 두 시즌 모두 팀 경기의 절반 이상 출전.",
            _ => "우승 팀 선수의 플레이오프 활약 점수와 출전 경기로 뽑습니다.",
        };

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
