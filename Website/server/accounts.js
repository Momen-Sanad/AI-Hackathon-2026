import { createHash, randomBytes, randomInt, scrypt, timingSafeEqual } from 'node:crypto';
import { promisify } from 'node:util';
import { createQueue } from './limits.js';

const scryptAsync = promisify(scrypt);
export const SESSION_SECONDS = 30 * 24 * 3600;

// 32 MB of memory and about 0.1 s for a password. Two at a time leave the other two threads of Node's pool to the files.
const COST = { N: 2 ** 15, r: 8, p: 3 };
const hashQueue = createQueue(2, 150);

/** Too many passwords are being checked at this moment. */
export class BusyError extends Error {}

async function derive(password, salt, { N, r, p }) {
  // The same Arabic text can be typed as different code points on different phones: NFC makes them equal.
  const hash = await hashQueue(() => scryptAsync(password.normalize('NFC'), salt, 32, { N, r, p, maxmem: 256 * N * r }));
  if (!hash) throw new BusyError();
  return hash;
}

export async function hashPassword(password) {
  const salt = randomBytes(16);
  const hash = await derive(password, salt, COST);
  return ['scrypt', COST.N, COST.r, COST.p, salt.toString('base64'), hash.toString('base64')].join('$');
}

// Unknown usernames are checked against this, so that they take as long as known ones.
const NOBODY = ['scrypt', COST.N, COST.r, COST.p, randomBytes(16).toString('base64'), randomBytes(32).toString('base64')].join('$');

async function checkPassword(password, stored = NOBODY) {
  const [, N, r, p, salt, hash] = stored.split('$');
  const actual = await derive(password, Buffer.from(salt, 'base64'), { N: Number(N), r: Number(r), p: Number(p) });
  return timingSafeEqual(actual, Buffer.from(hash, 'base64'));
}

// Latin or Arabic letters (with the Egyptian and Persian ones), digits, _ and -. No vowel marks or tatweel: they are hard to see.
const USERNAME = /^[A-Za-z0-9_\-\u0621-\u063A\u0641-\u064A\u0671-\u06D3]{3,20}$/;

/** The username in its stored form, or null when it is not allowed. */
export function cleanUsername(value) {
  if (typeof value !== 'string' || value.length > 100) return null;
  const name = value.normalize('NFC');
  return USERNAME.test(name) ? name : null;
}
const keyOf = (username) => username.normalize('NFC').toLowerCase();

export const isGoodPassword = (value) => typeof value === 'string' && value.length >= 8 && value.length <= 200;

export function randomPassword() {
  const letters = 'abcdefghjkmnpqrstuvwxyz23456789'; // without 0/o and 1/i/l, because somebody reads it aloud
  return Array.from({ length: 14 }, () => letters[randomInt(letters.length)]).join('');
}

const hashToken = (token) => createHash('sha256').update(token).digest('hex');

export function createAccounts(db) {
  const sql = {
    find: db.prepare('SELECT id, username, password FROM users WHERE username_key = ?'),
    add: db.prepare('INSERT INTO users (username, username_key, password, created_at) VALUES (?, ?, ?, ?) ON CONFLICT DO NOTHING'),
    list: db.prepare(`SELECT username, created_at AS createdAt, count(slot) AS saves, max(updated_at) AS lastSave
      FROM users LEFT JOIN saves ON user_id = id GROUP BY id ORDER BY username_key`),
    setPassword: db.prepare('UPDATE users SET password = ? WHERE id = ?'),
    remove: db.prepare('DELETE FROM users WHERE id = ?'),
    addSession: db.prepare('INSERT INTO sessions (token_hash, user_id, expires_at) VALUES (?, ?, ?)'),
    session: db.prepare('SELECT id, username FROM sessions JOIN users ON id = user_id WHERE token_hash = ? AND expires_at > ?'),
    endSession: db.prepare('DELETE FROM sessions WHERE token_hash = ?'),
    endAll: db.prepare('DELETE FROM sessions WHERE user_id = ?'),
    endExpired: db.prepare('DELETE FROM sessions WHERE expires_at <= ?')
  };
  return {
    find: (username) => sql.find.get(keyOf(username)),
    list: () => sql.list.all(),
    remove: (user) => sql.remove.run(user.id),

    /** The new player, or null when the name is taken. */
    async register(username, password) {
      const hash = await hashPassword(password);
      const { changes, lastInsertRowid } = sql.add.run(username, keyOf(username), hash, new Date().toISOString());
      return changes ? { id: Number(lastInsertRowid), username } : null;
    },
    checkPassword: (user, password) => checkPassword(password, user?.password),
    async setPassword(user, password) {
      sql.setPassword.run(await hashPassword(password), user.id);
      sql.endAll.run(user.id);
    },

    startSession(user) {
      const token = randomBytes(32).toString('base64url');
      sql.addSession.run(hashToken(token), user.id, Date.now() + SESSION_SECONDS * 1000);
      return token;
    },
    playerOf: (token) => (token ? sql.session.get(hashToken(token), Date.now()) ?? null : null),
    endSession: (token) => { if (token) sql.endSession.run(hashToken(token)); },
    endExpiredSessions: () => sql.endExpired.run(Date.now())
  };
}
