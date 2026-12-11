# 농구 선수 매니저

> 내 선수 한 명을 만들어 드래프트부터 은퇴까지 커리어를 보내는 농구 게임. Unity 6 · C#.
> 혼자, AI 코딩 도구(Claude Code)와 함께 한 달 동안 만들고 지인 배포로 운영했습니다.

![경기 화면](Docs/portfolio/media/hero-game.gif)

**[게임 다운로드 (Windows)](https://github.com/sisibodev/basketball-manager-public/releases/latest)** · **[포트폴리오 문서](Docs/portfolio/portfolio.md)** · [개발 문서](Docs/development.md) · [소개 영상 (1분 15초)](Docs/portfolio/media/portfolio-trailer.mp4) · [플레이 영상 (2분 33초)](https://github.com/sisibodev/basketball-manager-public/releases/download/v1.18.202611222/BasketballManager-gameplay.mp4)

## 하이라이트

- **결정론 시뮬 코어** — 외부 의존성 없는 순수 C# 라이브러리. 정수 연산 + 자체 난수로 같은 시드면 같은 경기. 세이브는 시작 상태 + 결정 기록만 담고 다시 시뮬해 복원합니다.
- **위치 기반 가중치 시뮬** — 코트 위 10명의 좌표를 0.5초마다 진행하고, 선수마다 슛 · 패스 · 돌파 · 기다리기를 상황 가중치로 골라 움직임에서 결과가 나옵니다. 탑뷰로 재현할 수 있는 기술(스핀 무브 · 유로스텝 · 핸드오프 …)을 골라 넣었고, 경기 화면은 그 좌표를 그대로 재생합니다.
- **규칙 판 1~43** — 계산 공식을 바꿀 때마다 판을 올려 옛 세이브는 옛 규칙 그대로.
- **측정 먼저 한 최적화** — 프레임당 할당 테스트를 먼저 만들고 고침. 벤치 화면 312KB → 104KB/프레임, 5.0 → 2.3ms.
- **테스트 2,000개 이상 + 원클릭 배포** — 시뮬 1,356 · Unity 715. 작업 중엔 바꾼 곳 테스트만, 배포 빌드 때 전체 테스트. 빌드 · 스모크 테스트 · 패치노트 · 업로드를 스크립트 하나로, 단계별 시간 급증 경고.
- **직접 만든 런처** — 지인 플레이테스트용. 파일별 해시를 비교해 바뀐 파일만 받기 (200MB → 0.6MB), 서명 확인 · 되돌리기.
- **AI 협업 방식** — 플레이테스트 → 작업 목록 → 시안 → 병렬 구현 → 시뮬 대량 검증 → 배포. 사람이 결정하고 AI가 실행과 근거 수치를 냅니다.

| 숫자로 보기 | |
|---|---|
| 기간 · 커밋 | 32일 · 278개 |
| 코드 | 시뮬 2.6만 줄 · Unity 4.8만 줄 · 테스트 3.5만 줄 |
| 지인 배포 | 29회 (자체 런처 자동 업데이트) |

## 스크린샷

| | |
|---|---|
| ![선수 홈](Docs/portfolio/media/player-home.png) | ![경기 결과](Docs/portfolio/media/result.png) |
| 선수 홈 — 훈련 · 일정 · 추천 | 경기 결과 — 박스 스코어 · 수훈 선수 |
| ![계약 오퍼](Docs/portfolio/media/offer.png) | ![시즌 시상식](Docs/portfolio/media/awards.png) |
| 계약 오퍼 — 팀마다 연봉 · 역할 · 기조 비교 | 시즌 시상식 — MVP 투표 결과 |
| ![내 플레이 보기](Docs/portfolio/media/my-plays.png) | ![은퇴식](Docs/portfolio/media/retirement.png) |
| 내 플레이 보기 — 내 장면만 골라 재생 | 은퇴식 — 영구결번 |

### 탑뷰로 재현한 기술

농구 기술 중 **위에서 내려다봐도 움직임으로 구분되는 것**만 골라 구현을 요청했습니다. 위치 기반 시뮬이 고른 동작이 좌표 그대로 재생되고, 기술 이름은 글자로 함께 뜹니다.

| | |
|---|---|
| ![스텝백](Docs/portfolio/media/skill-stepback.gif) | ![훅슛](Docs/portfolio/media/skill-hook.gif) |
| ![유로스텝](Docs/portfolio/media/skill-eurostep.gif) | ![스핀 무브](Docs/portfolio/media/skill-spin.gif) |
| ![턴어라운드 점퍼](Docs/portfolio/media/skill-turnaround.gif) | |

## 구조

```
src/Basketball.Sim      시뮬 코어 (netstandard2.1, 의존성 없음, 결정론)
  ├─ Core               난수(PCG32) · 정수 연산 · 해시
  ├─ Game · SpatialSim  확률 시뮬 · 위치 기반 시뮬
  ├─ Seasons            일정 · 순위 · 플레이오프 · 규칙 판
  ├─ PlayerMode         내 선수 커리어 (훈련 · 성장 · 계약 · 은퇴)
  └─ Saves · Replay     세이브 검증 · 재생 프레임
src/Basketball.Sim.IO   데이터 팩 로더 (.NET 8)
src/Basketball.Cli      개발용 CLI (리그 대량 시뮬 · 비교)
tests/                  xUnit 시뮬 테스트
unity/                  Unity 6 클라이언트 (시뮬 코어를 로컬 패키지로 사용)
server/retiree-share    은퇴 선수 공유 서버 (Cloudflare Workers + D1)
```

```
 Unity 클라이언트 ──(같은 소스, 로컬 패키지)──▶ Basketball.Sim ◀── xUnit 테스트 · CLI (.NET 8)
        │                                         │
        └─ 좌표 기록 재생 ◀── 위치 기반 시뮬 trace ─┘
```

## 실행

- 바로 해 보기: [Releases](https://github.com/sisibodev/basketball-manager-public/releases/latest)에서 Windows용 zip을 받아 압축을 풀고 `BasketballManager.exe` 실행.
- Unity 6000.3.11f1로 `unity/`를 열고 `Assets/Scenes/Home.unity`에서 Play.
- 시뮬 테스트: `dotnet test tests/Basketball.Sim.Tests -c Release`
- 리그 비교 시뮬: `dotnet run --project src/Basketball.Cli -c Release -- compare --pack fictional --games 1000 --seed 7`

선수 · 팀 이름은 모두 게임이 만든 가상의 이름입니다.
