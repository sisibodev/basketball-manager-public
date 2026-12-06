using System;
using System.Collections.Generic;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 명경기 보관함 (확정 시안 D01-21): 경기 요약에서 보관한 경기 5판. 한 줄에 번호 · 언제 · 경기 · 내 기록 · 다시 보기 · 지우기.
    // 빈 칸은 맨 아래 한 줄로 모은다. 지우기 전까지 커리어에 남는다
    public sealed class ReplayBoxPage : IPage
    {
        private const float RowH = 110f, RowGap = 12f, ButtonH = 52f, PadX = 20f, ColGap = 16f;
        private const float IndexW = 40f, WhenW = 240f, LineW = 240f, EmptyH = 70f;

        public void Render(Shell shell, RectTransform content)
        {
            Theme t = shell.T;
            PlayerCareerSession p = shell.Player;
            List<KeptGame> games = p.Data.KeptGames;
            const float left = Shell.PlayerLeft, top = Shell.PlayerTop;
            float w = Shell.PlayerRight - left;
            Ui.Label(content, "Help", "경기 요약에서 보관한 경기 · 다음 시즌에도 남고, 지우기 전까지 그대로입니다", left, top, w - 140f, 22f, 15, t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "명경기 보관함", left, top + 20f, w - 140f, 48f, 40, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tile(content, "Count", "보관", $"{games.Count} / {KeptGames.Max}", Shell.PlayerRight - 120f, top, 120f, 68f, t, 29);

            float y = top + 68f + 18f;
            Kit.Head(content, "ListHead", "보관한 경기", "보관한 순서", left, y, w, t, 20);
            y += 30f + 12f;
            for (int i = 0; i < games.Count && i < KeptGames.Max; i++) Row(shell, content, t, games[i], i, left, y + i * (RowH + RowGap), w);
            int empty = KeptGames.Max - games.Count;
            if (empty > 0) Empty(content, t, empty, left, y + games.Count * (RowH + RowGap), w);
        }

        private static void Row(Shell shell, Transform parent, Theme t, KeptGame g, int i, float x, float y, float w)
        {
            Transform r = Ui.Card(parent, $"Kept {i}", x, y, w, RowH, t).transform;
            float watchW = Kit.TextWidth("다시 보기", 17, FontStyle.Bold) + 40f, forgetW = Kit.TextWidth("지우기", 17, FontStyle.Bold) + 40f;
            float forgetX = w - PadX - forgetW, watchX = forgetX - ColGap - watchW, by = (RowH - ButtonH) / 2f;
            float cx = PadX;
            Ui.Label(r, "Index", (i + 1).ToString(), cx, 0f, IndexW, RowH, 29, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            cx += IndexW + ColGap;
            string when = string.IsNullOrEmpty(g.Stage) ? g.When : $"{g.When} · {g.Stage}";
            Ui.Label(r, "When", when, cx, 0f, WhenW, RowH, 15, t.Sub, TextAnchor.MiddleLeft);
            cx += WhenW + ColGap;
            float matchW = watchX - ColGap - LineW - ColGap - cx;
            Ui.Label(r, "Match", MatchLine(g, t), cx, 0f, matchW, RowH, 24, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            cx += matchW + ColGap;
            bool tagged = !string.IsNullOrEmpty(g.Tag);
            Ui.Label(r, "Line", g.Line, cx, tagged ? 26f : 0f, LineW, tagged ? 28f : RowH, 17, t.Text, TextAnchor.MiddleLeft);
            if (tagged) Ui.Label(r, "Tag", g.Tag, cx, 56f, LineW, 26f, 14, t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);

            Kit.Primary(r, $"Watch {i}", "다시 보기", watchX, by, watchW, ButtonH, t, () => shell.PlayerRewatch(KeptGames.Open(g), Page.ReplayBox), 17);
            Kit.Secondary(r, $"Forget {i}", "지우기", forgetX, by, forgetW, ButtonH, t, () =>
            {
                KeptGames.Forget(shell.Player, g.Id);
                shell.SaveNow();
                shell.Rebuild();
            }, 17);
        }

        // "홈 115 : 129 원정 · 승" (보관해 둔 글에서 만든다. 모양이 다르면 그대로)
        public static string MatchLine(KeptGame g, Theme t)
        {
            string[] teams = (g.Match ?? "").Split(new[] { " vs " }, StringSplitOptions.None);
            string[] score = (g.Score ?? "").Split(' ');
            if (teams.Length != 2 || score.Length != 4 || score[1] != ":") return string.IsNullOrEmpty(g.Score) ? g.Match : $"{g.Match} · {g.Score}";
            string outcome = $"<color=#{PlayerUi.Hex(g.Won ? t.GoodText : t.BadText)}>{score[3]}</color>";
            return $"{teams[0]} {score[0]} : {score[2]} {teams[1]} · {outcome}";
        }

        private static void Empty(Transform parent, Theme t, int count, float x, float y, float w)
        {
            UnityEngine.UI.Image box = Ui.Rect(parent, "Empty", x, y, w, EmptyH, t.Panel2, Kit.CardRadius);
            Ui.Border(box, t.Line2, 2f);
            Ui.Label(box.transform, "Text", $"빈 칸 {count}개 · 경기 요약에서 ‘보관하기’를 누르면 여기에 담깁니다", PadX, 0f, w - PadX * 2f, EmptyH, 17, t.Sub, TextAnchor.MiddleLeft);
        }

        // 보관함이 가득 찼을 때: 지울 경기를 고른다 (디자인 ReplaySave.dc.html)
        public static void DrawFullDialog(Transform parent, PlayerCareerSession p, Theme t, Action<string> forget, Action cancel)
        {
            const float W = 880f, H = 560f, Inner = W - 64f;
            UnityEngine.UI.Image shade = Ui.Rect(parent, "KeepShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0.13f, 0.11f, 0.09f, 0.55f));
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Transform d = Ui.Card(parent, "KeepDialog", (Ui.Reference.x - W) / 2f, (Ui.Reference.y - H) / 2f, W, H, t).transform;
            Ui.Label(d, "Title", "보관함이 가득 찼습니다", 32f, 28f, Inner, 40f, 28, t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(t));
            Ui.Label(d, "Help", "이 경기를 담으려면 한 경기를 지워야 합니다. 지울 경기를 고르세요.", 32f, 74f, Inner, 24f, 16, t.Sub);
            List<KeptGame> games = p.Data.KeptGames;
            for (int i = 0; i < games.Count; i++)
            {
                KeptGame g = games[i];
                float y = 110f + i * 66f;
                var b = Ui.Button(d, $"Replace {i}", "", 32f, y, Inner, 56f, t.Panel2, t.Text, 10, () => forget(g.Id));
                Ui.Label(b.transform, "Name", $"{g.When} · {g.Match} · {g.Line}", 18f, 0f, Inner - 180f, 56f, 15, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(b.transform, "Act", "이 경기 지우기", Inner - 160f, 0f, 142f, 56f, 15, t.AccentText, TextAnchor.MiddleRight, FontStyle.Bold);
            }
            Ui.Button(d, "KeepCancel", "그만두기", W - 32f - 130f, H - 50f - 18f, 130f, 50f, t.Dark, t.SideTitle, 10, () => cancel(), fontSize: 16);
        }
    }
}
