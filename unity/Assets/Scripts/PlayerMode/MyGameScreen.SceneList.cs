using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 오른쪽 칸 '내 장면' 탭 (확정 시안 P45SceneHover · P45SceneWatch): 지나간 내 장면 목록, 최근 것이 위.
    // 줄마다 시각(14px 굵게) · 장면 이름(17px 굵게) · [다시 보기]. 다시 보는 장면 줄은 옅은 금색 바탕 + "다시 보는 중" 꼬리표.
    // 목록 끝에 "앞으로 나올 내 장면은 재생된 뒤 여기에 쌓인다", 칸 아래에 "지나간 내 장면 N개 · 최근 것이 위".
    // 버튼이 다시 그리기에 사라지지 않게 칸 전체를 버튼 층에 그린다 (지나간 장면 수 · 다시 보기 상태가 바뀔 때만 다시 만든다)
    public sealed partial class MyGameScreen
    {
        private const float SceneRowH = 68f, SceneRowPad = 8f, SceneClockW = 92f, SceneRowGap = 14f;
        private const float SceneNoteH = 54f, SceneButtonH = 40f, SceneTagH = 28f;
        public const string SceneListNote = "앞으로 나올 내 장면은 재생된 뒤 여기에 쌓입니다";

        private void SceneListCard(Theme t)
        {
            float h = SideH;
            Transform card = Ui.Card(_controls, "MyScenes", SideX, CourtY, SideW, h, t).transform;
            int past = PastSceneCount;
            float footY = h - SideTop - 22f;
            Ui.Label(card, "Head", $"지나간 내 장면 {past}개 · 최근 것이 위", SidePad, footY, SideW - SidePad * 2f, 22f, 14, t.Sub, TextAnchor.MiddleLeft);
            float listH = footY - 8f - SideBodyY;
            RectTransform list = Kit.Scroll(card, "SceneScroll", SidePad, SideBodyY, SideW - SidePad * 2f, listH, past * SceneRowH + SceneNoteH, t);
            float w = list.sizeDelta.x, y = 0f;
            for (int i = past - 1; i >= 0; i--)
            {
                SceneListRow(list, t, i, y, w);
                y += SceneRowH;
            }
            Kit.Divider(list, "NoteLine", 0f, y, w, t);
            Ui.Label(list, "SceneNote", SceneListNote, SceneRowPad, y + 16f, w - SceneRowPad * 2f, 22f, 14, t.Sub, TextAnchor.MiddleLeft);
        }

        // 한 줄: 위 구분선, 시각 | 장면 이름 | [다시 보기] 또는 "다시 보는 중"
        private void SceneListRow(Transform list, Theme t, int i, float y, float w)
        {
            bool watching = i == _replayScene;
            RectTransform row = Ui.Box(list, $"SceneRow {i}", 0f, y, w, SceneRowH);
            if (watching) Ui.Rect(row, "Watching", 0f, 0f, w, SceneRowH, t.MeRow, 8);
            Kit.Divider(row, "RowLine", 0f, 0f, w, t);
            Ui.Label(row, "Clock", SceneClock(_scenes[i].EventDs), SceneRowPad, 0f, SceneClockW, SceneRowH, 14, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);

            float right = w - SceneRowPad, rightW;
            if (watching)
            {
                rightW = Kit.TextWidth("다시 보는 중", 14, FontStyle.Bold) + 16f;
                Kit.Tag(row, "WatchingTag", "다시 보는 중", right - rightW, (SceneRowH - SceneTagH) / 2f, t.Me, t.MeOn, 14, SceneTagH);
            }
            else
            {
                int index = i;
                rightW = Kit.TextWidth("다시 보기", 14, FontStyle.Bold) + 28f;
                Kit.Secondary(row, $"Replay {i}", "다시 보기", right - rightW, (SceneRowH - SceneButtonH) / 2f, rightW, SceneButtonH, t, () => ReplayScene(index), 14);
            }
            float labelX = SceneRowPad + SceneClockW + SceneRowGap;
            Ui.Label(row, "Label", _scenes[i].Label, labelX, 0f, Mathf.Max(0f, right - rightW - SceneRowGap - labelX), SceneRowH, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }
    }
}
