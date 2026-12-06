using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 만들기 2/3 (확정 시안 D01-02, D06-07): 왼쪽 고른 스킬 3칸, 가운데 분야 탭 + 목록, 오른쪽 살펴보는 스킬과 버튼.
    // 목록 줄을 누르면 예전처럼 넣거나 빼고, 그 스킬을 오른쪽에 보여 준다
    public sealed partial class PlayerCreateScreen
    {
        private const float SkLeftW = 400f, SkMidX = Pad + SkLeftW + ColGap, SkMidW = RightX - ColGap - SkMidX, SkRowH = 72f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private void SkillStep()
        {
            Header("시작 스킬 3개 고르기", 1);
            PickedSkills();
            SkillList();
            InspectCard();
        }

        // ── 왼쪽: 고른 스킬 3칸 + 환생 ──

        private void PickedSkills()
        {
            Section("PickedHead", LeftX, "고른 스킬", $"{_skills.Count} / {SkillCatalog.StartCount}");
            const float slotH = 104f, gap = 12f;
            for (int i = 0; i < SkillCatalog.StartCount; i++)
            {
                bool has = i < _skills.Count;
                SkillInfo s = has ? SkillCatalog.Get(_skills[i]) : null;
                float y = CardY + i * (slotH + gap);
                Button slot = has
                    ? Ui.Button(_content, $"StartSkill {i}", "", LeftX, y, SkLeftW, slotH, _t.Panel, _t.Text, Kit.CardRadius, () => ToggleSkill(s.Id))
                    : Ui.Button(_content, $"StartSkill {i}", "", LeftX, y, SkLeftW, slotH, _t.Panel2, _t.Text, Kit.CardRadius, null, _t.Line2);
                if (has) Kit.Drop(slot.targetGraphic, _t.ShadowColor, 6f);
                Transform c = slot.transform;
                Ui.Label(c, "No", $"스킬 {i + 1}", 18f, 14f, 200f, 20f, 14, _t.Sub);
                Ui.Label(c, "Name", has ? s.Name : "비어 있음", 18f, 36f, SkLeftW - 36f, 32f, 22, has ? _t.Text : _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "Effect", has ? s.Effect : "목록에서 고르세요", 18f, 70f, SkLeftW - 36f, 22f, 14, _t.Sub);
            }
            float hy = CardY + SkillCatalog.StartCount * (slotH + gap) + 4f;
            Ui.Label(_content, "Help", "칸을 누르면 뺍니다. 스킬은 나중에 큰돈을 들여야 늘릴 수 있고, 고른 스킬은 바꿀 수 없습니다.", LeftX, hy, SkLeftW, 44f, 14, _t.Sub);

            // 환생 켜기/끄기 (켜면 은퇴한 전설이 신인으로 돌아온다)
            float ry = hy + 70f;
            Ui.Label(_content, "RebirthHead", "환생", LeftX, ry, SkLeftW, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(_content, "RebirthHelp", "켜면 명예의 전당 선수가 신인으로 드래프트에 돌아옵니다. 커리어 중에는 옵션에서 바꿉니다.", LeftX, ry + 30f, SkLeftW, 44f, 14, _t.Sub);
            Ui.Button(_content, "RebirthToggle", Rebirth ? "환생 켜짐" : "환생 꺼짐", LeftX, ry + 84f, SkLeftW, 52f, Rebirth ? _t.MeRow : _t.Panel2, Rebirth ? _t.Text : _t.Sub,
                Kit.ButtonRadius, ToggleRebirth, Rebirth ? _t.Me : _t.Line2, 18);
        }

        // ── 가운데: 분야 탭 + 목록 ──

        private void SkillList()
        {
            Section("ListHead", SkMidX, "스킬 고르기");
            Kit.Primary(_content, "SkillHelp", "? 스킬 설명 보기", SkMidX + SkMidW - 190f, SectionY - 4f, 190f, 40f, _t, () => OpenHelpWindow(HelpPage.Tab.Skills), 16);

            Transform c = Ui.Card(_content, "SkillList", SkMidX, CardY, SkMidW, Bottom - CardY, _t).transform;
            IReadOnlyList<TrainingLine> lines = TrainingDrills.Lines;
            int firstRow = (lines.Count + 1) / 2;   // 8분야 = 4개 + 4개 두 줄, 탭은 같은 폭
            LineBar(c, lines.Take(firstRow).ToList(), 14f);
            LineBar(c, lines.Skip(firstRow).ToList(), 14f + 50f + 8f);

            IReadOnlyList<SkillInfo> skills = SkillCatalog.Of(_skillLine);
            float y = 14f + (50f + 8f) * 2f + 6f, w = SkMidW - 36f;
            SkillId inspected = InspectedSkill;
            foreach (SkillInfo s in skills)
            {
                SkillInfo captured = s;
                bool has = _skills.Contains(s.Id), on = s.Id == inspected;
                Button row = Ui.Button(c, $"Skill {s.Id}", "", 18f, y, w, SkRowH, on ? _t.MeRow : Clear, _t.Text, 8, () => ToggleSkill(captured.Id), on ? _t.Me : (Color?)null);
                if (!on) Ui.Rect(row.transform, "Line", 0f, 0f, w, 1f, _t.Line);
                Ui.Label(row.transform, "Name", s.Name, 14f, 10f, w - 120f, 28f, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(row.transform, "Effect", s.Effect, 14f, 38f, w - 120f, 24f, 14, on ? _t.Text : _t.Sub);
                if (has) Ui.Label(row.transform, "Picked", "고름", w - 100f, 0f, 86f, SkRowH, 14, _t.AccentText, TextAnchor.MiddleRight, FontStyle.Bold);
                y += SkRowH + 4f;
            }
        }

        // 분야 탭 한 줄 (짙은 판 안, 고른 분야는 보조 강조색). 고른 스킬이 있는 분야는 개수를 붙인다
        private void LineBar(Transform c, List<TrainingLine> lines, float y)
        {
            const float tabH = 40f, pad = 5f;
            int perRow = (TrainingDrills.Lines.Count + 1) / 2;
            float cellW = (SkMidW - 36f - pad * 2f - (perRow - 1) * 4f) / perRow;
            var labels = lines.Select(line =>
            {
                int used = _skills.Count(id => SkillCatalog.Get(id).Line == line);
                return used > 0 ? $"{TrainingDrills.LineName(line)} {used}" : TrainingDrills.LineName(line);
            }).ToList();
            float[] widths = labels.Select(_ => cellW).ToArray();
            Image bar = Ui.Rect(c, "LineBar", 18f, y, widths.Sum() + pad * 2f + (lines.Count - 1) * 4f, tabH + pad * 2f, _t.Side, 12);
            float x = pad;
            for (int i = 0; i < lines.Count; i++)
            {
                TrainingLine line = lines[i];
                bool on = line == _skillLine;
                Button b = Ui.Button(bar.transform, $"SkillLine {line}", labels[i], x, pad, widths[i], tabH, on ? _t.Me : Clear, on ? _t.MeOn : _t.SideText, 7,
                    () => PickSkillLine(line), fontSize: 16);
                Text label = b.GetComponentInChildren<Text>();
                label.color = on ? _t.MeOn : _t.SideText;
                label.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                x += widths[i] + 4f;
            }
        }

        private SkillId InspectedSkill => _inspectSkill ?? SkillCatalog.Of(_skillLine).First().Id;

        // ── 오른쪽: 살펴보는 스킬 + 이전 · 드래프트 ──

        private void InspectCard()
        {
            Section("InspectHead", RightX, "살펴보는 스킬");
            float h = Bottom - 20f - 12f - 60f - 14f - CardY;
            Image card = Ui.Card(_content, "Inspect", RightX, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            SkillInfo s = SkillCatalog.Get(InspectedSkill);
            float w = RightW - 36f;
            Ui.Label(c, "Name", s.Name, 18f, 18f, w, 44f, 32, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Line", $"{TrainingDrills.LineName(s.Line)} 분야", 18f, 66f, w, 22f, 15, _t.Sub);
            Ui.Label(c, "Effect", s.Effect, 18f, 102f, w, 120f, 18, _t.Text);

            bool has = _skills.Contains(s.Id), full = _skills.Count >= SkillCatalog.StartCount;
            if (has) Kit.Secondary(c, "InspectToggle", "고른 스킬에서 빼기", 18f, h - 78f, w, 60f, _t, () => ToggleSkill(s.Id), 20);
            else Kit.Primary(c, "InspectToggle", full ? "3개를 모두 골랐다" : $"스킬 {_skills.Count + 1}에 넣기", 18f, h - 78f, w, 60f, _t,
                () => ToggleSkill(s.Id), 20, interactable: !full);

            float by = Bottom - 20f - 12f - 60f;
            Kit.Secondary(_content, "BackToForm", "◀ 선수 만들기", RightX, by, 180f, 60f, _t, BackToForm, 19);
            bool ready = _skills.Count == SkillCatalog.StartCount;
            Kit.Primary(_content, "EnterDraft", "다음 · 드래프트 ▶", RightX + 192f, by, RightW - 192f, 60f, _t, () => JoinDraft(), 20, interactable: ready);
            Ui.Label(_content, "ReadyHelp", "3개를 모두 골라야 드래프트에 나갈 수 있습니다.", RightX, Bottom - 20f, RightW, 20f, 14, _t.Sub);
        }
    }
}
