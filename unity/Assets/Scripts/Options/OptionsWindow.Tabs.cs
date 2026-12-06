using Basketball.Sim.Model;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Options
{
    // 옵션 창 화면 탭(테마 · 경기 화면 글자)과 소리 탭(소리 켬/끔 · 전체 크기 · 종류별 켬/끔. 림 소리는 고정이라 고르는 칸이 없다)
    public sealed partial class OptionsWindow
    {
        private const float ThemeH = 56f, ThemeColGap = 20f, ThemeRowGap = 12f, FxH = 48f, FxGap = 12f;
        private const float KindRowH = 52f, KindPillW = 84f, KindPillH = 36f;

        private static readonly (PlayFxShow show, string label)[] FxChoices =
        {
            (PlayFxShow.All, "모두"), (PlayFxShow.MyTeam, "우리 팀"), (PlayFxShow.Me, "나만"), (PlayFxShow.Off, "끄기"),
        };

        // ── 화면 ──

        private void ViewTab(Transform body, Theme t, float w, TeamIdentity team)
        {
            Heading(body, "ThemeTitle", "테마", 0f, t);
            float tw = (w - ThemeColGap) / 2f, ty = 52f;
            int count = ThemeCatalog.All.Count;
            for (int i = 0; i < count; i++) ThemeButton(body, ThemeCatalog.All[i], i % 2 * (tw + ThemeColGap), ty + i / 2 * (ThemeH + ThemeRowGap), tw, t, team);
            float y = ty + (count + 1) / 2 * (ThemeH + ThemeRowGap) - ThemeRowGap + 44f;

            float hw = Heading(body, "FxTitle", "경기 화면 글자", y, t);
            Ui.Label(body, "FxHint", "슛 · 블록 같은 플레이 글자를 누구에게 띄울지", hw + 14f, y, w - hw - 14f, 40f, 15, t.Sub, TextAnchor.MiddleLeft);
            float bw = (w - FxGap * (FxChoices.Length - 1)) / FxChoices.Length, by = y + 50f;
            PlayFxShow now = PlayFxSettings.Show;
            for (int i = 0; i < FxChoices.Length; i++)
            {
                PlayFxShow show = FxChoices[i].show;
                float x = i * (bw + FxGap);
                string name = $"PlayFx {show}";
                if (show == now) Kit.Primary(body, name, FxChoices[i].label, x, by, bw, FxH, t, () => PickFx(show), 17);
                else Ui.Button(body, name, FxChoices[i].label, x, by, bw, FxH, t.Panel2, t.Text, Kit.ButtonRadius, () => PickFx(show), t.Line2, 17);
            }
            Ui.Label(body, "FxNote", "경기 화면 아래 [글자: 모두] 버튼과 같은 설정입니다. 그 버튼은 그대로 둡니다.", 0f, by + FxH + 14f, w, 24f, 15, t.Sub);
        }

        private void PickTheme(string name)
        {
            ThemeSettings.Set(name);
            _redraw();
        }

        private void PickFx(PlayFxShow show)
        {
            PlayFxSettings.Show = show;
            _redraw();
        }

        // 테마 한 칸: 그 테마의 바탕 · 강조색 동그라미 + 이름. 고른 것은 강조색 (저장 화면에 있던 버튼과 같은 모양)
        private void ThemeButton(Transform c, Theme theme, float x, float y, float w, Theme t, TeamIdentity team)
        {
            string name = theme.Name;
            bool on = ThemeSettings.Selected == name;
            Theme look = name == ThemeCatalog.Default ? ThemeSettings.Resolve(name, true, team) : theme;   // 팀 색은 지금 팀 색으로
            Button b = on ? Kit.Primary(c, $"Theme {name}", "", x, y, w, ThemeH, t, () => PickTheme(name), 18)
                : Ui.Button(c, $"Theme {name}", "", x, y, w, ThemeH, t.Panel2, t.Text, Kit.ButtonRadius, () => PickTheme(name), t.Line2, 18);
            Image dot = Ui.Circle(b.transform, "Swatch", 16f, (ThemeH - 30f) / 2f, 30f, look.Bg, "", 1);
            Ui.Border(dot, look.Accent, 3f);
            Ui.Label(b.transform, "Label", name, 60f, 0f, w - 72f, ThemeH, 18, on ? t.OnAccent : t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // ── 소리 ──

        private void SoundTab(Transform body, Theme t, float w)
        {
            Heading(body, "SoundTitle", "소리", 0f, t);
            bool on = SoundSettings.On;
            Pill(body, "SoundAll", on ? "소리 켬" : "소리 끔", w - 130f, 0f, 130f, 40f, on, t, () =>
            {
                SoundSettings.On = !SoundSettings.On;
                _redraw();
            });

            Ui.Label(body, "VolumeTitle", "전체 크기", 0f, 64f, 110f, 40f, 17, t.Sub, TextAnchor.MiddleLeft);
            Text value = Ui.Label(body, "VolumeValue", SoundSettings.Volume.ToString(), w - 56f, 64f, 56f, 40f, 20, t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Slider(body, "Volume", 120f, 64f, w - 120f - 72f, 40f, 100, SoundSettings.Volume, t.Track, t.Accent, t.Panel, v =>
            {
                SoundSettings.Volume = Mathf.RoundToInt(v);
                value.text = SoundSettings.Volume.ToString();
            });

            Ui.Label(body, "KindsTitle", "소리 종류", 0f, 124f, 300f, 22f, 15, t.Muted);
            float ry = 152f;
            string note = ColorUtility.ToHtmlStringRGB(t.Muted);
            foreach ((SoundKind kind, string name, string hint) in SoundPanel.Kinds)
            {
                SoundKind k = kind;
                bool kindOn = SoundSettings.IsOn(k);
                string text = hint.Length > 0 ? $"{name}  <size=14><color=#{note}>{hint}</color></size>" : name;
                Ui.Label(body, $"Kind {k}", text, 0f, ry, w - KindPillW - 16f, KindRowH, 18, t.Text, TextAnchor.MiddleLeft);
                Pill(body, $"Toggle {k}", kindOn ? "켬" : "끔", w - KindPillW, ry + (KindRowH - KindPillH) / 2f, KindPillW, KindPillH, kindOn && on, t, () =>
                {
                    SoundSettings.Set(k, !SoundSettings.IsOn(k));
                    _redraw();
                });
                Ui.Rect(body, "Line", 0f, ry + KindRowH - 1f, w, 1f, t.Line);
                ry += KindRowH;
            }
        }
    }
}
