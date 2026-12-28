import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { folderName } from '../saves.js';
import { createPlayer, saveOf, signedUp, startServer, summary } from './helpers.js';

let server;
before(async () => { server = await startServer(); });
after(() => server.stop());

const fileOf = (username, name) => path.join(server.config.dataFolder, 'saves', username, name);

test('every call for saves needs a player', async () => {
  const nobody = createPlayer(server.port);
  for (const [method, url, body] of [['GET', '/saves'], ['GET', '/saves/1'], ['PUT', '/saves/1', saveOf('x')], ['DELETE', '/saves/1']]) {
    const answer = await nobody.call(method, url, body);
    assert.deepEqual([answer.status, answer.json], [401, { error: 'signed_out' }]);
  }
});

test('save, list, load, delete', async () => {
  const player = await signedUp(server.port, 'Saver');
  assert.deepEqual((await player.call('GET', '/saves')).json, { slots: [null, null, null] });
  assert.deepEqual([(await player.call('GET', '/saves/2')).status, (await player.call('GET', '/saves/2')).json], [404, { error: 'no_save' }]);

  const state = '{"day":1,"words":["ماء","𓈖"],"big":12345678901234567890,"x":1.0}';
  const first = await player.call('PUT', '/saves/2', { ...saveOf(state, 61.4), summary: { ...summary, extra: 'dropped' } });
  assert.equal(first.status, 200);
  await player.call('PUT', '/saves/2', saveOf(state, 60));
  const { slots } = (await player.call('GET', '/saves')).json;
  assert.deepEqual([slots[0], slots[2]], [null, null]);
  assert.deepEqual({ ...slots[1], updatedAt: 0 }, { slot: 2, summary, startedAt: first.json.updatedAt, updatedAt: 0, playSeconds: 121 });

  const loaded = (await player.call('GET', '/saves/2')).json;
  assert.deepEqual(loaded, { slot: 2, state, summary, updatedAt: slots[1].updatedAt }, 'the state comes back letter for letter');

  assert.equal((await player.call('DELETE', '/saves/2')).status, 204);
  assert.equal((await player.call('DELETE', '/saves/2')).status, 204);
  assert.equal((await player.call('GET', '/saves/2')).status, 404);
  assert.deepEqual(await fs.readdir(path.dirname(fileOf('Saver', 'x'))), []);
});

test('players do not see each other', async () => {
  const [one, two] = [await signedUp(server.port, 'PlayerOne'), await signedUp(server.port, 'PlayerTwo')];
  await one.call('PUT', '/saves/1', saveOf('of one'));
  assert.equal((await two.call('GET', '/saves/1')).status, 404);
  await two.call('PUT', '/saves/1', saveOf('of two'));
  await two.call('DELETE', '/saves/1');
  assert.equal((await one.call('GET', '/saves/1')).json.state, 'of one');
});

test('the file is readable JSON, and the version before it is kept', async () => {
  const player = await signedUp(server.port, 'قارئ');
  await player.call('PUT', '/saves/1', saveOf('{"day":1}'));
  await player.call('PUT', '/saves/1', saveOf('{"day":2}'));
  const now = JSON.parse(await fs.readFile(fileOf('قارئ', 'slot1.json'), 'utf8'));
  const previous = JSON.parse(await fs.readFile(fileOf('قارئ', 'slot1.previous.json'), 'utf8'));
  assert.deepEqual([now.state, now.username, previous.state], [{ day: 2 }, 'قارئ', { day: 1 }]);
});

test('a damaged file: the previous version is used and never overwritten by the damaged one', async () => {
  const player = await signedUp(server.port, 'Unlucky');
  await player.call('PUT', '/saves/1', saveOf('good'));
  await player.call('PUT', '/saves/1', saveOf('newer'));
  for (const damage of ['{"state": "ne', '', '\0\0\0\0', 'null', '{"state":5}']) {
    await fs.writeFile(fileOf('Unlucky', 'slot1.json'), damage);
    const answer = await player.call('GET', '/saves/1');
    assert.deepEqual([answer.status, answer.json.state], [200, 'good']);
  }
  await player.call('PUT', '/saves/1', saveOf('newest'));
  await fs.rm(fileOf('Unlucky', 'slot1.json'));
  assert.equal((await player.call('GET', '/saves/1')).json.state, 'good');
  await fs.writeFile(fileOf('Unlucky', 'slot1.previous.json'), '?');
  assert.equal((await player.call('GET', '/saves/1')).json.error, 'no_save');
  assert.equal((await player.call('GET', '/health')).status, 200);
});

test('limits and wrong contents', async () => {
  const player = await signedUp(server.port, 'Checker');
  const put = async (body) => { const { status, json } = await player.call('PUT', '/saves/1', body); return [status, json.error]; };
  assert.deepEqual(await put(saveOf('x'.repeat(2 * 1024 * 1024))), [200, undefined]);
  assert.deepEqual(await put(saveOf('x'.repeat(2 * 1024 * 1024 + 1))), [413, 'too_big']);
  assert.deepEqual(await put(saveOf('ي'.repeat(1100 * 1024))), [413, 'too_big']);
  assert.deepEqual(await put(saveOf('x'.repeat(2800 * 1024))), [413, 'too_big']);
  assert.deepEqual(await put(saveOf('x'.repeat(3 * 1024 * 1024))), [413, 'too_big']);
  // Far too big: the server hangs up, and the answer may not arrive any more.
  await put(saveOf('x'.repeat(20 * 1024 * 1024))).then((answer) => assert.deepEqual(answer, [413, 'too_big']), (error) => assert.match(error.code, /ECONN|EPIPE/));
  assert.equal((await player.call('GET', '/health')).status, 200);
  for (const wrong of [{ state: '' }, { state: { a: 1 } }, { playSeconds: -1 }, { playSeconds: '5' }, { playSeconds: null }, { summary: null }, { summary: 'x' },
    ...[{ chapter: 0 }, { chapter: 8 }, { chapter: 1.5 }, { chapterId: 'x'.repeat(41) }, { chapterId: '<b>' }, { day: -1 }, { words: '2' }, { finished: 1 }, { difficulty: undefined }]
      .map((change) => ({ summary: { ...summary, ...change } }))])
    assert.deepEqual(await put({ ...saveOf('x'), ...wrong }), [400, 'bad_save'], JSON.stringify(wrong));
});

test('many saves of one slot at once stay whole', async () => {
  const player = await signedUp(server.port, 'Fast');
  const answers = await Promise.all(Array.from({ length: 20 }, (_, i) => player.call(i % 3 ? 'PUT' : 'GET', '/saves/1', i % 3 ? saveOf(`{"i":${i}}`, 1) : undefined)));
  assert.ok(answers.every(({ status }) => status === 200 || status === 404));
  assert.match((await player.call('GET', '/saves/1')).json.state, /^\{"i":\d+\}$/);
  assert.equal((await player.call('GET', '/saves')).json.slots[0].playSeconds, 13);
});

test('usernames that Windows does not take as a folder', async () => {
  for (const name of ['CON', 'nul', 'Com1', 'LPT9', 'aux']) assert.equal(folderName(name), 'player.' + name);
  for (const name of ['console', 'com10', 'ahmed-', 'أحمد']) assert.equal(folderName(name), name);
  const player = await signedUp(server.port, 'Con');
  await player.call('PUT', '/saves/1', saveOf('fine'));
  assert.equal((await player.call('GET', '/saves/1')).json.state, 'fine');
  await fs.access(fileOf('player.Con', 'slot1.json'));
});
