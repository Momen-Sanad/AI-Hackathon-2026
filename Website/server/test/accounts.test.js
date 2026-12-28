import assert from 'node:assert/strict';
import { execFile } from 'node:child_process';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { after, before, test } from 'node:test';
import { promisify } from 'node:util';
import { createPlayer, password, request, saveOf, signedUp, startServer } from './helpers.js';

let server;
before(async () => { server = await startServer(); });
after(() => server.stop());

const errorOf = (answer) => [answer.status, answer.json.error];

test('health, and me without a player', async () => {
  const nobody = createPlayer(server.port);
  assert.deepEqual((await nobody.call('GET', '/health')).json, { ok: true });
  const me = await nobody.call('GET', '/me');
  assert.deepEqual([me.status, me.json], [200, { user: null }]);
  assert.equal(me.headers['cache-control'], 'no-store');
});

test('register, me, logout, login', async () => {
  const player = createPlayer(server.port);
  const registered = await player.call('POST', '/register', { username: 'Meryt', password });
  assert.deepEqual([registered.status, registered.json], [201, { user: { username: 'Meryt' } }]);
  const cookie = registered.headers['set-cookie'][0];
  assert.match(cookie, /^thoth_session=[\w-]{43}; Path=\/; HttpOnly; SameSite=Lax; Max-Age=2592000$/);
  assert.deepEqual((await player.call('GET', '/me')).json, { user: { username: 'Meryt' } });

  const old = player.cookie;
  assert.equal((await player.call('POST', '/logout')).status, 204);
  assert.equal(player.cookie, 'thoth_session=');
  player.cookie = old;
  assert.deepEqual((await player.call('GET', '/me')).json, { user: null }, 'the old cookie is worth nothing');

  const back = await player.call('POST', '/login', { username: 'mERYT', password });
  assert.deepEqual([back.status, back.json], [200, { user: { username: 'Meryt' } }]);
  assert.notEqual(player.cookie, old);
});

test('usernames: rules, case and Arabic', async () => {
  const player = createPlayer(server.port);
  for (const username of ['ab', 'a'.repeat(21), 'with space', '../up', 'a.b', 'a/b', 'a\\b', 'نـص__', '', null, 7, ['abc'], undefined])
    assert.deepEqual(errorOf(await player.call('POST', '/register', { username, password })), [400, 'bad_username'], String(username));
  await signedUp(server.port, 'Taken_1');
  assert.deepEqual(errorOf(await player.call('POST', '/register', { username: 'taken_1', password })), [409, 'username_taken']);
  // "أحمد" with the hamza as its own sign, as some keyboards type it, is the same name.
  await signedUp(server.port, 'أحمد');
  assert.deepEqual(errorOf(await player.call('POST', '/register', { username: 'أحمد'.normalize('NFD'), password })), [409, 'username_taken']);
  assert.equal((await player.call('POST', '/login', { username: 'أحمد'.normalize('NFD'), password })).status, 200);
});

test('two people take the same name at once: one gets it', async () => {
  const answers = await Promise.all([1, 2, 3].map(() => createPlayer(server.port).call('POST', '/register', { username: 'Race', password })));
  assert.deepEqual(answers.map((one) => one.status).sort(), [201, 409, 409]);
});

test('passwords: rules and wrong ones', async () => {
  const player = createPlayer(server.port);
  for (const bad of ['short12', 'x'.repeat(201), null, 12345678, undefined])
    assert.deepEqual(errorOf(await player.call('POST', '/register', { username: 'Nobody', password: bad })), [400, 'bad_password']);
  await signedUp(server.port, 'Hori');
  for (const body of [{ username: 'Hori', password: 'wrong password' }, { username: 'Unknown', password }, { username: 'Hori' }, { username: { a: 1 }, password }, {}])
    assert.deepEqual(errorOf(await player.call('POST', '/login', body)), [401, 'bad_login']);
});

test('an unknown username takes as long as a wrong password', async () => {
  await signedUp(server.port, 'Slow');
  const time = async (username) => {
    const start = performance.now();
    for (let i = 0; i < 3; i++) await createPlayer(server.port).call('POST', '/login', { username, password: 'wrong password' });
    return performance.now() - start;
  };
  const known = await time('Slow'), unknown = await time('Nobody_here');
  assert.ok(unknown > known / 3 && unknown < known * 3, `${known} and ${unknown} ms`);
});

test('neither passwords nor tokens are stored or logged', async () => {
  const player = await signedUp(server.port, 'Secret');
  const db = new DatabaseSync(path.join(server.config.dataFolder, 'thoth.db'), { readOnly: true });
  const everything = JSON.stringify([db.prepare('SELECT * FROM users').all(), db.prepare('SELECT * FROM sessions').all()]);
  db.close();
  for (const text of [everything, server.lines.join('\n')]) {
    assert.ok(!text.includes(password));
    assert.ok(!text.includes(player.cookie.split('=')[1]));
  }
  assert.ok(server.lines.some((line) => /^POST \/api\/register 201 \d+ ms$/.test(line)));
});

test('sessions end after 30 days', async () => {
  const player = await signedUp(server.port, 'Old');
  const db = new DatabaseSync(path.join(server.config.dataFolder, 'thoth.db'), { timeout: 2000 });
  const [{ days }] = db.prepare('SELECT (expires_at - ?) / 86400000.0 AS days FROM sessions JOIN users ON id = user_id WHERE username = ?').all(Date.now(), 'Old');
  assert.ok(days > 29.9 && days <= 30);
  db.prepare("UPDATE sessions SET expires_at = ? WHERE user_id = (SELECT id FROM users WHERE username = 'Old')").run(Date.now() - 1);
  db.close();
  assert.deepEqual((await player.call('GET', '/me')).json, { user: null });
});

test('Secure and HSTS only behind https, and only when this machine says so', async () => {
  const answer = await createPlayer(server.port, { 'X-Forwarded-Proto': 'https' }).call('POST', '/register', { username: 'Https', password });
  assert.match(answer.headers['set-cookie'][0], /; Secure$/);
  assert.ok(answer.headers['strict-transport-security']);
  assert.equal((await request(server.port, 'GET', '/api/health')).headers['strict-transport-security'], undefined);
});

test('From the internet without https, pages lead to https and passwords are refused', async () => {
  const headers = { 'X-Forwarded-Proto': 'http', Host: 'play.example' };
  const page = await request(server.port, 'GET', '/guide?a=1', { headers });
  assert.deepEqual([page.status, page.headers.location], [308, 'https://play.example/guide?a=1']);
  const answer = await createPlayer(server.port, { 'X-Forwarded-Proto': 'http' }).call('POST', '/register', { username: 'Open', password });
  assert.deepEqual(errorOf(answer), [403, 'https_only']);
});

test('calls from other websites are refused', async () => {
  const player = await signedUp(server.port, 'Guarded');
  const host = `127.0.0.1:${server.port}`;
  for (const headers of [{ 'Sec-Fetch-Site': 'cross-site' }, { 'Sec-Fetch-Site': 'same-site' }, { Origin: 'https://evil.example' }, { Origin: 'null' }]) {
    assert.deepEqual(errorOf(await player.call('POST', '/logout', undefined, headers)), [403, 'other_site']);
    assert.deepEqual(errorOf(await player.call('PUT', '/saves/1', saveOf('x'), headers)), [403, 'other_site']);
    assert.deepEqual(errorOf(await player.call('DELETE', '/saves/1', undefined, headers)), [403, 'other_site']);
  }
  assert.equal((await player.call('PUT', '/saves/1', saveOf('x'), { Origin: `http://${host}` })).status, 200);
  assert.equal((await player.call('PUT', '/saves/1', saveOf('x'), { 'Sec-Fetch-Site': 'same-origin' })).status, 200);
  const form = await request(server.port, 'POST', '/api/login', { headers: { 'Content-Type': 'text/plain' }, body: '{}' });
  assert.deepEqual(errorOf(form), [415, 'not_json']);
});

test('broken bodies, unknown calls, wrong methods', async () => {
  const send = (body) => request(server.port, 'POST', '/api/login', { headers: { 'Content-Type': 'application/json' }, body });
  for (const body of ['', '{', 'null', '[]', '"x"']) assert.deepEqual(errorOf(await send(body)), [400, 'bad_request']);
  assert.deepEqual(errorOf(await send(JSON.stringify({ username: 'x'.repeat(5000) }))), [413, 'too_big']);
  for (const path of ['/api', '/api/', '/api/nothing', '/api/saves/0', '/api/saves/4', '/api/saves/1/x', '/api/saves/:slot', '/api/constructor'])
    assert.deepEqual(errorOf(await request(server.port, 'GET', path)), [404, 'not_found'], path);
  const wrong = await request(server.port, 'GET', '/api/login');
  assert.deepEqual([...errorOf(wrong), wrong.headers.allow], [405, 'bad_method', 'POST']);
});

test('admin.js: list, reset-password, delete', async () => {
  const admin = (...args) => promisify(execFile)(process.execPath, [path.join(import.meta.dirname, '../admin.js'), ...args],
    { env: { ...process.env, PLAYER_DATA: server.config.dataFolder } });
  const player = await signedUp(server.port, 'Forgot');
  await player.call('PUT', '/saves/1', saveOf('{"a":1}'));
  assert.match((await admin('list')).stdout, /Forgot +since .* saves 1/);

  // The waiting time after too many tries ends with the reset, too.
  const visitor = createPlayer(server.port);
  for (let i = 0; i < 11; i++) await visitor.call('POST', '/login', { username: 'Forgot', password: 'wrong password' });
  const { stdout } = await admin('reset-password', 'forgot');
  const fresh = stdout.match(/: (\S{14})\n/)[1];
  assert.deepEqual((await player.call('GET', '/me')).json, { user: null }, 'signed out everywhere');
  assert.equal((await visitor.call('POST', '/login', { username: 'Forgot', password })).status, 401);
  assert.equal((await visitor.call('POST', '/login', { username: 'Forgot', password: fresh })).status, 200);
  assert.deepEqual((await visitor.call('GET', '/saves/1')).json.state, '{"a":1}');

  await admin('delete', 'Forgot');
  assert.deepEqual((await visitor.call('GET', '/me')).json, { user: null });
  assert.ok(!existsSync(path.join(server.config.dataFolder, 'saves', 'Forgot')));
  await assert.rejects(admin('delete', 'Forgot'), /no player/);
  await assert.rejects(admin('nonsense'), /reset-password/);
});
