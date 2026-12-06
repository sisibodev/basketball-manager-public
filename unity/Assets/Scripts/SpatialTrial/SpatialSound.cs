using System.Collections.Generic;
using Basketball.Unity.Replay;
using UnityEngine;

namespace Basketball.Unity.SpatialTrial
{
    // 시험 화면 효과음: 본 경기와 같은 소리 파일·크기·설정을 쓰고, 재생 위치가 소리 시점(PlayCue)을 지날 때 낸다.
    // 크게 건너뛴 구간(끝으로 이동·새 경기)은 조용히 넘어간다
    public sealed class SpatialSound : MonoBehaviour
    {
        private const float MaxStepFrames = 4f;      // 한 번에 이보다 많이 지나가면 건너뛴 것으로 본다
        private const float DribbleVolume = 0.7f;
        private const float CrowdVolume = 0.18f;

        private AudioSource _source, _ambient;
        private SpatialPlayback _playback;
        private float _cursor;
        private int _nextCue;
        private int _bounce;
        private int _turn;

        // 지금까지 낸 소리 수 (테스트용)
        public int Played { get; private set; }

        public void Begin(SpatialPlayback playback)
        {
            _playback = playback;
            _cursor = 0f;
            _nextCue = 0;
            _bounce = 0;
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _ambient = gameObject.AddComponent<AudioSource>();
                _ambient.playOnAwake = false;
                _ambient.loop = true;
                _ambient.clip = ReplaySound.CrowdClip;
            }
            _source.Stop();   // 지난 경기의 남은 소리가 새 경기로 넘어오지 않게 한다
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        }

        // 재생 위치가 cursor까지 왔다 (speed = 배속, playing = 시계가 가는 중)
        public void Advance(float cursor, float speed, bool playing)
        {
            if (_playback == null) return;
            bool skipped = cursor - _cursor > MaxStepFrames || cursor < _cursor;
            IReadOnlyList<PlayCue> cues = _playback.Cues;
            while (_nextCue < cues.Count && cues[_nextCue].At <= cursor)
            {
                if (!skipped) PlayCueSound(cues[_nextCue].Kind);
                _nextCue++;
            }
            int bounce = _playback.DribbleBounce(cursor);
            if (!skipped && playing && bounce != _bounce && ReplaySound.DribbleAudible(_bounce, bounce, speed) && _playback.HasBall(cursor)) Play(Next(ReplaySound.DribbleClips), DribbleVolume, SoundKind.Dribble);
            _bounce = bounce;
            _cursor = cursor;
            Ambient(playing && cursor < _playback.LastFrame);
        }

        private void PlayCueSound(PlayCueKind kind)
        {
            switch (kind)
            {
                case PlayCueKind.SwishNear: Play(Any(ReplaySound.SwishClips(true)), 0.9f, SoundKind.Shot); break;
                case PlayCueKind.SwishFar: Play(Any(ReplaySound.SwishClips(false)), 0.9f, SoundKind.Shot); break;
                case PlayCueKind.Rim: Play(Next(ReplaySound.RimClips), 0.7f, SoundKind.Shot); break;
                case PlayCueKind.FreeThrowMade: Play(Any(ReplaySound.SwishClips(false)), 0.6f, SoundKind.Shot); break;
                case PlayCueKind.FreeThrowMissed: Play(Next(ReplaySound.RimClips), 0.6f, SoundKind.Shot); break;
                case PlayCueKind.Block: Play(Next(ReplaySound.BlockClips), 1f, SoundKind.Shot); break;
                case PlayCueKind.Dunk:
                    Play(ReplaySound.DunkBodyClip, 1f, SoundKind.Shot);
                    Play(ReplaySound.SwishDunkClip, 0.9f, SoundKind.Shot);
                    Play(Next(ReplaySound.RimClips), 0.9f, SoundKind.Shot);
                    Play(ReplaySound.CheerClip, 0.9f, SoundKind.Applause);
                    break;
                case PlayCueKind.Whistle: Play(ReplaySound.WhistleClip, 0.2f, SoundKind.Whistle); break;
                case PlayCueKind.Buzzer: Play(ReplaySound.BuzzerClip, 0.25f, SoundKind.Whistle); break;
                case PlayCueKind.Cheer: Play(ReplaySound.CheerClip, 0.6f, SoundKind.Applause); break;
                case PlayCueKind.BigCheer: Play(ReplaySound.CheerClip, 0.9f, SoundKind.Applause); break;
                case PlayCueKind.Board: Play(Any(ReplaySound.BoardClips), ReplaySound.BoardVolume, SoundKind.Shot); break;   // 뱅크샷: 보드에 닿는 소리
            }
        }

        private void Ambient(bool running)
        {
            if (_ambient == null) return;
            bool on = running && SoundSettings.Audible(SoundKind.Crowd);
            _ambient.volume = CrowdVolume * SoundSettings.Gain;
            if (!_ambient.isActiveAndEnabled || on == _ambient.isPlaying) return;
            if (on) _ambient.Play();
            else _ambient.Pause();
        }

        private AudioClip Next(AudioClip[] clips) => clips == null || clips.Length == 0 ? null : clips[_turn++ % clips.Length];

        private static AudioClip Any(AudioClip[] clips) => clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        private void Play(AudioClip clip, float volume, SoundKind kind)
        {
            if (clip == null || !SoundSettings.Audible(kind)) return;
            Played++;
            if (_source != null && _source.isActiveAndEnabled) _source.PlayOneShot(clip, volume * SoundSettings.Gain);
        }
    }
}
