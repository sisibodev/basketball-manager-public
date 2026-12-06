using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Replay;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 경기 화면 아래 조작 줄 (확정 시안 D01-08): [재생 | 일시정지 1x 2x 4x] | [보기 | 내 플레이 전체 경기 글자: 모두] … [넘기기 | 1쿼터 … 경기 끝].
    // 가운데 빈자리에 지금 보는 방식 안내와 '진행 화면으로'. 경기가 끝나면 오른쪽은 '경기 요약 보기'
    public sealed partial class MyGameScreen
    {
        private const float FootBtnH = 42f, FootGap = 8f, FootGroupGap = 22f, FootPad = 16f;
        private const float SpeedChipW = 52f;

        private void Footer(Theme t)
        {
            float y = FootY + (FootH - FootBtnH) / 2f;
            float x = PageX + FootPad;
            x = GroupLabel("PlayHead", "재생", x, y, t);
            float pauseW = Kit.TextWidth("일시정지", 16, FontStyle.Bold) + 40f;
            Kit.Primary(_controls, "Pause", Paused ? "재생" : "일시정지", x, y, pauseW, FootBtnH, t, TogglePause, 16);
            x += pauseW + FootGap;
            foreach (float s in Speeds)
            {
                float speed = s;
                Kit.Chip(_controls, $"Speed {s}x", $"{s}x", x, y, SpeedChipW, FootBtnH, t, Mathf.Approximately(Speed, s), () => SetSpeed(speed));
                x += SpeedChipW + FootGap;
            }
            x += FootGroupGap - FootGap;
            Ui.Rect(_controls, "FootDivider", x, y + 3f, 1f, 36f, t.Line2);
            x += 1f + FootGroupGap;
            x = GroupLabel("ViewHead", "보기", x, y, t);
            x = ViewToggle(t, x, y);   // 소리 설정은 '설정·저장' 화면으로 옮겼다
            string fx = PlayFxSettings.Label(PlayFxSettings.Show);
            float fxW = Kit.TextWidth(fx, 15, FontStyle.Bold) + 28f;
            Kit.Chip(_controls, "PlayFx", fx, x, y, fxW, FootBtnH, t, false, CyclePlayFx);
            x += fxW;

            // 오른쪽 끝: 경기가 끝났으면 요약 보기, 아니면 쿼터별 넘기기 (전체 경기·내 플레이 모두)
            float right = PageX + PageW - FootPad;
            const float finishW = 200f;
            float left = Finished ? right - finishW : right - SkipGroupWidth();
            if (ForcedCourt && !HighlightsOnly && !Finished && !Spectating)   // 올스타전 관전은 진행 화면이 없다
            {
                float backW = Kit.TextWidth("진행 화면으로", 15, FontStyle.Bold) + 32f;
                left -= 12f + backW;
                Kit.Secondary(_controls, "BackToBench", "진행 화면으로", left, y, backW, FootBtnH, t, BackToBench, 15);
            }
            string note = Spectating ? "올스타전 관전 · 순위 · 시즌 기록에 들어가지 않습니다"
                : HighlightsOnly ? "내 장면만 재생 · 사이 구간은 빠르게 넘깁니다"
                : ForcedCourt ? "벤치에서 보는 중 · 코트에 들어가면 그대로 이어집니다" : "벤치로 나오면 진행 바로 돌아갑니다";
            Ui.Label(_controls, "Note", note, x + 18f, y, Mathf.Max(0f, Mathf.Min(520f, left - 18f - x - 18f)), FootBtnH, 14, t.Sub, TextAnchor.MiddleLeft);
            if (Finished) Kit.Primary(_controls, "Finish", "경기 요약 보기", right - finishW, y, finishW, FootBtnH, t, Finish, 16);
            else SkipGroup(t, right - SkipGroupWidth(), y, FootBtnH);
        }

        // 묶음 앞의 작은 굵은 이름 ("재생" · "보기" · "넘기기"). 다음 x를 돌려준다
        private float GroupLabel(string name, string text, float x, float y, Theme t)
        {
            float w = Kit.TextWidth(text, 13, FontStyle.Bold);
            Ui.Label(_controls, name, text, x, y, w + 2f, FootBtnH, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            return x + w + FootGap;
        }

        private static IEnumerable<int> SkipPeriods() => Enumerable.Range(1, LastRegularPeriod);

        private static float SkipChipW(string label) => Kit.TextWidth(label, 15, FontStyle.Bold) + 24f;

        private static float SkipGroupWidth() =>
            Kit.TextWidth("넘기기", 13, FontStyle.Bold) + FootGap
            + SkipPeriods().Sum(p => SkipChipW(ReplayTimeline.PeriodLabel(p)) + FootGap) + SkipChipW("경기 끝");

        // [넘기기 | 1쿼터 | 2쿼터 | 3쿼터 | 4쿼터 | 경기 끝]: 지금 쿼터는 강조, 어느 쿼터든 그 처음부터 본다. 오른쪽 끝 x를 돌려준다
        private float SkipGroup(Theme t, float x, float y, float h)
        {
            float bx = GroupLabel("SkipHead", "넘기기", x, y + (h - FootBtnH) / 2f, t);
            int now = Finished ? 0 : CurrentPeriod;
            foreach (int p in SkipPeriods())
            {
                int period = p;
                string label = ReplayTimeline.PeriodLabel(p);
                float w = SkipChipW(label);
                Button b = Kit.Chip(_controls, $"SkipTo {p}", label, bx, y, w, h, t, p == now, () => SkipToPeriod(period));
                b.interactable = p <= _timeline.Periods;
                bx += w + FootGap;
            }
            float endW = SkipChipW("경기 끝");
            Kit.Chip(_controls, "Skip", "경기 끝", bx, y, endW, h, t, false, SkipToEnd);
            return bx + endW;
        }
    }
}
