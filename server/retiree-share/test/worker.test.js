// 서버 길 셋(목록 · 올리기 · 지우기)과 검사 · 키 · 하루 제한. 실행: npm test (계정 · 설치 없이 Node 22.5+)
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { handle } from '../src/index.js';
import { validateRetiree } from '../src/validate.js';
import { fakeD1 } from './d1-fake.js';

const UPLOAD_KEY = 'test-upload-key';
const ADMIN_KEY = 'test-admin-key';
const NOW = new Date('2026-11-20T09:15:00.000Z');

function env(extra = {}) {
  return { DB: fakeD1(), UPLOAD_KEYS: `old-key, ${UPLOAD_KEY}`, ADMIN_KEY, DAILY_UPLOAD_LIMIT: '3', ...extra };
}

function retiree(over = {}) {
  return {
    id: '5f1c9a2e-0b7d-4c55-9a51-2f6c0e8d1a33', nickname: '파워차', firstName: '', lastName: '강도윤',
    primary: 'SG', secondary: null, heightCm: 196, strengths: ['Three', 'Speed', 'IQ'], skills: ['InsideFinisher', 'Clutch'],
    peakOvr: 99, seasons: 19, mvps: 1, titles: 2, ...over,
  };
}

function post(e, body, key = UPLOAD_KEY, now = NOW) {
  const headers = { 'content-type': 'application/json' };
  if (key !== null) headers['x-upload-key'] = key;
  const text = typeof body === 'string' ? body : JSON.stringify(body);
  return handle(new Request('https://share.test/retirees', { method: 'POST', headers, body: text }), e, now);
}

const get = (e) => handle(new Request('https://share.test/retirees'), e);

test('empty list at first', async () => {
  const res = await get(env());
  assert.equal(res.status, 200);
  assert.deepEqual(await res.json(), { count: 0, retirees: [] });
});

test('upload then list shows the player with uploadedAt, newest first', async () => {
  const e = env();
  assert.equal((await post(e, retiree())).status, 201);
  assert.equal((await post(e, retiree({ id: 'aaaaaaaa-2', lastName: '이서준' }), UPLOAD_KEY, new Date('2026-11-20T10:00:00Z'))).status, 201);
  const body = await (await get(e)).json();
  assert.equal(body.count, 2);
  assert.equal(body.retirees[0].lastName, '이서준');
  assert.equal(body.retirees[1].lastName, '강도윤');
  assert.equal(body.retirees[1].uploadedAt, NOW.toISOString());
  assert.equal(body.retirees[1].nickname, '파워차');
  assert.equal(body.retirees[1].keyHash, undefined);
});

test('same id again is a duplicate success and not counted', async () => {
  const e = env({ DAILY_UPLOAD_LIMIT: '1' });
  assert.equal((await post(e, retiree())).status, 201);
  const again = await post(e, retiree());
  assert.equal(again.status, 200);
  assert.equal((await again.json()).duplicate, true);
  assert.equal((await (await get(e)).json()).count, 1);
});

test('missing or wrong upload key is 401', async () => {
  const e = env();
  assert.equal((await post(e, retiree(), null)).status, 401);
  assert.equal((await post(e, retiree(), 'nope')).status, 401);
  assert.equal((await post(env({ UPLOAD_KEYS: '' }), retiree())).status, 401);
});

test('daily limit per key is 429, next day works again', async () => {
  const e = env();
  for (let i = 0; i < 3; i++) assert.equal((await post(e, retiree({ id: `limit-id-${i}` }))).status, 201);
  assert.equal((await post(e, retiree({ id: 'limit-id-9' }))).status, 429);
  assert.equal((await post(e, retiree({ id: 'limit-id-9' }), UPLOAD_KEY, new Date('2026-11-21T00:00:01Z'))).status, 201);
});

test('bad body: not JSON 400, too large 413, invalid fields 400', async () => {
  const e = env();
  assert.equal((await post(e, '{nope')).status, 400);
  assert.equal((await post(e, retiree({ lastName: 'x'.repeat(5000) }))).status, 413);
  const bad = await post(e, retiree({ nickname: '열세글자가넘는닉네임입니다아' }));
  assert.equal(bad.status, 400);
  assert.match((await bad.json()).error, /nickname/);
  assert.equal((await (await get(e)).json()).count, 0);
});

test('validator rules', () => {
  assert.ok(validateRetiree(retiree()).value);
  assert.ok(validateRetiree(retiree({ nickname: 'Power12' })).value);
  assert.ok(validateRetiree(retiree({ nickname: '가나다라마바사아자차카타' })).value);   // 12자
  const bad = [
    { nickname: '' }, { nickname: '가나다라마바사아자차카타파' }, { nickname: '파워 차' }, { nickname: '<b>' },
    { id: 'short' }, { id: 'has space in it' }, { lastName: '' }, { lastName: '   ' }, { lastName: '<script>' },
    { primary: 'XX' }, { secondary: 'G' }, { heightCm: 100 }, { heightCm: 196.5 }, { peakOvr: 500 },
    { strengths: ['A', 'B', 'C', 'D'] }, { skills: ['Bad Name'] }, { skills: 'Clutch' }, { mvps: -1 }, { titles: '2' },
  ];
  for (const over of bad) assert.ok(validateRetiree(retiree(over)).error, JSON.stringify(over));
  assert.ok(validateRetiree(null).error);
  assert.ok(validateRetiree([]).error);
});

test('stored payload keeps only known fields', async () => {
  const e = env();
  await post(e, retiree({ extra: 'x'.repeat(100), admin: true }));
  const [entry] = (await (await get(e)).json()).retirees;
  assert.equal(entry.extra, undefined);
  assert.equal(entry.admin, undefined);
});

test('admin delete needs the admin key', async () => {
  const e = env();
  await post(e, retiree());
  const del = (key) => handle(new Request(`https://share.test/retirees/${retiree().id}`, {
    method: 'DELETE', headers: key ? { authorization: `Bearer ${key}` } : {},
  }), e);
  assert.equal((await del(null)).status, 401);
  assert.equal((await del(UPLOAD_KEY)).status, 401);
  const ok = await del(ADMIN_KEY);
  assert.equal(ok.status, 200);
  assert.deepEqual(await ok.json(), { deleted: true });
  assert.equal((await (await get(e)).json()).count, 0);
  assert.deepEqual(await (await del(ADMIN_KEY)).json(), { deleted: false });
});

test('unknown paths and methods', async () => {
  const e = env();
  assert.equal((await handle(new Request('https://share.test/'), e)).status, 404);
  assert.equal((await handle(new Request('https://share.test/retirees', { method: 'PUT' }), e)).status, 405);
  assert.equal((await handle(new Request('https://share.test/retirees/abc'), e)).status, 405);
});
