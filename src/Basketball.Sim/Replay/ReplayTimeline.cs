using System;
using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.Replay
{
    // 이벤트 하나가 일어난 직후의 경기 상태 (재생용). 좌표는 뷰가 정한다
    public sealed class ReplayFrame
    {
        private readonly int[][] _court;

        internal ReplayFrame(GameEvent e, int clockDs, int homeScore, int awayScore, int[] homeCourt, int[] awayCourt,
            int ballSide, int ballHolderId, CourtZone ballZone, string? text)
        {
            Event = e;
            ClockDs = clockDs;
            HomeScore = homeScore;
            AwayScore = awayScore;
            _court = new[] { homeCourt, awayCourt };
            BallSide = ballSide;
            BallHolderId = ballHolderId;
            BallZone = ballZone;
            Text = text;
        }

        public GameEvent Event { get; }
        public int TimeDs => Event.TimeDs;
        public int Period => Event.Period;
        public int ClockDs { get; }             // 이 쿼터 남은 시간 (0.1초)
        public int HomeScore { get; }
        public int AwayScore { get; }
        public int BallSide { get; }            // 공격권 팀 (0 홈, 1 원정, -1 없음)
        public int BallHolderId { get; }        // 공을 가진 선수 (0 = 없음: 슛이 떠 있거나 데드볼)
        public CourtZone BallZone { get; }
        public string? Text { get; }            // 중계 문구 (패스처럼 자잘한 이벤트는 null)

        // 코트 위 5명 (슬롯 0~4 = PG~C 자리, 교체 선수는 나간 선수의 슬롯을 이어받는다)
        public IReadOnlyList<int> OnCourt(int side) => _court[side];
    }

    // 경기 결과의 이벤트 로그를 재생용 프레임 목록으로 바꾼다. 뷰는 시간 t의 프레임을 찾아 그리고 사이를 보간한다
    public sealed class ReplayTimeline
    {
        private readonly List<ReplayFrame> _frames = new List<ReplayFrame>();
        private readonly Dictionary<int, Player> _players = new Dictionary<int, Player>();
        private readonly Dictionary<int, int> _sideOf = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _periodStartDs = new Dictionary<int, int>();

        private ReplayTimeline(GameResult result)
        {
            Result = result;
            LengthDs = result.GameLengthDs;
        }

        public GameResult Result { get; }
        public int LengthDs { get; }
        public IReadOnlyList<ReplayFrame> Frames => _frames;
        public int Periods => Result.Periods;

        public static ReplayTimeline Build(GameResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var t = new ReplayTimeline(result);
            t.Run();
            return t;
        }

        public Player PlayerOf(int playerId) => _players[playerId];

        public int SideOf(int playerId) => _sideOf[playerId];

        // 시간 t(경기 시작부터 0.1초)까지 일어난 마지막 프레임. 첫 이벤트 전이면 0
        public int IndexAt(int timeDs)
        {
            int lo = 0, hi = _frames.Count - 1, found = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_frames[mid].TimeDs <= timeDs)
                {
                    found = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            return found;
        }

        // 쿼터(연장 포함) 시작 시각. 없는 쿼터면 경기 끝
        public int PeriodStartDs(int period) => _periodStartDs.TryGetValue(period, out int t) ? t : LengthDs;

        // "Q3", "OT1"
        public static string PeriodLabel(int period) =>
            period <= SimTuning.RegulationPeriods ? $"{period}쿼터" : $"연장{period - SimTuning.RegulationPeriods}";

        private void Run()
        {
            var court = new[] { Starters(Result.Home, GameResult.HomeSide), Starters(Result.Away, GameResult.AwaySide) };
            int[] score = new int[2];
            int ballSide = -1, holder = 0;
            CourtZone zone = CourtZone.None;
            int periodStart = 0;

            for (int i = 0; i < Result.Events.Count; i++)
            {
                GameEvent e = Result.Events[i];
                switch (e.Type)
                {
                    case GameEventType.PeriodStart:
                        periodStart = e.TimeDs;
                        _periodStartDs[e.Period] = e.TimeDs;
                        holder = 0;
                        zone = CourtZone.Backcourt;
                        break;
                    case GameEventType.Substitution:
                        int slot = Array.IndexOf(court[e.Team], e.OtherId);
                        if (slot >= 0) court[e.Team][slot] = e.PlayerId;
                        break;
                    case GameEventType.Pass:
                        (ballSide, holder, zone) = (e.Team, e.OtherId, e.ZoneTo);
                        break;
                    case GameEventType.Shot:
                        score[e.Team] += e.Made ? (e.Shot == ShotKind.Three ? 3 : 2) : 0;
                        (ballSide, holder, zone) = (e.Team, 0, e.Zone);
                        break;
                    case GameEventType.FreeThrow:
                        score[e.Team] += e.Made ? 1 : 0;
                        (ballSide, holder, zone) = (e.Team, e.PlayerId, CourtZone.Paint);
                        break;
                    case GameEventType.Rebound:
                    case GameEventType.Steal:
                        (ballSide, holder, zone) = (e.Team, e.PlayerId, e.Zone == CourtZone.None ? CourtZone.Paint : e.Zone);
                        break;
                    case GameEventType.Turnover:
                        (ballSide, holder, zone) = (1 - e.Team, 0, CourtZone.Backcourt);
                        break;
                    case GameEventType.Block:
                        holder = 0;
                        break;
                    case GameEventType.Foul when CountsAsTeamFoul(e):
                        _teamFouls[e.Team]++;
                        break;
                }
                if (e.Type == GameEventType.PeriodStart) _teamFouls[0] = _teamFouls[1] = 0;

                int clock = SimTuning.PeriodLengthDs(e.Period) - (e.TimeDs - periodStart);
                _frames.Add(new ReplayFrame(e, Math.Max(0, clock), score[0], score[1], (int[])court[0].Clone(), (int[])court[1].Clone(),
                    ballSide, holder, zone, TextAt(i)));
            }
        }

        // 들어간 슛 바로 뒤의 그 슈터에 대한 슈팅 파울: 앤드원 (자유투 1개)
        private bool IsAndOne(int shotIndex) => ShootingFoulFollows(shotIndex, made: true);

        // 슈팅 파울을 당한 실패 슛: 야투 시도에 세지 않는다 (시뮬 박스 스코어와 같다. SpatialPlays.Shoot·PossessionResolver)
        public bool IsFouledMiss(int shotIndex) => ShootingFoulFollows(shotIndex, made: false);

        // 슈터의 야투 시도에 세는 슛인가: 파울당한 실패 슛과 규칙 판 33 팀 헤이브(빗나간 장거리 버저 헤이브)는 빠진다 (시뮬 박스 스코어와 같다)
        public bool CountsForShooter(int shotIndex) =>
            shotIndex >= 0 && shotIndex < Result.Events.Count && Result.Events[shotIndex].Type == GameEventType.Shot
            && !Result.Events[shotIndex].TeamShot && !IsFouledMiss(shotIndex);

        // 슛 바로 다음 이벤트가 같은 순간 그 슈터에 대한 슈팅 파울(Offensive 표시)인가. 시뮬은 슛을 남기고 곧바로 파울을 남긴다
        private bool ShootingFoulFollows(int shotIndex, bool made)
        {
            if (shotIndex < 0 || shotIndex + 1 >= Result.Events.Count) return false;
            GameEvent shot = Result.Events[shotIndex], foul = Result.Events[shotIndex + 1];
            return shot.Type == GameEventType.Shot && shot.Made == made && foul.Type == GameEventType.Foul && foul.Offensive
                && foul.TimeDs == shot.TimeDs && foul.OtherId == shot.PlayerId;
        }

        // 개인 파울 (박스 스코어 PF·6개 퇴장에 세는 것): 테크니컬과 수비 3초(팀 테크니컬)만 빼고 모든 파울 (시뮬과 같다)
        public static bool IsPersonalFoul(GameEvent e) =>
            e.Type == GameEventType.Foul && e.Style != PlayStyle.Technical && e.Style != PlayStyle.DefensiveThreeSeconds;

        // 슛 중계: "스텝백 점프슛 성공", "페이더어웨이 3점슛 실패", "앨리웁 덩크 성공", "풋백슛 성공", "레이업 성공", "골밑슛 실패" 등
        private string ShotText(GameEvent e, int i)
        {
            // 골밑 슛은 마무리 종류로 (레이업·골밑슛·풋백슛·덩크·풋백 덩크): 재생 화면의 연출과 같은 기준이다 (RimFinishes)
            string kind = e.Shot == ShotKind.Rim
                ? RimFinishes.Name(i >= 0 ? RimFinishes.Of(Result.Events, i) : RimFinishes.OfStyle(e), e.Dunk)
                : e.Dunk ? "덩크" : e.Shot == ShotKind.Three ? "3점슛" : RimFinishes.PaintName(e) ?? "점프슛";
            string result = e.Made ? "성공" : "실패";
            string who = Name(e.PlayerId);
            switch (e.Style)
            {
                case PlayStyle.OneManBreak: return $"{who} 원맨 속공 {kind} {result}";
                case PlayStyle.AlleyOop: return $"{who} 앨리웁 {kind} {result}";
                case PlayStyle.BuzzerBeater: return e.Made ? $"{who} 버저비터! {kind} 성공" : $"{who} 버저와 함께 {kind} 실패";
                case PlayStyle.StepBack: return $"{who} 스텝백 {kind} {result}";
                case PlayStyle.SideStep: return $"{who} 사이드스텝 {kind} {result}";
                case PlayStyle.EuroStep: return $"{who} 유로스텝 {kind} {result}";
                case PlayStyle.DropStep: return $"{who} 드롭스텝 {kind} {result}";
                case PlayStyle.Turnaround: return $"{who} 턴어라운드 점프슛 {result}";
                case PlayStyle.Fadeaway: return $"{who} 페이더어웨이 {kind} {result}";
                case PlayStyle.DeepThree: return $"{who} 딥 쓰리 {result}";
            }
            return $"{who} {kind} {result}";
        }

        // 성공 슛을 도운 선수 (없으면 0). 규칙 판 32 경기는 슛 이벤트의 OtherId (NBA식 판정), 옛 경기는 같은 팀이 슛한 선수에게 준 바로 앞 패스가 2초 안이면 어시스트다.
        // 박스 스코어와 같은 기준이다 (두 엔진 모두 패스 이벤트 뒤에 슛이 온다. 좌표 엔진은 그 사이 자유투 없는 파울·교체로 끊겼다 이어져도 센다)
        public int AssisterOf(int i)
        {
            GameEvent shot = Result.Events[i];
            if (shot.Type != GameEventType.Shot || !shot.Made) return 0;
            // 규칙 판 32: 시뮬이 슛 이벤트에 어시스트한 선수를 남긴다 (-1 = 어시스트 없음). 재생은 드리블 동작을 못 보니 그대로 쓴다
            if (shot.OtherId > 0) return shot.OtherId;
            if (shot.OtherId < 0) return 0;
            for (int k = i - 1; k >= 0; k--)
            {
                GameEvent e = Result.Events[k];
                if (shot.TimeDs - e.TimeDs > AssistWindowDs) return 0;
                if (e.Type == GameEventType.Substitution || e.Type == GameEventType.Foul || e.Type == GameEventType.Timeout || e.Type == GameEventType.TacticCard) continue;
                if (e.Type != GameEventType.Pass) return 0;
                return e.Team == shot.Team && e.OtherId == shot.PlayerId ? e.PlayerId : 0;
            }
            return 0;
        }

        private const int AssistWindowDs = SpatialSim.SpatialTuning.AssistWindowDs;

        private string? TextAt(int i)
        {
            GameEvent e = Result.Events[i];
            if (e.Type == GameEventType.Shot)
            {
                int by = AssisterOf(i);
                string text = by != 0 ? $"{ShotText(e, i)} ({Name(by)} 어시스트)" : ShotText(e, i);
                return IsAndOne(i) ? $"{text} · 앤드원" : text;
            }
            if (e.Type == GameEventType.Foul && IsAndOne(i - 1)) return $"{Name(e.PlayerId)} 슈팅 파울 ({Name(e.OtherId)} 앤드원 자유투)";
            if (e.Type == GameEventType.Pass && IsAlleyOopPass(i)) return $"{Name(e.PlayerId)}, 림 위로 높이 띄운다! {Name(e.OtherId)}에게 앨리웁 패스";
            if (e.Type == GameEventType.Pass && e.Style == PlayStyle.Handoff) return $"{Name(e.PlayerId)}, {Name(e.OtherId)}에게 핸드오프";   // 판 36
            return Describe(e);
        }

        // 이 패스를 받은 선수가 바로 앨리웁으로 마무리했나 (그 슛의 어시스트가 이 패스일 때)
        private bool IsAlleyOopPass(int i)
        {
            for (int k = i + 1; k < Result.Events.Count; k++)
            {
                GameEvent next = Result.Events[k];
                if (next.Type == GameEventType.Shot) return next.Style == PlayStyle.AlleyOop && AssisterOf(k) == Result.Events[i].PlayerId;
                if (next.Type == GameEventType.Pass || next.TimeDs - Result.Events[i].TimeDs > AssistWindowDs) return false;
            }
            return false;
        }

        private int[] Starters(TeamBox box, int side)
        {
            var starters = new List<Player>();
            foreach (PlayerLine line in box.Lines)
            {
                _players[line.Player.Id] = line.Player;
                _sideOf[line.Player.Id] = side;
                if (line.Started) starters.Add(line.Player);
            }
            // 시뮬이 세운 슬롯 순서 그대로 (감독이 C를 PG 자리에 세웠으면 PG 자리에 그린다)
            if (box.StartingSlots.Count == starters.Count)
            {
                var slots = new int[box.StartingSlots.Count];
                for (int i = 0; i < slots.Length; i++) slots[i] = box.StartingSlots[i];
                return slots;
            }
            starters.Sort((a, b) => a.Primary != b.Primary ? a.Primary.CompareTo(b.Primary) : a.Id.CompareTo(b.Id));
            var ids = new int[starters.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = starters[i].Id;
            return ids;
        }

        // 쿼터마다 새로 세는 팀 파울 (Run이 Describe 전에 센다)
        private readonly int[] _teamFouls = new int[2];

        // 일반 파울에 붙이는 이름 (시뮬은 종류를 나누지 않아, 순간과 선수로 하나를 고정해 고른다)
        private static readonly string[] CommonFoulNames = { "핸드체킹", "홀딩", "리칭인", "푸싱" };

        private static string CommonFoulKind(GameEvent e) => CommonFoulNames[(e.TimeDs + e.PlayerId) % CommonFoulNames.Length];

        // 시뮬에는 공을 쥔 선수가 없어 연출에서 정한다. 홀딩·푸싱의 절반은 공 없는 곳에서 난 파울로 보여 준다 (결과와 상관없다)
        private const int OffBallHoldingPct = 50;

        public static bool IsOffBallFoul(GameEvent e)
        {
            if (e.Type != GameEventType.Foul || e.Offensive || e.Style != PlayStyle.None || e.OtherId == 0) return false;
            string kind = CommonFoulKind(e);
            return (kind == "홀딩" || kind == "푸싱") && (e.TimeDs + e.OtherId) % 100 < OffBallHoldingPct;
        }

        private static string CommonFoulLabel(GameEvent e) => IsOffBallFoul(e) ? "공 없는 곳 파울" : "수비 파울";

        // 파울 이름 (장면 이름 등 짧은 자리용): "수비 파울 · 홀딩", "슈팅 파울", "공격자 파울 · 차징", "테크니컬 파울", "플래그런트 파울"
        public static string FoulName(GameEvent e) =>
            e.Style == PlayStyle.Charge ? "공격자 파울 · 차징"
            : e.Style == PlayStyle.Technical ? "테크니컬 파울"
            : e.Style == PlayStyle.DefensiveThreeSeconds ? "수비 3초 · 테크니컬"
            : e.Style == PlayStyle.Flagrant ? "플래그런트 파울"
            : e.Offensive ? "슈팅 파울"
            : $"{CommonFoulLabel(e)} · {CommonFoulKind(e)}";

        // 공격자 파울·테크니컬·수비 3초는 팀 파울에 안 센다 (시뮬과 같다)
        public static bool CountsAsTeamFoul(GameEvent e) =>
            e.Style != PlayStyle.Charge && e.Style != PlayStyle.Technical && e.Style != PlayStyle.DefensiveThreeSeconds;

        // 슈팅 파울: "A 슈팅 파울 (B 자유투)" / 일반 파울: "A 수비 파울 · 홀딩 (팀 파울 3)", 보너스면 "· 자유투"
        // 공격자 파울·테크니컬·플래그런트는 그 이름으로
        private string FoulText(GameEvent e)
        {
            switch (e.Style)
            {
                case PlayStyle.Charge: return $"{Name(e.PlayerId)} 공격자 파울 (차징 · {Name(e.OtherId)} 유도)";
                case PlayStyle.Technical: return $"{Name(e.PlayerId)} 테크니컬 파울 ({Name(e.OtherId)} 자유투 1개)";
                case PlayStyle.DefensiveThreeSeconds: return $"{Name(e.PlayerId)} 수비 3초 ({Name(e.OtherId)} 자유투 1개 · 공격권 유지)";
                case PlayStyle.Flagrant: return $"{Name(e.PlayerId)} 플래그런트 파울 ({Name(e.OtherId)} 자유투 2개 · 공격권 유지)";
            }
            if (e.Offensive) return $"{Name(e.PlayerId)} 슈팅 파울 ({Name(e.OtherId)} 자유투)";
            string kind = CommonFoulKind(e);
            int fouls = e.Team >= 0 && e.Team < 2 ? _teamFouls[e.Team] : 0;
            int bonusAt = e.Period > SimTuning.RegulationPeriods ? SimTuning.OvertimeBonusFoulCount : SimTuning.BonusFoulCount;
            string bonus = fouls >= bonusAt ? " · 자유투" : "";
            return $"{Name(e.PlayerId)} {CommonFoulLabel(e)} · {kind} → {Name(e.OtherId)} (팀 파울 {fouls}{bonus})";
        }

        private string Name(int id) => id != 0 && _players.TryGetValue(id, out Player? p) ? p.KoreanName : "?";

        // 한글 중계 문구. 선수 이름 뒤 조사가 이름마다 달라지지 않게 "이름 + 명사" 꼴로 쓴다
        private string? Describe(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.PeriodStart:
                    return $"{PeriodLabel(e.Period)} 시작";
                case GameEventType.PeriodEnd:
                    return $"{PeriodLabel(e.Period)} 종료";
                case GameEventType.Shot:
                    return ShotText(e, -1);
                case GameEventType.FreeThrow:
                    return $"{Name(e.PlayerId)} 자유투 {(e.Made ? "성공" : "실패")}";
                case GameEventType.Block:
                    // 위치 기반 시뮬: 뒤에서 따라와 쳐낸 체이스다운 블록, 공이 라인 밖으로 나간 블록
                    if (e.Style == PlayStyle.ChaseBlock) return $"{Name(e.PlayerId)} 체이스다운 블록 ({Name(e.OtherId)}의 슛)";
                    if (e.Style == PlayStyle.BlockedOut) return $"{Name(e.PlayerId)} 블록 ({Name(e.OtherId)}의 슛) · 공이 라인 밖으로";
                    return $"{Name(e.PlayerId)} 블록 ({Name(e.OtherId)}의 슛)";
                case GameEventType.Rebound:
                    return $"{Name(e.PlayerId)} {(e.Offensive ? "공격" : "수비")} 리바운드";
                case GameEventType.Steal:
                    return $"{Name(e.PlayerId)} 스틸 ({Name(e.OtherId)}의 공)";
                case GameEventType.Turnover:
                    return $"{Name(e.PlayerId)} 턴오버";
                case GameEventType.BlockedOut:
                    return "블록된 공이 라인 밖으로 · 공격권 유지";
                case GameEventType.Foul:
                    return FoulText(e);
                case GameEventType.Substitution:
                    return $"교체: {Name(e.PlayerId)} 투입, {Name(e.OtherId)} 벤치로";
                case GameEventType.TacticCard:
                    return e.Card.HasValue ? $"{(e.IsLive ? "경기 중 작전" : "작전 카드")}: {TacticCatalog.Get(e.Card.Value).Name}" : null;
                case GameEventType.Injury:
                    return $"{Name(e.PlayerId)} 부상";
                case GameEventType.Timeout:
                    return $"작전 타임: {(e.Team == GameResult.HomeSide ? Result.Home : Result.Away).Team.Identity.KoreanName} — {(e.Card.HasValue ? TacticCatalog.Get(e.Card.Value).Name : "팀 기조로")}";
                default:
                    return null;
            }
        }
    }
}
