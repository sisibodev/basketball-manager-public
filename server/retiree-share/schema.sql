-- 은퇴 선수 공유 서버 D1 표. 처음 한 번: npx wrangler d1 execute retiree-share --remote --file=schema.sql
CREATE TABLE IF NOT EXISTS retirees (
  id TEXT PRIMARY KEY,          -- 게임이 만든 Id (GUID)
  nickname TEXT NOT NULL,       -- 올린 사람 닉네임
  payload TEXT NOT NULL,        -- 검사를 통과한 선수 JSON
  key_hash TEXT NOT NULL,       -- 올린 키의 해시 앞 32자 (키 자체는 남기지 않는다)
  uploaded_at TEXT NOT NULL     -- ISO-8601 UTC
);
CREATE INDEX IF NOT EXISTS retirees_uploaded_at ON retirees (uploaded_at);

-- 올리기 키마다 하루(UTC) 올린 수
CREATE TABLE IF NOT EXISTS upload_counts (
  key_hash TEXT NOT NULL,
  day TEXT NOT NULL,            -- 2026-11-20
  count INTEGER NOT NULL,
  PRIMARY KEY (key_hash, day)
);
