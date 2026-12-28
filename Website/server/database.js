import { existsSync, mkdirSync } from 'node:fs';
import fs from 'node:fs/promises';
import path from 'node:path';
import { DatabaseSync, backup } from 'node:sqlite';

export function openDatabase(dataFolder) {
  mkdirSync(dataFolder, { recursive: true });
  // The timeout lets admin.js write while the server is running.
  const db = new DatabaseSync(path.join(dataFolder, 'thoth.db'), { timeout: 5000 });
  db.exec(`
    PRAGMA journal_mode = WAL;
    PRAGMA synchronous = NORMAL;
    PRAGMA foreign_keys = ON;
    CREATE TABLE IF NOT EXISTS users (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      username TEXT NOT NULL,
      username_key TEXT NOT NULL UNIQUE,
      password TEXT NOT NULL,
      created_at TEXT NOT NULL
    );
    CREATE TABLE IF NOT EXISTS sessions (
      token_hash TEXT PRIMARY KEY,
      user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
      expires_at INTEGER NOT NULL
    );
    CREATE INDEX IF NOT EXISTS sessions_user ON sessions(user_id);
    CREATE TABLE IF NOT EXISTS saves (
      user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
      slot INTEGER NOT NULL,
      summary TEXT NOT NULL,
      started_at TEXT NOT NULL,
      updated_at TEXT NOT NULL,
      play_seconds REAL NOT NULL,
      PRIMARY KEY (user_id, slot)
    );`);
  return db;
}

/** Makes today's copy of the database if there is none yet, and keeps the last `keep`. */
export async function backupDaily(db, dataFolder, keep = 7) {
  const folder = path.join(dataFolder, 'backups');
  const file = path.join(folder, `thoth-${new Date().toISOString().slice(0, 10)}.db`);
  if (existsSync(file)) return false;
  await fs.mkdir(folder, { recursive: true });
  // Under another name first: a half-written copy must not count as today's backup.
  await fs.rm(file + '.tmp', { force: true });
  await backup(db, file + '.tmp');
  await fs.rename(file + '.tmp', file);
  const copies = (await fs.readdir(folder)).filter((name) => /^thoth-\d{4}-\d\d-\d\d\.db$/.test(name)).sort();
  for (const old of copies.slice(0, -keep)) await fs.rm(path.join(folder, old), { force: true });
  return true;
}
