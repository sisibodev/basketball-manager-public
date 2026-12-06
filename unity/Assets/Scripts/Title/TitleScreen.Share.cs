using System;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Title
{
    // 받아 온 서버 선수 수 (작업 69, 시안 P69All ④): 오른쪽 위 [연출 보기] [업데이트 소식] 아래 오른쪽 맞춤 알약.
    // 연결됨 = 초록 점 "서버 선수 128명 · 방금 받음", 못 받음 = 주황 점 "… · 연결 안 됨 · 11월 18일 목록". 누르는 동작은 없다.
    // 게임을 켜고 처음 타이틀 화면을 열 때 목록을 한 번 받는다. 설정 파일이 없는 빌드는 그리지 않는다
    public sealed partial class TitleScreen
    {
        public const string SharePillName = "SharePill";
        private const float PillH = 44f, PillY = 126f;
        private static readonly Color OnlineDot = Theme.Hex("#3CCB7F"), OfflineDot = Theme.Hex("#F29A38"), WaitDot = Theme.Hex("#A9A49B");
        private Action _onShareChanged;

        // 알약 글: 숫자 앞 · 숫자 · 숫자 뒤
        public static (string head, string number, string tail) SharePillText(ShareListState state, int count, DateTime? listDate)
        {
            string tail = state == ShareListState.Connected ? "명 · 방금 받음"
                : state == ShareListState.Fetching ? "명 · 받는 중"
                : listDate is DateTime d ? $"명 · 연결 안 됨 · {d.Month}월 {d.Day}일 목록" : "명 · 연결 안 됨";
            return ("서버 선수 ", count.ToString(), tail);
        }

        private void StartShare()
        {
            if (!RetireeShare.Enabled) return;
            _onShareChanged = () =>
            {
                if (this != null && _canvas != null) Rebuild();
            };
            RetireeShare.Changed += _onShareChanged;
            RetireeShare.FetchOnce();
        }

        private void OnDestroy()
        {
            if (_onShareChanged != null) RetireeShare.Changed -= _onShareChanged;
        }

        private void SharePill()
        {
            if (!RetireeShare.Enabled) return;
            if (!RetireeShareStore.ServerPlayersOn)
            {
                OffPill();
                return;
            }
            (string head, string number, string tail) = SharePillText(RetireeShare.ListState, RetireeShare.ListCount, RetireeShare.ListDate);
            const int size = 17, numSize = 22;
            const float dot = 10f, padL = 18f, padR = 20f, gap = 10f;
            float hw = Kit.TextWidth(head, size, FontStyle.Bold), nw = Kit.TextWidth(number, numSize, FontStyle.Bold, Ui.Num) + 2f, tw = Kit.TextWidth(tail, size, FontStyle.Bold);
            float w = padL + dot + gap + hw + nw + tw + padR, x = 1920f - Side - w;
            Image pill = Ui.Rect(_content, SharePillName, x, PillY, w, PillH, new Color(0f, 0f, 0f, 0.28f), (int)(PillH / 2f));
            Ui.Border(pill, new Color(1f, 1f, 1f, 0.22f), 1f);
            Transform c = pill.transform;
            Color dotColor = RetireeShare.ListState == ShareListState.Connected ? OnlineDot : RetireeShare.ListState == ShareListState.Fetching ? WaitDot : OfflineDot;
            Ui.Circle(c, "Dot", padL, (PillH - dot) / 2f, dot, dotColor, "", 1);
            float tx = padL + dot + gap;
            Ui.Label(c, "Head", head, tx, 0f, hw + 2f, PillH, size, _t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Count", number, tx + hw, 0f, nw, PillH, numSize, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Tail", tail, tx + hw + nw, 0f, tw + 4f, PillH, size, _t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 옵션에서 서버 선수를 껐을 때 (작업 89 ⑩): 같은 자리 · 오른쪽 맞춤, 회색 점 + "서버 선수 끔"
        private void OffPill()
        {
            const string text = "서버 선수 끔";
            const int size = 17;
            const float dot = 10f, padL = 18f, padR = 20f, gap = 10f;
            float tw = Kit.TextWidth(text, size, FontStyle.Bold), w = padL + dot + gap + tw + padR, x = 1920f - Side - w;
            Image pill = Ui.Rect(_content, SharePillName, x, PillY, w, PillH, new Color(0f, 0f, 0f, 0.28f), (int)(PillH / 2f));
            Ui.Border(pill, new Color(1f, 1f, 1f, 0.22f), 1f);
            Ui.Circle(pill.transform, "Dot", padL, (PillH - dot) / 2f, dot, WaitDot, "", 1);
            Ui.Label(pill.transform, "Head", text, padL + dot + gap, 0f, tw + 4f, PillH, size, _t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
        }
    }
}
