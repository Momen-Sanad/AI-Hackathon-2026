import fs from 'node:fs/promises';
import path from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { createLocks } from './limits.js';

export const SLOTS = [1, 2, 3];
const MAX_STATE_BYTES = 2 * 1024 * 1024;
const MAX_PLAY_SECONDS = 24 * 3600; // since the last save

/** Windows opens a device for these names, whatever the extension. */
export const isWindowsDevice = (name) => /^(con|prn|aux|nul|conin\$|conout\$|com\d|lpt\d)$/i.test(name.split('.')[0]);

/** The username itself, except for names that Windows forbids. No username has a dot, so "player.con" is nobody else's. */
export const folderName = (username) => (isWindowsDevice(username) ? 'player.' + username : username);

/** The part of a summary that CONTRACT.md knows, or null when something in it is wrong. */
function cleanSummary(value) {
  const { chapter, chapterId, day, words, finished, difficulty } = value ?? {};
  const whole = (number, min, max) => Number.isInteger(number) && number >= min && number <= max;
  const word = (text) => typeof text === 'string' && /^[A-Za-z0-9_ -]{1,40}$/.test(text);
  return whole(chapter, 1, 7) && word(chapterId) && whole(day, 0, 10_000) && whole(words, 0, 10_000) && typeof finished === 'boolean' && word(difficulty)
    ? { chapter, chapterId, day, words, finished, difficulty } : null;
}

/** Checks the body of a save: {save} or {error}. */
export function checkSave({ state, summary, playSeconds = 0 }) {
  if (typeof state !== 'string' || !state) return { error: 'bad_save' };
  if (Buffer.byteLength(state) > MAX_STATE_BYTES) return { error: 'too_big' };
  const clean = cleanSummary(summary);
  if (!clean || !Number.isFinite(playSeconds) || playSeconds < 0) return { error: 'bad_save' };
  return { save: { state, summary: clean, playSeconds: Math.min(playSeconds, MAX_PLAY_SECONDS) } };
}

// The state is written as JSON that a person can read, but only when the very same text comes back out of it.
function packState(state) {
  try {
    const value = JSON.parse(state);
    if (value && typeof value === 'object' && JSON.stringify(value) === state) return value;
  } catch { /* not JSON: kept as text */ }
  return state;
}
const unpackState = (value) => (typeof value === 'string' ? value : JSON.stringify(value));

/** The save in a file, or null when there is none or it is damaged. */
async function readFile(file, log) {
  let text;
  try { text = await fs.readFile(file, 'utf8'); }
  catch (error) {
    if (error.code !== 'ENOENT') log(`cannot read ${file}: ${error.message}`);
    return null;
  }
  try {
    const { state, summary, updatedAt } = JSON.parse(text);
    if (!state || !cleanSummary(summary) || Number.isNaN(Date.parse(updatedAt))) throw new Error('parts are missing');
    return { state: unpackState(state), summary, updatedAt };
  } catch (error) {
    log(`damaged save ${file}: ${error.message}`);
    return null;
  }
}

/** On Windows a virus scanner can hold a new file for a moment. */
async function rename(from, to) {
  for (let attempt = 1; ; attempt++) {
    try { return await fs.rename(from, to); }
    catch (error) {
      if (attempt === 6 || !['EPERM', 'EACCES', 'EBUSY'].includes(error.code)) throw error;
      await sleep(30 * attempt);
    }
  }
}

export function createSaves(db, dataFolder, log) {
  const locks = createLocks();
  const sql = {
    list: db.prepare('SELECT slot, summary, updated_at AS updatedAt, started_at AS startedAt, play_seconds AS playSeconds FROM saves WHERE user_id = ?'),
    has: db.prepare('SELECT 1 FROM saves WHERE user_id = ? AND slot = ?'),
    put: db.prepare(`INSERT INTO saves (user_id, slot, summary, started_at, updated_at, play_seconds) VALUES (?1, ?2, ?3, ?4, ?4, ?5)
      ON CONFLICT DO UPDATE SET summary = ?3, updated_at = ?4, play_seconds = play_seconds + ?5`),
    remove: db.prepare('DELETE FROM saves WHERE user_id = ? AND slot = ?')
  };
  const folderOf = (user) => path.join(dataFolder, 'saves', folderName(user.username));
  const filesOf = (user, slot) => {
    const start = path.join(folderOf(user), `slot${slot}`);
    return { current: start + '.json', previous: start + '.previous.json', temporary: start + '.tmp' };
  };
  const locked = (user, slot, job) => locks.run(`${user.id}/${slot}`, job);

  return {
    idle: locks.idle,

    list(user) {
      const rows = sql.list.all(user.id);
      return SLOTS.map((slot) => {
        const row = rows.find((one) => one.slot === slot);
        return row ? { ...row, summary: JSON.parse(row.summary), playSeconds: Math.round(row.playSeconds) } : null;
      });
    },

    load: (user, slot) => locked(user, slot, async () => {
      if (!sql.has.get(user.id, slot)) return null;
      const { current, previous } = filesOf(user, slot);
      const save = await readFile(current, log) ?? await readFile(previous, log);
      return save && { slot, ...save };
    }),

    store: (user, slot, { state, summary, playSeconds }) => locked(user, slot, async () => {
      const { current, previous, temporary } = filesOf(user, slot);
      const updatedAt = new Date().toISOString();
      const text = JSON.stringify({ username: user.username, slot, updatedAt, summary, state: packState(state) }, null, 1);
      await fs.mkdir(folderOf(user), { recursive: true });
      // flush: after a power cut the renamed file must have its contents.
      await fs.writeFile(temporary, text, { flush: true });
      // A damaged file must not push out the good previous one.
      if (await readFile(current, log)) await rename(current, previous);
      await rename(temporary, current);
      sql.put.run(user.id, slot, JSON.stringify(summary), updatedAt, playSeconds);
      return { updatedAt };
    }),

    remove: (user, slot) => locked(user, slot, async () => {
      sql.remove.run(user.id, slot);
      for (const file of Object.values(filesOf(user, slot))) await fs.rm(file, { force: true, maxRetries: 5 });
    }),

    removeAll: (user) => fs.rm(folderOf(user), { recursive: true, force: true, maxRetries: 5 })
  };
}
