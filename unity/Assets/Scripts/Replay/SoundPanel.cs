using System;
using System.Collections.Generic;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Replay
{
    // 사운드 패널 (감독 모드 경기 화면 "소리" 버튼 · 감독 모드 설정·저장): 소리 켬/끔, 전체 크기, 종류별 켬/끔.
    // 림 소리는 고정이라 고르는 칸이 없다 (작업 89). 육성 모드는 옵션 창 소리 탭(Options.OptionsWindow)이 같은 설정을 쓴다.
    // 바꾸면 SoundSettings에 바로 저장하고 changed로 알려 패널을 다시 그리게 한다. 패널 밖을 누르면 close
    public static class SoundPanel
    {
        public const float W = 560f;
        public const float H = 440f;
        private const float Pad = 26f;
        private const float RowH = 40f;
        private const float PillW = 72f;
        private const float PillH = 34f;

        // 소리 종류 (이름 · 작은 설명). 옵션 창 소리 탭도 이 목록을 쓴다
        public static readonly IReadOnlyList<(SoundKind kind, string name, string note)> Kinds = new[]
        {
            (SoundKind.Dribble, "드리블", ""),
            (SoundKind.Shot, "슛", "그물 · 림"),
            (SoundKind.Whistle, "휘슬 · 버저", ""),
            (SoundKind.Applause, "박수", "3점 · 막판 득점"),
            (SoundKind.Crowd, "관중 배경음", "경기 내내 웅성임"),
            (SoundKind.Ui, "버튼 소리", "클릭 · 선택"),
        };

        // parent는 1920×1080 무대(Ui.Stage). (x, y)는 패널 왼쪽 위
        public static RectTransform Build(Transform parent, float x, float y, Theme t, Action changed, Action close)
        {
            Image blocker = Ui.Rect(parent, "SoundBlocker", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0f, 0f, 0f, 0f));
            var shield = blocker.gameObject.AddComponent<Button>();
            shield.transition = Selectable.Transition.None;
            if (close != null) shield.onClick.AddListener(() => close());

            Image card = Ui.Card(parent, "SoundPanel", x, y, W, H, t);
            Transform c = card.transform;
            Ui.Label(c, "Title", "사운드", Pad, 22f, 200f, 34f, 20, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            bool on = SoundSettings.On;
            Pill(c, "All", on ? "소리 켬" : "소리 끔", W - Pad - 110f, 22f, 110f, on, t, () =>
            {
                SoundSettings.On = !SoundSettings.On;
                changed?.Invoke();
            });

            Ui.Label(c, "VolumeTitle", "전체 크기", Pad, 72f, 100f, 34f, 15, t.Sub, TextAnchor.MiddleLeft);
            Text value = Ui.Label(c, "VolumeValue", SoundSettings.Volume.ToString(), W - Pad - 44f, 72f, 44f, 34f, 18, t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Slider(c, "Volume", Pad + 104f, 72f, W - Pad * 2f - 104f - 56f, 34f, 100, SoundSettings.Volume, t.Track, t.Accent, t.Panel, v =>
            {
                SoundSettings.Volume = Mathf.RoundToInt(v);
                value.text = SoundSettings.Volume.ToString();
            });

            Ui.Label(c, "KindsTitle", "소리 종류", Pad, 122f, 300f, 20f, 13, t.Muted);
            float ry = 146f;
            string note = ColorUtility.ToHtmlStringRGB(t.Muted);
            foreach ((SoundKind kind, string name, string hint) in Kinds)
            {
                SoundKind k = kind;
                bool kindOn = SoundSettings.IsOn(k);
                string text = hint.Length > 0 ? $"{name}  <size=13><color=#{note}>{hint}</color></size>" : name;
                Ui.Label(c, $"Kind {k}", text, Pad, ry, W - Pad * 2f - PillW, RowH, 16, t.Text, TextAnchor.MiddleLeft);
                Pill(c, $"Toggle {k}", kindOn ? "켬" : "끔", W - Pad - PillW, ry + (RowH - PillH) / 2f, PillW, kindOn && on, t, () =>
                {
                    SoundSettings.Set(k, !SoundSettings.IsOn(k));
                    changed?.Invoke();
                });
                Ui.Rect(c, "Line", Pad, ry + RowH - 1f, W - Pad * 2f, 1f, t.Line);
                ry += RowH;
            }

            Ui.Label(c, "Note", "설정은 다음 경기와 다음 실행에도 그대로", Pad, H - 38f, W - Pad * 2f, 20f, 13, t.Muted);
            return card.rectTransform;
        }

        private static void Pill(Transform parent, string name, string label, float x, float y, float w, bool on, Theme t, Action click) =>
            Ui.Button(parent, name, label, x, y, w, PillH, on ? t.Accent : t.Panel2, on ? t.OnAccent : t.Sub, Mathf.RoundToInt(PillH / 2f), () => click(), fontSize: 14);
    }
}
