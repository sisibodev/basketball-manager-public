using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 만들기 (확정 시안 D01-01 · 02, D04-03, D06-05~08): 1/3 기본 정보 · 능력치 분배 · 이런 선수가 된다 → 2/3 시작 스킬 3개 → 3/3 드래프트 결과.
    // 1/3 · 2/3은 소속 팀이 없어 기본 색(코트 우드), 3/3 결과 칸은 지명 팀 색. 도움말 창(능력치 · 스킬 탭)은 HelpWindow로 띄운다.
    // 그리기는 PlayerCreateScreen.Form / .Skills / .Reveal에 나눠 둔다
    public sealed partial class PlayerCreateScreen : MonoBehaviour
    {
        // 세 칸 배치 (시안 여백 40, 칸 사이 16)
        private const float Pad = 40f, ColGap = 16f;
        private const float LeftX = Pad, LeftW = 380f;
        private const float RightW = 440f, RightX = 1920f - Pad - RightW;
        private const float MidX = LeftX + LeftW + ColGap, MidW = RightX - ColGap - MidX;
        private const float SectionY = 120f, CardY = 162f, Bottom = 1050f;
        public const int MaxNameLength = 12;
        public const int DefaultJersey = 7;

        private Camera _camera;
        private Canvas _canvas;
        private RectTransform _content;
        private Theme _t;
        private string _packId, _rulesId;
        private int _seed, _games;
        private ulong _draftSeed; // 화면을 열 때마다 새로 뽑는다: 같은 리그라도 커리어마다 지명 순번·팀이 다르다
        private Action<PlayerCareerSession> _onDone;
        private Action _onCancel;
        private readonly int[] _points = new int[RatingIds.Count];
        private Player _base;                       // 포인트를 넣기 전 기본 능력치 (포지션·체형이 바뀌면 다시 만든다)
        private int _pickedJersey = -1;             // 드래프트 뒤 겹친 번호 대신 고른 번호
        private readonly List<SkillId> _skills = new List<SkillId>();   // 고른 시작 스킬
        private TrainingLine _skillLine;
        private bool _skillStep;                    // 포인트를 다 나눈 뒤 시작 스킬을 고르는 단계

        // 슬라이더를 끄는 동안 화면을 다시 만들지 않고 글자만 고친다
        private readonly Text[] _rowValues = new Text[RatingIds.Count];
        private readonly Slider[] _sliders = new Slider[RatingIds.Count];
        private Text _ovr, _left;
        private RectTransform _leftBar;
        private RectTransform _strong;
        private Text _note;
        private Button _join;
        private Text _joinLabel;
        private Text _heightValue, _heightEffect, _profileLine;
        private const int DefaultHeightCm = 195;
        private const float ChipH = 31f, NoteGap = 14f, NoteMinGap = 104f;   // 강점 칸: 설명 글은 강점 두 줄 아래가 기본
        private float _chipsY;
        private RatingId? _inspect;                 // 능력치 줄을 눌러 설명을 보는 능력치 (없으면 지금 포지션 종합에 가장 크게 반영되는 것)
        private SkillId? _inspectSkill;             // 2/3 단계에서 살펴보는 스킬 (마지막에 누른 것)
        private HelpPage.Tab? _helpWindow;          // 연 도움말 창의 탭 (없으면 닫힘)

        public Canvas Canvas => _canvas;
        public string PlayerName { get; private set; } = "";   // 처음엔 비어 있다. 이름을 넣어야 드래프트에 참가한다
        public int Jersey { get; private set; } = DefaultJersey;   // -1 = 아직 입력하지 않았다
        public Position Position { get; private set; } = Position.SG;
        public int HeightCm { get; private set; } = DefaultHeightCm;
        public IReadOnlyList<int> Points => _points;
        public int PointsLeft => PlayerCareer.StartPoints - _points.Sum();
        public bool HasName => PlayerName.Length > 0;
        public bool CanJoin => HasName && PointsLeft == 0 && Jersey >= 0;
        public PlayerCareerSession Session { get; private set; }   // 드래프트 참가 뒤에만 있다
        public bool Revealed => Session != null;
        public bool NeedsNewJersey => Session != null && Session.JerseyTaken;

        public static PlayerCreateScreen Build(Camera camera, string packId, string rulesId, int seed, int gamesPerTeam,
            Action<PlayerCareerSession> onDone, Action onCancel)
        {
            Canvas canvas = Ui.Root("PlayerCreate", camera);
            var screen = canvas.gameObject.AddComponent<PlayerCreateScreen>();
            screen._camera = camera;
            screen._canvas = canvas;
            screen._packId = packId;
            screen._rulesId = rulesId;
            screen._seed = Math.Max(1, seed);
            screen._draftSeed = (ulong)new System.Random().Next(1, int.MaxValue);
            screen._games = gamesPerTeam;
            screen._onDone = onDone;
            screen._onCancel = onCancel;
            screen.Rebuild();
            return screen;
        }

        // ── 조작 ──

        // 너무 길면 자른다. 비워 두면 비운 채로 둔다 (드래프트에 참가할 수 없다)
        public void SetName(string name)
        {
            string trimmed = (name ?? "").Trim();
            PlayerName = trimmed.Length > MaxNameLength ? trimmed.Substring(0, MaxNameLength) : trimmed;
            Rebuild();
        }

        // 숫자 두 자리까지. 비우면 -1 (드래프트에 참가할 수 없다)
        public void SetJersey(string text)
        {
            string digits = new string((text ?? "").Where(char.IsDigit).Take(2).ToArray());
            Jersey = digits.Length == 0 ? -1 : int.Parse(digits);
            Refresh();
        }

        public void PickPosition(Position p)
        {
            UiSound.MarkSelect();
            Position = p;
            _base = null;
            Rebuild();
        }

        // 키는 포지션과 상관없이 고른다. 끄는 중에도 불리므로 화면을 다시 만들지 않고 글자만 바꾼다
        public void SetHeight(int cm)
        {
            HeightCm = Mathf.Clamp(cm, PlayerCareer.MinHeightCm, PlayerCareer.MaxHeightCm);
            _base = null;
            if (_heightValue != null) _heightValue.text = $"{HeightCm}cm";
            if (_heightEffect != null) _heightEffect.text = PlayerLabels.HeightEffect(HeightCm, Position);
            if (_profileLine != null) _profileLine.text = ProfileLine;
            Refresh();
        }

        // 한 능력치의 포인트. 0~최대치, 남은 포인트를 넘지 않게 줄인다. 실제로 들어간 값을 돌려준다
        public int SetPoints(RatingId id, int points)
        {
            int others = _points.Sum() - _points[(int)id];
            _points[(int)id] = Mathf.Clamp(points, 0, Math.Min(PlayerCareer.MaxPointsPerRating, PlayerCareer.StartPoints - others));
            if (_sliders[(int)id] != null) _sliders[(int)id].SetValueWithoutNotify(_points[(int)id]);
            Refresh();
            return _points[(int)id];
        }

        // 종합에 크게 반영되는 능력치부터 한 점씩 돌아가며 모두 나눈다
        public void SpreadPoints()
        {
            Array.Clear(_points, 0, _points.Length);
            int[] order = Enumerable.Range(0, RatingIds.Count).Where(i => OvrWeight((RatingId)i) >= 2)
                .OrderByDescending(i => OvrWeight((RatingId)i)).ToArray();
            for (int left = PlayerCareer.StartPoints, k = 0; left > 0; k++)
            {
                int i = order[k % order.Length];
                if (_points[i] >= PlayerCareer.MaxPointsPerRating) continue;
                _points[i]++;
                left--;
            }
            Rebuild();
        }

        public void ResetPoints()
        {
            Array.Clear(_points, 0, _points.Length);
            Rebuild();
        }

        // 지금 포지션의 추천 분배와 추천 키를 한 번에 넣는다 (처음 하는 사람용)
        public void RecommendPoints()
        {
            UiSound.MarkSelect();
            RecommendedBuilds.Build build = RecommendedBuilds.For(Position);
            Apply(build.Position, build.HeightCm, build.Points);
        }

        // 프리셋 칸에 지금 포지션 · 키 · 분배를 저장한다 (있던 값은 덮어쓴다)
        public void SavePreset(int slot)
        {
            UiSound.MarkSelect();
            CreatePresets.Set(slot, Position, HeightCm, _points);
            Rebuild();
        }

        // 프리셋 칸을 불러온다. 빈 칸이면 아무것도 하지 않고 false
        public bool LoadPreset(int slot)
        {
            CreatePresets.Preset preset = CreatePresets.Get(slot);
            if (preset == null) return false;
            UiSound.MarkSelect();
            Apply(preset.Position, preset.HeightCm, preset.Points);
            return true;
        }

        private void Apply(Position position, int heightCm, IReadOnlyList<int> points)
        {
            Position = position;
            HeightCm = Mathf.Clamp(heightCm, PlayerCareer.MinHeightCm, PlayerCareer.MaxHeightCm);
            _base = null;
            for (int i = 0; i < _points.Length; i++) _points[i] = points[i];
            Rebuild();
        }

        private string ProfileLine => $"{PlayerLabels.PositionName(Position)} · {PlayerCareer.StartAge}세 · {HeightCm}cm";

        public MyPlayerSpec Spec() => new MyPlayerSpec("", PlayerName, Position, _points, HeightCm) { StartSkills = _skills.ToList() };

        public IReadOnlyList<SkillId> StartSkills => _skills;

        // 환생(황금 세대) 켜기/끄기. 기본 켜짐, 커리어 중에는 설정 화면에서 바꾼다
        public bool Rebirth { get; private set; } = true;

        public void ToggleRebirth()
        {
            UiSound.MarkSelect();
            Rebirth = !Rebirth;
            Rebuild();
        }

        // 2단계로: 포인트를 다 쓰고 등번호를 넣어야 스킬을 고를 수 있다
        public void OpenSkillStep()
        {
            if (!CanJoin) return;
            _skillStep = true;
            Rebuild();
        }

        public void BackToForm()
        {
            _skillStep = false;
            Rebuild();
        }

        public void PickSkillLine(TrainingLine line)
        {
            UiSound.MarkSelect();
            _skillLine = line;
            _inspectSkill = null;
            Rebuild();
        }

        // 스킬을 넣거나 뺀다 (3개까지)
        public void ToggleSkill(SkillId id)
        {
            UiSound.MarkSelect();
            _inspectSkill = id;
            if (!_skills.Remove(id) && _skills.Count < SkillCatalog.StartCount) _skills.Add(id);
            Rebuild();
        }

        // 능력치 줄을 누르면 표 아래 한 줄에 그 능력치 설명과 포지션 종합 반영 정도를 보여 준다
        public void InspectRating(RatingId id)
        {
            UiSound.MarkSelect();
            _inspect = id;
            Rebuild();
        }

        public RatingId Inspected => _inspect ?? Enumerable.Range(0, RatingIds.Count).Select(i => (RatingId)i).OrderByDescending(OvrWeight).First();

        // 리그에 넣지 않고 같은 시드로 만든 선수 (드래프트 참가 때와 같은 능력치)
        public Player Preview() => PlayerCareer.Preview(Spec(), _draftSeed);

        private Player Base => _base ??= PlayerCareer.Base(Position, HeightCm, _draftSeed);

        private int ValueOf(RatingId id) => Math.Min(RatingIds.Max, Base.Ratings[id] + _points[(int)id]);

        private int PreviewOvr()
        {
            int[] values = Base.Ratings.ToArray();
            for (int i = 0; i < values.Length; i++) values[i] = Math.Min(RatingIds.Max, values[i] + _points[i]);
            return Ovr.Scale(Ovr.At(new Ratings(values), Position));
        }

        // 포지션 종합에서 이 능력치의 비중 (가중치 합 100)
        private int OvrWeight(RatingId id)
        {
            var one = new int[RatingIds.Count];
            one[(int)id] = 100;
            return Ovr.At(new Ratings(one), Position);
        }

        // 리그를 만들고 내 선수를 넣는다 → 지명 결과 화면 (포인트를 다 쓰고 등번호를 넣어야 한다)
        public PlayerCareerSession JoinDraft()
        {
            if (Session != null) return Session;
            if (!CanJoin) return null;
            Session = PlayerCareerSession.NewCareer(UnityPackLoader.Load(_packId), UnityRulesLoader.Load(_rulesId), Spec(), Jersey, (ulong)_seed, _games,
                _packId, _rulesId, _draftSeed, Rebirth);
            Rebuild();
            return Session;
        }

        // 겹친 번호 대신 쓸 번호를 고른다 (확인 전)
        public void PickNewJersey(int number)
        {
            _pickedJersey = number;
            Rebuild();
        }

        public void ConfirmNewJersey()
        {
            if (Session == null || _pickedJersey < 0) return;
            Session.SetJersey(_pickedJersey);
            _pickedJersey = -1;
            Rebuild();
        }

        public void Finish()
        {
            if (Session != null && !NeedsNewJersey) _onDone?.Invoke(Session);
        }

        public void Cancel() => _onCancel?.Invoke();

        // ── 그리기 ──

        public void Rebuild()
        {
            ThemeSettings.UsePlayer(null);   // 소속 팀이 정해지기 전: 기본 색 (3/3 결과 칸만 지명 팀 색)
            _t = ThemeSettings.Current;
            if (_camera != null) _camera.backgroundColor = _t.Bg;
            if (_content != null)
            {
                if (Application.isPlaying) Destroy(_content.gameObject);
                else DestroyImmediate(_content.gameObject);
            }
            _content = Ui.Stage(_canvas.transform, "Content");
            Ui.Rect(_content, "Background", 0f, 0f, Ui.Reference.x, Ui.Reference.y, _t.Bg);
            if (Revealed) Reveal();
            else if (_skillStep) SkillStep();
            else Form();
            bool dark = Revealed;   // 3/3은 짙은 머리 띠 위
            Ui.Button(_content, "HelpButton", _helpOpen ? "도움말 닫기" : "도움말", 1920f - Pad - 150f, 34f, 150f, 46f, dark ? _t.SideActive : _t.Panel,
                dark ? _t.SideTitle : _t.Text, 10, ToggleHelp, dark ? _t.SideText : _t.Line2, 17);
            if (_helpOpen) HelpPanel();
            if (_helpWindow.HasValue) DrawHelpWindow();
        }

        // ── 도움말 창 (능력치 · 스킬 설명 보기): 도움말 화면과 같은 내용 ──

        public HelpPage.Tab? HelpWindowTab => _helpWindow;

        public void OpenHelpWindow(HelpPage.Tab tab)
        {
            UiSound.MarkSelect();
            _helpWindow = tab;
            Rebuild();
        }

        public void CloseHelpWindow()
        {
            _helpWindow = null;
            Rebuild();
        }

        private void DrawHelpWindow()
        {
            string back = _skillStep ? "◀ 시작 스킬로 돌아가기" : "◀ 선수 만들기로 돌아가기";
            HelpWindow.Draw(_content, _t, _helpWindow.Value, true, "선수 만들기에서 열었습니다 · 왼쪽 메뉴의 도움말과 같은 내용", back, OpenHelpWindow, CloseHelpWindow);
        }

        // ── 도움말: 선수 만들기 전체 흐름과 각 칸의 뜻 ──

        private bool _helpOpen;
        public bool HelpOpen => _helpOpen;

        public void ToggleHelp()
        {
            _helpOpen = !_helpOpen;
            Rebuild();
        }

        private static readonly (string head, string body)[] HelpSections =
        {
            ("진행 순서", "1단계 기본 정보와 능력치 → 2단계 시작 스킬 3개 → 3단계 드래프트 결과. 드래프트에서 정해진 팀으로 첫 시즌을 시작합니다."),
            ("기본 정보", "이름과 등번호는 화면에 보이는 표시입니다. 포지션은 종합(OVR)을 계산하는 기준이자 경기에서 맡는 자리입니다. 키는 포지션마다 장단점이 있습니다 (키 아래 설명 참고)."),
            ("능력치 분배", $"포인트 {PlayerCareer.StartPoints}개를 능력치에 나눕니다. 한 능력치에는 최대 +{PlayerCareer.MaxPointsPerRating}. ●가 많은 능력치일수록 고른 포지션의 종합에 크게 반영됩니다. '종합에 맞춰 고르게'는 종합이 잘 오르도록 자동으로 나눕니다. 멘탈은 성장 속도, 클러치는 접전 4쿼터, 체력은 출전 시간에 쓰입니다."),
            ("종합과 성장", "포인트를 다 쓰면 시작 종합은 59~73입니다. 경기와 훈련으로 크고, 2년 차에 종합 73 안팎, 그 뒤로는 점점 느리게 오릅니다. 시즌 중반 겨울 훈련(7일)에 크게 오릅니다."),
            ("시작 스킬", "스킬 3개를 골라야 드래프트에 나갈 수 있습니다. 고른 스킬은 바꿀 수 없고, 나중에는 큰돈을 들여야 늘리거나 바꿀 수 있습니다."),
            ("드래프트", "지명 순번과 팀은 커리어마다 무작위로 정해집니다. 1라운드 루키 계약 안이면 신인 계약, 그 밖이면 최저 연봉 계약입니다. 처음에는 벤치에서 시작하는 일이 많고, 잘하면 출전 시간이 늘어납니다."),
        };

        private void HelpPanel()
        {
            const float X = 360f, Y = 110f, W = 1200f, H = 860f, Head = 96f;
            Ui.Rect(_content, "HelpDim", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0f, 0f, 0f, 0.55f));   // 뒤 화면을 누르지 못하게 막는다
            Transform panel = Ui.Rect(_content, "Help", X, Y, W, H, _t.Panel, 18).transform;
            Ui.Rect(panel, "Header", 0f, 0f, W, Head, _t.Side, 18);
            Ui.Rect(panel, "HeaderFoot", 0f, Head - 18f, W, 18f, _t.Side);
            Ui.Label(panel, "HelpTitle", "선수 만들기 도움말", 40f, 0f, W - 200f, Head, 30, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Display(_t));
            Ui.Button(panel, "HelpClose", "✕", W - 92f, 22f, 52f, 52f, _t.SideActive, _t.SideTitle, 10, ToggleHelp, fontSize: 24);
            float y = Head + 26f;
            const float RowH = 118f;
            foreach ((string head, string body) in HelpSections)
            {
                Ui.Label(panel, $"Head {head}", head, 40f, y, 240f, 30f, 20, _t.AccentText, TextAnchor.UpperLeft, FontStyle.Bold);
                Ui.Label(panel, $"Body {head}", body, 280f, y, W - 320f, RowH - 12f, 17, _t.Text, TextAnchor.UpperLeft);
                y += RowH;
            }
        }

    }
}
