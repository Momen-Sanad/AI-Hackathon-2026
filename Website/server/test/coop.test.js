import assert from 'node:assert/strict';
import { mkdtempSync, rmSync } from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { createApp } from '../app.js';
import { readConfig } from '../config.js';
import { request, signedUp, startServer } from './helpers.js';

let server, host, guest, third;
before(async () => {
  server = await startServer();
  [host, guest, third] = await Promise.all(['Host_1', 'Guest_1', 'Third_1'].map((name) => signedUp(server.port, name)));
});
after(() => server.stop());

/** A player's WebSocket. next() gives the messages in order, ended gives the close code. */
function connect(player, query, { port = server.port, headers = {} } = {}) {
  const socket = new WebSocket(`ws://127.0.0.1:${port}/ws/coop?${query}`, { headers: { ...(player && { Cookie: player.cookie }), ...headers } });
  const waiting = [], arrived = [];
  socket.onmessage = ({ data }) => (waiting.length ? waiting.shift()(data) : arrived.push(data));
  const ended = new Promise((resolve) => { socket.onclose = (event) => resolve(event.code); });
  const raw = () => (arrived.length ? Promise.resolve(arrived.shift()) : new Promise((resolve, reject) => {
    const late = setTimeout(() => reject(new Error(`no message for ${query}`)), 3000);
    waiting.push((data) => { clearTimeout(late); resolve(data); });
  }));
  return {
    socket, ended, raw, arrived,
    next: async () => JSON.parse(await raw()),
    send: (value) => socket.send(typeof value === 'string' || value instanceof Uint8Array ? value : JSON.stringify(value))
  };
}

/** A room with both players in it. */
async function pair(a = host, b = guest, options) {
  const one = connect(a, 'role=host', options);
  const room = await one.next();
  const two = connect(b, `role=guest&code=${room.code}`, options);
  assert.equal((await two.next()).t, 'room');
  assert.equal((await one.next()).t, 'friend');
  return { one, two, code: room.code };
}

const closeAll = async (...links) => {
  for (const link of links) link.socket.close();
  await Promise.all(links.map((link) => link.ended));
};
const refusedWith = async (link, why) => {
  assert.deepEqual(await link.next(), { t: 'no', why });
  assert.equal(await link.ended, 4000);
};
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

test('join by code, without regard to case, and each learns of the other', async () => {
  const one = connect(host, 'role=host');
  const room = await one.next();
  assert.match(room.code, /^[ABCDEFGHJKMNPQRSTUVWXYZ]{5}$/);
  assert.deepEqual(room, { t: 'room', code: room.code, role: 'host', me: 'Host_1', friend: null });
  const two = connect(guest, `role=guest&code=${room.code.toLowerCase()}`);
  assert.deepEqual(await two.next(), { t: 'room', code: room.code, role: 'guest', me: 'Guest_1', friend: 'Host_1' });
  assert.deepEqual(await one.next(), { t: 'friend', on: true, name: 'Guest_1' });
  await closeAll(one, two);
});

test('refusals', async () => {
  await refusedWith(connect(null, 'role=host'), 'signed_out');
  await refusedWith(connect({ cookie: 'thoth_session=nonsense' }, 'role=host'), 'signed_out');
  await refusedWith(connect(guest, 'role=guest&code=ZZZZZ'), 'no_room');
  await refusedWith(connect(guest, 'role=guest'), 'no_room');
  await refusedWith(connect(guest, 'role=king'), 'no_room');
  await refusedWith(connect(host, 'role=host&code=AB1'), 'no_room');
  await refusedWith(connect(host, 'role=host', { headers: { Origin: 'http://elsewhere.example' } }), 'other_site');
  const { one, two, code } = await pair();
  await refusedWith(connect(third, `role=guest&code=${code}`), 'full');
  await refusedWith(connect(third, `role=host&code=${code}`), 'full');
  await closeAll(one, two);
});

test('the same origin as the host header is welcome', async () => {
  const one = connect(host, 'role=host', { headers: { Origin: `http://127.0.0.1:${server.port}` } });
  assert.equal((await one.next()).t, 'room');
  await closeAll(one);
});

test('messages pass unchanged, and only the right seat may send some', async () => {
  const { one, two } = await pair();
  const fromHost = '{"t":"world","ack":7, "chapter":"Scribe","note":"كلمة 𓈗"}';
  one.send(fromHost);
  assert.equal(await two.raw(), fromHost);
  two.send({ t: 'world', ack: 1 }); // a guest cannot change the story
  two.send({ t: 'state', state: 'x' });
  one.send({ t: 'ask', n: 1 }); // nor does the host ask
  two.send({ t: 'room', code: 'AAAAA' }); // only the server says this
  two.send('not json');
  two.send({ t: 'nonsense' });
  two.send({ t: 'did', n: 1, kind: 'read' });
  assert.deepEqual(await one.next(), { t: 'did', n: 1, kind: 'read' });
  two.send({ t: 'ask', n: 2, what: 'day' });
  assert.deepEqual(await one.next(), { t: 'ask', n: 2, what: 'day' });
  for (const message of [{ t: 'pos', x: 1, y: 0, z: 2 }, { t: 'talk', who: 'meryt', on: true }, { t: 'away', on: true }]) {
    one.send(message);
    assert.deepEqual(await two.next(), message);
  }
  one.send({ t: 'scene', what: 'spread' });
  assert.equal((await two.next()).t, 'scene');
  assert.equal(one.arrived.length + two.arrived.length, 0);
  await closeAll(one, two);
});

test('size caps: a big save passes, too big messages do not', async () => {
  const { one, two } = await pair();
  const save = JSON.stringify({ t: 'state', state: 'ا'.repeat(1_000_000), summary: {} });
  one.send(save);
  assert.equal(await two.raw(), save);
  one.send({ t: 'pos', junk: 'x'.repeat(70_000) });
  one.send({ t: 'world', junk: 'x'.repeat(1_100_000) });
  one.send({ t: 'world', junk: 'x'.repeat(900_000) });
  assert.equal((await two.next()).junk.length, 900_000);
  one.send({ t: 'state', state: 'x'.repeat(2_500_000) });
  assert.equal(await one.ended, 1009);
  assert.deepEqual(await two.next(), { t: 'friend', on: false, name: 'Host_1', why: 'lost' });
  await closeAll(two);
});

test('the last save waits for a guest who comes later, and is forgotten by a new start', async () => {
  const one = connect(host, 'role=host');
  const { code } = await one.next();
  one.send('{"t":"state","state":"first","summary":{}}');
  one.send('{"t":"state","state":"second","summary":{}}');
  await sleep(50);
  const two = connect(guest, `role=guest&code=${code}`);
  assert.equal((await two.next()).t, 'room');
  assert.equal((await two.next()).state, 'second');
  await closeAll(two);
  await closeAll(one);
  const again = connect(host, 'role=host');
  assert.equal((await again.next()).code, code, 'the same host keeps the code');
  const late = connect(guest, `role=guest&code=${code}`);
  await late.next();
  again.send({ t: 'pos', x: 1 });
  assert.equal((await late.next()).t, 'pos', 'no old save before it');
  await closeAll(again, late);
});

test('a friend who says bye has left, one who just goes is lost, and the seat is free again', async () => {
  const { one, two, code } = await pair();
  two.send({ t: 'bye' });
  assert.equal(await two.ended, 1000);
  assert.deepEqual(await one.next(), { t: 'friend', on: false, name: 'Guest_1', why: 'left' });
  const other = connect(third, `role=guest&code=${code}`);
  assert.equal((await other.next()).t, 'room');
  assert.equal((await one.next()).on, true);
  await closeAll(other);
  assert.deepEqual(await one.next(), { t: 'friend', on: false, name: 'Third_1', why: 'lost' });
  await closeAll(one);
});

test('a newer connection of the same player replaces the old one', async () => {
  const { one, two, code } = await pair();
  const newer = connect(guest, `role=guest&code=${code}`);
  assert.equal((await newer.next()).friend, 'Host_1');
  assert.equal(await two.ended, 4001);
  assert.deepEqual(await one.next(), { t: 'friend', on: true, name: 'Guest_1' });
  const newHost = connect(host, `role=host&code=${code}`);
  assert.equal((await newHost.next()).friend, 'Guest_1');
  assert.equal(await one.ended, 4001);
  assert.deepEqual(await newer.next(), { t: 'friend', on: true, name: 'Host_1' });
  newHost.send({ t: 'pos', x: 3 });
  assert.equal((await newer.next()).x, 3);
  await closeAll(newHost, newer);
});

test('a host brings an old code back, as after a restart of the server', async () => {
  const one = connect(third, 'role=host&code=KMNPQ');
  assert.equal((await one.next()).code, 'KMNPQ');
  const two = connect(guest, 'role=guest&code=kmnpq');
  assert.equal((await two.next()).friend, 'Third_1');
  await closeAll(one, two);
});

/** A socket that speaks the frames by hand. */
async function rawPlayer(player, query, { port = server.port, headers = '' } = {}) {
  const socket = net.connect(port, '127.0.0.1');
  let data = Buffer.alloc(0);
  socket.on('data', (chunk) => { data = Buffer.concat([data, chunk]); });
  socket.on('error', () => {});
  const ended = new Promise((resolve) => socket.on('close', resolve));
  socket.write(`GET /ws/coop?${query} HTTP/1.1\r\nHost: 127.0.0.1:${port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n`
    + `Sec-WebSocket-Key: ${Buffer.alloc(16).toString('base64')}\r\nSec-WebSocket-Version: 13\r\nCookie: ${player.cookie}\r\n${headers}\r\n`);
  await sleep(100);
  const frame = (first, text, masked = true) => {
    const payload = Buffer.from(text);
    assert.ok(payload.length < 126);
    const mask = Buffer.from([1, 2, 3, 4]);
    socket.write(Buffer.concat([Buffer.from([first, (masked ? 0x80 : 0) | payload.length]), ...(masked ? [mask] : []),
      Buffer.from(masked ? payload.map((byte, i) => byte ^ mask[i % 4]) : payload)]));
  };
  return { socket, ended, frame, get data() { return data.toString('latin1'); }, get bytes() { return data; } };
}

test('fragments with a ping between them, sent byte by byte', async () => {
  const one = connect(host, 'role=host');
  const { code } = await one.next();
  const two = await rawPlayer(guest, `role=guest&code=${code}`);
  assert.equal((await one.next()).t, 'friend');
  const write = two.socket.write.bind(two.socket);
  const bytes = [];
  two.socket.write = (chunk) => bytes.push(...chunk);
  two.frame(0x01, '{"t":"pos",');
  two.frame(0x89, 'hi');
  two.frame(0x00, '"x":1');
  two.frame(0x80, '2}');
  for (const byte of bytes) { write(Buffer.from([byte])); await sleep(1); }
  assert.deepEqual(await one.next(), { t: 'pos', x: 12 });
  assert.ok(two.bytes.includes(Buffer.from([0x8a, 2, 0x68, 0x69])), 'a pong with the same text');
  two.socket.destroy();
  await closeAll(one);
});

test('broken frames end the connection', async () => {
  const cases = [['unmasked', 0x81, '{"t":"pos"}', false, 1002], ['binary', 0x82, 'x', true, 1003], ['continuation first', 0x80, 'x', true, 1002],
    ['reserved bit', 0xc1, 'x', true, 1002], ['broken utf-8', 0x81, Buffer.from([0xff, 0xfe]), true, 1007]];
  for (const [name, first, text, masked, code] of cases) {
    const link = await rawPlayer(host, 'role=host');
    link.frame(first, text, masked);
    await link.ended;
    assert.ok(link.bytes.includes(Buffer.from([0x88, 2, code >> 8, code & 255])), name);
  }
});

test('not a WebSocket, another path, or plain http from the internet', async () => {
  const headers = { Connection: 'Upgrade', Upgrade: 'websocket', 'Sec-WebSocket-Key': Buffer.alloc(16).toString('base64'), 'Sec-WebSocket-Version': '13' };
  const ask = (url, extra) => request(server.port, 'GET', url, { headers: { ...headers, ...extra } }).then((answer) => answer.status);
  assert.equal(await ask('/ws/other'), 404);
  assert.equal(await ask('/ws/coop', { 'Sec-WebSocket-Version': '8' }), 400);
  assert.equal(await ask('/ws/coop', { 'Sec-WebSocket-Key': 'short' }), 400);
  assert.equal(await ask('/ws/coop', { 'X-Forwarded-Proto': 'http' }), 403);
  assert.equal((await request(server.port, 'GET', '/api/health')).status, 200);
});

/** A server of its own with short times. */
async function quickServer(coop) {
  const folder = mkdtempSync(path.join(os.tmpdir(), 'thoth-coop-'));
  const config = { ...readConfig({ PLAYER_DATA: path.join(folder, 'PlayerData'), GAME_BUILDS: path.join(folder, 'Builds') }), port: 0, log: () => {}, coop };
  const app = createApp(config);
  const port = await app.listen();
  return {
    port, app,
    async stop() {
      await app.close(500);
      rmSync(folder, { recursive: true, force: true, maxRetries: 5, retryDelay: 100 });
    }
  };
}

test('a flood of messages ends the connection', async () => {
  const quick = await quickServer({ perSecond: 10, burst: 20, flood: 30 });
  const player = await signedUp(quick.port, 'Chatty');
  const one = connect(player, 'role=host', { port: quick.port });
  await one.next();
  for (let i = 0; i < 80; i++) one.send({ t: 'talk' });
  await refusedWith(one, 'too_many');
  await quick.stop();
});

test('what piled up while the line stalled does not throw a player out; only old positions are dropped', async () => {
  const [a, b] = await Promise.all([signedUp(server.port, 'Stall_a'), signedUp(server.port, 'Stall_b')]);
  const { one, two } = await pair(a, b);
  for (let i = 0; i < 400; i++) one.send({ t: 'pos', i });
  one.send({ t: 'world', done: 'FirstWord' });
  let message, positions = 0;
  while ((message = await two.next()).t === 'pos') positions++;
  assert.equal(message.done, 'FirstWord', 'what matters still arrives');
  assert.ok(positions >= 100 && positions < 200, `${positions} positions were passed on`);
  assert.equal(one.socket.readyState, WebSocket.OPEN);
  await closeAll(one, two);
});

test('asking for codes as a host is no way around the limit', async () => {
  const quick = await quickServer({ joinsPerAddress: 3 });
  const [owner, spy] = await Promise.all([signedUp(quick.port, 'Owner'), signedUp(quick.port, 'Spy')]);
  const one = connect(owner, 'role=host', { port: quick.port });
  const { code } = await one.next();
  for (let i = 0; i < 3; i++) await refusedWith(connect(spy, `role=host&code=${code}`, { port: quick.port }), 'full');
  await refusedWith(connect(spy, `role=host&code=${code}`, { port: quick.port }), 'too_many');
  await refusedWith(connect(spy, 'role=host&code=ZZZZZ', { port: quick.port }), 'too_many');
  const back = connect(owner, `role=host&code=${code}`, { port: quick.port });
  assert.equal((await back.next()).code, code, 'the own room is always open');
  await closeAll(back);
  await quick.stop();
});

test('guessing of codes stops', async () => {
  const quick = await quickServer({ joinsPerAddress: 3 });
  const player = await signedUp(quick.port, 'Guesser');
  for (let i = 0; i < 3; i++) await refusedWith(connect(player, 'role=guest&code=ZZZZZ', { port: quick.port }), 'no_room');
  await refusedWith(connect(player, 'role=guest&code=ZZZZZ', { port: quick.port }), 'too_many');
  await quick.stop();
});

test('pings keep a quiet player, a silent one is dropped, and a room without host ends', async () => {
  const quick = await quickServer({ pingMs: 100, silenceMs: 400, graceMs: 300 });
  const [a, b] = await Promise.all([signedUp(quick.port, 'Quiet_a'), signedUp(quick.port, 'Quiet_b')]);
  const { one, two, code } = await pair(a, b, { port: quick.port });
  await sleep(800);
  assert.equal(one.socket.readyState, WebSocket.OPEN, 'it answered the pings by itself');
  // A raw socket never answers them.
  const mute = await rawPlayer(b, `role=guest&code=${code}`, { port: quick.port });
  assert.equal(await two.ended, 4001);
  await mute.ended;
  assert.equal((await one.next()).on, true);
  assert.equal((await one.next()).why, 'lost');
  const three = connect(b, `role=guest&code=${code}`, { port: quick.port });
  await three.next();
  await closeAll(one);
  assert.equal((await three.next()).on, false);
  assert.deepEqual(await three.next(), { t: 'no', why: 'no_room' });
  await quick.stop();
});

test('every player hears from the server now and then, also alone in a room', async () => {
  const quick = await quickServer({ beatMs: 50 });
  const player = await signedUp(quick.port, 'Beating');
  const one = connect(player, 'role=host', { port: quick.port });
  await one.next();
  assert.equal(await one.raw(), '{"t":"hb"}');
  assert.equal(await one.raw(), '{"t":"hb"}');
  await closeAll(one);
  await quick.stop();
});

test('stopping the server does not wait for open connections', async () => {
  const quick = await quickServer({});
  const player = await signedUp(quick.port, 'Stopper');
  const one = connect(player, 'role=host', { port: quick.port });
  await one.next();
  const mute = await rawPlayer(player, 'role=host', { port: quick.port }); // this one never closes its side
  const start = Date.now();
  await quick.stop();
  assert.ok(Date.now() - start < 3000);
  await mute.ended;
});
