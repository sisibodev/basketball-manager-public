# 캡처 · 영상 목록

공개용이므로 **반드시 가상 리그**로 찍습니다. 가장 안전한 방법은 공개판 빌드(`-edition public`)로 새 커리어를 만들어 찍는 것입니다.
찍은 파일은 `Docs/portfolio/media/`에 아래 파일 이름으로 둡니다.

## 만든 것 (2026-12-01, 에디터 배치 캡처 · 가상 리그)

- 스크린샷 8장: `title` · `player-home` · `game-court` · `result` · `offer` · `awards` · `my-plays` · `retirement`
- GIF 6개: `hero-game.gif`(크로스오버 → 미드레인지 → 리바운드, 4초) · 기술별 4초씩 `skill-stepback` · `skill-hook` · `skill-eurostep` · `skill-spin` · `skill-turnaround` (그 기술이 나온 하프코트만 잘라 키움, 스핀은 선수 둘레만 0.5배속)
- 소개 영상 초안: `portfolio-trailer.mp4` (1분 15초, 화면 캡처 + 경기 장면 15초 + 기술 5가지 20초 + 자막 · 소개 카드, 음악 없음)
- 빠진 것: 명예의 전당(공개판에서는 "NBA 기록판" 메뉴를 숨겼으니 공개판 설정으로 찍으면 됨), 15런처 창, 빌드 기록 · 테스트 결과 화면

다시 만들기 (`Docs/portfolio/tools/`, 결과는 `tools/out/`, git 제외):

```
tools/shot.sh title -title 1 -titleEdition public -emptySaves 1 -titlePack fictional
tools/shot.sh home -player Home -homeGames 12
tools/shot.sh seq/play -player traceplay -frames 40 -frameStep 0.1 -frameLead 2.5   # GIF용 연속 프레임
python tools/gif.py "tools/out/seq/play_*.png" hero-game.gif 20,125,1300,885 900 10
tools/shot.sh fx/stepback -player traceword -fxWord StepBack -frames 40 -frameStep 0.1 -frameLead 2.0   # Hook · EuroStep · Turnaround 같은 방식
tools/shot.sh fx/spin -player traceword -fxWord Spin -fxSkip 1 -fxIndex 1 -frames 40 -frameStep 0.05 -frameLead 1.0   # 스핀은 경로가 2피트만 휘어 0.05초 간격 · 선수 둘레만 확대 (0.5배속)
python tools/skills.py tools/out/fx media   # 기술별 GIF (자막 포함)
python tools/video.py portfolio-trailer.mp4   # imageio-ffmpeg 필요
```

`-shotPack fictional`(가상 리그)과 `-frames`·`-emptySaves`·`-player traceword -fxWord`는 `PlayerModeShots.cs`·`HomeSceneTools.cs`의 캡처 옵션입니다.

## 찍기 전 확인

- [ ] 공개판 빌드 · 가상 리그 커리어인지 (명예의 전당 · 기록판 · 은퇴 소식까지 게임이 만든 이름만 보이는지)
- [ ] 지인 전용 기능 표시(업데이트 알림, 서버 선수)가 안 보이는지
- [ ] 1920×1080 창, 기본 테마 "코트 우드"

## 스크린샷 (PNG)

| 파일 이름 | 화면 | 보여 줄 것 |
|---|---|---|
| `title.png` | 타이틀 | 게임 첫인상 |
| `player-home.png` | 내 선수 홈 | 훈련 3칸 · 다음 경기 · 추천 칸 |
| `game-court.png` | 경기 화면 (코트) | 10명 좌표 · 스코어보드 · 중계 |
| `result.png` | 경기 결과 | 쿼터 점수 · 박스 스코어 · 수훈 선수 |
| `offer.png` | 계약 오퍼 · 감독 면담 | 커리어 선택의 무게 |
| `awards.png` | 시상식 (MVP 등) | 연출 |
| `retirement.png` | 은퇴식 | 시즌별 카드 · 트로피 |
| `hall-of-fame.png` | 명예의 전당 | 장기 플레이 결과 |
| `launcher.png` | 15런처 창 | 게임 목록 · 업데이트 버튼 · 패치노트 |
| `build-times.png` | `Docs/build-times.csv` 또는 배포 스크립트 출력 | 단계별 시간 · "지난번 대비" 경고 |
| `tests.png` | Unity Test Runner 또는 `dotnet test` 결과 | 테스트 수 · 전부 통과 |

에디터 배치 캡처 명령(저장소 README의 "스크린샷" 항목)도 쓸 수 있지만, 이때도 팩을 가상 리그로 지정했는지 확인합니다.

## GIF (5~8초, 600~900px 폭)

| 파일 이름 | 장면 |
|---|---|
| `hero-game.gif` | 경기 화면 대표 장면 — 픽앤롤 → 슛 (README 맨 위) |
| `skill-*.gif` | 스텝백 · 훅슛 · 유로스텝 · 스핀 무브 · 턴어라운드 점퍼 (만듦) |
| `three-seconds.gif` | 공격 3초를 의식해 페인트에서 나가는 움직임 (규칙 판정 예) |
| `my-plays.gif` | "내 플레이 보기" — 장면 종류 체크 → 그 장면만 재생 |

도구: ScreenToGif(무료) 또는 OBS 녹화 → ffmpeg 변환
`ffmpeg -i clip.mp4 -vf "fps=15,scale=900:-1:flags=lanczos" clip.gif`

## 플레이 영상 (1~2분)

| 시간 | 장면 | 자막 (예) |
|---|---|---|
| 0:00~0:08 | 타이틀 → 새 커리어, 내 선수 만들기 | "내 선수 한 명으로 은퇴까지" |
| 0:08~0:20 | 드래프트 → 선수 홈 · 훈련 칸 고르기 | "훈련을 골라 능력치를 키웁니다" |
| 0:20~0:50 | 경기 화면: 픽앤롤 · 스텝백 · 훅슛 · 유로스텝 · 스핀 무브 · 턴어라운드 | "10명의 좌표를 0.5초마다 계산하는 위치 기반 시뮬" |
| 0:50~1:00 | "내 플레이 보기"로 내 장면만 | "같은 좌표 기록을 그대로 다시 재생" |
| 1:00~1:15 | 결과 → 시상식 | |
| 1:15~1:30 | 계약 오퍼 · 노화 → 은퇴 선택 → 은퇴식 트로피 | "커리어 20시즌" |
| 1:30~1:45 | (개발) 배포 스크립트 실행 화면 → 15런처 업데이트 | "테스트 2,000개 · 원클릭 배포 · 자동 업데이트" |
| 1:45~1:55 | (개발) 작업 목록 · 시뮬 비교표 한 장 | "사람이 방향을 정하고 AI가 구현과 근거 수치를 냅니다" |

만드는 방법:
1. **녹화:** OBS Studio, 1920×1080 · 60fps, 게임 창만 캡처. 장면별로 따로 녹화하면 편집이 쉽습니다. 긴 커리어 장면(은퇴식)은 미리 키워 둔 가상 리그 세이브를 씁니다.
2. **편집:** Clipchamp(Windows 기본) 또는 DaVinci Resolve(무료). 자막은 위 표의 문장을 짧게, 배경 음악은 저작권 없는 것만.
3. **올리기:** YouTube "일부 공개"로 올리고 README와 포트폴리오 문서에 링크. 올리기 전에 처음부터 끝까지 한 번 더 봅니다.

## 공개 저장소 반영 순서 (참고)

1. 이 폴더의 `README.md`를 다듬어 확정 → 공개판 README로 쓸지 결정 (지금 저장소 README는 개발 문서라 그대로 두고, 내보내기 때 바꾸는 방식을 추천).
2. `media/`에 캡처 넣기 → 비공개 저장소에 커밋.
3. `tools/export-public.ps1 -DryRun`으로 확인 → 내보내기 → 공개 저장소 push는 직접.
   공개 저장소의 마지막 내보내기는 2026-11-15라, 그 뒤 작업도 함께 들어갑니다.
