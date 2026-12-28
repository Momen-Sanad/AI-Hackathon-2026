import assert from 'node:assert/strict';
import { test } from 'node:test';
import { setTimeout as sleep } from 'node:timers/promises';
import { describeClient } from '../http.js';
import { RateLimit, createLocks, createQueue } from '../limits.js';
import { createPlayer, password, signedUp, startServer } from './helpers.js';

test('failed logins per username, also for the right password, and only for that name', async (t) => {
  const server = await startServer({ limits: { failedLoginsPerUsername: 3 } });
  t.after(() => server.stop());
  await signedUp(server.port, 'Target');
  await signedUp(server.port, 'Other');
  const player = createPlayer(server.port);
  const login = async (username, word) => (await player.call('POST', '/login', { username, password: word })).status;
  for (let i = 0; i < 2; i++) assert.equal(await login('Target', 'wrong password'), 401);
  assert.equal(await login('Target', password), 200, 'a good login starts the count again');
  for (let i = 0; i < 3; i++) assert.equal(await login('tARGET', 'wrong password'), 401);
  assert.equal(await login('Target', password), 429);
  assert.equal(await login('Other', password), 200);
});

test('failed logins and registrations per address', async (t) => {
  const server = await startServer({ limits: { failedLoginsPerAddress: 3, registrationsPerAddress: 2 } });
  t.after(() => server.stop());
  const home = createPlayer(server.port, { 'CF-Connecting-IP': '203.0.113.5' });
  const other = createPlayer(server.port, { 'CF-Connecting-IP': '203.0.113.6' });
  const register = async (player, username) => (await player.call('POST', '/register', { username, password })).status;
  assert.equal(await register(home, 'no'), 400, 'mistakes do not count');
  assert.equal(await register(home, 'One1'), 201);
  assert.equal(await register(home, 'One1'), 409);
  assert.equal(await register(home, 'Two2'), 201);
  assert.equal(await register(home, 'Three3'), 429);
  assert.equal(await register(other, 'Three3'), 201);
  const login = async (player, username, word) => (await player.call('POST', '/login', { username, password: word })).status;
  for (let i = 0; i < 5; i++) assert.equal(await login(home, 'One1', password), 200, 'good logins do not count');
  for (let i = 0; i < 3; i++) assert.equal(await login(home, 'Name' + i, 'wrong password'), 401);
  assert.equal(await login(home, 'One1', password), 429);
  assert.equal(await login(other, 'One1', password), 200);
});

test('headers of a proxy count only from this machine', () => {
  const ask = (remoteAddress, trust = true, address = '203.0.113.5') =>
    describeClient({ socket: { remoteAddress }, headers: { 'cf-connecting-ip': address, 'x-forwarded-proto': 'https' } }, trust);
  assert.deepEqual(ask('127.0.0.1'), { address: '203.0.113.5', https: true, unsafe: false });
  assert.deepEqual(ask('::ffff:127.0.0.1'), { address: '203.0.113.5', https: true, unsafe: false });
  assert.deepEqual(ask('192.168.1.7'), { address: '192.168.1.7', https: false, unsafe: false });
  assert.deepEqual(ask('127.0.0.1', false), { address: '127.0.0.1', https: false, unsafe: false });
  assert.equal(ask('127.0.0.1', true, 'nonsense').address, '127.0.0.1');
  assert.equal(ask('127.0.0.1', true, '2001:db8:1:2:3::9').address, ask('127.0.0.1', true, '2001:DB8:1:2::1').address);
  assert.notEqual(ask('127.0.0.1', true, '2001:db8:1:2::1').address, ask('127.0.0.1', true, '2001:db8:1:3::1').address);
});

test('limits forget, the queue keeps its size, locks keep the order', async () => {
  const limit = new RateLimit(1, 30);
  assert.deepEqual([limit.take('a'), limit.take('a'), limit.take('b')], [true, false, true]);
  await sleep(50);
  assert.equal(limit.take('a'), true);

  const run = createQueue(2, 3);
  let now = 0, most = 0, done = 0;
  const results = await Promise.all(Array.from({ length: 8 }, () => run(async () => { most = Math.max(most, ++now); await sleep(5); now--; return ++done; })));
  assert.deepEqual([most, done, results.filter((one) => one === null).length], [2, 5, 3]);

  const locks = createLocks(), order = [];
  const slow = locks.run('x', async () => { await sleep(20); order.push(1); throw new Error('fails'); });
  const next = locks.run('x', async () => order.push(2));
  await assert.rejects(slow);
  await next;
  assert.deepEqual(order, [1, 2]);
});
