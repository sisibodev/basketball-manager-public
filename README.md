# Basketball Manager — 시뮬 코어

기획: [Docs/basketball-manager-brief.md](Docs/basketball-manager-brief.md)

1~5단계(경기 시뮬, 시즌, 감독 운영 루프, Unity UI + 2D 시각화, 육성 모드) 완료 — Unity만으로 감독 커리어와 선수 커리어를 시작·저장·이어 할 수 있고 Windows 실행 파일이 스모크 테스트를 통과한다. 다음은 6단계(로스터 편집·임포트). 시뮬 코어는 순수 C#이고 Unity는 같은 소스를 로컬 패키지로 쓴다. 배포 빌드는 GitHub Releases에 올린다.

## 구조

| 프로젝트 | 대상 | 역할 |
|---|---|---|
| `src/Basketball.Sim` | netstandard2.1, C# 9 | 시뮬 코어. 외부 의존성 없음, 결정론적 (PCG32 + 정수 bp 연산) |
| `src/Basketball.Sim.IO` | net8.0 | 데이터 팩 JSON 로더, 이벤트 로그 JSON, 텍스트 박스스코어 |
| `src/Basketball.Cli` | net8.0 | 개발용 CLI |
| `tests/Basketball.Sim.Tests` | net8.0, xUnit | 단위·결정론·1000경기 튜닝·작전 카드 테스트 |
| `data/packs` | JSON | 이름·구단 데이터 팩 |
| `unity` | Unity 6000.3.11f1 (6.3 LTS) | 게임 클라이언트. PC 가로 1920×1080, 단순 도형 아트 |

`Basketball.Sim` 폴더 구성: `Core`(RNG, bp, 해시) · `Model`(능력치, 선수, 팀) · `Data`(데이터 팩) · `Generation`(로스터 생성) · `Game`(경기 시뮬, 작전 카드, 컨디션) · `Seasons`(일정, 순위, 플레이오프, 시즌 진행) · `Replay`(이벤트 로그 → 재생 프레임).

빌드 결과는 저장소 루트 `artifacts/`에 쌓인다 (`UseArtifactsOutput`). `src/Basketball.Sim`에 bin·obj가 생기지 않아야 Unity가 그 폴더를 패키지로 읽을 수 있다.

## Unity

`unity/`를 Unity Hub에서 연다 (6000.3.11f1). 시뮬 코어는 `Packages/manifest.json`의 `"com.sisibo.basketball.sim": "file:../../src/Basketball.Sim"`로 들어온다 (`package.json`, `Basketball.Sim.asmdef`가 그 폴더에 있고, Unity가 만든 `.meta`도 커밋한다). 에디터가 열리면 `Editor/DataSync`가 저장소 `data/`를 `Assets/StreamingAssets/data/`로 복사한다 (git 제외).

- 타이틀 (`Title/TitleScreen.cs`): `Assets/Scenes/Home.unity`(첫 장면)를 열고 Play하면 먼저 나온다. 새 커리어(데이터 팩 가상 리그/패러디, 리그 시드, 30팀 중 맡을 팀: 컨퍼런스·전력(상위 8명 평균 종합)·연봉 표시) 또는 이어 하기(세이브 슬롯 3개). `HomeBootstrap`의 `startWithTitle`을 끄면 인스펙터의 팩·규정·팀 약칭·시드로 바로 시작한다
- 저장·불러오기 (`Saves/SavePage.cs`, `Career/SaveSlots.cs`): 슬롯 3개(`persistentDataPath/saves/slotN.json`). 덮어쓰기·불러오기는 두 번 눌러 확인. 세이브는 CLI career와 같은 JSON(camelCase, enum 이름)이라 서로 읽을 수 있다 (`Data/UnitySaveFile.cs`, 검증은 시뮬의 `SaveGameValidation`). 시즌 시작 리그와 결정 기록을 저장하고 불러올 때 같은 날까지 다시 진행한다. 오프시즌 중에는 저장할 수 없다(다음 시즌 프리시즌에 저장). "메인 메뉴로"는 타이틀
- 홈 화면: 커리어를 시작하거나 불러오면 나온다. 성적·다음 경기·구단주 목표·팀 연봉·컨퍼런스 순위·몸 상태·최근 경기를 보여 주고, "하루 진행"과 "다음 경기"로 시즌을 진행한다 (`Career/CareerSession.cs`가 시즌을 감싼다). 사이드바·테마·화면 전환은 `UI/Shell.cs`, 화면은 `IPage` (`Home/HomePage.cs`, `GamePlan/GamePlanPage.cs`)
- 일정 (`Calendar/SchedulePage.cs`): 4주 달력(월~일 7칸). 우리 경기는 홈(vs)/원정(@)·상대, 치른 경기는 승패와 점수 색, 연전·트레이드 마감일·오늘 표시. 칸을 누르면 그날 리그 전체 경기와 점수. 남은 경기(홈/원정)·연전 수·상대 평균 승률·다음 5경기. 점수는 시뮬의 `Season.RegularSeasonScores`(불러오면 다시 진행하며 채워진다)
- 경기 흐름: 홈의 "경기 시작" → 경기 준비(작전) → "경기 진행"(실제 기록대로 점수·시계·중계가 4초 동안 올라가는 화면, 클릭·Enter로 건너뛰기, `Results/GameProgress.cs`) 또는 "경기 보기"(관전) → 결과 화면(승패·최종 점수·쿼터별 점수·수훈 선수·박스 스코어·순위 변화, `Results/ResultPage.cs`) → 홈. 홈의 "결과만 보기"는 바로 결과 화면
- 로스터·훈련 (`Roster/RosterPage.cs`): 선수 표(등번호, 포지션, 나이, 종합·잠재력, 경기당 출전, 컨디션·부상, 사기, 올해 연봉, 계약 종류·옵션·버드), 주간 팀 훈련 분야 6종·강도 3종(바꾸면 `Season.SetTraining`)과 선수별 개인 훈련 분야(비워 두면 팀 분야를 따른다, `Season.SetPlayerTraining`, 저장 기록에 남는다). 슈팅 훈련은 포지션마다 오르는 슛이 다르다(가드 3점·미드레인지, SF 3점·미드레인지·골밑, 빅맨 골밑·미드레인지, 모두 자유투), 고른 선수의 시즌 평균과 능력치 19종(지금 훈련 분야 능력치 강조). 프리시즌·정규 시즌에는 방출(두 번 눌러 확인, 남은 연봉은 데드 머니)과 "FA 영입" 탭(종합 상위 16명, 최저 연봉 1년 계약)으로 13~15명 안에서 로스터를 바꾼다 (`Season.WaivePlayer`/`SignFreeAgent`, 저장 기록에 남는다). 규정이 있는 새 리그는 벤치급 FA 20명으로 시작한다
- 순위 (`Standings/StandingsPage.cs`): 탭 3개. 컨퍼런스(동·서부 순위표: 승률·승차·홈/원정·연속·부상자 수, 플레이오프 커트라인), 플레이오프 대진(시작 전엔 지금 순위 기준 예상 1라운드, 시작 뒤엔 라운드별 시리즈 전적과 우승 팀), 개인 기록(득점·리바운드·어시스트·스틸·블록 경기당 상위 10명, 최다 출장의 절반 이상 뛴 선수만)
- 트레이드 (`Trade/TradePage.cs`): 상대 팀 고르기(29팀, 우승 도전/리빌딩 표시), 보내는 선수·받는 선수 고르기(선수마다 상대 팀이 매기는 가치 표시), 검토(보내는 연봉·트레이드 후 연봉·인원·각 팀 기준 가치 변화, 연봉 매칭·로스터 규정 체크를 한글로), 상대 AI 수락/거절 판정. 수락할 때만 "트레이드 확정"(`Season.ExecuteTrade`, 저장 기록에 남는다). 로스터 화면의 "트레이드 매물로"가 고른 선수를 넣고 연다. 마감일이 지나면 고를 수 없다
- 오프시즌 (`Offseason/OffseasonPage.cs`): 시즌이 끝나면 홈의 "오프시즌 시작". 옵션 결정(행사/거절, 계약 만료 선수) → 드래프트(신인 후보·지명 순서, 우리 차례면 지명) → FA(포지션 필터, 라운드별 요구액, 첫해 연봉·연수 제안, 우리 제안 목록·취소, 라운드 뒤 영입 결과) → 로스터 정리(방출, 남은 FA 최저 연봉 영입, 13~15명) → 성장·노화 → "다음 시즌 시작". 단계마다 "AI에 맡기기". 다음 시즌은 작전·훈련 계획을 이어 가고 구단주가 새 목표를 정한다 (`CareerSession.BeginOffseason`/`StartNextSeason`, 시드 규칙은 CLI career와 같다). 시뮬의 영어 사유 문구는 한글로 바꿔 보여 준다
- 경기 보기: 홈·경기 준비의 "경기 보기"로 다음 우리 경기를 코트에서 관전한다 (`Watch/WatchGame.cs`). 오른쪽 패널의 **작전 타임**(경기당 7번)으로 그 쿼터 끝(또는 다음 타임아웃)까지 쓸 작전을 고르고, 다음 쿼터에는 팀 기조로 돌아간다. **선수 교체**로 뺄 선수와 들어갈 벤치 선수를 고른다(이름·체력·파울 표시). **자동 교체**를 끄면 파울 아웃·부상만 자동으로 바뀐다. 지시를 내리면 그 순간부터 다시 시뮬해 이어서 보여 주고, 나가면 같은 지시로 시즌 하루를 진행해(`Season.SetHumanCommands`) 본 경기 그대로 기록하고 저장 기록에도 남는다. 스코어보드에 24초 공격 시간(공격 리바운드 뒤 14초, `Replay/ShotClock.cs`)
- 경기 준비 (`GamePlan/GamePlanPage.cs`): 스카우팅(로테이션 8명 평균 성향 비교), **팀 기조** 1장(매 쿼터 기본으로 쓰는 작전, 비우면 작전 없이 경기), 상대 AI 감독의 예상 작전(전반·후반, 오늘 컨디션 기준)과 상성 경고, 카드 11장(분류 필터, 실측 승률 변화, 강함·약함). 고른 기조는 바꿀 때까지 매 경기 쓴다. 기조 카드마다 그 작전에 맞는 능력치 2개가 매주 0.05씩(시즌마다 약 1) 더 오르는 것도 보여 준다. **선발 5명**: 자리(PG~C)를 고르고 세울 선수를 누른다(이미 선발이면 자리를 맞바꾼다). 비워 두거나 결장자가 생기면 종합 능력치 순으로 자동 선발 (`Season.SetHumanStarters`). 카드 설명 표는 `UI/TacticCardInfo.cs` (카드 수치를 바꾸면 같이 고친다)
- 팀 이름: 팩 JSON의 `cityKo`·`nicknameKo`로 Unity 화면은 한글(`TeamIdentity.KoreanName`, 세이브에도 남는다), CLI는 영어 이름. 약칭(PIT 등)은 영어 그대로. 선수 이름도 Unity 화면은 한글(`Player.KoreanName`, 코트 위에서는 "K.커닝엄"처럼 짧게 `ShortKoreanName`), CLI는 영어
- 육성 모드 (`PlayerMode/`): 타이틀에서 고르면 내 선수 한 명을 만들어(이름·포지션·플레이 스타일·키) 드래프트로 팀에 들어가고, 은퇴할 때까지 그 선수로 뛴다. 출전 시간·역할은 감독(AI)이 정한다. **훈련 3칸**: 계통 8개(2점·3점·플레이메이킹·외곽 수비·골밑 수비·리바운드·피지컬·멘탈)의 훈련 35종 중 3개를 골라 칸에 넣는다(특훈 12 / 복합 각 6 / 종합 각 4 경험치, `Sim/PlayerMode/TrainingDrill.cs`). 경기마다 경험치가 쌓이고 능력치 게이지(59 이하 175 ~ 90 이상 525)가 차면 +1 (`GameGrowth.cs`, 나이·출전 여부 보정). **경기 화면** (`MyGameScreen.cs`): 내가 벤치면 진행 막대, 코트면 코트 재생. "내 활약만"을 켜면 내 장면(슛·리바운드·스틸 등 6초 전~2초 뒤)만 재생하고 사이는 빠르게 넘긴다 (`MyScenes.cs`). 배속과 보기 방식은 바꿀 때까지 유지된다(PlayerPrefs). 화면의 종합 능력치는 상위권이 90점대로 보이게 늘린 표시 척도다 (`Ovr.Scale`, 시뮬은 원래 값)
- 팀 유니폼: 팩의 `primary`·`secondary`(#RRGGBB) 팀 색으로 경기 중 홈은 흰 원(팀 색 테두리·글자), 원정은 팀 색 원(보조색 테두리)으로 그린다 (`UI/TeamUniform.cs`). 경기 밖은 팀 색 원. 팀 색이 없는 팩은 테마 색
- 테마: `UI/Theme.cs`에 디자인 캔버스와 같은 색 토큰 5종 (기본 코트 우드, 다크, 라이트 매거진, 아레나 화이트, 레트로 중계). 홈 사이드바의 테마 설정에서 바꾸면 PlayerPrefs에 남고 화면을 다시 그린다. 화면 코드는 색을 직접 쓰지 않고 토큰만 쓴다
- 규정 파일은 `UnityRulesLoader`가 읽는다. 문서 모양·검증은 시뮬의 `RulesDocument`라 CLI와 같다
- 경기 재생: `Assets/Scenes/Replay.unity`를 열고 Play. `ReplayBootstrap` 컴포넌트의 팩·시드·팀 약칭으로 한 경기를 시뮬해 보여 준다. 선수는 팀 색 동그라미 + 등번호, 이름 (등번호는 선수 Id로 정한다). 시뮬 이벤트는 공격 끝(패스·슛)에 몰려 있어서, 공격마다 플레이 대본을 만들어 채운다 (`Replay/PlayScript.cs`): 리바운드·스틸·인바운드 → 하프라인 넘기기 → 볼 돌리기·픽앤롤·돌파 후 빼주기·포스트 엔트리·컷 → 기록된 패서가 기록된 슈터에게, 기록된 구역·시각에 슛. 같은 경기면 같은 대본(경기 seed). 수비는 맨투맨(공 가진 선수는 바짝, 멀수록 골밑 쪽 도움 수비, 공이 백코트면 먼저 내려간다). 선수는 가속·감속하며 따라가고, 공은 드리블·패스·슛으로만 움직인다. 선수가 몰리면 이름표를 아래·위·오른쪽·왼쪽 중 겹치지 않는 자리로 옮긴다 (`Replay/NameLayout.cs`). 재생/일시정지, 1x·2x·4x·10x, 쿼터 이동, 끝으로 버튼과 최근 중계 3줄
- 홈은 전반에 오른쪽 골대, 후반·연장에 왼쪽 골대를 공격한다. 위치는 이벤트의 구역(`CourtZone`)과 포지션별 기본 대형에서 정하고 사이를 이동시킨다 (`Replay/CourtLayout.cs`)
- 메뉴 `Basketball/Create Home Scene`, `Basketball/Create Replay Scene`, `Basketball/Sync Data`
- Windows 실행 파일: 메뉴 `Basketball/Build Windows` 또는 `Unity.exe -batchmode -quit -projectPath unity -executeMethod Basketball.Unity.Editor.BuildTools.BuildFromCommandLine` → `unity/Builds/Windows/BasketballManager.exe` (git 제외). data/를 먼저 복사해 넣는다. 빌드 점검은 `BasketballManager.exe -smokeTest -logFile player.log` (타이틀 → 3경기 → 모든 화면 → 저장·불러오기 후 로그에 `SMOKE OK`, 종료 코드 0). 세이브는 `%USERPROFILE%\AppData\LocalLow\sisibo\Basketball Manager\saves`. 화면은 기본 1920×1080 창(크기 조절 가능), Alt+Enter 전체 화면은 모니터 원래 해상도로 그린다 (`UI/DisplayMode.cs`). Unity는 마지막 창 크기를 레지스트리 `HKCU\Software\sisibo\Basketball Manager`에 기억한다
- 테스트: Test Runner의 EditMode, 또는 배치 모드 `Unity.exe -batchmode -projectPath unity -runTests -testPlatform EditMode -testResults results.xml`
- 스크린샷: `Unity.exe -batchmode -quit -projectPath unity -executeMethod Basketball.Unity.Editor.ReplaySceneTools.CaptureFromCommandLine -replayShot out.png -replayAt 1500` (경기 시간 초). 홈 화면은 `-executeMethod Basketball.Unity.Editor.HomeSceneTools.CaptureFromCommandLine -homeShot out.png -homeTheme "다크" -homeGames 12` (일정 화면은 `-homePage Schedule`, 경기 준비 화면은 `-homePage GamePlan -homeCards RunAndGun`(첫 카드를 팀 기조로), 타이틀은 `-title 1 -titleTeam LOU`, 저장 화면은 `-homePage Saves`, FA 영입 탭은 `-homePage Roster -rosterTab FreeAgents`, 관전 화면은 `-watchAt 1500 [-watchCard RunAndGun]`(그 시각에 작전 타임), 경기 진행 화면은 `-progressAt 0.5`, 그 밖에 `-standingsTab`·`-tradeDemo`·`-offseason`)

아직 없는 것: 6단계(로스터 편집·임포트). 시즌 중 영입 계약은 남은 기간 비례(프로레이트) 없이 최저 연봉 1년 전액이다.

## 실행

```bash
dotnet test
```

```bash
dotnet run --project src/Basketball.Cli -- stats --games 1000
```

```bash
dotnet run --project src/Basketball.Cli -- game --pack fictional --home LAS --away BOS --seed 7 --home-cards three --events game.json
```

```bash
dotnet run --project src/Basketball.Cli -- game --pack fictional --home LAS --away BOS --home-first run --home-second three --away-live run@q4-6:00
```

```bash
dotnet run --project src/Basketball.Cli -- season --pack fictional --seed 1
```

명령: `teams`, `roster --team ABR`, `game`, `stats`, `season --games 82|41|20`. 공통 옵션 `--pack fictional|parody|<path.json>`, `--league-seed N`, `--teams N`(짝수, 동·서부에서 번갈아 고름).

## 시즌

- 일정: 서클 방식 라운드로빈. 82경기면 모든 상대와 2~3번, 홈·원정 41±1, 백투백 포함
- 순위: 승률 → 2팀 동률은 상대 전적 → 컨퍼런스 승률 → 득실차
- 플레이오프: 컨퍼런스별 8팀(작은 리그는 자동 축소), 7전 4선승, 2-2-1-1-1 홈, 이틀에 한 경기
- 컨디션: 뛴 시간만큼 줄고 매일 회복한다. 낮으면 신체 능력치(스피드·점프 등)가 크게, 기술 능력치가 조금 떨어지고 경기 시작 체력도 낮다. 상수는 `Game/Condition.cs`, `Seasons/ConditionTracker.cs`
- 부상: 포제션마다 코트 위 선수에게 판정 (컨디션이 낮을수록 위험). 다치면 바로 교체되고 그 경기에 돌아오지 않는다. 결장은 소속 팀 경기 수로 센다 (55%는 1~3경기, 드물게 시즌 아웃). `--injuries off`로 끌 수 있다. 상수는 `Game/Injuries.cs`
## 오프시즌 (career 모드)

```bash
dotnet run --project src/Basketball.Cli -- career --pack fictional --team LAS --seasons 3
```

시즌 중에는 프리시즌과 트레이드 마감일에 멈춘다. `plan <전반> <후반>`(작전 카드), `training <focus> <강도>`, `trade "팀" "줄 선수" "받을 선수"` → `confirm`, `standings`, `save [파일]`, `go`. 시즌 시작 때 구단주 목표, 끝날 때 평가가 나온다.

저장한 지점에서 이어 하려면 `career --load career-save.json` (`--seasons`는 다시 지정). 세이브는 시즌 시작 때 리그와 그 뒤 사람의 결정(작전·훈련·트레이드)을 담고, 불러올 때 같은 날까지 다시 진행한다. 시뮬이 결정론적이라 저장하지 않고 계속한 것과 결과가 같다. 그래서 경기 상수(`SimTuning`)를 바꾸면 진행 중이던 시즌의 세이브는 다른 결과로 이어진다. 오프시즌 도중에는 저장할 수 없다 (다음 프리시즌에 저장). 형식은 `Saves/SaveModels.cs`, 파일 입출력은 `Sim.IO/SaveGameFile.cs`.

구단주 평가:

- 목표: 로테이션 8명 평균 OVR 리그 순위로 정한다. 1~6위 Contend(시리즈 1번 이상 승리), 7~16위 Playoffs(진출), 나머지 Rebuild(승률 .300 이상, 사치세 없음)
- 신뢰도: 60에서 시작해 0~100. 우승 +35, 목표 달성 +10~+30, 실패 −12~−30. 우승 경쟁 팀이 아닌데 사치세가 3천만 달러를 넘으면 −10. 20 미만이면 경질되고 커리어가 끝난다 (`Seasons/Owner.cs`)

나머지 29팀은 AI다. 경기마다 상대를 보고 전·후반 카드를 고르고, 6점 이상 지고 있으면 3·4쿼터 시작 때 상대 카드를 받아치는 카드를 낸다 (`Coaching/AiCoach.cs`). 마감일 전까지 2주마다 리빌딩 팀의 베테랑과 우승 경쟁 팀의 유망주를 바꾸는 트레이드를 시도한다 (`Coaching/AiTrades.cs`).

훈련은 정규 시즌 동안 매주 반영된다. 집중 분야 능력치가 오르는 만큼 나머지가 조금 내려간다 (Balanced는 변화 없음, 젊을수록 많이 변한다). Hard는 1.5배지만 컨디션 −3%에 경기 중 부상 위험 ×1.25, Light는 0.5배에 컨디션 +3% (`Seasons/Training.cs`).

사기(0~100, `morale` 명령)는 따로 저장하지 않고 시즌 기록에서 구한다: 기대 출전 시간(이번 시즌 리그에서 팀 내 OVR 순위가 같은 선수들의 평균) 대비 실제 출전 시간 ±, 팀 승률 ±. 계약이 끝난 선수는 FA에서 원소속 팀 제안을 사기만큼 더 쳐준다 (50이면 +5%, 25 미만이면 오히려 감점). AI 감독은 작전을 고를 때 부상자를 빼고 양 팀을 본다 (`Seasons/Morale.cs`).

시즌을 치른 뒤 오프시즌을 직접 운영한다 (`help`로 명령 목록, `--auto on`이면 시즌·오프시즌 모두 멈추지 않고 AI). 순서:

1. **팀 옵션**: 다음 시즌이 옵션 해인 계약. 플레이어 옵션은 선수가 시장 가격을 보고 정한다
2. **계약 넘기기**: 만료 선수는 FA 풀로 (3시즌 이상 뛴 팀은 버드 권리 보유), 나머지 계약 1년 차감, 데드 머니 차감
3. **드래프트**: 플레이오프 탈락 팀 로터리(상위 4순위 추첨, NBA 확률표) → 성적 역순, 2라운드. 1라운드는 루키 스케일 4년(팀 옵션), 2라운드는 최소 연봉
4. **FA** (10라운드): 매 라운드 AI 팀과 내가 제안 → 선수는 받아들일 만한 제안 중 가장 좋은 조건을 고른다 (돈·기간·우승 경쟁팀·친정팀). 요구액은 라운드마다 내려간다. 계약 방식은 버드 권리 / 캡 여유 / 논택스페이어·택스페이어 MLE / 룸 예외 / 최소 연봉 중 규정에 맞는 것
5. **로스터 정리**: 13~15명으로 (넘치면 웨이브 → 데드 머니)
6. **성장·노화**: 전원 나이 +1, 젊으면 잠재력·멘탈에 따라 성장, 30대부터 신체 능력치 위주로 하락. 계약 없는 고령·저능력 선수는 은퇴

부상은 오프시즌에 모두 회복된다. 드래프트 픽 트레이드는 아직 없다

## 계약·샐러리캡·트레이드

- 규정: `data/rules/nba-2025-26.json` (캡·사치세·에이프런은 2025-26 공식 수치, 최소 연봉·루키 스케일·매칭 구간은 근사치). `--rules`로 다른 파일 지정
- 리그를 규정과 함께 생성하면(`LeagueOptions(teams, rules)`) 선수마다 계약이 붙는다. 시장 가치(`SalaryScale`, OVR 곡선) ± 노이즈, 젊은 선수 일부는 루키 스케일, 가치가 낮으면 최소 연봉. 최소 팀 연봉 미달 팀은 맞춰 올린다
- 사치세: 세금 라인 초과분을 500만 달러 구간별 누진 세율로 계산 (리피터 세율 지원)
- 트레이드 합법성: 마감일, 로스터 13~15명, 샐러리 매칭(200%+25만 / +750만 / 125%+25만), 1차 에이프런 초과 팀은 받는 연봉 ≤ 보내는 연봉, 2차 에이프런 초과 팀은 연봉 합치기 불가. 드래프트 픽·트레이드 예외(TPE)·최근 계약 선수 제한은 아직 없다
- AI 수락: 선수 가치(실력 곡선 + 나이·잠재력 + 계약 대비 가치) 차이가 기준 이상이고 사치세 증가분을 감안해도 이득일 때. 우승 경쟁 팀과 리빌딩 팀의 평가 기준이 다르다
- 시즌 중 트레이드는 `Season.EvaluateTrade` / `ExecuteTrade` (마감일 이후·플레이오프 중 불가)

```bash
dotnet run --project src/Basketball.Cli -- payroll --pack fictional --team LAS
```

```bash
dotnet run --project src/Basketball.Cli -- trade --pack fictional --team LAS --with BOS --give "Julian Kendrick" --get "Miles Zimmer,Chris Whitfield"
```

## 작전 카드 사용

카드 11장(공격: 3점 집중, 런앤건, 에이스 아이솔레이션, 포스트업 집중, 리바운드 집중 / 수비: 지역 방어, 풀코트 프레스, 박스앤원, 스위치 디펜스 / 운영: 템포 다운, 로테이션 확대)의 효과·약점·상성표·실측 승률은 [Docs/tactic-cards.md](Docs/tactic-cards.md). 다시 측정하려면 `cards --games 4000`.

- 경기 전: 전반(1·2쿼터)용 1장과 후반(3·4쿼터)용 1장을 고른다 (`TacticPlan.ByHalf`, `MaxCardsPerHalf = 1`). 연장은 후반 카드
- 경기 중: 시뮬을 볼 때(`GameSession`) 팀마다 한 번, 원하는 시점에 카드를 더 낼 수 있다 (`PlayLiveCard`). 그 하프가 끝날 때까지 적용
- 스킵(`GameSimulator.Simulate`)은 경기 중 카드 없이 끝까지 진행한다. 같은 시드에 같은 시점, 같은 카드를 쓰면 항상 같은 결과가 나온다

## 데이터 팩

이름과 구단은 코드에 없고 `data/packs/*.json`에서 읽는다.

- `fictional.json` — 가상 리그. 실제 도시에 새 구단 별명·컬러·선수 이름 (선수 능력은 real 팩에서 옮김). 마크·코트는 `unity/Assets/Resources/VirtualLeague`. 배포용 기본값
- `parody.json` — 공개판에서는 가상 리그 팩과 같은 내용 (패러디 팩은 비공개 저장소에만 둔다)

`players`에 넣은 선수는 지정한 팀에 배치되고, 능력치는 `tier`(superstar/star/starter/role/bench)와 `strengths`/`weaknesses`로 생성된다. 나머지 로스터는 `firstNames`/`lastNames`로 자동 생성된다.

## 튜닝

경기 상수는 `src/Basketball.Sim/Game/SimTuning.cs` 한 곳에 있다. 목표(브리프 5.2)와 검증은 `CalibrationTests`, 현재 값은 `stats` 명령으로 확인한다.

## 작전 카드 추가

1. `Game/Tactics.cs`의 `TacticCardId`에 항목 추가
2. `TacticCatalog.All`에 이름·효과·보정치(`TacticModifiers`) 추가
3. 기존 보정치 종류로 표현이 안 될 때만 `TacticModifiers`에 필드를 늘리고 시뮬에서 읽는다
4. 상성이 있으면 `TacticCatalog.Matchups`에 추가하고, `Coaching/AiCoach.cs`의 선택 점수·`LiveCounter`, CLI의 `TacticArgs.ParseCard`를 갱신한다
5. `cards` 명령으로 단독 승률이 ±2%p 안인지 확인하고 `Docs/tactic-cards.md`를 다시 만든다
