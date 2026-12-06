using Basketball.Unity.Replay;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 화면 효과음: 버튼을 누르면 짧은 클릭, 항목을 고르면(탭·포지션·훈련 등) 두 음 올라가는 소리.
    // 파일 없이 코드로 만든다. 소리 설정(전체·크기·버튼 소리)을 따른다
    public static class UiSound
    {
        private const int SampleRate = 44100;
        private const float ClickSeconds = 0.035f, ClickHz = 1100f, ClickVolume = 0.32f;
        private const float SelectToneSeconds = 0.055f, SelectLowHz = 660f, SelectHighHz = 990f, SelectVolume = 0.22f;

        private static AudioSource _source;
        private static AudioClip _click, _select;
        private static bool _selecting;

        // 버튼의 동작 안에서 부른다: 이번 누름은 클릭 대신 선택 소리를 낸다
        public static void MarkSelect() => _selecting = true;

        // 버튼의 동작이 끝난 뒤에 불린다
        public static void AfterClick()
        {
            bool select = _selecting;
            _selecting = false;
            if (!Application.isPlaying || !SoundSettings.Audible(SoundKind.Ui)) return;
            if (_source == null)
            {
                var go = new GameObject("UiSound") { hideFlags = HideFlags.HideInHierarchy };
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _click = Clip("UiClick", ClickSamples());
                _select = Clip("UiSelect", SelectSamples());
            }
            _source.PlayOneShot(select ? _select : _click, SoundSettings.Gain);
        }

        private static AudioClip Clip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static float[] ClickSamples() => Tone(ClickHz, ClickSeconds, ClickVolume);

        public static float[] SelectSamples()
        {
            float[] low = Tone(SelectLowHz, SelectToneSeconds, SelectVolume), high = Tone(SelectHighHz, SelectToneSeconds * 1.4f, SelectVolume);
            var all = new float[low.Length + high.Length];
            low.CopyTo(all, 0);
            high.CopyTo(all, low.Length);
            return all;
        }

        // 빠르게 사라지는 사인파 (앞뒤로 튀는 소리가 없게 처음을 살짝 올린다)
        private static float[] Tone(float hz, float seconds, float volume)
        {
            var samples = new float[Mathf.RoundToInt(SampleRate * seconds)];
            const float AttackSeconds = 0.002f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / AttackSeconds);
                float decay = 1f - i / (float)samples.Length;
                samples[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * volume * attack * decay * decay;
            }
            return samples;
        }
    }
}
