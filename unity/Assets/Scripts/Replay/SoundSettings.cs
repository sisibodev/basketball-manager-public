using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 소리 종류 (사운드 패널에서 하나씩 켜고 끈다)
    public enum SoundKind
    {
        Dribble,
        Shot,      // 그물·림
        Whistle,   // 휘슬·버저
        Applause,  // 3점·막판 득점
        Crowd,     // 경기 내내 깔리는 관중 웅성임
        Ui,        // 버튼 클릭·선택 소리
    }

    // 소리 설정 (PlayerPrefs, 다음 경기와 다음 실행에도 그대로): 전체 켬/끔, 전체 크기, 종류별 켬/끔 (림 소리는 고정)
    public static class SoundSettings
    {
        public const string Key = "sound.on";
        public const string VolumeKey = "sound.volume";
        public const string CrowdKey = "sound.crowd";
        public const string RimKey = "sound.rim2";   // 예전 림 소리 고르기 값 (작업 89부터 읽지 않는다: Rim은 FixedRim)
        public const int DefaultVolume = 80;

        // 첫째 = 실제 림 녹음 (Freesound CC0 "Sports Basketball Hit Basket Missed", 사용자가 고름). 나머지는 예전 효과음 묶음
        public static readonly string[] RimNames = { "실제 림 (녹음)", "철제 림 (중간)", "철제 림 (묵직)", "양철 (가벼움)" };

        public static bool On
        {
            get => PlayerPrefs.GetInt(Key, 1) == 1;
            set => SetInt(Key, value ? 1 : 0);
        }

        // 전체 크기 0~100
        public static int Volume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, DefaultVolume), 0, 100);
            set => SetInt(VolumeKey, Mathf.Clamp(value, 0, 100));
        }

        // 효과음에 곱하는 크기 (0~1)
        public static float Gain => Volume / 100f;

        // 관중 웅성임 배경음 (기본 꺼짐)
        public static bool Crowd
        {
            get => IsOn(SoundKind.Crowd);
            set => Set(SoundKind.Crowd, value);
        }

        // 림에 맞는 소리는 "실제 림 (녹음)"(RimNames[0])으로 고정 (작업 89, 2026-11-22 사용자 "림 소리는 고정해줘").
        // 고르는 버튼은 없앴고, 예전에 RimKey에 다른 소리를 골라 둔 기기도 이 소리로 돌아간다 (RimKey는 더 읽지 않는다)
        public const int FixedRim = 0;

        public static int Rim => FixedRim;

        public static bool IsOn(SoundKind kind) => PlayerPrefs.GetInt(KindKey(kind), kind == SoundKind.Crowd ? 0 : 1) == 1;

        public static void Set(SoundKind kind, bool on) => SetInt(KindKey(kind), on ? 1 : 0);

        // 소리가 실제로 나는가 (전체와 그 종류가 모두 켜져 있다)
        public static bool Audible(SoundKind kind) => On && IsOn(kind);

        // 화면을 다시 그릴지 판단할 때 쓰는 요약 (크기는 끄는 동안 바뀌므로 넣지 않는다)
        public static string Summary
        {
            get
            {
                var sb = new System.Text.StringBuilder(On ? "1" : "0");
                for (int k = 0; k <= (int)SoundKind.Crowd; k++) sb.Append(IsOn((SoundKind)k) ? '1' : '0');
                return sb.Append(Rim).ToString();
            }
        }

        private static string KindKey(SoundKind kind) => kind == SoundKind.Crowd ? CrowdKey : $"sound.kind.{kind.ToString().ToLowerInvariant()}";

        private static void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}
