using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴식 (확정 시안 P52, 인계 문서 2026-11-15): ① 은퇴 발표 → 시즌 필름(2026-11-16, RetirementCeremony.Film.cs) → ② 커리어 숫자(세어 올라간다) → ③ 커리어 평가
    // → (조건이면) ④ 영구결번 → (조건이면) ⑤ 명예의 전당. 시즌 필름은 최종 성적이 뜨면 누를 때까지 기다린다
    // (작업 78: 시즌이 지나가는 중에 누르면 최종 성적으로).
    // 아무 곳이나 누르면 바로 다음 장면, 누르지 않으면 장면 연출이 끝나고 4초 뒤 다음 장면. 장면이 바뀔 때 0.4초 페이드.
    // [건너뛰기 ▶▶]는 어느 장면에서든 바로 끝낸다 (끝나면 done → 은퇴 기록 화면).
    // 색: 은퇴할 때 소속 팀의 팀 색 테마 (④는 결번하는 팀의 색, ⑤는 명예의 전당 고유 색). 장면 그리기는 RetirementCeremony.Scenes.cs · Honors.cs
    public sealed partial class RetirementCeremony : MonoBehaviour
    {
        public const float FadeSeconds = 0.4f;      // 장면이 바뀔 때 검은 바탕에서 떠오르는 시간
        public const float HoldSeconds = 4f;        // 연출이 끝난 뒤 자동으로 넘어가기까지
        public const float CountUpSeconds = 1.6f;   // ② 숫자가 0에서 세어 올라가는 시간
        public const float RiseSeconds = 1.4f;      // ④ 깃발이 아래에서 올라와 걸리는 시간
        private const float RiseFrom = 900f;        // ④ 깃발이 출발하는 곳 (걸리는 자리에서 아래로)

        private static readonly string[] SceneNames = { "은퇴 발표", "커리어 숫자", "커리어 평가", "영구결번", "명예의 전당", "시즌 필름" };
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private PlayerCareerSession _p;
        private CareerEvaluation _e;
        private Action _done;
        private Action<int> _moved;
        private TeamIdentity _team;          // 은퇴할 때 소속 팀
        private TeamIdentity _retiredTeam;   // 영구결번하는 팀 (없으면 null)
        private Theme _t;                    // 은퇴할 때 소속 팀의 팀 색 테마
        private string _name;
        private int _jersey;
        private float _time;

        // 연출 대상 (장면마다 새로)
        private CanvasGroup _scene;
        private readonly List<(Text label, int target)> _counters = new List<(Text, int)>();
        private RectTransform _banner;
        private float _bannerY;
        private CanvasGroup _skipPill, _waitPill;   // 시즌 필름의 가운데 아래 안내 알약 (지나가는 중 / 최종 성적)

        public IReadOnlyList<CeremonyScene> Scenes { get; private set; } = Array.Empty<CeremonyScene>();
        public int Index { get; private set; }
        public CeremonyScene Scene => Scenes[Index];
        public CareerEvaluation Evaluation => _e;
        public bool Closed { get; private set; }

        // 장면 연출이 끝나는 시각 (페이드 포함). 그 뒤 HoldSeconds가 지나면 다음 장면
        public float AnimSeconds => Scene == CeremonyScene.Film ? FilmSeconds
            : FadeSeconds + (Scene == CeremonyScene.Numbers ? CountUpSeconds : Scene == CeremonyScene.RetiredNumber ? RiseSeconds : 0f);
        public float SceneSeconds => Scene == CeremonyScene.Film ? FilmSeconds : AnimSeconds + HoldSeconds;

        // start: 처음 보여 줄 장면 번호 (화면을 다시 그려도 보던 장면에서), moved: 장면이 바뀔 때마다, done: 끝나거나 건너뛰면 한 번
        public static RetirementCeremony Open(Transform parent, PlayerCareerSession p, CareerEvaluation e, int start, Action<int> moved, Action done)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (e == null) throw new ArgumentNullException(nameof(e));
            RectTransform stage = Ui.Stage(parent, "RetirementCeremony");
            var c = stage.gameObject.AddComponent<RetirementCeremony>();
            c._p = p;
            c._e = e;
            c._done = done;
            c._moved = moved;
            c._team = TeamOf(p, e.LastTeamAbbr) ?? p.Team?.Identity;
            c._retiredTeam = e.RetiredNumber == null ? null : TeamOf(p, e.RetiredNumber.TeamAbbr);
            c._t = ThemeSettings.ForTeam(c._team);
            c._name = p.Me?.KoreanName ?? HallName(p) ?? "내 선수";
            c._jersey = p.Jersey;
            c.Scenes = e.Scenes;
            c.Go(start);
            return c;
        }

        // 은퇴한 내 선수의 커리어 평가 (세이브 옆 기록 · 받은 상 · 리그 기록판 · 리그가 기억한 최고 종합)
        public static CareerEvaluation Evaluate(PlayerCareerSession p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            int tracked = p.League.Careers.TryGetValue(p.MyId, out CareerPeak peak) ? peak.PeakOvr : 0;
            string position = p.Me == null ? "" : PlayerLabels.PositionName(p.Me.Primary);
            IReadOnlyList<string> records = CareerEvaluation.HeldRecordLabels(p.Data.LeagueRecords, p.MyId);
            return CareerEvaluation.Evaluate(p.Data.Seasons, p.Data.Awards, records, position, tracked);
        }

        // 약자로 리그의 팀 (연고 이전 등으로 지금 없는 약자면 null)
        public static TeamIdentity TeamOf(PlayerCareerSession p, string abbr) =>
            string.IsNullOrEmpty(abbr) ? null : p.League.Teams.FirstOrDefault(t => t.Identity.Abbr == abbr)?.Identity;

        // 팀 짧은 이름 ("마이애미"): 한글 도시 이름, 없으면 한글 이름, 팀을 모르면 약자
        public static string ShortName(TeamIdentity team, string abbr) =>
            team == null ? abbr : team.CityKo.Length > 0 ? team.CityKo : team.KoreanName;

        private static string HallName(PlayerCareerSession p) =>
            p.League.HallOfFame.LastOrDefault(h => h.PlayerId == p.MyId && !h.Legend)?.KoreanName;

        private void Update()
        {
            if (Application.isPlaying) Advance(Time.unscaledDeltaTime);
        }

        // 연출 시계를 seconds만큼 진행 (테스트는 이걸로 돌린다). 연출이 끝나고 HoldSeconds가 지나면 다음 장면
        public void Advance(float seconds)
        {
            if (Closed) return;
            _time += seconds;
            bool film = Scene == CeremonyScene.Film;
            if (film) _time = Mathf.Min(_time, FilmSeconds);   // 시즌 필름의 최종 성적은 누를 때까지 그대로 (작업 78)
            Animate();
            if (film || _time < SceneSeconds) return;
            UiSound.MarkSelect();
            UiSound.AfterClick();   // 저절로 넘어갈 때도 고르는 소리 (있는 효과음)
            Next();
        }

        // 지금 장면의 연출을 끝난 모습으로 (캡처용. 자동 넘김 시계는 그 시각부터)
        public void Settle()
        {
            _time = AnimSeconds;
            Animate();
        }

        public void Go(int index)
        {
            if (Closed) return;
            Index = Mathf.Clamp(index, 0, Scenes.Count - 1);
            _time = 0f;
            Draw();
            Animate();
            _moved?.Invoke(Index);
        }

        // 다음 장면 (마지막 장면이면 끝)
        public void Next()
        {
            if (Closed) return;
            if (Index + 1 >= Scenes.Count) Close();
            else Go(Index + 1);
        }

        // 아무 곳이나 눌렀을 때: 시즌 필름에서 시즌이 지나가는 중이면 최종 성적으로, 아니면 다음 장면
        public void Click()
        {
            if (Closed) return;
            if (Scene == CeremonyScene.Film && _time < _filmFinalAt)
            {
                _time = _filmFinalAt;
                Animate();
                return;
            }
            Next();
        }

        public void Skip() => Close();

        private void Close()
        {
            if (Closed) return;
            Closed = true;
            _done?.Invoke();
        }

        // ── 그리기 ──

        private void Draw()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _counters.Clear();
            _banner = null;
            _filmAnim = null;
            _skipPill = _waitPill = null;

            // 모든 것을 검은 바탕 그림 아래에 둔다 (Kit.RecolorOnBackground가 그림 아래 글자는 건드리지 않는다)
            Image root = Ui.Rect(transform, "CeremonyBg", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Color.black);
            root.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Ui.Button(root.transform, "CeremonyNext", "", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Clear, Color.white, 0, Click);
            RectTransform body = Ui.Box(root.transform, "Scene", 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            _scene = body.gameObject.AddComponent<CanvasGroup>();
            _scene.blocksRaycasts = false;   // 장면 그림 위를 눌러도 다음 장면
            _scene.interactable = false;

            Theme t = SceneTheme;
            switch (Scene)
            {
                case CeremonyScene.Announce:
                    Announce(body, t);
                    break;
                case CeremonyScene.Film:
                    Film(body);
                    break;
                case CeremonyScene.Numbers:
                    Numbers(body, t);
                    break;
                case CeremonyScene.Grade:
                    Grade(body, t);
                    break;
                case CeremonyScene.RetiredNumber:
                    Retired(body, t);
                    break;
                default:
                    Hall(body);
                    break;
            }
            Chrome(root.transform, t, Scene == CeremonyScene.HallOfFame);
        }

        // ④는 결번하는 팀의 팀 색 (마지막 소속 팀과 다를 때만 달라진다), 나머지는 은퇴할 때 소속 팀의 팀 색
        private Theme SceneTheme => Scene == CeremonyScene.RetiredNumber && _retiredTeam != null ? ThemeSettings.ForTeam(_retiredTeam) : _t;

        private void Animate()
        {
            if (_scene != null) _scene.alpha = Mathf.Clamp01(_time / FadeSeconds);
            _filmAnim?.Invoke(_time);
            float count = Ease((_time - FadeSeconds) / CountUpSeconds);
            foreach ((Text label, int target) in _counters) label.text = Mathf.RoundToInt(target * count).ToString("N0");
            if (_banner != null)
            {
                float y = Mathf.Lerp(_bannerY + RiseFrom, _bannerY, Ease((_time - FadeSeconds) / RiseSeconds));
                _banner.anchoredPosition = new Vector2(_banner.anchoredPosition.x, -y);
            }
        }

        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        // 모든 장면에 공통: 왼쪽 위 팀 마크 · "은퇴식", 왼쪽 아래 장면 점, 가운데 아래 안내, 오른쪽 아래 [건너뛰기 ▶▶]
        private void Chrome(Transform root, Theme t, bool hall)
        {
            Color accent = hall ? HallGold : t.Me;
            Color sub = hall ? HallMuted : t.SideText;
            const float top = 36f, mark = 44f;
            Ui.Circle(root, "TeamRing", 48f, top, mark, accent, "", 1);
            Kit.Mark(root, "TeamMark", _team, 51f, top + 3f, mark - 6f);
            float tx = 48f + mark + 12f;
            Ui.Label(root, "CeremonyTitle", "은퇴식", tx, top, 120f, mark, 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            tx += Kit.TextWidth("은퇴식", 18, FontStyle.Bold) + 12f;
            string teamName = _team?.KoreanName ?? "";
            Ui.Label(root, "CeremonySub", $"{teamName} · 시즌 {_e.LastSeasonNumber} 종료", tx, top, 700f, mark, 15, sub, TextAnchor.MiddleLeft);

            // 장면 점: 지금 장면만 길쭉한 막대 + 이름 (조건이 안 돼 빠진 장면은 점도 없다)
            float dx = 48f;
            const float dotY = 1016f;
            for (int i = 0; i < Scenes.Count; i++)
            {
                bool on = i == Index;
                Ui.Rect(root, $"Dot {i}", dx, dotY + 5f, on ? 28f : 10f, 10f, on ? accent : new Color(1f, 1f, 1f, 0.4f), 5).raycastTarget = false;
                dx += on ? 36f : 20f;
                if (!on) continue;
                string label = SceneNames[(int)Scenes[i]];
                Ui.Label(root, "DotName", label, dx, dotY, 160f, 20f, 14, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                dx += Kit.TextWidth(label, 14, FontStyle.Bold) + 10f;
            }

            if (Scene == CeremonyScene.Film) FilmHintPills(root);   // 시즌 필름은 알약 두 개 (RetirementCeremony.Trophies.cs)
            else Ui.Label(root, "CeremonyHint", "아무 곳이나 누르면 다음 장면으로 넘어갑니다", 0f, 1012f, Ui.Reference.x, 22f, 15, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);

            const string skip = "건너뛰기 ▶▶";
            const float skipH = 48f;
            float skipW = Kit.TextWidth(skip, 17, FontStyle.Bold) + 40f;
            Button b = Ui.Button(root, "CeremonySkip", skip, Ui.Reference.x - 48f - skipW, Ui.Reference.y - 34f - skipH, skipW, skipH,
                new Color(0f, 0f, 0f, 0.2f), Color.white, 12, Skip, fontSize: 17);
            Ui.Border(b.targetGraphic, new Color(1f, 1f, 1f, 0.85f), 2f);
        }

        // 글자가 maxW 안에 들어가는 가장 큰 크기 (size 이하)
        private static int Fit(string text, int size, float maxW, FontStyle style = FontStyle.Bold, Font font = null)
        {
            float w = Kit.TextWidth(text, size, style, font);
            return w <= maxW || w <= 0f ? size : Mathf.Max(12, Mathf.FloorToInt(size * maxW / w));
        }

        private static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
