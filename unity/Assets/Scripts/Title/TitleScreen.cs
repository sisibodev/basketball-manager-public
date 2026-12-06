using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Title
{
    // 시작 화면: 새 커리어(리그·육성 모드 선수 만들기) 또는 이어 하기(자동 저장 + 세이브 슬롯 3개, TitleScreen.Continue)
    public sealed partial class TitleScreen : MonoBehaviour
    {
        private const int StrengthPlayers = 8;

        private Camera _camera;
        private Canvas _canvas;
        private RectTransform _content;
        private Theme _t;
        private Action<CareerSession> _onStart;
        private Action<string, int> _onNewPlayer;                          // 육성 모드: 선수 만들기 (팩, 리그 시드)
        private Action<PlayerMode.PlayerCareerSession> _onLoadPlayer;
        private string _rulesId;
        private string _packId = LeaguePacks.Default;
        private readonly int _seed = 1;   // 리그 시드: 화면에서 바꾸지 않는다 (작업 76 B안)
        private string _teamAbbr;
        private string _message;
        private League _preview;          // 지금 팩·시드로 만든 리그 (팀 고르기용)
        private (string pack, int seed) _previewKey;
        private IReadOnlyList<PatchNote> _notes;   // 업데이트 소식 (최신부터)
        private bool _notesOpen, _notesFirstRun;   // 첫 실행 창은 최신 한 편만, 버튼으로 연 창은 버전 목록과 함께
        private int _noteIndex;

        public Canvas Canvas => _canvas;
        public string PackId => _packId;
        public int Seed => _seed;
        public string SelectedTeam => _teamAbbr;
        public bool IsPlayerMode { get; private set; } = true;   // 타이틀은 육성 모드만 내놓는다 (작업 76). false = 감독 모드: 코드(PickMode)로만 연다

        public static TitleScreen Build(Camera camera, Action<CareerSession> onStart, string rulesId,
            Action<string, int> onNewPlayer = null, Action<PlayerMode.PlayerCareerSession> onLoadPlayer = null)
        {
            Canvas canvas = Ui.Root("Title", camera);
            var screen = canvas.gameObject.AddComponent<TitleScreen>();
            screen._camera = camera;
            screen._canvas = canvas;
            screen._onStart = onStart;
            screen._onNewPlayer = onNewPlayer;
            screen._onLoadPlayer = onLoadPlayer;
            screen._rulesId = rulesId;
            screen.StartShare();   // 작업 69: 서버 선수 목록을 한 번 받는다 (TitleScreen.Share.cs)
            screen.Rebuild();
            return screen;
        }

        // ── 업데이트 소식 ──

        public IReadOnlyList<PatchNote> Notes => _notes ?? (_notes = PatchNotes.LoadAll());
        public bool NotesOpen => _notesOpen;
        public bool NotesFirstRun => _notesOpen && _notesFirstRun;
        public int NoteIndex => _noteIndex;

        // 새 버전을 처음 켰을 때: 아직 안 본 패치노트가 있으면 최신 한 편을 띄운다
        public void OpenNotesIfNew()
        {
            if (!PatchNotes.HasUnseen(Notes, PatchNotes.Seen)) return;
            _notesOpen = true;
            _notesFirstRun = true;
            _noteIndex = 0;
            Rebuild();
        }

        public void OpenNotes()
        {
            if (Notes.Count == 0) return;
            _notesOpen = true;
            _notesFirstRun = false;
            _noteIndex = 0;
            Rebuild();
        }

        public void PickNote(int index)
        {
            _noteIndex = Mathf.Clamp(index, 0, Math.Max(0, Notes.Count - 1));
            Rebuild();
        }

        // 닫으면 최신 패치노트를 본 것으로 남긴다
        public void CloseNotes()
        {
            if (!_notesOpen) return;
            _notesOpen = false;
            if (Notes.Count > 0) PatchNotes.Seen = Notes[0].Id;
            Rebuild();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) PressEscape();   // 업데이트 소식 창 · 옵션 창 닫기만 (TitleScreen.Options.cs)
        }

        // ── 조작 ──

        public void PickPack(string packId)
        {
            if (packId == LeaguePacks.Real && LeaguePacks.IsReal(_packId)) return;   // 실제 리그를 다시 눌러도 고른 시작 연도는 그대로
            _packId = packId;
            _teamAbbr = null;
            Rebuild();
        }

        // 시작 연도 (실제 리그만, 1990~2026). 그 해 개막 로스터·팀·기록으로 시작한다
        public int StartYear => LeaguePacks.StartYearOf(_packId);

        public void StepYear(int delta) => SetYear(StartYear + delta);

        // 칸에 직접 친 연도 (1990~2026 밖이면 가까운 끝으로, 숫자가 아니면 그대로)
        public void SetYear(string text)
        {
            if (int.TryParse(text?.Trim(), out int year)) SetYear(year);
            else Rebuild();
        }

        public void SetYear(int year)
        {
            if (!LeaguePacks.IsReal(_packId)) return;
            year = Math.Max(LeaguePacks.FirstYear, Math.Min(LeaguePacks.LastYear, year));
            if (year == StartYear)
            {
                Rebuild();   // 범위 밖 값을 쳤으면 칸을 원래 연도로 되돌린다
                return;
            }
            _packId = LeaguePacks.ForYear(year);
            _teamAbbr = null;
            Rebuild();
        }

        // 지금 리그에 없는 약칭은 무시한다
        public void PickTeam(string abbr)
        {
            if (!Preview().Teams.Any(t => t.Identity.Abbr == abbr)) return;
            _teamAbbr = abbr;
            Rebuild();
        }

        public void PickMode(bool player)
        {
            IsPlayerMode = player;
            Rebuild();
        }

        // 육성 모드: 고른 팩·시드 리그로 선수 만들기 화면을 연다
        public void StartPlayer()
        {
            if (_onNewPlayer == null) return;
            _onNewPlayer(_packId, _seed);
        }

        public void StartNew()
        {
            if (_teamAbbr == null) return;
            CareerSession session = CareerSession.NewCareer(UnityPackLoader.Load(_packId), UnityRulesLoader.Load(_rulesId), _teamAbbr, (ulong)_seed,
                packId: _packId, rulesId: _rulesId);
            _onStart(session);
        }

        public void Load(int slot)
        {
            try
            {
                if (SaveSlots.IsPlayerSave(slot))
                {
                    if (_onLoadPlayer == null) throw new InvalidOperationException("player-mode saves cannot be opened here");
                    _onLoadPlayer(SaveSlots.LoadPlayer(slot));
                }
                else _onStart(SaveSlots.Load(slot));
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                _message = $"{Josa.Of(SaveSlots.NameOf(slot), "을", "를")} 불러오지 못했습니다: {ex.Message}";
                Rebuild();
            }
        }

        // ── 그리기 (확정 시안 D04-01: 짙은 머리 띠, 왼쪽 새 커리어, 오른쪽 이어 하기) ──

        private const float Side = 120f, HeadH = 318f, GridY = 246f, GridBottom = 1024f;
        private const float LoadW = 540f, LoadX = 1920f - Side - LoadW, NewX = Side, NewW = LoadX - 36f - NewX, CardH = GridBottom - GridY;

        public void Rebuild()
        {
            ThemeSettings.UsePlayer(null);   // 타이틀은 기본 색. 세이브 칸만 그 세이브 팀 색
            _t = ThemeSettings.Current;
            if (_camera != null) _camera.backgroundColor = _t.Bg;
            if (_content != null)
            {
                if (Application.isPlaying) Destroy(_content.gameObject);
                else DestroyImmediate(_content.gameObject);
            }
            _content = Ui.Stage(_canvas.transform, "Content");
            Ui.Rect(_content, "Background", 0f, 0f, Ui.Reference.x, Ui.Reference.y, _t.Bg);
            Ui.Rect(_content, "HeadBand", 0f, 0f, Ui.Reference.x, HeadH, _t.Side);
            Ui.Rect(_content, "HeadEdge", 0f, HeadH, Ui.Reference.x, 8f, _t.Accent);

            Ui.Label(_content, "Brand", $"농구 선수 <color=#{ColorUtility.ToHtmlStringRGB(_t.Me)}>매니저</color>", Side, 50f, 1100f, 124f, 112, _t.SideTitle,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            // 이름 밑 설명 줄은 두지 않는다 (작업 76, 2026-11-21 사용자: 감독 모드를 빼면서 같이 뺐다)
            NewCareerCard();
            ContinueCard();
            if (_message != null) Ui.Label(_content, "Message", _message, Side, GridBottom + 12f, 1680f, 24f, 16, _t.Bad, TextAnchor.UpperLeft, FontStyle.Bold);
            float x = NotesButton();
            x = ScenesButton(x);
            OptionsButton(x);
            SharePill();
            if (_notesOpen) PatchNotesWindow.Draw(_content, _t, Notes, _noteIndex, !_notesFirstRun, PickNote, CloseNotes);
            else Options.Draw(_content, _t, null);
        }

        // '업데이트 소식' 왼쪽 '연출 보기': 경기 연출(레이업·리바운드·자유투 등)을 골라 바로 본다. 지인용 빌드에는 없다
        public const string ScenesButtonName = "Scenes";

        // 버튼 왼쪽 x를 돌려준다 (지인용 빌드는 그리지 않고 right 그대로)
        private float ScenesButton(float right)
        {
#if !FRIENDS_BUILD
            const float H = 52f, Y = 62f;
            float w = Kit.TextWidth("연출 보기", 18, FontStyle.Bold) + 44f;
            Ui.Button(_content, ScenesButtonName, "연출 보기", right - 12f - w, Y, w, H, new Color(0f, 0f, 0f, 0f), _t.SideTitle, 12, OpenScenes, _t.SideText, 18);
            return right - 12f - w;
#else
            return right;
#endif
        }

        public void OpenScenes()
        {
            _canvas.gameObject.SetActive(false);
            SpatialTrial.SpatialTrialScreen.OpenFromTitle();
        }

        // 오른쪽 위 '업데이트 소식'. 아직 안 본 버전이 있으면 '새 버전' 꼬리표. 버튼 왼쪽 x를 돌려준다
        private float NotesButton()
        {
            float right = 1920f - Side;
            if (Notes.Count == 0) return right;
            const float H = 52f, Y = 62f;
            bool fresh = PatchNotes.HasUnseen(Notes, PatchNotes.Seen);
            float textW = Kit.TextWidth("업데이트 소식", 18, FontStyle.Bold), w = textW + 44f + (fresh ? 86f : 0f);
            Button b = Ui.Button(_content, "Notes", "", right - w, Y, w, H, _t.Panel, _t.Side, 12, OpenNotes, _t.Panel);
            Ui.Label(b.transform, "Label", "업데이트 소식", 22f, 0f, textW + 4f, H, 18, _t.Side, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (fresh) Kit.Tag(b.transform, "New", "새 버전", 22f + textW + 10f, (H - 26f) / 2f, _t.Accent, _t.OnAccent, 14, 26f);
            return right - w;
        }

        private League Preview()
        {
            if (_preview == null || _previewKey != (_packId, _seed))
            {
                _preview = LeagueGenerator.Generate(UnityPackLoader.Load(_packId), new LeagueOptions(0, UnityRulesLoader.Load(_rulesId)), (ulong)_seed);
                _previewKey = (_packId, _seed);
            }
            return _preview;
        }

        private void NewCareerCard()
        {
            Image card = Ui.Card(_content, "New", NewX, GridY, NewW, CardH, _t);
            Transform c = card.transform;
            const float pad = 36f;
            float inner = NewW - pad * 2f;
            Ui.Label(c, "Title", "새 커리어", pad, 30f, 300f, 44f, 30, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            LeagueChips(c, NewW - pad, 30f);

            // 모드 고르기 칸은 두지 않는다: 타이틀은 육성 모드만 내놓는다 (작업 76, 2026-11-21 사용자).
            // 감독 모드 코드(팀 고르기·StartNew)는 남겨 둔다: 스모크 테스트·캡처 도구가 PickMode(false)로 연다
            float footY = CardH - 30f - 76f, bodyY = 96f, bodyH = footY - 22f - 22f - bodyY;
            Ui.Rect(c, "FootLine", pad, footY - 22f, inner, 1f, _t.Line);
            if (IsPlayerMode)
            {
                PlayerModeIntro(c, pad, bodyY, inner, bodyH, footY);
                return;
            }
            TeamGrid(c, Preview(), pad, bodyY, inner, bodyH);
            UnityAction start = _teamAbbr == null ? (UnityAction)null : StartNew;
            float yw = YearStepper(c, pad, footY);
            Ui.Label(c, "ManagerNote", "고른 팀의 감독이 되어 작전·훈련·트레이드·오프시즌을 직접 맡습니다.", pad + yw, footY, inner - 420f - yw, 76f, yw > 0f ? 14 : 16, _t.Sub, TextAnchor.MiddleLeft);
            Kit.Primary(c, "Start", _teamAbbr == null ? "맡을 팀을 고른다" : $"{Josa.Ro(Preview().Find(_teamAbbr).Identity.KoreanName)} 시작", NewW - pad - 380f, footY, 380f, 76f, _t,
                start, 24, interactable: start != null);
        }

        // 위 줄 오른쪽 끝: 리그 [실제 리그] [가상 리그]. 고를 리그가 하나뿐이면(공개판) 아무것도 그리지 않는다.
        // 리그 시드 칸은 두지 않는다 (작업 76 B안): 시드는 1 고정 — 시작 선수단은 늘 같고, 드래프트·트레이드·경기는 커리어마다 새로 뽑는다
        private void LeagueChips(Transform c, float right, float y)
        {
            string[] packs = LeaguePacks.Shown;
            if (packs.Length < 2) return;
            float x = right;
            for (int i = packs.Length - 1; i >= 0; i--)
            {
                string id = packs[i];
                string label = LeaguePacks.Label(id);
                float pw = Kit.TextWidth(label, 16, FontStyle.Bold) + 32f;
                x -= pw + (i < packs.Length - 1 ? 8f : 0f);
                bool on = id == _packId || (id == LeaguePacks.Real && LeaguePacks.IsReal(_packId));
                Kit.Chip(c, $"Pack {id}", label, x, y, pw, 44f, _t, on, () => PickPack(id), 16);
            }
            float lw = Kit.TextWidth("리그", 15) + 4f;
            x -= 10f + lw;
            Ui.Label(c, "PackTitle", "리그", x, y, lw, 44f, 15, _t.Sub, TextAnchor.MiddleLeft);
        }

        // 아래 줄 왼쪽: 시작 연도 [1996] ◀ ▶ · 1996-97 시즌 (실제 리그만). 칸에 연도를 직접 친다. 쓴 너비 (가상 리그는 0)
        private float YearStepper(Transform c, float x, float footY)
        {
            if (!LeaguePacks.IsReal(_packId)) return 0f;
            float left = x, y = footY + 12f;
            int year = StartYear;
            float tw = Kit.TextWidth("시작 연도", 15) + 4f;
            Ui.Label(c, "YearTitle", "시작 연도", x, y, tw, 52f, 15, _t.Sub, TextAnchor.MiddleLeft);
            x += tw + 8f;
            YearField(c, x, y, 104f, 52f, year);
            x += 104f + 6f;
            Ui.Button(c, "YearDown", "◀", x, y + 4f, 40f, 44f, _t.Panel2, _t.Text, 10, () => StepYear(-1), _t.Line2, 16);
            x += 40f + 4f;
            Ui.Button(c, "YearUp", "▶", x, y + 4f, 40f, 44f, _t.Panel2, _t.Text, 10, () => StepYear(1), _t.Line2, 16);
            x += 40f + 10f;
            string season = $"{year}-{(year + 1) % 100:00} 시즌";
            float sw = Kit.TextWidth(season, 15, FontStyle.Bold) + 12f;
            Ui.Label(c, "Year", season, x, y, sw, 26f, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "YearRange", $"{LeaguePacks.FirstYear}~{LeaguePacks.LastYear}", x, y + 26f, sw, 26f, 13, _t.Sub, TextAnchor.MiddleLeft);
            return x + sw + 20f - left;
        }

        // 연도 입력 칸 (네 자리 숫자, 입력을 마치면 반영)
        private void YearField(Transform c, float x, float y, float w, float h, int year)
        {
            Image bg = Ui.Rect(c, "YearField", x, y, w, h, _t.Panel2, 12);
            Ui.Border(bg, _t.Text, 2f);
            var field = bg.gameObject.AddComponent<InputField>();
            Text text = Ui.Label(bg.transform, "Text", "", 10f, 0f, w - 20f, h, 26, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            text.supportRichText = false;
            Text placeholder = Ui.Label(bg.transform, "Placeholder", "연도", 10f, 0f, w - 20f, h, 16, _t.Sub, TextAnchor.MiddleCenter);
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = 4;
            field.contentType = InputField.ContentType.IntegerNumber;
            field.targetGraphic = bg;
            field.text = year.ToString();
            field.onEndEdit.AddListener(SetYear);
        }

        private const float StepLineSpacing = 1.25f;   // 시안 줄 높이 1.6 (Unity 줄 간격은 글꼴 기본 줄 높이 배수)

        // 육성 모드 설명: 선수 만들기 → 드래프트(무작위 순번·팀) → 커리어 → 은퇴, 네 칸
        private void PlayerModeIntro(Transform c, float x, float y, float w, float h, float footY)
        {
            (string title, string body)[] steps =
            {
                ("선수 만들기", "이름·등번호·포지션·체형·플레이 스타일을 고르면 시작 능력치가 정해집니다"),
                ("드래프트", "지명 순번(1~60순위)과 소속 팀이 추첨으로 정해집니다"),
                ("커리어", "매 경기 팀 기조와 내 훈련 분야 능력치가 오릅니다. 코트에 서면 경기 화면으로 바뀝니다"),
                ("은퇴", "나이가 들고 기량이 떨어지면 은퇴하고 커리어 기록이 남습니다"),
            };
            // 2 × 2 (작업 76 B안): 한 장 509 × 259, 사이 14. 번호 동그라미 72 왼쪽 위, 그 오른쪽에 제목 30 · 설명 19
            const float gap = 14f, pad = 26f, no = 72f, textGap = 20f, titleH = 39f, bodyGap = 8f;
            float sw = (w - gap) / 2f, sh = (h - gap) / 2f, tx = pad + no + textGap, tw = sw - tx - pad;
            for (int i = 0; i < steps.Length; i++)
            {
                Image step = Ui.Rect(c, $"Step {i}", x + i % 2 * (sw + gap), y + i / 2 * (sh + gap), sw, sh, _t.Panel2, Kit.CardRadius);
                Ui.Border(step, i == 0 ? _t.Accent : _t.Line, i == 0 ? 3f : 1f);
                Transform s = step.transform;
                Ui.Circle(s, "No", pad, pad, no, i == 0 ? _t.Accent : _t.Side, (i + 1).ToString(), 39, i == 0 ? _t.OnAccent : _t.SideTitle);
                Ui.Label(s, "Title", steps[i].title, tx, pad, tw, titleH, 30, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                float by = pad + titleH + bodyGap;
                Ui.Label(s, $"StepText {i}", steps[i].body, tx, by, tw, sh - by - pad, 19, _t.Sub).lineSpacing = StepLineSpacing;
            }
            YearStepper(c, x, footY);   // "감독 모드와 달리 …" 설명은 두지 않는다 (2026-11-16 사용자)
            Kit.Primary(c, "StartPlayer", "선수 만들기  ▶", x + w - 380f, footY, 380f, 76f, _t, _onNewPlayer == null ? (UnityAction)null : StartPlayer, 26,
                interactable: _onNewPlayer != null);
        }

        // 30팀: 동부 → 서부, 이름순. 전력 = 종합 상위 8명 평균
        private void TeamGrid(Transform c, League league, float x, float y, float w, float h)
        {
            List<Team> teams = league.Teams.OrderBy(t => t.Identity.Conference).ThenBy(t => t.Identity.KoreanName).ToList();
            const int cols = 3;
            int rows = Mathf.CeilToInt(teams.Count / (float)cols);
            float cellW = (w - (cols - 1) * 10f) / cols, cellH = Mathf.Min(44f, (h - (rows - 1) * 4f) / rows);
            for (int i = 0; i < teams.Count; i++)
            {
                Team t = teams[i];
                string abbr = t.Identity.Abbr;
                bool on = abbr == _teamAbbr;
                int strength = (int)Math.Round(t.Roster.OrderByDescending(p => p.DisplayOvr).Take(StrengthPlayers).Average(p => p.DisplayOvr));
                long payroll = CapMath.TeamSalary(league.Contracts, t);
                string label = $"{t.Identity.KoreanName}  <size=12>{Labels.ConferenceName(t.Identity.Conference)} · 전력 {strength} · {Labels.Money(payroll)}</size>";
                Ui.Button(c, $"Team {abbr}", label, x + i % cols * (cellW + 10f), y + i / cols * (cellH + 4f), cellW, cellH, on ? _t.Accent : _t.Panel2,
                    on ? _t.OnAccent : _t.Text, 10, () => PickTeam(abbr), on ? (Color?)null : _t.Line, 15);
            }
        }
    }
}
