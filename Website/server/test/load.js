// How the server does with a full hall: node test/load.js [players]
// Every player registers, saves 5 times and loads 5 times, all at once.
import { password, createPlayer, saveOf, startServer } from './helpers.js';

const count = Number(process.argv[2] || 50);
const server = await startServer({ limits: { registrationsPerAddress: count } });
const state = JSON.stringify({ words: Array.from({ length: 1500 }, (_, i) => ({ sign: 'wave', by: i, day: i % 9 })) });
const times = {};
let failed = 0;

async function timed(name, promise, expected) {
  const start = performance.now();
  const { status } = await promise;
  (times[name] ??= []).push(performance.now() - start);
  if (status !== expected) failed++;
}

const start = performance.now();
await Promise.all(Array.from({ length: count }, async (_, i) => {
  const player = createPlayer(server.port);
  await timed('register', player.call('POST', '/register', { username: 'Player' + i, password }), 201);
  for (let turn = 0; turn < 5; turn++) {
    await timed('save', player.call('PUT', '/saves/1', saveOf(state)), 200);
    await timed('load', player.call('GET', '/saves/1'), 200);
    await timed('list', player.call('GET', '/saves'), 200);
  }
}));
const whole = performance.now() - start;

// The saves again without the slow passwords in between, all 50 in the same moment.
const players = await Promise.all(Array.from({ length: count }, async (_, i) => {
  const player = createPlayer(server.port);
  await player.call('POST', '/login', { username: 'Player' + i, password });
  return player;
}));
await Promise.all(players.map((player) => timed('save together', player.call('PUT', '/saves/2', saveOf(state)), 200)));
await Promise.all(players.map((player) => timed('load together', player.call('GET', '/saves/2'), 200)));

console.log(`${count} players, saves of ${Math.round(state.length / 1024)} KB, ${Math.round(whole)} ms in all, ${failed} failed, ${Math.round(process.memoryUsage().rss / 1048576)} MB of memory`);
for (const [name, list] of Object.entries(times)) {
  list.sort((a, b) => a - b);
  const at = (part) => `${Math.round(list[Math.min(list.length - 1, Math.floor(list.length * part))])} ms`;
  console.log(`${name.padEnd(14)} ${String(list.length).padStart(4)} calls   middle ${at(0.5).padStart(8)}   95% ${at(0.95).padStart(8)}   slowest ${at(1).padStart(8)}`);
}
await server.stop();
process.exitCode = failed ? 1 : 0;
