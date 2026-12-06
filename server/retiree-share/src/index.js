// 은퇴 선수 공유 서버 (Cloudflare Workers + D1). 길은 셋뿐이다:
//   GET    /retirees        올라온 선수 목록 전체 (게임이 타이틀 화면에서 한 번 받는다)
//   POST   /retirees        은퇴 선수 하나 올리기 (헤더 X-Upload-Key = 지인 빌드에 든 올리기 키)
//   DELETE /retirees/:id    지우기 (헤더 Authorization: Bearer <ADMIN_KEY>, 관리자만)
// 비밀 값(UPLOAD_KEYS, ADMIN_KEY)은 wrangler secret으로만 넣는다. 코드와 저장소에는 없다
import { MAX_BODY_BYTES, validateRetiree } from './validate.js';

const DEFAULT_DAILY_LIMIT = 30;   // 올리기 키 하나가 하루(UTC)에 올릴 수 있는 수
const MAX_LIST = 2000;

function json(status, data) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' },
  });
}

async function sha256Hex(text) {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

// 올리기 키 확인: 맞으면 그 키의 해시(하루 제한 칸)를, 아니면 null. 키는 해시끼리 비교한다
async function uploadKeyHash(request, env) {
  const given = request.headers.get('x-upload-key') ?? '';
  if (given.length === 0 || given.length > 200) return null;
  const keys = String(env.UPLOAD_KEYS ?? '').split(',').map((k) => k.trim()).filter((k) => k.length > 0);
  const givenHash = await sha256Hex(given);
  for (const key of keys) {
    if ((await sha256Hex(key)) === givenHash) return givenHash.slice(0, 32);
  }
  return null;
}

async function isAdmin(request, env) {
  const admin = String(env.ADMIN_KEY ?? '');
  const auth = request.headers.get('authorization') ?? '';
  if (admin.length === 0 || !auth.startsWith('Bearer ')) return false;
  return (await sha256Hex(auth.slice('Bearer '.length))) === (await sha256Hex(admin));
}

function rowToEntry(row) {
  return { ...JSON.parse(row.payload), uploadedAt: row.uploaded_at };
}

async function list(env) {
  const { results } = await env.DB.prepare(
    'SELECT payload, uploaded_at FROM retirees ORDER BY uploaded_at DESC, id LIMIT ?',
  ).bind(MAX_LIST).all();
  const retirees = (results ?? []).map(rowToEntry);
  return json(200, { count: retirees.length, retirees });
}

async function readBody(request) {
  const text = await request.text();
  if (new TextEncoder().encode(text).length > MAX_BODY_BYTES) return { status: 413, error: 'body too large' };
  try {
    return { body: JSON.parse(text) };
  } catch {
    return { status: 400, error: 'body is not JSON' };
  }
}

async function upload(request, env, now) {
  const keyHash = await uploadKeyHash(request, env);
  if (keyHash === null) return json(401, { error: 'upload key is missing or wrong' });
  const read = await readBody(request);
  if (read.error) return json(read.status, { error: read.error });
  const checked = validateRetiree(read.body);
  if (checked.error) return json(400, { error: checked.error });
  const entry = checked.value;

  // 같은 Id를 다시 올리면(응답을 못 받고 다시 누른 경우) 그대로 성공으로 본다. 하루 제한에 세지 않는다
  const existing = await env.DB.prepare('SELECT payload, uploaded_at FROM retirees WHERE id = ?').bind(entry.id).first();
  if (existing) return json(200, { ok: true, duplicate: true, retiree: rowToEntry(existing) });

  const day = now.toISOString().slice(0, 10);
  const limit = Number.parseInt(env.DAILY_UPLOAD_LIMIT ?? '', 10) || DEFAULT_DAILY_LIMIT;
  const counted = await env.DB.prepare('SELECT count FROM upload_counts WHERE key_hash = ? AND day = ?').bind(keyHash, day).first();
  if ((counted?.count ?? 0) >= limit) return json(429, { error: 'daily upload limit reached' });

  const uploadedAt = now.toISOString();
  await env.DB.batch([
    env.DB.prepare('INSERT INTO retirees (id, nickname, payload, key_hash, uploaded_at) VALUES (?, ?, ?, ?, ?)')
      .bind(entry.id, entry.nickname, JSON.stringify(entry), keyHash, uploadedAt),
    env.DB.prepare('INSERT INTO upload_counts (key_hash, day, count) VALUES (?, ?, 1) ON CONFLICT (key_hash, day) DO UPDATE SET count = count + 1')
      .bind(keyHash, day),
  ]);
  return json(201, { ok: true, duplicate: false, retiree: { ...entry, uploadedAt } });
}

async function remove(request, env, id) {
  if (!(await isAdmin(request, env))) return json(401, { error: 'admin key is missing or wrong' });
  const result = await env.DB.prepare('DELETE FROM retirees WHERE id = ?').bind(id).run();
  return json(200, { deleted: (result?.meta?.changes ?? 0) > 0 });
}

export async function handle(request, env, now = new Date()) {
  const url = new URL(request.url);
  const path = url.pathname.replace(/\/+$/, '');
  try {
    if (path === '/retirees') {
      if (request.method === 'GET') return await list(env);
      if (request.method === 'POST') return await upload(request, env, now);
      return json(405, { error: 'method not allowed' });
    }
    const match = /^\/retirees\/([A-Za-z0-9-]{1,64})$/.exec(path);
    if (match) {
      if (request.method === 'DELETE') return await remove(request, env, match[1]);
      return json(405, { error: 'method not allowed' });
    }
    return json(404, { error: 'not found' });
  } catch (err) {
    console.error('retiree-share failed', request.method, path, err);   // Workers 로그 (wrangler tail)
    return json(500, { error: 'server error' });
  }
}

export default {
  fetch: (request, env) => handle(request, env),
};
