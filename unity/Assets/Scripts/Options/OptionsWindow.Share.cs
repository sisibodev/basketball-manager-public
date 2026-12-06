using Basketball.Unity.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.Title;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Options
{
    // 옵션 창 서버 선수 탭(기기 설정: 켬/끔 · 받아 온 목록 상태 · 안내 네 줄)과 이 커리어 탭(환생 켬/끔, 세이브에 남는다)
    public sealed partial class OptionsWindow
    {
        public const string ServerToggleName = "ServerToggle";
        public const string RebirthName = "Rebirth";
        private const float StatusH = 60f, BulletH = 34f, ToggleW = 110f;
        private static readonly Color OnDot = Theme.Hex("#3CCB7F"), OffDot = Theme.Hex("#A9A49B");

        private static readonly string[] ServerNotes =
        {
            "끄면 다음 드래프트부터 서버 선수가 나오지 않습니다.",
            "이미 리그에 들어온 서버 선수는 그대로 남습니다.",
            "내 은퇴 선수를 서버에 올리는 것은 꺼 둔 상태에서도 할 수 있습니다.",
            "이 기기의 모든 커리어에 적용됩니다.",
        };

        // 상태 칸 글: 켬 = "받아 온 목록 128명 · 방금 받음"(타이틀 알약과 같은 세 상태), 끔 = "서버 선수 끔 · 받아 온 목록 128명은 쓰지 않습니다"
        public static string ServerStatus(bool on, ShareListState state, int count, System.DateTime? listDate)
        {
            if (!on) return $"서버 선수 끔 · 받아 온 목록 <b>{count}</b>명은 쓰지 않습니다";
            (_, string number, string tail) = TitleScreen.SharePillText(state, count, listDate);
            return $"받아 온 목록 <b>{number}</b>{tail}";
        }

        private void ServerTab(Transform body, Theme t, float w)
        {
            Heading(body, "ServerTitle", "서버 선수", 0f, t);
            bool on = RetireeShareStore.ServerPlayersOn;
            Pill(body, ServerToggleName, on ? "켬" : "끔", w - ToggleW, 0f, ToggleW, 40f, on, t, () =>
            {
                RetireeShareStore.ServerPlayersOn = !RetireeShareStore.ServerPlayersOn;
                _redraw();
            });
            Ui.Label(body, "ServerHelp", "다른 사람이 올린 은퇴 선수가 오프시즌 드래프트에 19세 신인으로 나올 수 있습니다.", 0f, 56f, w, 30f, 17, t.Sub);

            Transform box = Ui.Rect(body, "ServerStatus", 0f, 104f, w, StatusH, t.Panel2, 12).transform;
            Ui.Circle(box, "Dot", 22f, (StatusH - 12f) / 2f, 12f, on ? OnDot : OffDot, "", 1);
            Ui.Label(box, "Text", ServerStatus(on, RetireeShare.ListState, RetireeShare.ListCount, RetireeShare.ListDate), 48f, 0f, w - 68f, StatusH, 18,
                on ? t.Text : t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);

            for (int i = 0; i < ServerNotes.Length; i++)
            {
                Ui.Label(body, $"ServerNote {i}", "• " + ServerNotes[i], 0f, 192f + i * BulletH, w, BulletH, 17, t.Sub, TextAnchor.MiddleLeft);
            }
        }

        private void CareerTab(Transform body, Theme t, float w)
        {
            PlayerCareerSession p = Career;
            if (p == null) return;
            float hw = Heading(body, "RebirthTitle", "환생", 0f, t);
            Ui.Label(body, "CareerName", $"지금 커리어 · {p.Me?.KoreanName ?? ""}", hw + 14f, 0f, w - hw - 14f - ToggleW - 16f, 40f, 15, t.Sub, TextAnchor.MiddleLeft);
            bool on = p.Rebirth;
            Pill(body, RebirthName, on ? "켬" : "끔", w - ToggleW, 0f, ToggleW, 40f, on, t, () =>
            {
                p.SetRebirth(!p.Rebirth);
                _redraw();
            });
            Ui.Label(body, "RebirthHelp", "환생을 켜면 명예의 전당 선수가 다음 오프시즌부터 신인으로 돌아옵니다.", 0f, 60f, w, 30f, 17, t.Text);
            Ui.Label(body, "CareerNote", "이 탭의 설정은 지금 커리어에만 적용되고, 저장하면 세이브에 남습니다. 타이틀 화면에서 연 옵션에는 이 탭이 없습니다.",
                0f, 100f, w, 50f, 15, t.Sub);
        }
    }
}
