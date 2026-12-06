using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 경기 재생 효과음: 드리블, 그물(성공), 림(실패, 네 가지 중 SoundSettings.Rim), 휘슬(파울·턴오버·작전 타임), 쿼터 버저, 박수(3점·막판 득점), 관중 웅성임(배경, 반복).
    // 소리 파일은 Resources/Audio (CC0·퍼블릭 도메인, 출처는 Audio/CREDITS.txt). 같은 소리는 여러 파일을 돌아가며 낸다.
    // 재생 중 지나간 이벤트에만 소리를 내고, 크게 건너뛴(넘기기·되감기) 구간은 조용히 넘어간다
    public sealed class ReplaySound : MonoBehaviour
    {
        private const string Folder = "Audio/";
        private const float MaxJumpDs = 30f;      // 한 프레임에 이보다 많이 지나가면 건너뛴 것으로 보고 소리를 내지 않는다
        private const int DunkRattleDelayDs = 1;
        private const float DunkRimVolume = 0.9f, DunkRattleVolume = 0.5f, DunkCheerVolume = 0.9f;
        private const int ShotFlightDs = 8;       // 슛을 쏘고 공이 림에 닿을 때까지 (0.1초)
        private const float FullDribbleSpeed = 2f; // 이 배속까지는 공이 바닥에 닿을 때마다, 더 빠르면 몇 번에 한 번만 소리를 낸다 (소리가 겹쳐 뭉개지지 않게)
        private const int ClutchDs = 1200;        // 4쿼터·연장 남은 2분
        private const int ClutchMargin = 5;
        private const float ApplauseSeconds = 3f; // 박수 파일에서 쓰는 앞부분
        private const float DunkSwishVolume = 0.9f;
        public const float BoardVolume = 0.8f;    // 뱅크샷 보드 소리
        private const float CrowdVolume = 0.18f;  // 관중 배경음 크기

        private static AudioClip[] _dribble, _blockHit, _swishNear, _swishFar;
        private static AudioClip[] _board;   // 뱅크샷 공이 백보드에 닿는 소리 (CC0 녹음 세 가지)
        private static AudioClip _swishDunk;
        private static AudioClip _dunkBody;
        private static AudioClip[][] _rims;   // SoundSettings.RimNames 순서
        private static AudioClip _whistle, _buzzer, _cheer, _crowd;

        private ReplayView _view;
        private AudioSource _source, _ambient;
        private float _lastDs = -1f;
        private int _lastIndex = -1;
        private int _lastBounce;
        private int _turn;   // 여러 파일을 돌아가며 고르는 순번
        private float _stillFor;   // 경기 시간이 멈춰 있던 실제 시간 (일시정지 판단)
        private const float StillSeconds = 0.5f;
        private readonly List<(float atDs, AudioClip clip, float volume, SoundKind kind)> _pending = new List<(float, AudioClip, float, SoundKind)>();

        public static ReplaySound Attach(ReplayView view)
        {
            ReplaySound sound = view.GetComponent<ReplaySound>();
            if (sound == null) sound = view.gameObject.AddComponent<ReplaySound>();
            sound._view = view;
            AudioSource[] sources = sound.GetComponents<AudioSource>();
            sound._source = sources.Length > 0 ? sources[0] : sound.gameObject.AddComponent<AudioSource>();
            sound._ambient = sources.Length > 1 ? sources[1] : sound.gameObject.AddComponent<AudioSource>();
            sound._source.playOnAwake = false;
            sound._ambient.playOnAwake = false;
            sound._ambient.loop = true;
            sound._ambient.volume = CrowdVolume * SoundSettings.Gain;
            if (FindAnyObjectByType<AudioListener>() == null) sound.gameObject.AddComponent<AudioListener>();
            Load();
            sound._ambient.clip = _crowd;
            return sound;
        }

        // 지금까지 낸 소리 수 (테스트용)
        public int Played { get; private set; }

        // 관중 배경음이 지금 깔리고 있는가 (재생 중이고 소리가 켜져 있을 때)
        public bool AmbientOn { get; private set; }

        // 소리 파일 읽기 (한 번만)
        private static void Load()
        {
            if (_dribble != null) return;
            _blockHit = Clips("impactSoft_heavy_000", "impactSoft_heavy_001", "impactSoft_heavy_002");
            _dribble = Clips("dribble_new_000", "dribble_new_001", "dribble_new_002", "dribble_new_003", "dribble_new_004");
            _rims = new[] { RimSet("rim_real", RealRimClips), RimSet("impactMetal_medium"), RimSet("impactMetal_heavy"), RimSet("impactTin_medium") };
            _swishNear = Clips("swish_near_000", "swish_near_001", "swish_near_002");
            _swishFar = Clips("swish_far_000", "swish_far_001", "swish_far_002");
            _board = Clips("board_000", "board_001", "board_002");
            _swishDunk = Resources.Load<AudioClip>(Folder + "swish_dunk");
            _dunkBody = Resources.Load<AudioClip>(Folder + "dunk_body");
            _whistle = Resources.Load<AudioClip>(Folder + "whistle");
            _buzzer = Resources.Load<AudioClip>(Folder + "buzzer");
            _cheer = Head(Resources.Load<AudioClip>(Folder + "applause"), ApplauseSeconds);
            _crowd = Resources.Load<AudioClip>(Folder + "crowd_loop");
        }

        public const int RealRimClips = 5;   // 실제 림 (녹음): rim_real_000~004, 다른 림 소리는 세 가지씩

        private static AudioClip[] RimSet(string prefix, int count = 3) =>
            Clips(Enumerable.Range(0, count).Select(n => $"{prefix}_{n:000}").ToArray());

        // 림 소리 미리 듣기용 (사운드 패널)
        public static AudioClip RimSample(int choice)
        {
            Load();
            AudioClip[] set = _rims[Mathf.Clamp(choice, 0, _rims.Length - 1)];
            return set.Length > 0 ? set[0] : null;
        }

        private static AudioClip[] Rim => _rims[SoundSettings.Rim];

        // 신규 시뮬 시험 화면도 같은 소리 파일을 쓴다
        public static AudioClip[] DribbleClips { get { Load(); return _dribble; } }
        public static AudioClip[] BlockClips { get { Load(); return _dribble; } }
        public static AudioClip[] RimClips { get { Load(); return Rim; } }
        public static AudioClip[] BoardClips { get { Load(); return _board; } }
        public static AudioClip[] SwishClips(bool near) { Load(); return near ? _swishNear : _swishFar; }
        public static AudioClip SwishDunkClip { get { Load(); return _swishDunk; } }
        public static AudioClip DunkBodyClip { get { Load(); return _dunkBody; } }
        public static AudioClip WhistleClip { get { Load(); return _whistle; } }
        public static AudioClip BuzzerClip { get { Load(); return _buzzer; } }
        public static AudioClip CheerClip { get { Load(); return _cheer; } }
        public static AudioClip CrowdClip { get { Load(); return _crowd; } }

        private static AudioClip[] Clips(params string[] names) =>
            names.Select(n => Resources.Load<AudioClip>(Folder + n)).Where(c => c != null).ToArray();

        // 긴 파일의 앞 seconds초만 (끝은 짧게 줄여 끊기는 소리가 나지 않게). 데이터를 읽을 수 없으면 원본 그대로
        private static AudioClip Head(AudioClip clip, float seconds)
        {
            if (clip == null || clip.length <= seconds) return clip;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int frames = Mathf.Min(clip.samples, (int)(seconds * clip.frequency));
            var data = new float[frames * clip.channels];
            if (!clip.GetData(data, 0)) return clip;
            int fade = Mathf.Min(frames, clip.frequency / 4);
            for (int f = 0; f < fade; f++)
            {
                float k = 1f - (float)f / fade;
                for (int c = 0; c < clip.channels; c++) data[(frames - fade + f) * clip.channels + c] *= k;
            }
            AudioClip head = AudioClip.Create(clip.name + "_head", frames, clip.channels, clip.frequency, false);
            head.SetData(data, 0);
            return head;
        }

        // 뷰가 시간을 진행한 뒤 지나간 이벤트의 소리를 낸다
        private void LateUpdate() => Tick();

        private void OnDisable()
        {
            if (_ambient != null) _ambient.Stop();
            AmbientOn = false;
        }

        public void Tick()
        {
            if (_view == null || _view.Timeline == null) return;
            if (_view.TraceMode)
            {
                TraceTick();
                return;
            }
            float now = _view.TimeDs;
            int index = _view.FrameIndex;
            bool jumped = _lastDs < 0f || now < _lastDs || now - _lastDs > MaxJumpDs;
            if (jumped) _pending.Clear();
            else if (index > _lastIndex) Collect(_lastIndex + 1, index);
            Flush(now, jumped);
            bool moving = !jumped && now > _lastDs;   // 화면마다 시간을 미는 방식이 달라(MyGameScreen은 직접 민다) Playing 대신 시계가 가는지로 본다
            _stillFor = moving || _view.Holding ? 0f : _stillFor + Time.unscaledDeltaTime;   // 자유투·작전 타임으로 시계만 멈춘 동안에도 관중 소리는 이어진다
            float rate = Time.unscaledDeltaTime > 0f ? (now - _lastDs) / 10f / Time.unscaledDeltaTime : 1f;   // 실제 1초에 흐르는 경기 초 = 배속
            Dribble(now, moving, rate);
            Ambient();
            _lastDs = now;
            _lastIndex = index;
        }

        // ── 좌표 재생: 소리 시점은 재생 위치(프레임 번호 + 소수)로 정해져 있다 (SpatialPlayback.Cues) ──

        private const float MaxTraceJumpFrames = 8f;   // 한 번에 이보다 많이 지나가면 건너뛴 것으로 본다
        private const float DunkRattleSeconds = 0.1f;  // 덩크: 림이 한 번 더 떨리는 소리
        private TraceDriver _traceFor;
        private int _nextCue, _lastSeeks = -1;
        private float _lastCursor = -1f, _lastPlayed;
        private readonly List<(float at, AudioClip clip, float volume, SoundKind kind)> _later = new List<(float, AudioClip, float, SoundKind)>();
        private float _clock;   // 실제 시간 (늦게 낼 소리)

        private void TraceTick()
        {
            TraceDriver trace = _view.Trace;
            IReadOnlyList<Basketball.Unity.SpatialTrial.PlayCue> cues = trace.Playback.Cues;
            float cursor = trace.Cursor;
            float dt = Time.unscaledDeltaTime;
            _clock += dt;
            bool jumped = trace != _traceFor || trace.Seeks != _lastSeeks || cursor < _lastCursor || cursor - _lastCursor > MaxTraceJumpFrames;
            if (jumped)
            {
                // 건너뛰거나 되감은 구간은 조용히: 다음에 낼 소리를 지금 자리로 맞춘다
                _traceFor = trace;
                _later.Clear();
                _nextCue = 0;
                while (_nextCue < cues.Count && cues[_nextCue].At <= cursor) _nextCue++;
            }
            else
            {
                while (_nextCue < cues.Count && cues[_nextCue].At <= cursor) PlayCue(cues[_nextCue++].Kind);
            }
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                if (_later[i].at > _clock) continue;
                Play(_later[i].clip, _later[i].volume, _later[i].kind);
                _later.RemoveAt(i);
            }
            bool moving = !jumped && trace.PlayedSeconds > _lastPlayed;   // 쿼터 끝·작전 타임 걸음도 진행으로 본다
            _stillFor = moving || _view.OuterHold ? 0f : _stillFor + dt;
            float rate = dt > 0f ? (trace.PlayedSeconds - _lastPlayed) / dt : 1f;
            int bounce = trace.DribbleBounce;
            if (moving && trace.Dribbler != 0 && bounce != _lastBounce && DribbleAudible(_lastBounce, bounce, rate)) Play(Pick(_dribble), 0.7f, SoundKind.Dribble);
            _lastBounce = bounce;
            Ambient();
            _lastCursor = cursor;
            _lastSeeks = trace.Seeks;
            _lastPlayed = trace.PlayedSeconds;
        }

        private void PlayCue(Basketball.Unity.SpatialTrial.PlayCueKind kind)
        {
            switch (kind)
            {
                case Basketball.Unity.SpatialTrial.PlayCueKind.SwishNear: Play(RandomOf(_swishNear), 0.9f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.SwishFar: Play(RandomOf(_swishFar), 0.9f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Rim: Play(Pick(Rim), 0.7f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.FreeThrowMade: Play(RandomOf(_swishFar), 0.6f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.FreeThrowMissed: Play(Pick(Rim), 0.6f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Block: Play(Pick(_blockHit), 1f, SoundKind.Shot); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Dunk:
                    Play(_dunkBody, 1f, SoundKind.Shot);
                    Play(_swishDunk, DunkSwishVolume, SoundKind.Shot);
                    Play(Pick(Rim), DunkRimVolume, SoundKind.Shot);
                    _later.Add((_clock + DunkRattleSeconds, Pick(Rim), DunkRattleVolume, SoundKind.Shot));
                    Play(_cheer, DunkCheerVolume, SoundKind.Applause);
                    break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Whistle: Play(_whistle, 0.2f, SoundKind.Whistle); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Buzzer: Play(_buzzer, 0.25f, SoundKind.Whistle); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Cheer: Play(_cheer, 0.6f, SoundKind.Applause); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.BigCheer: Play(_cheer, 0.9f, SoundKind.Applause); break;
                case Basketball.Unity.SpatialTrial.PlayCueKind.Board: Play(RandomOf(_board), BoardVolume, SoundKind.Shot); break;   // 뱅크샷: 보드에 닿고 그다음 그물
            }
        }

        // 지나간 이벤트 → 소리 (슛 소리는 공이 림에 닿을 때)
        private void Collect(int from, int to)
        {
            IReadOnlyList<ReplayFrame> frames = _view.Timeline.Frames;
            int whistleAt = -1;
            for (int i = from; i <= to && i < frames.Count; i++)
            {
                ReplayFrame f = frames[i];
                GameEvent e = f.Event;
                switch (e.Type)
                {
                    case GameEventType.Shot when !e.Made && i + 1 < frames.Count && frames[i + 1].Event.Type == GameEventType.Block:
                        Queue(e.TimeDs + ShotFlightDs / 3, Pick(_blockHit), 1f, SoundKind.Shot);   // 블록: 림 대신 손바닥에 맞는 소리
                        break;
                    case GameEventType.Shot:
                        float landDs = _view.Script.LandDs(i, Math.Min(e.TimeDs + ShotFlightDs, _view.Script.At(e.TimeDs).EndDs));   // 공이 림에 닿는 순간
                        if (e.Dunk)
                        {
                            // 덩크: 쿵·그물·울림 위에 옵션에서 고른 림 소리를 겹치고, 림이 한 번 더 떨린다
                            Queue(landDs, _dunkBody, 1f, SoundKind.Shot);
                            Queue(landDs, _swishDunk, DunkSwishVolume, SoundKind.Shot);
                            Queue(landDs, Pick(Rim), DunkRimVolume, SoundKind.Shot);
                            Queue(landDs + DunkRattleDelayDs, Pick(Rim), DunkRattleVolume, SoundKind.Shot);
                            Queue(landDs, _cheer, DunkCheerVolume, SoundKind.Applause);
                            break;
                        }
                        Queue(landDs, e.Made ? RandomOf(e.Shot == ShotKind.Rim ? _swishNear : _swishFar) : Pick(Rim), e.Made ? 0.9f : 0.7f, SoundKind.Shot);
                        bool big = e.Style == PlayStyle.BuzzerBeater || e.Style == PlayStyle.AlleyOop;   // 버저비터·앨리웁은 크게
                        if (e.Made && (big || e.Shot == ShotKind.Three || Clutch(f)))
                        {
                            Queue(landDs, _cheer, big || Clutch(f) ? 0.9f : 0.6f, SoundKind.Applause);
                        }
                        break;
                    case GameEventType.FreeThrow:
                        Queue(_view.Script.LandDs(i, e.TimeDs + ShotFlightDs), e.Made ? RandomOf(_swishFar) : Pick(Rim), 0.6f, SoundKind.Shot);   // 기록 시각이 슛과 같아도 그 자유투가 닿을 때
                        break;
                    case GameEventType.Timeout:
                        Queue(e.TimeDs, _buzzer, 0.25f, SoundKind.Whistle);   // 작전 타임은 휘슬 대신 버저
                        break;
                    case GameEventType.Foul:
                    case GameEventType.BlockedOut:
                    case GameEventType.Turnover when !StealAt(frames, i):
                        if (whistleAt == e.TimeDs) break;   // 같은 순간에는 한 번만
                        whistleAt = e.TimeDs;
                        Queue(e.TimeDs, _whistle, 0.2f, SoundKind.Whistle);
                        break;
                    case GameEventType.PeriodEnd:
                        Queue(e.TimeDs, _buzzer, 0.25f, SoundKind.Whistle);
                        break;
                }
            }
        }

        // 그물 소리: 골밑은 근거리 3개, 중거리·3점·자유투는 원거리 3개 중 무작위 (연출이라 경기 결과와 상관없다)
        private static AudioClip RandomOf(AudioClip[] clips) => clips == null || clips.Length == 0 ? null : clips[UnityEngine.Random.Range(0, clips.Length)];

        private AudioClip Pick(AudioClip[] clips) => clips == null || clips.Length == 0 ? null : clips[_turn++ % clips.Length];

        private static bool StealAt(IReadOnlyList<ReplayFrame> frames, int i)
        {
            int t = frames[i].TimeDs;
            for (int k = i; k < frames.Count && frames[k].TimeDs == t; k++) if (frames[k].Event.Type == GameEventType.Steal) return true;
            for (int k = i - 1; k >= 0 && frames[k].TimeDs == t; k--) if (frames[k].Event.Type == GameEventType.Steal) return true;
            return false;
        }

        // 4쿼터·연장 남은 2분, 5점 차 이내
        private static bool Clutch(ReplayFrame f) => f.Period >= 4 && f.ClockDs <= ClutchDs && Math.Abs(f.HomeScore - f.AwayScore) <= ClutchMargin;

        private void Queue(float atDs, AudioClip clip, float volume, SoundKind kind)
        {
            if (clip != null) _pending.Add((atDs, clip, volume, kind));
        }

        private void Flush(float now, bool jumped)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].atDs > now) continue;
                if (!jumped) Play(_pending[i].clip, _pending[i].volume, _pending[i].kind);
                _pending.RemoveAt(i);
            }
        }

        // 공을 가진 선수가 드리블하면 공이 바닥에 닿을 때마다: 화면의 공이 가장 작아지는 순간 (ReplayView의 드리블 박자에서 |sin| = 1)
        private void Dribble(float now, bool moving, float rate)
        {
            int bounce = _view.DribbleBounce;
            if (moving && _view.BallHolder != 0 && bounce != _lastBounce && DribbleAudible(_lastBounce, bounce, rate)) Play(Pick(_dribble), 0.7f, SoundKind.Dribble);
            _lastBounce = bounce;
        }

        // 배속에서도 드리블 소리를 낸다: 2배속까지는 튈 때마다, 4배속은 두 번에 한 번, 8배속은 네 번에 한 번 (실제 1초에 나는 소리 수가 2배속과 같다)
        // 빠른 배속에서는 한 번에 여러 번 튈 수 있어, 지난번과 이번 사이에 소리 낼 차례가 들었는지로 본다
        public static bool DribbleAudible(int last, int bounce, float speed)
        {
            if (speed <= FullDribbleSpeed) return true;
            int every = Mathf.CeilToInt(speed / FullDribbleSpeed - 0.01f);
            return Mathf.FloorToInt(bounce / (float)every) != Mathf.FloorToInt(last / (float)every);
        }

        public static int BounceAt(float phase) => Mathf.FloorToInt((phase + Mathf.PI / 2f) / Mathf.PI);

        // 관중 웅성임: 경기 시계가 가고 소리가 켜져 있으면 계속 깔린다 (멈추면 잠시 뒤 쉰다)
        private void Ambient()
        {
            bool on = SoundSettings.Audible(SoundKind.Crowd) && _stillFor < StillSeconds && !_view.Finished && _crowd != null;
            if (_ambient != null) _ambient.volume = CrowdVolume * SoundSettings.Gain;   // 전체 크기를 바로 따른다
            if (on == AmbientOn) return;
            AmbientOn = on;
            if (_ambient == null || !_ambient.isActiveAndEnabled) return;
            if (on) _ambient.Play();
            else _ambient.Pause();
        }

        private void Play(AudioClip clip, float volume, SoundKind kind)
        {
            if (clip == null || !SoundSettings.Audible(kind)) return;
            Played++;
            if (_source != null && _source.isActiveAndEnabled) _source.PlayOneShot(clip, volume * SoundSettings.Gain);
        }
    }
}
