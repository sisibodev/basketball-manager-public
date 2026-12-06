// 올린 은퇴 선수 한 줄 검사 (게임 쪽 RetireeShareJson과 같은 규칙). 통과하면 저장할 모양으로, 아니면 오류 글을 돌려준다
export const MAX_BODY_BYTES = 4096;
export const POSITIONS = ['PG', 'SG', 'SF', 'PF', 'C'];

const ID = /^[A-Za-z0-9-]{8,64}$/;
const NICKNAME = /^[가-힣A-Za-z0-9]{1,12}$/u;
const NAME_PART = /^[가-힣A-Za-z0-9 .'-]{0,16}$/u;
const ENUM_NAME = /^[A-Za-z]{1,32}$/;

const LIMITS = {
  heightCm: [150, 240],
  peakOvr: [0, 120],
  seasons: [0, 40],
  mvps: [0, 40],
  titles: [0, 40],
};

function isInt(v, [min, max]) {
  return Number.isInteger(v) && v >= min && v <= max;
}

function enumList(v, max) {
  return Array.isArray(v) && v.length <= max && v.every((s) => typeof s === 'string' && ENUM_NAME.test(s));
}

export function validateRetiree(body) {
  if (body === null || typeof body !== 'object' || Array.isArray(body)) return { error: 'body must be a JSON object' };
  const { id, nickname, firstName = '', lastName, primary, secondary = null, strengths, skills } = body;
  if (typeof id !== 'string' || !ID.test(id)) return { error: 'id: 8-64 letters, digits or -' };
  if (typeof nickname !== 'string' || !NICKNAME.test(nickname)) return { error: 'nickname: 1-12 Korean, English letters or digits' };
  if (typeof firstName !== 'string' || !NAME_PART.test(firstName)) return { error: 'firstName: up to 16 letters' };
  if (typeof lastName !== 'string' || !NAME_PART.test(lastName) || lastName.trim().length === 0) return { error: 'lastName: 1-16 letters' };
  if (!POSITIONS.includes(primary)) return { error: 'primary: PG, SG, SF, PF or C' };
  if (secondary !== null && !POSITIONS.includes(secondary)) return { error: 'secondary: PG, SG, SF, PF, C or null' };
  if (!enumList(strengths, 3)) return { error: 'strengths: up to 3 rating names' };
  if (!enumList(skills, 8)) return { error: 'skills: up to 8 skill names' };
  for (const [key, range] of Object.entries(LIMITS)) {
    if (!isInt(body[key], range)) return { error: `${key}: integer ${range[0]}-${range[1]}` };
  }
  return {
    value: {
      id, nickname, firstName, lastName, primary, secondary, strengths, skills,
      heightCm: body.heightCm, peakOvr: body.peakOvr, seasons: body.seasons, mvps: body.mvps, titles: body.titles,
    },
  };
}
