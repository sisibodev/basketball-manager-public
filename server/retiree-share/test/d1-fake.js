// 계정 없이 돌리는 D1 흉내: Node 내장 SQLite(node:sqlite) 위에 D1의 prepare/bind/all/first/run/batch만 맞춘다.
// 진짜 schema.sql을 그대로 읽어 같은 SQL을 시험한다
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';

const schemaPath = new URL('../schema.sql', import.meta.url);

class FakeStatement {
  constructor(db, sql, params = []) {
    this.db = db;
    this.sql = sql;
    this.params = params;
  }

  bind(...params) {
    return new FakeStatement(this.db, this.sql, params);
  }

  async all() {
    return { results: this.db.prepare(this.sql).all(...this.params), success: true };
  }

  async first() {
    return this.db.prepare(this.sql).get(...this.params) ?? null;
  }

  async run() {
    const info = this.db.prepare(this.sql).run(...this.params);
    return { success: true, meta: { changes: Number(info.changes) } };
  }
}

export function fakeD1() {
  const db = new DatabaseSync(':memory:');
  db.exec(readFileSync(schemaPath, 'utf8'));
  return {
    raw: db,
    prepare: (sql) => new FakeStatement(db, sql),
    async batch(statements) {
      db.exec('BEGIN');
      try {
        const results = [];
        for (const s of statements) results.push(await s.run());
        db.exec('COMMIT');
        return results;
      } catch (err) {
        db.exec('ROLLBACK');
        throw err;
      }
    },
  };
}
