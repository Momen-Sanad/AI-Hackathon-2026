import { mkdtempSync, rmSync } from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { createApp } from '../app.js';
import { readConfig } from '../config.js';

/** A server on a free port with its own temporary folders. Never the real PlayerData. */
export async function startServer({ limits, ownPages } = {}) {
  const folder = mkdtempSync(path.join(os.tmpdir(), 'thoth-test-'));
  const lines = [];
  const base = readConfig({ PLAYER_DATA: path.join(folder, 'PlayerData'), GAME_BUILDS: path.join(folder, 'Builds') });
  const config = { ...base, port: 0, log: (line) => lines.push(line), ...(ownPages && { publicFolder: path.join(folder, 'public') }), limits: { ...base.limits, ...limits } };
  const app = createApp(config);
  const port = await app.listen();
  return {
    port, folder, config, lines, app, url: `http://127.0.0.1:${port}`,
    async stop() {
      await app.close(500);
      rmSync(folder, { recursive: true, force: true, maxRetries: 5, retryDelay: 100 });
    }
  };
}

/** One raw request: fetch() would tidy up the path, unpack the body and hide some headers. */
export function request(port, method, url, { headers = {}, body } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ port, host: '127.0.0.1', method, path: url, headers }, (res) => {
      const chunks = [];
      res.on('data', (chunk) => chunks.push(chunk));
      res.on('error', reject);
      res.on('end', () => {
        const data = Buffer.concat(chunks);
        resolve({ status: res.statusCode, headers: res.headers, data, get json() { return data.length ? JSON.parse(data) : undefined; } });
      });
    });
    req.on('error', reject);
    req.end(body);
  });
}

/** A browser with a cookie. */
export function createPlayer(port, extraHeaders = {}) {
  const player = {
    cookie: '',
    async call(method, path, value, headers = {}) {
      const answer = await request(port, method, '/api' + path, {
        headers: {
          ...(player.cookie && { Cookie: player.cookie }), ...(value !== undefined && { 'Content-Type': 'application/json' }), ...extraHeaders, ...headers
        },
        body: value === undefined ? undefined : JSON.stringify(value)
      });
      const set = answer.headers['set-cookie']?.[0];
      if (set) player.cookie = set.split(';')[0];
      return answer;
    }
  };
  return player;
}

export const password = 'a good password';
export const summary = { chapter: 2, chapterId: 'FirstWord', day: 1, words: 2, finished: false, difficulty: 'Normal' };
export const saveOf = (state, playSeconds = 10) => ({ state, summary, playSeconds });

export async function signedUp(port, username) {
  const player = createPlayer(port);
  const answer = await player.call('POST', '/register', { username, password });
  if (answer.status !== 201) throw new Error(`register ${username}: ${answer.status} ${answer.data}`);
  return player;
}
