using System;
using Basketball.Sim.Offseasons;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴 선수 올리기 창 (시안 P69All ②): 뒤를 어둡게 덮고 가운데 흰 창 840 × 640.
    // 머리 띠(먹색 + 금색 아래 선) · 선수 요약 · 물려주는 것 알약 다섯 · 닉네임(처음엔 입력 칸, 그 뒤엔 정해 둔 닉네임 칸) · 아래 줄 [취소] [올리기 ↑].
    // 올리는 중 = 버튼 "올리는 중…"(꺼짐) + 입력 잠금, 실패 = 닉네임 아래 옅은 빨강 칸 + [다시 올리기 ↑]
    public static class RetireeUploadDialog
    {
        public const string Name = "ShareDialog", NicknameFieldName = "NicknameField", UploadName = "ShareUpload", CancelName = "ShareCancel";
        public const float W = 840f, H = 640f;
        private const float Pad = 36f, HeadH = 96f, FieldH = 64f, BtnW = 220f, BtnH = 60f;
        private static readonly Color Dim = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.62f);
        private static readonly string[] Inherits = { "이름", "포지션", "키", "주특기 3개", "전성기 스킬" };

        public sealed class View
        {
            public string PlayerName = "";
            public string GradeName = "";
            public string Summary = "";        // "슈팅 가드 · 프로 19년 · 최고 종합 99 · MVP 1회 · 우승 2회"
            public int Jersey;
            public string FixedNickname;       // 정해 둔 닉네임 (null = 처음 올린다: 입력 칸)
            public string Draft = "";          // 입력 칸 글
            public ShareUploadState State;
            public Action<string> DraftChanged;
            public Action Submit;
            public Action Cancel;
        }

        public static RectTransform Draw(Transform parent, View v)
        {
            Image dim = Ui.Rect(parent, Name, 0f, 0f, Ui.Reference.x, Ui.Reference.y, Dim);
            dim.raycastTarget = true;
            float x = (Ui.Reference.x - W) / 2f, y = (Ui.Reference.y - H) / 2f;
            Image win = Ui.Rect(dim.transform, "Window", x, y, W, H, Color.white, Kit.CardRadius);
            Kit.Drop(win, new Color(0f, 0f, 0f, 0.35f), 10f);
            Transform c = win.transform;
            Head(c);
            Summary(c, v, HeadH + 24f);
            InheritRow(c, HeadH + 140f);
            float after = Nickname(c, v, HeadH + 214f);
            if (v.State == ShareUploadState.Failed) FailBox(c, after + 6f);
            Foot(c, v);
            return (RectTransform)dim.transform;
        }

        private static void Head(Transform c)
        {
            Image head = Ui.Rect(c, "Head", 0f, 0f, W, HeadH, FixedPalette.Ink, Kit.CardRadius);
            Ui.Rect(head.transform, "HeadSquare", 0f, HeadH - Kit.CardRadius, W, Kit.CardRadius, FixedPalette.Ink);
            Ui.Rect(c, "HeadEdge", 0f, HeadH - 6f, W, 6f, FixedPalette.Gold);
            Ui.Label(head.transform, "Kicker", "은퇴한 내 선수를 다른 사람의 리그로", Pad, 14f, W - Pad * 2f, 22f, 15, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
            Ui.Label(head.transform, "Title", "은퇴 선수 올리기", Pad, 36f, W - Pad * 2f, 44f, 32, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private static void Summary(Transform c, View v, float y)
        {
            Transform box = Ui.Rect(c, "Summary", Pad, y, W - Pad * 2f, 100f, FixedPalette.Soft, 12).transform;
            Ui.Circle(box, "Jersey", 20f, 20f, 60f, FixedPalette.Ink, v.Jersey.ToString(), 26, Color.white);
            float nx = 96f, nameW = Kit.TextWidth(v.PlayerName, 26, FontStyle.Bold) + 4f;
            Ui.Label(box, "Name", v.PlayerName, nx, 14f, nameW, 36f, 26, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (v.GradeName.Length > 0) Kit.Tag(box, "Grade", v.GradeName, nx + nameW + 10f, 19f, FixedPalette.Gold, FixedPalette.OnGold, 15, 26f);
            Ui.Label(box, "Line", v.Summary, nx, 54f, W - Pad * 2f - nx - 20f, 26f, 16, FixedPalette.SubText, TextAnchor.MiddleLeft);
        }

        private static void InheritRow(Transform c, float y)
        {
            Ui.Label(c, "InheritHead", "다른 사람의 드래프트에 19세 신인으로 나올 때 물려주는 것", Pad, y, W - Pad * 2f, 22f, 15, FixedPalette.SubText, TextAnchor.MiddleLeft);
            float x = Pad;
            for (int i = 0; i < Inherits.Length; i++)
            {
                float w = Kit.TextWidth(Inherits[i], 15, FontStyle.Bold) + 28f;
                Image pill = Ui.Rect(c, $"Inherit {i}", x, y + 30f, w, 32f, FixedPalette.Soft, 16);
                Ui.Border(pill, FixedPalette.ChipLine, 1f);
                Ui.Label(pill.transform, "Text", Inherits[i], 0f, 0f, w, 32f, 15, FixedPalette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                x += w + 8f;
            }
        }

        // 닉네임 칸. 아래 안내 줄 끝 y를 돌려준다
        private static float Nickname(Transform c, View v, float y)
        {
            Ui.Label(c, "NickHead", "닉네임", Pad, y, 200f, 24f, 17, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float fy = y + 30f, fw = W - Pad * 2f;
            if (v.FixedNickname != null)
            {
                string nick = v.FixedNickname;
                Transform box = Ui.Rect(c, "NickFixed", Pad, fy, fw, FieldH, FixedPalette.Soft, 12).transform;
                float nw = Kit.TextWidth(nick, 26, FontStyle.Bold) + 4f;
                Ui.Label(box, "Nick", nick, 20f, 0f, nw, FieldH, 26, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Kit.Tag(box, "FixedTag", "정해 둔 닉네임", 20f + nw + 12f, (FieldH - 28f) / 2f, FixedPalette.Ink, Color.white, 15, 28f);
                Ui.Label(c, "NickHint", $"처음 올릴 때 정한 닉네임으로 올립니다. 다른 사람 화면에 \"<b>{nick}의 선수</b>\"로 보입니다.",
                    Pad, fy + FieldH + 8f, fw, 22f, 15, FixedPalette.SubText, TextAnchor.MiddleLeft);
                return fy + FieldH + 30f;
            }
            Field(c, v, fy, fw);
            return fy + FieldH + 52f;
        }

        private static void Field(Transform c, View v, float fy, float fw)
        {
            Image bg = Ui.Rect(c, NicknameFieldName, Pad, fy, fw, FieldH, Color.white, 12);
            Ui.Border(bg, FixedPalette.Gold, 3f);
            var field = bg.gameObject.AddComponent<InputField>();
            Text text = Ui.Label(bg.transform, "Text", "", 20f, 0f, fw - 120f, FieldH, 26, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            text.supportRichText = false;
            text.raycastTarget = true;
            Text hint = Ui.Label(bg.transform, "Placeholder", "닉네임을 적어 주세요", 20f, 0f, fw - 120f, FieldH, 22, FixedPalette.LoserScore, TextAnchor.MiddleLeft);
            Text count = Ui.Label(bg.transform, "Count", "", fw - 110f, 0f, 90f, FieldH, 18, FixedPalette.SubText, TextAnchor.MiddleRight, FontStyle.Bold);
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = SharedRetiree.MaxNicknameLength + 8;   // 넘긴 것을 보여 주고 줄이게 한다
            field.targetGraphic = bg;
            field.text = v.Draft ?? "";
            ColorBlock locked = field.colors;
            locked.disabledColor = FixedPalette.Soft;   // 올리는 동안 잠근 칸: 옅은 회색
            field.colors = locked;
            field.interactable = v.State != ShareUploadState.Uploading;
            Text help = Ui.Label(c, "NickHint", "", Pad, fy + FieldH + 8f, fw, 44f, 15, FixedPalette.SubText, TextAnchor.UpperLeft);
            Paint(v.Draft ?? "", bg, count, help);
            field.onValueChanged.AddListener(s =>
            {
                v.DraftChanged?.Invoke(s);
                Paint(s, bg, count, help);
            });
        }

        // 글자 수 · 테두리 · 안내 줄 · 올리기 버튼을 지금 글에 맞춘다 (다시 그리면 입력 칸의 초점이 사라지니 칸만 바꾼다)
        private static void Paint(string s, Image bg, Text count, Text help)
        {
            string error = s.Length == 0 ? null : RetireeShareJson.NicknameError(s);
            bool bad = error != null;
            count.text = $"{s.Length} / {SharedRetiree.MaxNicknameLength}";
            count.color = bad ? FixedPalette.Bad : FixedPalette.SubText;
            Outline line = bg.GetComponent<Outline>();
            if (line != null) line.effectColor = bad ? FixedPalette.Bad : FixedPalette.Gold;
            string shown = s.Length == 0 ? "닉네임" : s;
            help.color = bad ? FixedPalette.Bad : FixedPalette.SubText;
            help.text = bad ? error
                : $"한글 · 영문 · 숫자 {SharedRetiree.MaxNicknameLength}자 이내. 한 번 정하면 앞으로도 이 닉네임으로 올립니다. 다른 사람 화면에 \"<b>{shown}의 선수</b>\"로 보입니다.";
            Button upload = bg.transform.parent.Find(UploadName)?.GetComponent<Button>();
            if (upload != null) PaintUpload(upload, RetireeShareJson.NicknameError(s) == null);
        }

        private static void FailBox(Transform c, float y)
        {
            Transform box = Ui.Rect(c, "ShareFailed", Pad, y, W - Pad * 2f, 64f, FixedPalette.ClockDangerFill, 10).transform;
            Ui.Label(box, "Head", "올리지 못했습니다 — 인터넷 연결을 확인하고 다시 올려 주세요.", 18f, 8f, W - Pad * 2f - 36f, 24f, 16, FixedPalette.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "Sub", "선수는 그대로 남아 있습니다. 나중에 은퇴 화면에서 다시 올릴 수 있습니다.", 18f, 34f, W - Pad * 2f - 36f, 22f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft);
        }

        private static void Foot(Transform c, View v)
        {
            float fy = H - Pad - BtnH;
            Ui.Label(c, "Note1", "닉네임은 처음 한 번만 정합니다.", Pad, fy + 6f, 380f, 22f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft);
            Ui.Label(c, "Note2", "한 선수는 한 번만 올리고, 올린 선수는 지울 수 없습니다.", Pad, fy + 30f, 380f, 22f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft);
            bool uploading = v.State == ShareUploadState.Uploading;
            string label = uploading ? "올리는 중…" : v.State == ShareUploadState.Failed ? "다시 올리기 ↑" : "올리기 ↑";
            Button up = Ui.Button(c, UploadName, label, W - Pad - BtnW, fy, BtnW, BtnH, FixedPalette.Gold, FixedPalette.OnGold, Kit.ButtonRadius, () => v.Submit?.Invoke(), fontSize: 21);
            string nick = v.FixedNickname ?? v.Draft ?? "";
            PaintUpload(up, !uploading && RetireeShareJson.NicknameError(nick) == null);
            const float cancelW = 120f;
            Button cancel = Ui.Button(c, CancelName, "취소", W - Pad - BtnW - 12f - cancelW, fy, cancelW, BtnH, Color.white, FixedPalette.Text, Kit.ButtonRadius,
                () => v.Cancel?.Invoke(), fontSize: 19, interactable: !uploading);
            Ui.Border(cancel.targetGraphic, FixedPalette.Text, 2f);
        }

        // 올리기 버튼 켜기/끄기 (꺼지면 회색)
        private static void PaintUpload(Button b, bool on)
        {
            b.interactable = on;
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;
            b.colors = colors;
            ((Image)b.targetGraphic).color = on ? FixedPalette.Gold : FixedPalette.Disabled;
            Text t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = on ? FixedPalette.OnGold : FixedPalette.OnDisabled;
        }

        // ── 올렸다 (작은 창 600 × 220, 금색 위 선). 아무 데나 누르면 닫힌다 ──

        public const string DoneName = "ShareDone";

        public static void DrawDone(Transform parent, string nickname, Action close)
        {
            Image dim = Ui.Rect(parent, DoneName, 0f, 0f, Ui.Reference.x, Ui.Reference.y, Dim);
            var button = dim.gameObject.AddComponent<Button>();
            button.targetGraphic = dim;
            button.onClick.AddListener(() => close?.Invoke());
            const float w = 600f, h = 220f;
            float x = (Ui.Reference.x - w) / 2f, y = (Ui.Reference.y - h) / 2f;
            Image win = Ui.Rect(dim.transform, "Window", x, y, w, h, Color.white, Kit.CardRadius);
            Ui.Rect(win.transform, "TopEdge", 0f, 0f, w, 6f, FixedPalette.Gold);
            Ui.Circle(win.transform, "Check", (w - 56f) / 2f, 28f, 56f, FixedPalette.Good, "✓", 30, Color.white);
            Ui.Label(win.transform, "Title", "서버에 올렸습니다", 0f, 92f, w, 42f, 30, FixedPalette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(win.transform, "Sub", $"이제 다른 사람의 드래프트에 \"{nickname}의 선수\"로 나올 수 있습니다", 20f, 144f, w - 40f, 26f, 17, FixedPalette.SubText, TextAnchor.MiddleCenter);
        }
    }
}
