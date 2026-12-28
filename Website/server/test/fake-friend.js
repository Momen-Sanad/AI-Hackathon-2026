// A friend who is not there: joins a room, walks in circles and prints what arrives. For trying the co-op by hand.
//   node test/fake-friend.js --code ABCDE                    joins as the guest
//   node test/fake-friend.js --host                          opens a room and prints its code
//   --url http://localhost:8080   the website (https for one behind a tunnel)
//   --name N --password P         an account to use (made if it is new); without them a new one with a random password
//   --center x,y,z                where to walk; without it around the other player, once that one has moved
//   --did ['{"kind":...}']        send one "did" when both are there
//   --seconds 300                 leave after this time and say whether the connection held
import { randomBytes } from 'node:crypto';
import { parseArgs } from 'node:util';

const argv = process.argv.slice(2);
const bare = argv.indexOf('--did'); // --did alone sends the sample
if (bare >= 0 && (argv[bare + 1] === undefined || argv[bare + 1].startsWith('--')))
  argv.splice(bare + 1, 0, '{"kind":"quest","quest":"carryGrain","step":"lift"}');
const { values: options } = parseArgs({
  args: argv,
  options: {
    url: { type: 'string', default: 'http://localhost:8080' }, code: { type: 'string' }, host: { type: 'boolean' },
    name: { type: 'string' }, password: { type: 'string' }, center: { type: 'string' }, did: { type: 'string' }, seconds: { type: 'string' }
  }
});
if (!options.host && !options.code) {
  console.error('Give --code ABCDE to join, or --host to open a room.');
  process.exit(2);
}

const name = options.name ?? `Fake_${randomBytes(4).toString('hex')}`;
const password = options.password ?? randomBytes(18).toString('base64url');
const call = (what) => fetch(new URL(`/api/${what}`, options.url), {
  method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username: name, password })
});
let answer = options.name ? await call('login') : null;
if (!answer?.ok) answer = await call('register');
if (!answer.ok) {
  console.error(`Cannot sign in as ${name}: ${answer.status} ${await answer.text()}`);
  process.exit(1);
}
const cookie = answer.headers.getSetCookie()[0].split(';')[0];

const address = new URL('/ws/coop', options.url);
address.protocol = address.protocol === 'https:' ? 'wss:' : 'ws:';
address.search = new URLSearchParams(options.host ? { role: 'host', ...(options.code && { code: options.code }) } : { role: 'guest', code: options.code });
const socket = new WebSocket(address, { headers: { Cookie: cookie } });

const started = Date.now();
let center = options.center?.split(',').map(Number) ?? null;
let friend = false, angle = 0, leaving = false;
const counts = {};
const send = (value) => socket.readyState === WebSocket.OPEN && socket.send(JSON.stringify(value));

const walk = setInterval(() => {
  if (!friend) return;
  angle += 0.1 / 2; // half a turn in about six seconds
  const [x, y, z] = center ?? [0, 0, 0];
  const degrees = (-angle * 180 / Math.PI % 360 + 360) % 360;
  send({ t: 'pos', x: +(x + 2 * Math.cos(angle)).toFixed(2), y, z: +(z + 2 * Math.sin(angle)).toFixed(2), r: +degrees.toFixed(1), v: 1, busy: false });
}, 100);

function came() {
  if (options.did) send({ t: 'did', n: 1, ...JSON.parse(options.did) });
  friend = true;
}

socket.onmessage = ({ data }) => {
  const message = JSON.parse(data);
  counts[message.t] = (counts[message.t] ?? 0) + 1;
  if (message.t === 'hb') return;
  if (message.t === 'pos') center ??= [message.x, message.y, message.z];
  else console.log(data.length > 300 ? `${data.slice(0, 300)}... (${data.length} characters)` : data);
  if (message.t === 'room') {
    console.log(`room ${message.code}, I am ${message.me}`);
    if (message.friend) came();
  }
  if (message.t === 'friend') { if (message.on) came(); else friend = false; }
};
socket.onclose = ({ code }) => {
  clearInterval(walk);
  const held = Math.round((Date.now() - started) / 1000);
  console.log(`closed with ${code} after ${held} s; received ${JSON.stringify(counts)}`);
  process.exit(leaving ? 0 : 1);
};

const leave = () => { leaving = true; send({ t: 'bye' }); };
process.on('SIGINT', leave);
if (options.seconds) setTimeout(leave, Number(options.seconds) * 1000);
