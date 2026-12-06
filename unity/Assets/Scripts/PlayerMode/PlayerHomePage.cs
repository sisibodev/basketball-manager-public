using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Records;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 내 선수 홈 (확정 시안 D01-03): 세 줄 배치 — 지금 할 일(다음 경기 · 추천 · 최근 경기) · 내 상태(나 · 감독 평가 · 시즌 평균 · 능력치) · 성장(훈련 3칸 · 팀 기조 · 최근 변화)
    // 칸별 그리기는 PlayerHomePage.Now.cs · .Status.cs · .Growth.cs
    public sealed partial class PlayerHomePage : IPage
    {
        private const float Col1X = Shell.PlayerLeft, Col1W = 560f;
        private const float Col3W = 520f, Col3X = Shell.PlayerRight - Col3W;
        private const float ColGap = 20f;
        private const float Col2X = Col1X + Col1W + ColGap, Col2W = Col3X - ColGap - Col2X;
        private const float HeadY = Shell.PlayerTop;
        private const float CardTop = HeadY + 44f;   // 줄 제목(높이 32) + 12
        private const float CardGap = 12f;
        private const float Bottom = Shell.PlayerBottom;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private int _pickedJersey = -1;   // 이적한 팀에서 번호가 겹쳤을 때 새로 고른 번호 (확인 전)

        private PlayerCareerSession P => _shell.Player;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            NowColumn();
            StatusColumn();
            GrowthColumn();
            Dialogs(content);
            FirstRunGuide.ShowIfNeeded(shell, content);   // 새 커리어로 처음 들어오면 네 군데를 짚는 안내 (알림창들 뒤, 맨 끝)
        }

        // 한 번에 하나만: 규칙 변경 선택 → 등번호 → 시상식 → 플레이오프 알림 → 올스타 발표 → 새 시즌 팀 변화 → 내 팀 감독 교체 → 환생
        private void Dialogs(RectTransform content)
        {
            if (P.RulesChoicePending) RulesChoiceDialog.Draw(content, P, RulesPick, _rulesConfirming, RulesActions());   // 패치로 규칙 판이 바뀐 시즌 도중 세이브 (다른 알림보다 먼저)
            else if (P.RetireAskOpen) RetireChoiceDialog.Draw(content, P, _retireConfirming, RetireActions());   // 작업 79: 시즌 마무리를 누른 35세 이상 (고를 때까지 다시 뜬다)
            else if (P.JerseyTaken) JerseyPicker.Draw(content, P, _t, _pickedJersey, PickJersey, ConfirmJersey, "{n}번으로 바꾼다");   // 이적한 팀에 같은 번호가 있다
            // 탈락 알림은 시상식보다 먼저 (2026-11-18 사용자: 부상으로 빠진 채 끝까지 넘기니 우승 팀 시상식이 내 탈락보다 먼저 떴다)
            else if (P.CurrentPlayoffAlert is PlayoffAlert gone && IsOut(gone)) PlayoffAlertDialog.Draw(content, P, gone, _t, SeePlayoffAlert, OpenBracket);
            else if (P.PendingAwards is { Count: > 0 } awards) OpenAwards(content, awards);   // 시상식이 플레이오프 알림보다 먼저 (정규 시즌 상 → 1라운드 시작)
            else if (P.CurrentPlayoffAlert is PlayoffAlert alert) PlayoffAlertDialog.Draw(content, P, alert, _t, SeePlayoffAlert, OpenBracket);
            else if (P.PendingAllStars is AllStarSelection stars) AllStarDialog.Draw(content, P, stars, AllStarActions());   // 겨울 휴식 가운데 날의 올스타 발표 (못 보고 지나쳤으면 플레이오프 알림 뒤에)
            else if (P.PendingTeamChanges is { Count: > 0 } changes)
                TeamChangesDialog.Draw(content, P.League, NbaRecords.SeasonLabel(P.League.SeasonNumber, P.League.StartYear), changes, _t, SeeTeamChanges);
            else if (P.PendingCoachChange is Basketball.Sim.Coaching.CoachChange coach) CoachChangeDialog.Draw(content, P, coach, _t, SeeCoachChange, OpenTeamFromCoach);   // 작업 84
            else if (P.PendingRebirth is Player reborn) RebirthDialog.Draw(content, P, reborn, _t, SeeRebirth, OpenHall);
        }

        public void SeeCoachChange()
        {
            P.SeeCoachChange();
            _shell.Rebuild();
        }

        // 알림을 닫고 소속 팀 화면으로
        public void OpenTeamFromCoach()
        {
            P.SeeCoachChange();
            _shell.Navigate(Page.TeamRoster);
        }

        // ── 작업 79 은퇴 창 ([은퇴한다…] → 확인 → 은퇴) ──

        public bool RetireConfirming => _retireConfirming;
        private bool _retireConfirming;

        private RetireChoiceDialog.Actions RetireActions() => new RetireChoiceDialog.Actions
        {
            Continue = () => ChooseRetirement(false),
            Ask = () =>
            {
                _retireConfirming = true;
                _shell.Rebuild();
            },
            Back = () =>
            {
                _retireConfirming = false;
                _shell.Rebuild();
            },
            Retire = () => ChooseRetirement(true),
        };

        private void ChooseRetirement(bool retire)
        {
            _retireConfirming = false;
            _shell.PlayerChooseRetirement(retire);
        }

        public static bool IsOut(PlayoffAlert a) => a.Kind == PlayoffAlertKind.Eliminated || a.Kind == PlayoffAlertKind.PlayInOut;

        // 올스타 발표 버튼: 어느 것을 눌러도 발표는 본 것으로 남기고(내 선정 · 올스타 MVP를 커리어 수상에), 경기는 처음 볼 때 한 번 치러 남긴다
        private AllStarDialog.Actions AllStarActions() => new AllStarDialog.Actions
        {
            Watch = () =>
            {
                P.SeeAllStars();
                _shell.PlayerWatchAllStar();
            },
            ResultOnly = () =>
            {
                P.SeeAllStars();
                _shell.PlayerAllStarResult();
            },
            Close = () =>
            {
                P.SeeAllStars();
                _shell.SaveNow();
                _shell.Rebuild();
            },
            OpenPlayer = id => _shell.ShowPlayer(id),
        };

        // ── 규칙 변경 선택 (처음 열면 "다음 시즌부터 적용"이 골라져 있다) ──

        public RulesChoiceDialog.Pick RulesPick { get; private set; } = RulesChoiceDialog.Pick.Next;
        public bool RulesConfirming => _rulesConfirming;
        private bool _rulesConfirming;

        private RulesChoiceDialog.Actions RulesActions() => new RulesChoiceDialog.Actions
        {
            Select = PickRules,
            Go = GoRules,
            Back = BackFromRulesConfirm,
            Restart = RestartWithNewRules,
        };

        public void PickRules(RulesChoiceDialog.Pick pick)
        {
            if (pick == RulesChoiceDialog.Pick.Now && !P.CanApplyRulesNow) return;
            RulesPick = pick;
            _shell.Rebuild();
        }

        // 아래 진행 버튼: 다음 시즌부터 · 지금부터는 바로, 처음부터 다시는 확인 창으로
        public void GoRules()
        {
            switch (RulesPick)
            {
                case RulesChoiceDialog.Pick.Next:
                    P.KeepRulesUntilNextSeason();
                    AfterRulesChoice();
                    break;
                case RulesChoiceDialog.Pick.Now:
                    P.ApplyRulesNow();
                    AfterRulesChoice();
                    break;
                default:
                    _rulesConfirming = true;
                    _shell.Rebuild();
                    break;
            }
        }

        public void BackFromRulesConfirm()
        {
            _rulesConfirming = false;
            _shell.Rebuild();
        }

        public void RestartWithNewRules()
        {
            P.RestartSeasonWithNewRules();
            AfterRulesChoice();
        }

        // 고른 것을 저장하고 홈을 새로 그린다 (처음부터 다시면 시즌 · 기록이 바뀌어 모든 칸을 다시 읽는다)
        private void AfterRulesChoice()
        {
            RulesPick = RulesChoiceDialog.Pick.Next;
            _rulesConfirming = false;
            _shell.SaveNow();
            _shell.Navigate(Page.PlayerHome);
        }

        public AwardsCeremony Ceremony { get; private set; }

        private void OpenAwards(RectTransform content, IReadOnlyList<SeasonAward> awards)
        {
            bool playoffMvp = awards[0].Kind == AwardKind.PlayoffMvp;
            string sub = playoffMvp ? "플레이오프 종료 · 우승 팀에서" : $"정규 시즌 종료 · {P.Season.Options.GamesPerTeam}경기 기준";
            string done = playoffMvp || P.MySeries == null ? "확인" : "플레이오프로";
            Ceremony = AwardsCeremony.Open(content, P.Season, awards, P.MyId, $"시즌 {P.Year} 시상식", sub, done, () =>
            {
                P.SeeAwards(awards);
                Ceremony = null;
                _shell.Rebuild();
            });
        }

        public void SeeTeamChanges()
        {
            P.SeeTeamChanges();
            _shell.Rebuild();
        }

        public void SeeRebirth()
        {
            P.SeeRebirth();
            _shell.Rebuild();
        }

        public void OpenHall()
        {
            P.SeeRebirth();
            _shell.Navigate(Page.HallOfFame);
        }

        public void SeePlayoffAlert()
        {
            P.SeePlayoffAlert();
            _shell.Rebuild();
        }

        // 알림을 닫고 순위 화면의 플레이오프 대진으로
        public void OpenBracket()
        {
            P.SeePlayoffAlert();
            _shell.Navigate(Page.Standings);
            ((Rankings.StandingsPage)_shell.PageOf(Page.Standings)).SelectTab(Rankings.StandingsPage.BracketTab(P.Season));
        }

        public void PickJersey(int number)
        {
            _pickedJersey = number;
            _shell.Rebuild();
        }

        public void ConfirmJersey()
        {
            if (_pickedJersey < 0) return;
            P.SetJersey(_pickedJersey);
            _pickedJersey = -1;
            _shell.Rebuild();
        }

        // 훈련 고르기 화면을 연다 (바꾼 훈련은 바꿀 때까지 매 경기 유지)
        public void OpenTraining() => TrainingPickPage.Open(_shell);

        // ── 공통 조각 ──

        // 줄 제목: "지금 할 일" (부제는 두지 않는다, 2026-11-16 사용자)
        private void ColumnHead(string name, string title, string sub, float x, float w) =>
            Kit.Head(_content, name, title, sub, x, HeadY, w, _t, 22);

        // 칸 제목 줄: 왼쪽 굵은 제목, 오른쪽 옅은 설명
        private static void CardHead(Transform c, string title, string right, float x, float y, float w, Color text, Color sub)
        {
            Ui.Label(c, "Head", title, x, y, w, 26f, 18, text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (!string.IsNullOrEmpty(right)) Ui.Label(c, "HeadSub", right, x, y, w, 26f, 14, sub, TextAnchor.MiddleRight);
        }

        // 글자가 폭에 들어가도록 글자 크기를 줄인다
        private static int FitSize(string text, int max, int min, float w, FontStyle style = FontStyle.Normal)
        {
            int size = max;
            while (size > min && Kit.TextWidth(text, size, style) > w) size--;
            return size;
        }

        // 컨퍼런스 순위와 전적: "서부 3위 · 20승 12패"
        private string RankLine(Team team) => $"{Labels.ConferenceName(team.Identity.Conference)} {ConferenceRank(team)}위 · {Labels.Record(P.Season.Standings.Of(team.Id))}";

        // 전적 먼저: "20승 12패 · 서부 3위"
        private string RecordLine(Team team) => $"{Labels.Record(P.Season.Standings.Of(team.Id))} · {Labels.ConferenceName(team.Identity.Conference)} {ConferenceRank(team)}위";

        private int ConferenceRank(Team team)
        {
            IReadOnlyList<TeamRecord> ranked = P.Season.Standings.Ranked(team.Identity.Conference);
            for (int i = 0; i < ranked.Count; i++)
            {
                if (ranked[i].Team.Id == team.Id) return i + 1;
            }
            return 1;
        }

        // 짧은 팀 이름 (도시 이름, 없으면 전체 이름)
        private static string ShortName(TeamIdentity id) => string.IsNullOrEmpty(id.CityKo) ? id.KoreanName : id.CityKo;

        // 선발 비율·출전 시간으로 정한 역할 (아직 뛰지 않았으면 팀 내 종합 순위로)
        // 다음 경기 선발 자리 (선발이 아니면 null). 시뮬과 같은 규칙: 뛸 수 있는 선수로 고르고 판 38이면 자리를 다시 나눈다
        private Position? TodaySlot()
        {
            Team team = P.Team;
            if (team == null || P.Me == null) return null;
            int[] lineup = Basketball.Sim.Game.StartingLineup.Pick(team.Roster, id => P.Season.InjuryGamesRemaining(id) == 0, null, P.Season.Options.UsesLineupFit);
            int i = System.Array.IndexOf(lineup, P.MyId);
            return i < 0 ? (Position?)null : (Position)i;
        }

        private string Role(PlayerSeasonLine line)
        {
            if (line != null && line.Games > 0)
            {
                if (line.Starts * 2 >= line.Games) return "주전";
                return line.TimeDs / 600 / line.Games >= 15 ? "식스맨" : "벤치";
            }
            Team team = P.Team;
            if (team == null) return "무소속";
            int rank = team.Roster.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList().FindIndex(p => p.Id == P.MyId);
            return rank < 5 ? "주전" : rank < 8 ? "식스맨" : "벤치";
        }

        // 이번 시즌 경기당 출전 시간 (분)
        private float MinutesPerGame()
        {
            PlayerSeasonLine line = P.Me == null ? null : P.MySeasonLine;
            return line == null || line.Games == 0 ? 0f : line.TimeDs / 600f / line.Games;
        }

        // 부상으로 남은 결장 경기 (시즌이 끝났거나 겨울 캠프 중이면 0)
        private int InjuryGames() => P.IsFinished || P.AtWinterCamp ? 0 : P.Season.InjuryGamesRemaining(P.MyId);

        // 판 35 통증: 남은 경기 (0 = 없음)
        private int PainGames() => P.IsFinished || P.AtWinterCamp ? 0 : P.Season.PainGamesLeft(P.MyId);
    }
}
