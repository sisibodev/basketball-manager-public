# 은퇴 선수 공유 서버 (작업 69)

은퇴한 내 선수를 올리고, 다른 사람의 게임이 그 목록을 받아 드래프트에 19세 신인으로 내보낸다.
Cloudflare Workers + D1 무료 요금제로 돌린다 (지인 몇십 명 · 선수 수백 명 규모).

| 길 | 하는 일 |
|---|---|
| `GET /retirees` | 올라온 선수 목록 전체 (`{ count, retirees: [...] }`). 게임이 타이틀 화면에서 한 번 받는다 |
| `POST /retirees` | 선수 하나 올리기. 헤더 `X-Upload-Key` = 올리기 키. 같은 Id를 다시 올리면 그대로 성공(중복) |
| `DELETE /retirees/<id>` | 지우기. 헤더 `Authorization: Bearer <관리자 키>` |

- 검사: 닉네임 한글·영문·숫자 1~12자, 이름 16자 이내, 포지션 PG/SG/SF/PF/C, 키 150~240, 주특기 3개 · 스킬 8개 이내, 본문 4KB 이내.
- 올리기 키 하나당 하루(UTC) 30명까지 (`wrangler.toml`의 `DAILY_UPLOAD_LIMIT`).
- 올리기 키 · 관리자 키는 저장소에 없다. Cloudflare 비밀 값과 내 PC의 `%USERPROFILE%\.game-release\`에만 둔다.

## 계정 없이 시험

```
cd server/retiree-share
npm test
```

Node 22.5 이상이면 설치 없이 돈다 (Node 내장 SQLite로 D1을 흉내 낸다).

## 처음 한 번 설정 (사용자가 직접)

1. https://dash.cloudflare.com 에서 Cloudflare 계정을 만든다 (무료).
2. 로그인: `cd server/retiree-share` 후 `npx wrangler login` (브라우저가 열리면 허락).
3. 데이터베이스 만들기: `npx wrangler d1 create retiree-share`
   - 나오는 `database_id`를 `wrangler.toml`의 `REPLACE_WITH_DATABASE_ID` 자리에 넣는다.
4. 표 만들기: `npx wrangler d1 execute retiree-share --remote --file=schema.sql`
5. 비밀 값 넣기 (긴 무작위 글자. 예: PowerShell `[guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')`):
   - `npx wrangler secret put UPLOAD_KEYS` → 올리기 키 (게임 지인 빌드에 들어간다)
   - `npx wrangler secret put ADMIN_KEY` → 관리자 키 (지우기용, 게임에는 넣지 않는다)
6. 올리기: `npx wrangler deploy` → 주소 `https://retiree-share.<내 이름>.workers.dev` 가 나온다.
7. 지인 빌드가 읽을 파일 두 개를 만든다 (저장소 밖, 한 줄씩):
   - `%USERPROFILE%\.game-release\share-server.url` ← 6의 주소 (예: `https://retiree-share.example.workers.dev`)
   - `%USERPROFILE%\.game-release\share-upload.key` ← 5의 올리기 키
   - 둘 다 있으면 지인 빌드(`tools/release-friends.ps1` → Unity `-edition friends`)가 `StreamingAssets/retiree-share.json`을 만들어 넣고, 빌드가 끝나면 지운다. 하나라도 없으면 게임에서 이 기능이 보이지 않는다. 내 빌드 · 공개판에는 넣지 않는다.

## 관리

- 선수 지우기: `curl -X DELETE -H "Authorization: Bearer <관리자 키>" https://<주소>/retirees/<id>`
- 목록 보기: `curl https://<주소>/retirees`
- 로그: `npx wrangler tail`
- 올리기 키를 바꾸려면 `UPLOAD_KEYS`에 새 키를 쉼표로 더하고(옛 빌드도 잠시 올릴 수 있게), 새 지인 빌드를 낸 뒤 옛 키를 뺀다.
