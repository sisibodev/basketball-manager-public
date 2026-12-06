using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 만들기 1/3 (확정 시안 D01-01, D06-05): 왼쪽 기본 정보, 가운데 능력치 분배(무리별 2열 + 고른 능력치 설명 줄), 오른쪽 "이런 선수가 된다"
    public sealed partial class PlayerCreateScreen
    {
        private const float RatingRowH = 44f, GroupHeadH = 26f, GroupGap = 16f, ExplainH = 64f;

        private void Form()
        {
            Header("나만의 선수 만들기", 0);
            BasicCard();
            AllocCard();
            ProfileCard();
            float by = Bottom - 20f - 12f - 60f;
            Kit.Secondary(_content, "Cancel", "취소", RightX, by, 150f, 60f, _t, Cancel, 20);
            _join = Kit.Primary(_content, "JoinDraft", "", RightX + 162f, by, RightW - 162f, 60f, _t, OpenSkillStep, 20);
            _joinLabel = _join.GetComponentInChildren<Text>();
            Ui.Label(_content, "JoinHelp", "이름이 비어 있으면 다음으로 갈 수 없습니다.", RightX, Bottom - 20f, RightW, 20f, 14, _t.Sub);
            Refresh();
        }

        // 머리줄: 작은 글 + 큰 제목, 오른쪽에 1 → 2 → 3 단계 (step = 0부터, 지금 단계)
        private void Header(string title, int step)
        {
            Ui.Label(_content, "Step", $"육성 모드 · 새 커리어 · {step + 1}/3 단계", Pad, 26f, 800f, 22f, 15, _t.Sub);
            Ui.Label(_content, "Title", title, Pad, 48f, 1000f, 58f, 43, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] names = { "선수 만들기", "시작 스킬", "드래프트" };
            float x = 1920f - Pad - 150f - 28f - StepsWidth(names);
            for (int i = 0; i < names.Length; i++)
            {
                bool on = i == step;
                Image dot = Ui.Circle(_content, $"StepDot {i}", x, 42f, 30f, on ? _t.Accent : new Color(0f, 0f, 0f, 0f), (i + 1).ToString(), 15, on ? _t.OnAccent : _t.Text);
                if (!on) Ui.Border(dot, _t.Accent, 2f);
                float tw = Kit.TextWidth(names[i], 16, FontStyle.Bold);
                Ui.Label(_content, $"StepName {i}", names[i], x + 38f, 42f, tw + 4f, 30f, 16, on ? _t.Text : _t.Sub, TextAnchor.MiddleLeft, on ? FontStyle.Bold : FontStyle.Normal);
                x += 38f + tw + 10f;
                if (i == names.Length - 1) break;
                Ui.Rect(_content, $"StepLink {i}", x, 56f, 40f, 2f, _t.Line2);
                x += 50f;
            }
        }

        private static float StepsWidth(string[] names) => names.Sum(n => 38f + Kit.TextWidth(n, 16, FontStyle.Bold) + 10f) + (names.Length - 1) * 50f - 10f;

        // 칸 제목 (굵은 글 + 옅은 설명)
        private void Section(string name, float x, string title, string sub = null) =>
            Kit.Head(_content, name, title, sub, x, SectionY, 600f, _t, 20);

        // ── 왼쪽: 기본 정보 ──

        private void BasicCard()
        {
            Section("BasicHead", LeftX, "기본 정보");
            Transform c = Ui.Card(_content, "Basic", LeftX, CardY, LeftW, Bottom - CardY, _t).transform;
            const float x = 20f;
            float w = LeftW - 40f;
            Ui.Label(c, "NameHead", "이름", x, 18f, w, 20f, 14, _t.Sub);
            Field(c, "NameField", x, 42f, w, 52f, PlayerName, "이름을 입력하세요", MaxNameLength, false, SetName, null);
            Ui.Label(c, "JerseyHead", "등번호 0~99", x, 110f, w, 20f, 14, _t.Sub);
            Field(c, "JerseyField", x, 134f, 120f, 52f, Jersey < 0 ? "" : Jersey.ToString(), "번호", 2, true, null, SetJersey);

            Ui.Label(c, "PosHead", "포지션", x, 202f, w, 20f, 14, _t.Sub);
            Image bar = Ui.Rect(c, "PosBar", x, 226f, w, 50f, _t.Side, 12);
            float pw = (w - 10f - 4f * (PlayerLabels.Positions.Length - 1)) / PlayerLabels.Positions.Length;
            for (int i = 0; i < PlayerLabels.Positions.Length; i++)
            {
                Position p = PlayerLabels.Positions[i];
                bool on = p == Position;
                Button b = Ui.Button(bar.transform, $"Pos {p}", p.ToString(), 5f + i * (pw + 4f), 5f, pw, 40f, on ? _t.Me : new Color(0f, 0f, 0f, 0f), on ? _t.MeOn : _t.SideText, 7,
                    () => PickPosition(p), fontSize: 16);
                Text label = b.GetComponentInChildren<Text>();
                label.color = on ? _t.MeOn : _t.SideText;
                label.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            }
            Ui.Label(c, "PosName", PlayerLabels.PositionName(Position), x, 282f, w, 20f, 14, _t.Sub);

            Ui.Label(c, "BodyHead", "체형 · 키", x, 316f, w - 120f, 24f, 14, _t.Sub, TextAnchor.MiddleLeft);
            _heightValue = Ui.Label(c, "HeightValue", $"{HeightCm}cm", x + w - 120f, 312f, 120f, 30f, 24, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Slider(c, "Height", x, 346f, w, 28f, PlayerCareer.MaxHeightCm - PlayerCareer.MinHeightCm, HeightCm - PlayerCareer.MinHeightCm,
                _t.Track, _t.Accent, Color.white, v => SetHeight(PlayerCareer.MinHeightCm + Mathf.RoundToInt(v)));
            _heightEffect = Ui.Label(c, "HeightEffect", PlayerLabels.HeightEffect(HeightCm, Position), x, 382f, w, 60f, 14, _t.Sub);

            Ui.Rect(c, "QuickDivider", x, 456f, w, 1f, _t.Line);
            Ui.Label(c, "RecommendHead", "처음이라면", x, 472f, w, 20f, 14, _t.Sub);
            RecommendedBuilds.Build rec = RecommendedBuilds.For(Position);
            Kit.Primary(c, "Recommend", $"{Position} 추천 스탯 넣기 · {rec.HeightCm}cm", x, 496f, w, 48f, _t, RecommendPoints, 17);
            PresetRows(c, x, 566f, w);
        }

        // 프리셋 5칸: 칸마다 내용 + 불러오기 + 저장. 빈 칸은 불러오기 대신 "비어 있음"
        private void PresetRows(Transform c, float x, float y, float w)
        {
            Ui.Label(c, "PresetHead", "프리셋 · 포지션 · 키 · 분배를 저장해 다시 씁니다", x, y, w, 20f, 14, _t.Sub);
            const float rowH = 56f, saveW = 80f, loadW = 84f;
            for (int i = 0; i < CreatePresets.Slots; i++)
            {
                int slot = i;
                float ry = y + 28f + i * rowH;
                CreatePresets.Preset p = CreatePresets.Get(slot);
                Transform row = Ui.Rect(c, $"Preset {slot}", x, ry, w, rowH - 8f, _t.Panel2, 10).transform;
                string text = p == null ? $"{slot + 1}  비어 있음" : $"{slot + 1}  {p.Position} · {p.HeightCm}cm · {p.Total}P";
                Ui.Label(row, "Text", text, 12f, 0f, w - saveW - loadW - 32f, rowH - 8f, 16, p == null ? _t.Sub : _t.Text, TextAnchor.MiddleLeft,
                    p == null ? FontStyle.Normal : FontStyle.Bold);
                if (p != null)
                    Kit.Primary(row, "Load", "불러오기", w - saveW - loadW - 12f, 6f, loadW, rowH - 20f, _t, () => LoadPreset(slot), 14);
                Kit.Secondary(row, "Save", p == null ? "저장" : "덮어쓰기", w - saveW - 6f, 6f, saveW, rowH - 20f, _t, () => SavePreset(slot), 14);
            }
        }

        // 글자 칸. onEnd = 입력을 마쳤을 때, onChange = 칠 때마다
        private void Field(Transform c, string name, float x, float y, float w, float h, string value, string hint, int limit, bool number,
            UnityAction<string> onEnd, UnityAction<string> onChange)
        {
            Image bg = Ui.Rect(c, name, x, y, w, h, _t.Panel2, 12);
            Ui.Border(bg, number ? _t.Text : _t.Line2, number ? 2f : 1f);
            var field = bg.gameObject.AddComponent<InputField>();
            Text text = Ui.Label(bg.transform, "Text", "", 14f, 0f, w - 28f, h, number ? 24 : 20, _t.Text, number ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, FontStyle.Bold);
            text.supportRichText = false;
            text.raycastTarget = true;
            Text placeholder = Ui.Label(bg.transform, "Placeholder", hint, 14f, 0f, w - 28f, h, 17, _t.Sub, number ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = limit;
            if (number) field.contentType = InputField.ContentType.IntegerNumber;
            field.targetGraphic = bg;
            field.text = value;
            if (onEnd != null) field.onEndEdit.AddListener(onEnd);
            if (onChange != null) field.onValueChanged.AddListener(onChange);
        }

        // ── 가운데: 능력치 분배 ──

        private void AllocCard()
        {
            Section("AllocHead", MidX, "능력치 분배", $"●가 많을수록 {Position} 종합에 크게 반영");
            float bx = MidX + MidW - 120f;
            Kit.Secondary(_content, "ResetPoints", "처음부터", bx, SectionY - 4f, 120f, 40f, _t, ResetPoints, 16);
            bx -= 10f + 190f;
            Kit.Secondary(_content, "Spread", "종합에 맞춰 고르게", bx, SectionY - 4f, 190f, 40f, _t, SpreadPoints, 16);
            bx -= 10f + 190f;
            Kit.Primary(_content, "RatingHelp", "? 능력치 설명 보기", bx, SectionY - 4f, 190f, 40f, _t, () => OpenHelpWindow(HelpPage.Tab.Ratings), 16);

            float noteY = Bottom - 20f, explainY = noteY - 12f - ExplainH, cardH = explainY - 14f - CardY;
            Transform c = Ui.Card(_content, "Alloc", MidX, CardY, MidW, cardH, _t).transform;
            float colW = (MidW - 36f - 30f) / 2f;
            float rowTwoY = 14f + GroupHeadH + 7f * RatingRowH + GroupGap;
            for (int g = 0; g < HelpContent.Ratings.Length; g++)
            {
                float gx = 18f + g % 2 * (colW + 30f), gy = g < 2 ? 14f : rowTwoY;
                RatingGroup(c, g, gx, gy, colW);
            }
            Explain(explainY);
            Ui.Label(_content, "AllocNote", $"한 능력치에 최대 +{PlayerCareer.MaxPointsPerRating} · 남은 포인트를 넘기지 않습니다 · 멘탈은 성장 속도, 클러치는 접전 4쿼터, 체력은 출전 시간에 쓰입니다",
                MidX, noteY, MidW, 20f, 14, _t.Sub);
        }

        private void RatingGroup(Transform c, int group, float x, float y, float w)
        {
            (string name, (string name, string role)[] items) = HelpContent.Ratings[group];
            Ui.Label(c, $"GroupHead {name}", name, x, y, w, 20f, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(c, $"GroupLine {name}", x, y + 21f, w, 1f, _t.Line2);
            int start = HelpContent.GroupStart(group);
            for (int k = 0; k < items.Length; k++) RatingRow(c, (RatingId)(start + k), x, y + GroupHeadH + k * RatingRowH, w);
        }

        private void RatingRow(Transform c, RatingId id, float x, float y, float w)
        {
            int i = (int)id, weight = OvrWeight(id);
            bool on = id == Inspected;
            if (on) Ui.Rect(c, $"RatingPick {id}", x - 6f, y + 2f, w + 12f, RatingRowH - 4f, _t.MeRow, 8);
            Button name = Ui.Button(c, $"RatingName {id}", "", x, y, 120f, RatingRowH, new Color(0f, 0f, 0f, 0f), _t.Text, 6, () => InspectRating(id));
            Ui.Label(name.transform, "Label", Labels.Rating(id), 0f, 0f, 120f, RatingRowH, 15, on ? _t.AccentText : _t.Text, TextAnchor.MiddleLeft,
                on ? FontStyle.Bold : FontStyle.Normal);
            Ui.Label(c, $"RatingDots {id}", Dots(weight), x + 124f, y, 36f, RatingRowH, 10, _t.Sub, TextAnchor.MiddleLeft);
            const float valueW = 84f;
            _sliders[i] = Ui.Slider(c, $"Points {id}", x + 166f, y + 8f, w - 166f - valueW - 8f, 28f, PlayerCareer.MaxPointsPerRating, _points[i],
                _t.Track, _t.Accent, Color.white, v => SetPoints(id, Mathf.RoundToInt(v)));
            _rowValues[i] = Ui.Label(c, $"RatingValue {id}", "", x + w - valueW, y, valueW, RatingRowH, 18, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private static string Dots(int weight) => weight >= 12 ? "●●●" : weight >= 6 ? "●●" : weight >= 2 ? "●" : "";

        // 고른 능력치 설명 줄: 그 능력치가 하는 일 + 지금 포지션 종합에 반영되는 정도
        private void Explain(float y)
        {
            RatingId id = Inspected;
            Image box = Ui.Rect(_content, "RatingExplain", MidX, y, MidW, ExplainH, _t.MeRow, 14);
            Ui.Border(box, _t.Me, 3f);
            Transform b = box.transform;
            string name = Labels.Rating(id);
            float nw = Kit.TextWidth(name, 19, FontStyle.Bold);
            Ui.Label(b, "Name", name, 18f, 0f, nw + 4f, ExplainH, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            const float hintW = 250f;
            Ui.Label(b, "Text", $"{HelpContent.Role(id)} · {Weight(OvrWeight(id))}", 18f + nw + 14f, 0f, MidW - nw - 64f - hintW, ExplainH, 16, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(b, "Hint", "능력치 줄을 누르면 설명이 바뀝니다", MidW - 18f - hintW, 0f, hintW, ExplainH, 14, _t.Sub, TextAnchor.MiddleRight);
        }

        private string Weight(int weight) =>
            weight >= 12 ? $"{Position} 종합에 크게 반영 (●●●)"
            : weight >= 6 ? $"{Position} 종합에 반영 (●●)"
            : weight >= 2 ? $"{Position} 종합에 조금 반영 (●)"
            : $"{Position} 종합에는 거의 반영되지 않습니다";

        // ── 오른쪽: 이런 선수가 된다 ──

        private void ProfileCard()
        {
            Section("ProfileHead", RightX, "이런 선수가 됩니다");
            float h = Bottom - 20f - 12f - 60f - 14f - CardY;
            Image card = Ui.Card(_content, "Profile", RightX, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            const float x = 18f;
            float w = RightW - 36f;
            PlayerUi.Number(c, "Number", x, 18f, 64f, new TeamUniform(_t.Accent, _t.Accent, Color.white), Jersey < 0 ? "?" : Jersey.ToString(), 28, _t, false);   // 팀이 정해지기 전
            Ui.Label(c, "Name", HasName ? PlayerName : "이름 없음", x + 80f, 18f, w - 80f, 36f, 26, HasName ? _t.Text : _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            _profileLine = Ui.Label(c, "Line", ProfileLine, x + 80f, 54f, w - 80f, 24f, 15, _t.Sub);

            float tw = (w - 8f) / 2f;
            Transform l = Ui.Rect(c, "LeftTile", x, 100f, tw, 100f, _t.Panel2, 12).transform;
            Ui.Label(l, "Head", "남은 포인트", 12f, 8f, tw - 24f, 18f, 13, _t.Sub);
            _left = Ui.Label(l, "Value", "", 12f, 26f, tw - 24f, 46f, 34, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Rect(l, "Track", 12f, 80f, tw - 24f, 8f, _t.Track, 4);
            _leftBar = Ui.Rect(l, "Bar", 12f, 80f, tw - 24f, 8f, _t.Accent, 4).rectTransform;

            Transform o = Ui.Rect(c, "OvrTile", x + tw + 8f, 100f, tw, 100f, _t.Panel2, 12).transform;
            Ui.Label(o, "Head", "예상 시작 종합", 12f, 8f, tw - 24f, 18f, 13, _t.Sub);
            _ovr = Ui.Label(o, "Value", "", 12f, 26f, tw - 24f, 46f, 34, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(o, "Sub", $"기본 {Ovr.Scale(Base.Ovr)} · 다 쓰면 59~73", 12f, 74f, tw - 24f, 18f, 13, _t.Sub);

            Ui.Label(c, "StrengthHead", "내가 만든 강점", x, 220f, w, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _chipsY = 254f;
            _strong = Ui.Box(c, "Chips", x, _chipsY, w, 92f);
            _note = Ui.Label(c, "Note", "", x, _chipsY + NoteMinGap, w, 120f, 15, _t.Sub);
            Ui.Rect(c, "Divider", x, h - 110f, w, 1f, _t.Line);
            Ui.Label(c, "GoalHead", "성장 목표", x, h - 98f, w, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Goal", "2년 차에 종합 73 안팎, 그 뒤로는 성장이 점점 느려집니다. 겨울 훈련(시즌 중반 7일)에 크게 오릅니다.", x, h - 68f, w, 54f, 14, _t.Sub);
        }

        // 포인트·등번호가 바뀌면 글자만 고친다 (슬라이더는 그대로)
        private void Refresh()
        {
            if (Revealed || _skillStep || _ovr == null) return;
            string plus = PlayerUi.Hex(_t.AccentText);
            for (int i = 0; i < RatingIds.Count; i++)
            {
                int add = _points[i];
                _rowValues[i].text = add > 0 ? $"{ValueOf((RatingId)i)} <size=14><color=#{plus}>+{add}</color></size>" : ValueOf((RatingId)i).ToString();
            }
            _ovr.text = PreviewOvr().ToString();
            _left.text = $"{PointsLeft}<size=20> / {PlayerCareer.StartPoints}</size>";
            float full = _leftBar.parent is RectTransform tile ? tile.sizeDelta.x - 24f : 200f;
            _leftBar.sizeDelta = new Vector2(Mathf.Max(0f, full * PointsLeft / PlayerCareer.StartPoints), _leftBar.sizeDelta.y);
            _leftBar.gameObject.SetActive(PointsLeft > 0);
            RefreshStrengths();
            _joinLabel.text = !HasName ? "이름을 입력해 주세요" : PointsLeft > 0 ? $"포인트 {PointsLeft} 남음" : Jersey < 0 ? "등번호를 입력해 주세요" : "다음 · 시작 스킬 ▶";
            _join.interactable = CanJoin;
            _joinLabel.color = CanJoin ? _t.OnAccent : new Color(_t.OnAccent.r, _t.OnAccent.g, _t.OnAccent.b, 0.6f);
        }

        // 강점 칩과 설명 글 (칩이 여러 줄이면 설명 글을 마지막 줄 아래로)
        private void RefreshStrengths()
        {
            for (int i = _strong.childCount - 1; i >= 0; i--)
            {
                GameObject chip = _strong.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(chip);
                else DestroyImmediate(chip);
            }
            var strong = Enumerable.Range(0, RatingIds.Count).Where(i => _points[i] >= 6).OrderByDescending(i => _points[i]).ThenBy(i => i).ToList();
            float cx = 0f, cy = 0f, maxW = _strong.sizeDelta.x;
            foreach (int i in strong)
            {
                string label = Labels.Rating((RatingId)i), value = $"+{_points[i]}";
                float w = (label.Length + value.Length) * 15f * 0.8f + 34f;
                if (cx + w > maxW)
                {
                    cx = 0f;
                    cy += 44f;
                }
                cx = PlayerUi.Chip(_strong, $"Strong {(RatingId)i}", cx, cy, label, value, _t.Panel2, _t.Text, _t.AccentText, 15);
            }
            float chipsBottom = strong.Count == 0 ? 0f : cy + ChipH;
            _note.rectTransform.anchoredPosition = new Vector2(_note.rectTransform.anchoredPosition.x, -(_chipsY + Mathf.Max(NoteMinGap, chipsBottom + NoteGap)));
            _note.text = strong.Count == 0
                ? "아직 강점이 없습니다. 슬라이더를 올려 나만의 강점을 만드세요. 종합에 크게 반영되는 능력치(●●●)에 몰면 시작 종합이 높고, 고르게 나누면 약점이 적습니다."
                : $"{string.Join(" · ", strong.Select(i => Labels.Rating((RatingId)i)))}에 집중했습니다." + (PointsLeft > 0 ? " 남은 포인트를 다 써야 드래프트에 참가할 수 있습니다." : "");
            if (!HasName) _note.text = "선수 이름을 입력해 주세요. 이름이 비어 있으면 드래프트에 참가할 수 없습니다.";
        }
    }
}
