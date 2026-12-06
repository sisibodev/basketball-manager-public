using System;
using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.PlayerMode;

namespace Basketball.Sim.Seasons
{
    // 시즌 규칙 판. 세이브는 만든 판으로 다시 진행한다 (옛 세이브가 새 규칙으로 바뀌어 다르게 진행되지 않게)
    public static class SeasonRules
    {
        public const int Legacy = 1;       // 휴식기 없음, 육성 모드 훈련 경험치는 경기마다
        public const int WinterCamp = 2;   // 정규 시즌 중간 7일 휴식기(겨울 훈련), 훈련 경험치는 하루마다, 새 나이 배율
        public const int CampHealing = 3;  // 겨울 훈련 휴식기에도 부상이 회복된다
        public const int RoleBasedPlay = 4; // 슛 선택에 주 능력치를 더 반영, 슈팅 파울에 수비 능력 반영, AI가 투맨 게임을 쓴다
        public const int PlayStyles = 5;  // 내 선수 플레이 스타일 적용, 블록된 공이 라인 밖으로 나갈 수 있다, 내 선수 25세까지 성장 ×1.5
        public const int QuarterlyCoaching = 6;  // AI 감독: 시즌마다 기조를 다시 정하고, 1쿼터는 기조로, 2쿼터부터 쿼터마다 작전을 판단한다
        public const int GrowthBoost = 7;  // 내 선수 26세 이후 성장 배율 완만하게 (26~27세 ×1.0, 28~30세 ×0.7, 31세 이상 ×0.4), 팀 기조 경험치 경기당 12, 투맨 게임 기조 능력치 드리블·패스
        public const int FoulManagement = 8;  // 파울이 많은 선수는 파울을 조심한다(대신 수비 약화), 4쿼터 파울 트러블 관리를 남은 3분까지
        public const int SlumpRelief = 9;  // 이번 경기 야투 실패 수가 성공 수보다 3개 이상 많으면 멘탈에 비례해 슛 성공률이 오른다
        public const int SpatialSim = 10;  // 경기를 위치 기반 시뮬(SpatialSimulator)로 치른다. 내 선수 팀 경기는 좌표를 남겨 경기 화면이 그대로 재생한다
        public const int InboundPass = 11; // 위치 기반 시뮬: 라인 밖 선수가 동료에게 인바운드 패스를 한다 (2~4쿼터 시작은 하프라인 옆), 보너스 전 수비 파울도 멈췄다 사이드라인에서 넣는다
        public const int SpatialBalance = 12; // 위치 기반 시뮬 득점 밸런스: 공격 초반 인내 185, 3점 선호 -60, 스타 고정 가산 ⅓, 한 경기 슛 분배, 카드 슛 비중 ⅓, 에이스 가산 ½, 존 간격 15
        public const int LastShots = 13; // 위치 기반 시뮬: 쿼터가 공격 시간보다 먼저 끝나면 기존 시뮬처럼 마지막 슛 시점을 정한다 (1~3쿼터 8% 버저·나머지 1~2.5초 전, 4쿼터·연장 3점 차 이내 열세·동점은 버저), 딥 쓰리 스킬은 2.5ft 바깥에 서고 27ft 넘는 3점은 딥 쓰리
        public const int QuarterSpread = 14; // 위치 기반 시뮬: 2~4쿼터 시작에 센터라인 일렬 대신 인바운드 대형으로 벌려 선다 (PG는 인바운드 쪽 백코트, 둘은 프런트코트 윙)
        public const int CatchFirst = 15; // 위치 기반 시뮬: 공을 잡자마자(리바운드·스틸 그 순간) 마지막 슛을 쏘지 않는다 (한 틱 잡고 쏜다, 시간이 없으면 못 쏜다).
                                          // 필드골 성공 뒤에는 교체하지 않는다 (NBA처럼 4쿼터·연장 마지막 2분만, 작전 타임·쿼터 사이·파울·라인 밖은 그대로).
                                          // 오프시즌 성장은 선수마다 따로 굴린다 (이적 화면에서 다음 시즌 오버롤을 미리 보인다)
        public const int PassTravel = 16; // 위치 기반 시뮬: 리드 패스를 받는 선수가 그 자리로 순간 이동하지 않고 뛰어 들어가 받는다.
                                          // 패스를 고를 때 15ft 넘는 패스는 길이만큼 꺼리고, 실제 가로채기는 길목의 수비 거리로만 정한다 (길이 배율 없음, 기본 확률 430 → 650).
                                          // 경기 중 부상 확률을 낮춘다 (선수·공격 1회당 100만분의 250 → 120: 팀당 경기마다 0.25건 → 0.12건).
                                          // 반응형 수비: 공을 막는 수비가 공격수가 가려는 곳이 아니라 직전 움직임을 보고 따라간다. 그 밸런스로
                                          // 따라붙는 속도 90 → 100%, 스트립 29 → 40, 슛 기준 1115 → 1150, 돌파 비용 225 → 255, 3점 선호 -60 → -85, 가로채기 650 → 720.
                                          // 빗나간 슛은 쏜 자리의 반대편으로 많이 튄다 (옆에서 쏘면 반대편 약 63%, 쏜 쪽 약 21%).
                                          // 선수끼리 몸이 겹치지 않는다 (움직인 뒤 1.8ft 안의 두 선수를 떼어 놓는다), 그래서 차징은 2.3ft 안에서 부딪힌 것으로 본다.
                                          // 관성: 한 틱에 더할 수 있는 속도 6ft (서 있다 출발·정반대로 꺾기), 페인트는 1.5초에 나가기 시작, 그 밸런스로 슛 기준 1150 → 1175, 돌파 비용 255 → 275.
                                          // 매치업: 스크린에 비슷한 체격(포지션 한 칸 안)·스위치 수비 스킬·스위치 디펜스 작전이면 바꿔 막고, 속공을 막으면 가까운 선수부터 잡는다 (그 공격까지만).
                                          // 슛 판단: 자기 슛 성공률을 농구 IQ만큼만 안다 (IQ 60 미만은 1 낮을 때마다 붙은 수비 영향을 1% 덜 보고, 판단마다 ±(100 - IQ) × 2 흔들린다)
        public const int VeteranCare = 17; // 경기 중 부상 위험에 체력 반영 (체력 60 기준 1당 1%, 60%~130%).
                                           // 계약 중인 35세 이상 선수도 은퇴한다 (35세 25%·36세 40%·37세 60%·38세 80%·39세 이상 100%).
                                           // 환생 확률은 지난 환생 뒤 오프시즌 수 × 3% (환생하면 다시 3%부터)
        public const int QuickWhileHurt = 18; // 육성 모드: 내 선수가 부상으로 빠진 날은 그날 모든 경기를 기존 시뮬로 빠르게 치른다 (위치 기반 시뮬보다 약 20배 빠르다)
        public const int TacticBalance = 19;  // 위치 기반 시뮬 작전 카드 밸런스: 카드 슛 비중 나눗수 60000 → 110000 (3점 집중·포스트업 집중 약하게),
                                              // 리바운드 집중 공격 리바운드 배율 기준 2150 → 4500, 존 디펜스가 상대에게 주는 3점 비중은 60000 그대로,
                                              // 스위치 디펜스 카드는 카드 없을 때처럼 포지션 한 칸 안만 바꿔 막고 상대 골밑 성공 가산은 없앤다(150 → 0), 풀코트 프레스 카드의 턴오버 가산은 패스·가로채기·스트립에 45%만 쓴다
                                              // 테크니컬·플래그런트·수비 3초 자유투 뒤에는 인바운드로 다시 시작한다 (테크니컬·수비 3초: 공이 있던 자리의 가까운 사이드라인,
                                              // 플래그런트: 프런트코트 자유투 라인 연장선의 사이드라인. 나머지 선수는 인바운드 대형으로 선다)
        public const int EarlyRetirement = 20; // 계약 중인 노장 은퇴를 오프시즌 시작(옵션·드래프트·FA 전)에 정한다 (확률은 판 17과 같고 다음 시즌 나이로 본다).
                                               // 은퇴할 선수는 FA 시장에 나오지 않고, FA에서 계약한 선수가 같은 오프시즌에 바로 은퇴하지 않는다
        public const int StyleGrowth = 21; // 모든 팀이 팀 기조 능력치 2개를 주마다 키운다 (23세 이하 0.12, 24~27세 0.08, 28세 이상 0.04. 예전은 감독 팀만 0.05),
                                           // 나머지 능력치(클러치·멘탈 제외)는 그 1/8씩 내린다. 육성 모드 내 선수는 빠진다.
                                           // 정규 시즌이 끝나면 1점이 안 된 훈련 누적치를 그 크기만큼의 확률로 1점 반영한다
        public const int Coaches = 22;     // 팀마다 감독(이름·기조)을 둔다. 기조 = 기조 능력치 2개의 (팀 주전 8명 평균 - 리그 평균)이 가장 큰 카드,
                                           // 한 기조는 리그 팀 수의 13.3%까지 (30팀이면 4팀). 감독이 있는 한 기조는 시즌이 바뀌어도 그대로다.
                                           // 경기 중 쿼터 판단에서 감독 기조 카드에 +30
        public const int FranchiseStars = 23; // 팀 방향(윈나우/균형/리빌딩)을 오프시즌 시작에 주전 8명 종합 순위 ⅓씩으로 정해 저장한다 (균형 팀의 스타가 30세 이상이면 윈나우).
                                              // FA 예산·선수 평가·AI 트레이드·로스터 정리가 이 방향을 따른다 (균형 팀 FA 예산은 캡과 사치세선의 가운데).
                                              // 계약이 끝난 프랜차이즈 스타(그 팀 2시즌 이상 또는 루키 계약 중 가치 1위)에게 원소속 팀이 FA 전에 먼저 재계약을 제안한다
                                              // (사기 35 미만 거절, 리빌딩 팀 30세 이상 60% 거절, 그 밖 10% 거절). 리빌딩 팀은 팀 종합 1위(중심 선수)도 연차와 관계없이 같은 조건으로 먼저 붙잡는다
        public const int TeamFit = 24;    // FA·드래프트·AI 트레이드가 선수 가치에 팀 적합도를 곱한다 (가치 × (100 + 적합도) / 100, 적합도 -10~+40%):
                                          // 포지션 필요 (상위 10명 중 그 포지션 0명 +25%, 1명 +12%), 감독 기조 능력치 (리그 평균 대비 1점당 1%, -10~+15%),
                                          // 프랜차이즈 스타(없으면 중심 선수) 유형을 보완하는 능력치 (1점당 1%, 0~+15%). 드래프트의 포지션 2명 미만 +15%는 포지션 필요로 바뀐다
        public const int CoachChanges = 25;  // 시즌이 끝나면 감독을 평가한다: 윈나우 팀 플레이오프 탈락, 승률 .350 미만 2시즌 연속, 5시즌 이상 맡고 플레이오프 2번 연속 탈락 중
                                             // 하나면 50% 경질 → 새 감독이 그때 로스터에 가장 맞는 (이전과 다른) 기조로 부임. 경질되지 않았는데 감독 기조 능력치가
                                             // 리그 평균보다 3점 넘게 낮으면 감독이 로스터에 맞는 기조로 바꾼다
        public const int GoldenGenerations = 26; // 환생: 오프시즌 확률 15% + 환생 없이 지난 해마다 3% (환생하면 15%부터), 한 번에 2~5명 (40/30/20/10%)
        public const int TimeoutInbounds = 27;   // 위치 기반 시뮬 작전 타임: 공이 살아 있을 때(수비 리바운드·스틸 직후)는 공을 가진 팀만 부를 수 있고,
                                                 // 부르면 그 팀이 공이 있던 자리에서 가까운 사이드라인에서 인바운드로 다시 시작한다 (작전 타임 동안 교체할 수 있다).
                                                 // 득점 뒤 등 데드볼 작전 타임은 예전처럼 원래 인바운드(엔드라인 등)로 시작한다
        public const int DriveFinish = 28;   // 위치 기반 시뮬 골밑 마무리: 나와 골대 사이 길목(드리블·스피드 평균 50이면 폭 4ft, 99면 2ft, 30이면 4.8ft)에 수비가 없으면
                                             // 9ft 안에서는 공격 초반 인내 가산과 2옵션 슛 감점 없이 마무리하고, 돌파 중이면 골대 앞까지 이어 간다(최대 2틱 더, 빈 길이면 6ft부터 돌파 시작).
                                             // 골밑 슛을 레이업(골대 쪽으로 움직이며)·골밑슛(제자리)·풋백으로 나눠 기록하고 레이업 +4%p, 골밑슛 -4%p.
                                             // 레이업은 슈터 쪽으로 달려오는 수비가 0.3초 동안 달리는 거리(최대 3ft)만큼 더 멀리서도 블록할 수 있다
        public const int RimFinishRates = 29;   // 위치 기반 시뮬 골밑 마무리 성공률을 NBA 쪽으로: 레이업 +11%p (판 28은 +4), 제자리 골밑슛 +1.5%p (판 28은 -4), 풋백 +7%p.
                                                // 림 가까이(10ft)에서 패스를 받자마자 꽂은 덩크는 모두 앨리웁 덩크로 기록한다 (예전은 그중 일부만 확률로)
        public const int PaintZones = 30;   // 위치 기반 시뮬 슛 구역을 NBA처럼: 골밑 슛은 림 4ft 안(노 차지 존 반원)만, 그 밖 페인트 안은 미드레인지 계산으로 쏘고
                                            // 플로터(골대 쪽으로 움직이며)·훅슛(제자리)으로 기록한다. 페인트 밖 2점은 예전처럼 미드레인지
        public const int Current = SlumpRelief;              // 감독 모드 새 시즌 (경기 중 지시가 신규 시뮬에 아직 없다)
        public const int ThreeBalance = 31; // 위치 기반 시뮬 3점을 NBA 쪽으로: 3점 능력치 55 위 1점마다 성공률 0.14%p, 80 위로는 0.5%p 더 깎고,
                                            // 한 경기 3점 시도 6개를 넘으면 하나마다 3점 기대 득점을 0.08 낮추며, 3점 선호는 0.09 올린다
                                            // (규칙 판 30 시즌 82경기: 3점 성공 1위 875 → 약 400개, 리그 3점 40.5% → 35.7%)
        public const int PositionRoles = 32; // 위치 기반 시뮬 포지션 역할·클러치·골밑슛·어시스트: 공격 중심·돌파·들고 버티기를 포지션(PG…C)과 핸들링으로 나누고
                                             // 센터·파워포워드 리바운더는 가드에게 아웃렛을 먼저 하며, 스크리너는 포지션으로 고른다.
                                             // 4쿼터·연장 막판 지는 팀은 서둘러 쏘고 이기는 팀은 공격 시간을 쓴다. 제자리 골밑슛 +4%p (판 29~31은 +1.5%p).
                                             // 어시스트는 NBA처럼: 패스를 받은 선수가 스스로 수비를 제치지(돌파·페이크·스텝백) 않고 넣으면 8초 안까지 어시스트
        public const int HeaveStats = 33;    // 위치 기반 시뮬 NBA 2025-26 헤이브 기록 규칙: 1~3쿼터 남은 3초 안에, 백코트에서 시작한 공격에서 림 36ft 밖에서 던져
                                             // 빗나간 슛은 슈터의 야투·3점 시도에 넣지 않고 팀 야투·3점 시도로만 센다 (성공하면 평소처럼 슈터 기록, 블록은 수비 기록 그대로)
        public const int AbilityRetirement = 34; // 은퇴를 나이 + 실력 확률로 (RetirementOdds): 매 오프시즌 33세 이상 선수가 나이 기본 확률 × 화면 종합 배수
                                                 // (× 다음 시즌 계약이 남았으면 절반)로 은퇴한다. FA "34세 이상 무조건 은퇴"는 없애고 계약 못 한 FA도 같은 확률.
                                                 // FA 요구 계약 기간도 나이 + 실력 (노장은 1년 단위, 스타는 조금 더 길게)
        public const int HomeAwayForm = 35;  // (2026-11-16) 세 가지를 함께 넣는다:
                                             // · 홈·원정 강세: 21번째 경기부터 홈 승률이 원정보다 .250 이상 높으면 홈 강세, 원정이 홈 이상이면 원정 강세. 강한 쪽 경기에서 컨디션 +3%p,
                                             //   약한 쪽 경기에서 −3%p (그 경기에만, 100% 상한). 플레이인·플레이오프는 정규 시즌 최종 전적으로 고정
                                             // · 통증: 결장 없이 3경기 동안 모든 능력치 −5% (뛴 시간에 비례해 경기 뒤 굴린다, 주전 한 시즌 약 1번)
                                             // · 은퇴 실력 배수 완화: 종합 75 이상은 은퇴를 잘 안 한다 (90+ ×0.1, 85~89 ×0.15, 80~84 ×0.25, 75~79 ×0.4)
        public const int FreeThrowLane = 36; // (2026-11-17) 위치 기반 시뮬 자유투 대형을 NBA 규칙 9대로: 골밑 첫 칸 양쪽은 수비 리바운드가 좋은 수비 둘,
                                             // 그다음 칸은 슈터를 뺀 공격 리바운드가 좋은 둘, 셋째 칸은 수비 한 명, 나머지는 3점선 밖. 레인 선수는 공이 손을 떠나면,
                                             // 슈터와 밖의 선수는 공이 림에 닿은 뒤(둘째 틱)부터 조깅으로만 움직인다.
                                             // 모든 리바운드: 잡는 선수를 떨어질 곳으로 옮기지 않고, 4ft 밖이면 자기 속도로 뛰어가 잡는다 (순간 이동 없음)
        public const int FaRequest = 37;     // (2026-11-17) 육성 모드 FA 영입 요청 (감독 면담): 시즌이 끝나 내 선수가 팀에 남고 중심 선수(종합 + 이 팀 시즌 가산,
                                             // 윈나우 시즌당 +1.5 최대 +6 · 균형 +1 최대 +4 · 리빌딩 0)이면 FA 선수 한 명 또는 조건을 요청한다.
                                             // 내 팀은 FA 라운드마다 요청 선수(놓치면 같은 포지션 · 유형의 비슷한 선수)에게 먼저 요구 연봉의 110%까지 제안한다 (예산 · 규정 안).
                                             // 요청하지 않으면 시장은 판 36과 같다
        public const int LineupFit = 38;     // (2026-11-18) 선발 다섯의 자리를 한꺼번에 나눈다: 포지션이 어긋나는 거리 합이 가장 작은 배치, 같으면 키 큰 선수가 큰 자리(C → PF → SF),
                                             // 그것도 같으면 종합 높은 선수가 제 포지션 (전에는 PG부터 차례로 채워 더 좋은 센터가 PF로 밀렸다). 감독이 고른 선발은 그대로.
                                             // FA 영입 요청: 요청한 선수 · 대신할 비슷한 선수에게는 감독 예산 한도를 넘어도 규정상 가능한 계약(캡 여유 · 예외 조항 · 최저 연봉)을 다 쓴다
        public const int FaBoost = 39;       // (2026-11-19) FA 영입 요청을 실제로 데려올 수단: 면담에서 다음 시즌 내 연봉을 10 · 20 · 30% 양보하면 팀 연봉이 내려가
                                             // 캡 여유 · 더 큰 예외 조항이 열린다 (영입 실패면 돌려받는다). 윈나우 팀 + 내 선수 리그 종합 상위 10명이면
                                             // 30세 이상 요청 선수는 우승을 노려 요구 연봉의 65%까지 받아들이고 우리 제안을 그만큼 더 쳐준다
        public const int DraftRookies = 40;  // (2026-11-20) 실제 리그 첫 시즌 신인 = 그해 드래프트 명단 (+ 내 선수. 자료 없는 해 · 가상 리그는 19세 이하 어림 그대로).
                                             // 38세 이상 노화 하락 능력치당 해마다 −2.4 → −2.8 (37세까지는 판 34 그대로)
        public const int FreeThrowTouch = 41; // (2026-11-20) 자유투는 수비 없이 던지니 능력치 70 위쪽을 1점당 0.6 → 0.75%p, 상한 96 → 99% (99면 99%)
        public const int SteeperOldAge = 42;  // (2026-11-21) 노화 하락 능력치당 해마다 37세 −2.4 → −2.8, 38세 −2.8 → −3.2, 39세 이상 −2.8 → −3.6 (36세까지는 그대로, 리그 전체)
        public const int NpcGrowth = 43;      // (2026-11-22) NPC 성장 (내 선수는 그대로): 24~25세 +0.6 → +0.8, 26~27세 −0.2 → +0.1, 잠재력 근처 최소 배율 30 → 40%
        public const int PlayerModeCurrent = NpcGrowth; // 육성 모드 새 시즌
        public const int Latest = NpcGrowth;

        public static AgeCurve AgeCurveOf(int rules) => rules >= GrowthBoost ? AgeCurve.Gentle
            : rules >= PlayStyles ? AgeCurve.FastYouth
            : AgeCurve.Standard;
    }

    public sealed class SeasonOptions
    {
        public const int MaxGamesPerTeam = 164;

        // gamesPerTeam: 82 기본, 41·20 단축 (브리프 3절). playoffTeamsPerConference: 2의 거듭제곱. injuries: 부상 발생 여부
        // humanTeamId: 사람이 맡은 팀 (-1 = 없음). aiCoaches: AI 팀이 작전 카드를 쓰고 서로 트레이드하는지.
        // myPlayerId: 육성 모드 내 선수 (-1 = 감독 모드). myGrowthPct: 경기당 성장 배율. myGrowthCarry: 지난 시즌에서 넘어온 능력치별 경험치 (0.01 단위).
        // myBuild: 내 선수 빌드. teamStyles: 지난 시즌에서 이어 갈 팀 기조 (null = 로스터로 새로 정한다).
        // myDrills: 시즌을 시작할 내 선수 훈련 3칸 (null = 빌드에 맞는 기본 3칸). rulesVersion: SeasonRules (옛 세이브만 Legacy)
        // rebirth: 오프시즌 환생(황금 세대)을 돌릴지 (기본 켜짐)
        public SeasonOptions(int gamesPerTeam = 82, int playoffTeamsPerConference = 8, bool injuries = true,
            int humanTeamId = -1, bool aiCoaches = true, int myPlayerId = -1, int myGrowthPct = 100,
            IReadOnlyList<int>? myGrowthCarry = null, PlayerBuild myBuild = PlayerBuild.AllAround,
            IReadOnlyList<TacticCardId>? teamStyles = null, IReadOnlyList<TrainingDrill>? myDrills = null,
            int rulesVersion = SeasonRules.Current, IReadOnlyList<TrainingDrill>? myGear = null,
            OffenseStyle myOffense = OffenseStyle.Balanced, DefenseStyle myDefense = DefenseStyle.Balanced,
            bool rebirth = true)
        {
            Rebirth = rebirth;
            MyOffense = myOffense;
            MyDefense = myDefense;
            if (rulesVersion < SeasonRules.Legacy || rulesVersion > SeasonRules.Latest)
            {
                throw new ArgumentOutOfRangeException(nameof(rulesVersion), rulesVersion, $"must be {SeasonRules.Legacy}-{SeasonRules.Latest}");
            }
            if (rulesVersion >= SeasonRules.SpatialSim && humanTeamId >= 0)
            {
                throw new ArgumentException("the position-based sim has no in-game coaching yet; manager mode stays on the legacy sim", nameof(rulesVersion));
            }
            RulesVersion = rulesVersion;
            MyBuild = myBuild;
            MyDrills = myDrills == null ? null : TrainingDrills.Validate(myDrills, nameof(myDrills));
            MyGear = myGear == null ? Array.Empty<TrainingDrill>() : new List<TrainingDrill>(myGear).ToArray();
            TeamStyles = teamStyles == null ? null : new List<TacticCardId>(teamStyles).ToArray();
            if (myPlayerId >= 0 && humanTeamId >= 0) throw new ArgumentException("player mode has no human team", nameof(myPlayerId));
            if (myGrowthPct < 0) throw new ArgumentOutOfRangeException(nameof(myGrowthPct), myGrowthPct, "must be >= 0");
            MyPlayerId = myPlayerId;
            MyGrowthPct = myGrowthPct;
            MyGrowthCarry = myGrowthCarry == null ? Array.Empty<int>() : new List<int>(myGrowthCarry).ToArray();
            Injuries = injuries;
            HumanTeamId = humanTeamId;
            AiCoaches = aiCoaches;
            if (gamesPerTeam < 1 || gamesPerTeam > MaxGamesPerTeam)
            {
                throw new ArgumentOutOfRangeException(nameof(gamesPerTeam), gamesPerTeam, $"must be 1-{MaxGamesPerTeam}");
            }
            if (playoffTeamsPerConference < 2 || (playoffTeamsPerConference & (playoffTeamsPerConference - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playoffTeamsPerConference), playoffTeamsPerConference,
                    "must be a power of two >= 2");
            }

            GamesPerTeam = gamesPerTeam;
            PlayoffTeamsPerConference = playoffTeamsPerConference;
        }

        public int GamesPerTeam { get; }
        public int PlayoffTeamsPerConference { get; }
        public bool Injuries { get; }
        public int HumanTeamId { get; }
        public bool AiCoaches { get; }
        public int MyPlayerId { get; }
        public bool IsPlayerMode => MyPlayerId >= 0;
        public int MyGrowthPct { get; }
        public bool Rebirth { get; }   // 환생(황금 세대) 켜기/끄기. 끄면 오프시즌에 환생 신인이 없고 환생 카운터도 그대로
        public IReadOnlyList<int> MyGrowthCarry { get; }
        public PlayerBuild MyBuild { get; }
        public IReadOnlyList<TrainingDrill>? MyDrills { get; }
        public IReadOnlyList<TrainingDrill> MyGear { get; }   // 시즌 시작 때 집에 놓은 훈련 도구 (그 훈련 경험치 +25%)
        public IReadOnlyList<TacticCardId>? TeamStyles { get; }
        public int RulesVersion { get; }

        // 정규 시즌 절반 지점의 겨울 훈련 휴식기 (경기 없음). 두 경기 이상인 시즌만
        public bool HasWinterBreak => RulesVersion >= SeasonRules.WinterCamp && GamesPerTeam >= 2;
        public bool HealsInCamp => RulesVersion >= SeasonRules.CampHealing;
        public bool RoleBasedPlay => RulesVersion >= SeasonRules.RoleBasedPlay;
        public bool UsesPlayStyles => RulesVersion >= SeasonRules.PlayStyles;
        public bool UsesQuarterlyCoaching => RulesVersion >= SeasonRules.QuarterlyCoaching;
        public AgeCurve AgeCurve => SeasonRules.AgeCurveOf(RulesVersion);
        public bool UsesFoulManagement => RulesVersion >= SeasonRules.FoulManagement;
        public bool UsesSlumpRelief => RulesVersion >= SeasonRules.SlumpRelief;
        public bool UsesSpatialSim => RulesVersion >= SeasonRules.SpatialSim;
        public bool UsesInboundPasses => RulesVersion >= SeasonRules.InboundPass;
        public bool UsesSpatialBalance => RulesVersion >= SeasonRules.SpatialBalance;
        public bool UsesLastShots => RulesVersion >= SeasonRules.LastShots;
        public bool UsesQuarterSpread => RulesVersion >= SeasonRules.QuarterSpread;
        public bool UsesCatchFirst => RulesVersion >= SeasonRules.CatchFirst;
        public bool UsesPassTravel => RulesVersion >= SeasonRules.PassTravel;
        public bool UsesLowerInjuries => RulesVersion >= SeasonRules.PassTravel;
        public bool UsesStaminaInjuryCare => RulesVersion >= SeasonRules.VeteranCare;     // 체력이 경기 중 부상 위험을 바꾼다
        public bool RetiresContractedVeterans => RulesVersion >= SeasonRules.VeteranCare; // 계약 중인 노장도 은퇴한다
        public bool UsesRebirthPity => RulesVersion >= SeasonRules.VeteranCare;           // 환생 확률이 오프시즌마다 쌓인다
        public bool RetiresBeforeFreeAgency => RulesVersion >= SeasonRules.EarlyRetirement; // 판 20: 노장 은퇴를 FA 전에 정한다
        public bool UsesStyleGrowth => RulesVersion >= SeasonRules.StyleGrowth;              // 판 21: 모든 팀 기조 성장
        public bool UsesCoaches => RulesVersion >= SeasonRules.Coaches;                      // 판 22: 팀 감독과 감독 기조
        public bool UsesFranchiseStars => RulesVersion >= SeasonRules.FranchiseStars;        // 판 23: 팀 방향과 프랜차이즈 스타 우선 협상
        public bool UsesTeamFit => RulesVersion >= SeasonRules.TeamFit;                      // 판 24: FA·드래프트·트레이드 팀 적합도
        public bool UsesCoachChanges => RulesVersion >= SeasonRules.CoachChanges;            // 판 25: 감독 경질·기조 조정
        public bool UsesGoldenGenerations => RulesVersion >= SeasonRules.GoldenGenerations;  // 판 26: 환생 황금 세대
        public bool UsesQuickWhileHurt => IsPlayerMode && UsesSpatialSim && RulesVersion >= SeasonRules.QuickWhileHurt;   // 내가 부상인 날은 기존 시뮬
        public bool UsesStoppageInbounds => UsesSpatialSim && RulesVersion >= SeasonRules.TacticBalance;   // 판 19: 테크니컬·플래그런트 뒤 인바운드
        public bool UsesTacticBalance => UsesSpatialSim && RulesVersion >= SeasonRules.TacticBalance;   // 신규 시뮬 작전 카드 밸런스 (판 19)
        public bool UsesTimeoutInbounds => UsesSpatialSim && RulesVersion >= SeasonRules.TimeoutInbounds;   // 판 27: 라이브 작전 타임 뒤 사이드라인 인바운드
        public bool UsesDriveFinish => UsesSpatialSim && RulesVersion >= SeasonRules.DriveFinish;   // 판 28: 빈 길 마무리·레이업/골밑슛
        public bool UsesRimFinishRates => UsesSpatialSim && RulesVersion >= SeasonRules.RimFinishRates;   // 판 29: 골밑 성공률·앨리웁 덩크
        public bool UsesPaintZones => UsesSpatialSim && RulesVersion >= SeasonRules.PaintZones;   // 판 30: 골밑 4ft·플로터/훅슛
        public bool UsesThreeBalance => UsesSpatialSim && RulesVersion >= SeasonRules.ThreeBalance;   // 판 31: 3점 성공률·시도 분배
        public bool UsesPositionRoles => UsesSpatialSim && RulesVersion >= SeasonRules.PositionRoles;   // 판 32: 포지션 역할·클러치·골밑슛·어시스트
        public bool UsesAbilityRetirement => RulesVersion >= SeasonRules.AbilityRetirement;   // 판 34: 나이 + 실력 은퇴 확률, 나이 + 실력 FA 계약 기간
        public bool UsesStarLongevity => RulesVersion >= SeasonRules.HomeAwayForm;   // 판 35: 종합 75 이상 은퇴 배수 완화
        public bool UsesHomeAwayForm => RulesVersion >= SeasonRules.HomeAwayForm;   // 판 35: 홈·원정 강세 컨디션 ±3%p
        public bool UsesPlayingHurt => Injuries && RulesVersion >= SeasonRules.HomeAwayForm;   // 판 35: 통증 (결장 없이 3경기 능력치 −5%)
        public bool UsesHeaveStats => UsesSpatialSim && RulesVersion >= SeasonRules.HeaveStats;   // 판 33: 빗나간 장거리 버저 헤이브는 팀 야투 시도로만
        public bool UsesFreeThrowLane => UsesSpatialSim && RulesVersion >= SeasonRules.FreeThrowLane;   // 판 36: NBA 자유투 대형, 리바운드 순간 이동 없음
        public bool UsesSkillMoves => UsesSpatialSim && RulesVersion >= SeasonRules.FreeThrowLane;   // 판 36: 사이드스텝·핸드오프·유로스텝 등 기술 동작
        public bool UsesFaRequest => MyPlayerId >= 0 && RulesVersion >= SeasonRules.FaRequest;   // 판 37: 육성 모드 FA 영입 요청
        public bool UsesLineupFit => RulesVersion >= SeasonRules.LineupFit;   // 판 38: 선발 자리 다시 나누기
        public bool UsesFaRequestExceptions => UsesFaRequest && RulesVersion >= SeasonRules.LineupFit;   // 판 38: 요청 선수에게는 예외 조항까지
        public bool UsesFaBoost => UsesFaRequest && RulesVersion >= SeasonRules.FaBoost;   // 판 39: 내 연봉 양보 · 우승 도전 할인
        public bool UsesDraftRookies => RulesVersion >= SeasonRules.DraftRookies;
        public bool UsesFreeThrowTouch => RulesVersion >= SeasonRules.FreeThrowTouch;   // 판 41: 자유투 70 위쪽 가파르게, 상한 99%   // 판 40: 첫 시즌 신인 = 드래프트 명단, 38세+ 노화 −2.8
        public bool UsesSteeperOldAge => RulesVersion >= SeasonRules.SteeperOldAge;
        public bool UsesNpcGrowth => RulesVersion >= SeasonRules.NpcGrowth;   // 판 43: NPC 성장   // 판 42: 37세 −2.8 · 38세 −3.2 · 39세+ −3.6
        public OffenseStyle MyOffense { get; }
        public DefenseStyle MyDefense { get; }

        // 육성 모드 훈련 경험치를 하루마다 쌓는다 (아니면 옛 규칙: 경기마다)
        public bool DailyTraining => RulesVersion >= SeasonRules.WinterCamp;

        public const int WinterBreakDays = 7;
        public const int CampHealEveryDays = 2;   // 정규 시즌의 경기 간격: 휴식기 이틀이 결장 한 경기 (7일이면 3경기)
        public const int CampHealGames = WinterBreakDays / CampHealEveryDays;

        // AI 팀끼리 트레이드를 시도하는 간격 (일). 마감일까지만
        public const int AiTradeIntervalDays = 14;

        // 트레이드 마감 = 정규 시즌 일정의 60% 지점
        public const int TradeDeadlineBp = 6000;

        // 플레이오프는 이틀에 한 경기 (사이 하루는 휴식)
        public const int PlayoffDaysBetweenGames = 2;
    }
}
