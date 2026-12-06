using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 등번호 겹침 (확정 시안 D04-19): 원하는 번호를 동료가 쓰고 있으면 알려 주고 빈 번호를 고르게 한다.
    // 실제 NBA처럼 먼저 있던 선수가 번호를 지킨다. 드래프트 결과와 이적 뒤 내 선수 홈에서 띄운다
    public static class JerseyPicker
    {
        private const float W = 1240f, H = 800f, SideW = 440f;
        private const int Columns = 10;

        // chosen = 지금 고른 번호 (-1 = 아직), pick = 칸을 눌렀을 때, confirm = 확인 버튼 (chosen이 있을 때만). confirmText의 {n}은 고른 번호
        // 확정 시안 D04-19: 왼쪽 짙은 칸(입단 팀 · 겹친 번호 · 먼저 있던 선수 · 규칙 · 범례), 오른쪽 추천 · 0~99 칸 · 확인
        public static void Draw(Transform parent, PlayerCareerSession p, Theme t, int chosen, Action<int> pick, Action confirm, string confirmText)
        {
            Image shade = Ui.Rect(parent, "JerseyShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0.13f, 0.11f, 0.09f, 0.62f));
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            float x = (Ui.Reference.x - W) / 2f, y = (Ui.Reference.y - H) / 2f;
            Image card = Ui.Card(parent, "JerseyDialog", x, y, W, H, t);
            Side(card.transform, p, t);
            Grid(card.transform, p, t, chosen, pick, confirm, confirmText);
        }

        private static void Side(Transform d, PlayerCareerSession p, Theme t)
        {
            Team team = p.Team;
            Transform s = Ui.Rect(d, "Side", 0f, 0f, SideW, H, t.Dark, Kit.CardRadius).transform;
            Ui.Rect(s, "SideSquare", SideW - Kit.CardRadius, 0f, Kit.CardRadius, H, t.Dark);
            const float pad = 34f;
            float w = SideW - pad * 2f;
            if (team != null) Kit.Mark(s, "TeamMark", team.Identity, pad, 36f, 40f);
            Ui.Label(s, "Team", $"{team?.Identity.KoreanName} 입단", pad + (team != null ? 50f : 0f), 36f, w - 50f, 40f, 16, t.SideText, TextAnchor.MiddleLeft);
            string number = $"<size=56><color=#{PlayerUi.Hex(t.Me)}>{p.Jersey}</color></size>";
            Ui.Label(s, "Title", $"등번호 {number}번은\n이미 주인이 있습니다", pad, 92f, w, 130f, 38, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);

            Player owner = Owner(p);
            Transform o = Ui.Rect(s, "Owner", pad, 240f, w, 100f, t.DarkCell, 14).transform;
            Ui.Circle(o, "Number", 18f, 16f, 68f, Color.white, p.Jersey.ToString(), 38, t.Dark);
            Ui.Label(o, "Name", owner?.KoreanName ?? "동료", 102f, 20f, w - 118f, 32f, 24, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(o, "Line", owner == null ? "" : $"{owner.Primary} · {owner.Age}세 · 먼저 있던 선수", 102f, 56f, w - 118f, 22f, 15, t.SideText);

            Ui.Label(s, "Rule", "NBA에서는 한 팀에서 같은 번호를 둘이 달 수 없습니다. 먼저 있던 선수가 번호를 지키고, 새로 온 선수가 빈 번호를 고릅니다.",
                pad, 364f, w, 110f, 16, t.SideText);
            Legend(s, 0, "동료가 쓰는 번호", t.Line, null, t.SideText);
            Legend(s, 1, "추천 (원래 번호와 비슷한 빈 번호)", t.Panel, t.Accent, t.SideText);
        }

        private static void Legend(Transform s, int row, string label, Color fill, Color? border, Color text)
        {
            float y = H - 100f + row * 36f;
            Image swatch = Ui.Rect(s, $"Legend {row}", 34f, y, 22f, 22f, fill, 5);
            if (border.HasValue) Ui.Border(swatch, border.Value, 3f);
            Ui.Label(s, $"LegendText {row}", label, 66f, y - 2f, SideW - 100f, 26f, 15, text, TextAnchor.MiddleLeft);
        }

        private static void Grid(Transform d, PlayerCareerSession p, Theme t, int chosen, Action<int> pick, Action confirm, string confirmText)
        {
            float x0 = SideW + 34f, inner = W - SideW - 68f;
            Ui.Label(d, "Head", "새 등번호 고르기", x0, 32f, 320f, 34f, 26, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(d, "HeadHelp", "이적할 때도 같은 방식으로 다시 고릅니다", x0 + 260f, 32f, inner - 260f, 34f, 15, t.Sub, TextAnchor.MiddleRight);

            HashSet<int> taken = p.TakenNumbers();
            IReadOnlyList<int> suggested = p.SuggestedNumbers();
            Ui.Label(d, "SuggestHead", "추천", x0, 84f, 50f, 52f, 16, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < suggested.Count; i++)
            {
                int n = suggested[i];
                bool on = n == chosen;
                Button b = Ui.Button(d, $"Suggest {n}", n.ToString(), x0 + 54f + i * 94f, 84f, 84f, 52f, on ? t.Accent : t.MeRow, on ? t.OnAccent : t.AccentText, 26,
                    () => pick(n), on ? (Color?)null : t.Me, 30);
                b.GetComponentInChildren<Text>().font = Ui.Num;
            }

            const float gap = 6f, cellH = 46f, gy = 156f;
            float cw = (inner - (Columns - 1) * gap) / Columns;
            for (int n = 0; n < PlayerCareerSession.JerseyCount; n++)
            {
                int number = n;
                bool isTaken = taken.Contains(n), on = n == chosen, rec = suggested.Contains(n);
                float cx = x0 + n % Columns * (cw + gap), cy = gy + n / Columns * (cellH + gap);
                Color fill = on ? t.Accent : isTaken ? t.Line : t.Panel;
                Color label = on ? t.OnAccent : isTaken ? t.Dim : rec ? t.AccentText : t.Text;
                Button b = Ui.Button(d, $"Number {n}", n.ToString(), cx, cy, cw, cellH, fill, label, 9, isTaken ? null : (UnityEngine.Events.UnityAction)(() => pick(number)),
                    on || isTaken ? (Color?)null : rec ? t.Accent : t.Line2, 24);
                b.GetComponentInChildren<Text>().font = Ui.Num;
                if (rec && !on) Ui.Border(b.targetGraphic, t.Accent, 3f);
            }

            float by = gy + 10 * (cellH + gap) + 14f;
            string status = chosen < 0 ? "빈 번호를 하나 고르세요 · 흐린 칸은 동료가 쓰는 번호입니다" : $"{chosen}번은 비어 있습니다";
            Ui.Label(d, "Status", status, x0, by, inner - 280f, 60f, 16, t.Sub, TextAnchor.MiddleLeft);
            Kit.Primary(d, "ConfirmJersey", confirmText.Replace("{n}", chosen < 0 ? "?" : chosen.ToString()), x0 + inner - 260f, by, 260f, 60f, t,
                chosen < 0 ? null : (UnityEngine.Events.UnityAction)(() => confirm()), 20, interactable: chosen >= 0);
        }

        // 원래 번호를 쓰는 동료
        private static Player Owner(PlayerCareerSession p)
        {
            Team team = p.Team;
            if (team == null) return null;
            Dictionary<int, int> numbers = JerseyNumbers.Assign(team.Roster.Where(x => x.Id != p.MyId));
            foreach (KeyValuePair<int, int> kv in numbers)
            {
                if (kv.Value == p.Jersey) return team.Roster.FirstOrDefault(x => x.Id == kv.Key);
            }
            return null;
        }
    }
}
