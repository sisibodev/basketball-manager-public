using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 검색 · 거르기 줄(포지션 · 종합 알약)과 범위 줄(지금 리그 선수 · 은퇴 선수도 보기 체크 알약).
    // 팀 색 테마(짙은 바탕): 고른 알약은 금색, 나머지는 반투명 흰 바탕 + 옅은 흰 테두리 (시안 P73). 다른 테마는 칩 모양 (Kit.Chip)
    public sealed partial class PlayerSearchPage
    {
        private const int PillFont = 16, PillLabelFont = 15;
        private static readonly Color GlassFill = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color GlassLine = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color GlassBox = new Color(1f, 1f, 1f, 0.7f);

        private void Filters(Transform parent)
        {
            float x = L;
            x += RowLabel(parent, "PosLabel", "포지션", x) + 8f;
            for (int i = 0; i < PosLabels.Length; i++)
            {
                Position? value = PosValues[i];
                x += Pill(parent, $"PosPill {PosLabels[i]}", PosLabels[i], x, _pos == value, () => PickPosition(value)) + 8f;
            }
            x += 22f;
            x += RowLabel(parent, "OvrLabel", "종합", x) + 8f;
            x += Pill(parent, "OvrPill 전체", "전체", x, _minOvr == 0, () => PickOvr(0)) + 8f;
            foreach (int step in PlayerSearch.OvrSteps)
            {
                int value = step;
                x += Pill(parent, $"OvrPill {step}", $"{step} 이상", x, _minOvr == step, () => PickOvr(value)) + 8f;
            }
            if (!HasCondition) return;
            const string clear = "조건 지우기 ✕";
            float w = Kit.TextWidth(clear, 15, FontStyle.Bold) + 28f;
            x += 10f;
            if (_t.TeamMinimal) Kit.OnDark(parent, "ClearConditions", clear, x, FilterY, w, PillH, _t, ClearConditions, 15, 8);
            else Kit.Secondary(parent, "ClearConditions", clear, x, FilterY, w, PillH, _t, ClearConditions, 15);
        }

        private float RowLabel(Transform parent, string name, string text, float x)
        {
            float w = Kit.TextWidth(text, PillLabelFont, FontStyle.Bold);
            Ui.Label(parent, name, text, x, FilterY, w + 4f, PillH, PillLabelFont, _t.BgSub, TextAnchor.MiddleLeft, FontStyle.Bold);
            return w;
        }

        // 알약 하나. 그린 폭을 돌려준다
        private float Pill(Transform parent, string name, string label, float x, bool on, UnityAction onClick)
        {
            float w = Mathf.Max(44f, Kit.TextWidth(label, PillFont, FontStyle.Bold) + 28f);
            if (!_t.TeamMinimal)
            {
                Kit.Chip(parent, name, label, x, FilterY, w, PillH, _t, on, onClick, PillFont);
                return w;
            }
            Ui.Button(parent, name, label, x, FilterY, w, PillH, on ? FixedPalette.Gold : GlassFill, on ? FixedPalette.OnGold : Color.white, (int)(PillH / 2f), onClick,
                on ? FixedPalette.Gold : GlassLine, PillFont);
            return w;
        }

        // 범위 줄: 지금 리그 선수(늘 켬) · 은퇴 선수도 보기(누르면 켜고 끈다) + 안내 한 줄
        private void Scope(Transform parent, int nowCount, int retiredCount)
        {
            float x = L;
            x += Check(parent, "ScopeNow", $"지금 리그 선수 (팀 · FA) {nowCount}명", x, true, null) + 10f;
            string retiredLabel = _showRetired && !HasCondition ? $"은퇴 선수도 보기 {retiredCount}명" : "은퇴 선수도 보기";
            x += Check(parent, "ScopeRetired", retiredLabel, x, _showRetired, ToggleRetired) + 18f;
            string note = _showRetired && HasCondition ? "포지션 · 종합을 고르면 은퇴 선수는 나오지 않습니다" : "종합이 높은 순 · 줄을 누르면 선수 정보";
            Ui.Label(parent, "ScopeNote", note, x, ScopeY, R - x, PillH, 15, _t.BgSub, TextAnchor.MiddleLeft);
        }

        // 체크 알약: 왼쪽 네모(켜면 ✓) + 글자. onClick이 없으면 누를 수 없는 표시 (늘 켬). 그린 폭을 돌려준다
        private float Check(Transform parent, string name, string label, float x, bool on, UnityAction onClick)
        {
            const float box = 20f, padL = 10f, gap = 8f, padR = 16f;
            float w = padL + box + gap + Kit.TextWidth(label, PillFont, FontStyle.Bold) + padR;
            bool minimal = _t.TeamMinimal;
            Color fill = minimal ? (on ? Color.white : GlassFill) : (on ? _t.Panel : _t.Panel2);
            Color ink = minimal ? (on ? FixedPalette.Text : Color.white) : (on ? _t.Text : _t.Sub);
            Color tick = minimal ? FixedPalette.Gold : _t.Accent;
            Color tickOn = minimal ? FixedPalette.OnGold : _t.OnAccent;
            Image chip;
            if (onClick != null) chip = (Image)Ui.Button(parent, name, "", x, ScopeY, w, PillH, fill, ink, (int)(PillH / 2f), onClick, minimal ? (Color?)null : _t.Line2).targetGraphic;
            else chip = Ui.Rect(parent, name, x, ScopeY, w, PillH, fill, (int)(PillH / 2f));
            Transform c = chip.transform;
            Image square = Ui.Rect(c, "Box", padL, (PillH - box) / 2f, box, box, on ? tick : Color.clear, 5);
            square.raycastTarget = false;
            if (!on) Ui.Border(square, minimal ? GlassBox : _t.Line2, 2f);
            else Ui.Label(square.transform, "Tick", "✓", 0f, 0f, box, box, 14, tickOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Text", label, padL + box + gap, 0f, w - padL - box - gap, PillH, PillFont, ink, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            return w;
        }
    }
}
