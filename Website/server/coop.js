// Two players in one village: a small WebSocket relay. The host's game decides everything; the server only passes the
// messages of one seat to the other and keeps the host's last save. The protocol is in ../COOP.md.
import { isUtf8 } from 'node:buffer';
import { createHash, randomInt } from 'node:crypto';
import { describeClient } from './http.js';
import { RateLimit } from './limits.js';

const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const LETTERS = 'ABCDEFGHJKMNPQRSTUVWXYZ';
const CODE = new RegExp(`^[${LETTERS}]{5}$`);
const TYPE = /^\s*\{\s*"t"\s*:\s*"([a-z]{1,16})"/;

const KB = 1024;
const STATE_MAX = 2400 * KB;
const WORLD_MAX = 1024 * KB;
const SMALL_MAX = 64 * KB;

// What a player may send. "from" limits a type to one seat. room, friend and no come from the server only.
const RULES = {
  state: { from: 'host', max: STATE_MAX },
  world: { from: 'host', max: WORLD_MAX },
  scene: { from: 'host', max: SMALL_MAX },
  ask: { from: 'guest', max: SMALL_MAX },
  did: { max: SMALL_MAX },
  pos: { max: SMALL_MAX },
  talk: { max: SMALL_MAX },
  away: { max: SMALL_MAX },
  bye: { max: SMALL_MAX }
};

const TIMINGS = {
  pingMs: 25_000,
  beatMs: 20_000,             // a page cannot see pings, so it also gets a message to know that the line is alive
  silenceMs: 60_000,          // no byte from a player for this long: the connection is dead
  graceMs: 10 * 60_000,       // a room without its host lives this long
  perSecond: 60,              // messages of one player
  burst: 120,                 // and after a short stop, so many at once
  flood: 1200,                // over that, positions are dropped; this many more of anything end the connection
  maxRooms: 500,
  joinsPerAddress: 100        // failed tries of a guest in one window, against guessing of codes
};

const DROP_POS_ABOVE = 64 * KB; // an old position is worth nothing when the line is full
const DROP_PEER_ABOVE = 8 * 1024 * KB;
const MAX_FRAGMENTS = 4096;

/** A frame from the server: never masked, never fragmented. */
function frameOf(opcode, payload) {
  const length = payload.length;
  const head = Buffer.alloc(length < 126 ? 2 : length < 65536 ? 4 : 10);
  head[0] = 0x80 | opcode;
  if (length < 126) head[1] = length;
  else if (length < 65536) { head[1] = 126; head.writeUInt16BE(length, 2); }
  else { head[1] = 127; head.writeBigUInt64BE(BigInt(length), 2); }
  return [head, payload];
}

/**
 * One WebSocket on an upgraded socket. onMessage gets the bytes of each whole text message, allow() is asked once per
 * message or control frame, onGone is called once when the connection ends, from either side.
 */
function createSocket(socket, { onMessage, allow, onGone }) {
  let chunks = [], have = 0;
  let parts = null, partsSize = 0;
  let closed = false, gone = false;

  const link = {
    lastSeen: Date.now(),
    get waiting() { return socket.writableLength; },
    get open() { return !closed && !socket.destroyed; },

    write(opcode, payload) {
      if (!link.open) return;
      if (socket.writableLength > DROP_PEER_ABOVE) return void link.destroy(); // this player does not read any more
      socket.cork();
      for (const piece of frameOf(opcode, payload)) socket.write(piece);
      socket.uncork();
    },
    send: (value) => link.write(1, Buffer.isBuffer(value) ? value : Buffer.from(typeof value === 'string' ? value : JSON.stringify(value))),

    /** Says goodbye with a code, and ends the connection a moment later at the latest. */
    close(code) {
      if (!link.open) return;
      const reason = Buffer.alloc(2);
      reason.writeUInt16BE(code);
      link.write(8, reason);
      closed = true;
      chunks = [], parts = null;
      socket.end();
      setTimeout(() => socket.destroy(), 1000).unref();
      end();
    },
    destroy() {
      closed = true;
      socket.destroy();
      end();
    }
  };

  function end() {
    if (gone) return;
    gone = true;
    onGone();
  }

  /** The first n bytes in one piece. */
  function peek(n) {
    while (chunks[0].length < n && chunks.length > 1) chunks.splice(0, 2, Buffer.concat([chunks[0], chunks[1]]));
    return chunks[0];
  }

  /** The next whole frame, or null while bytes are missing. */
  function takeFrame() {
    if (have < 2) return null;
    let head = peek(2);
    const short = head[1] & 0x7f;
    const headLength = 2 + (short === 126 ? 2 : short === 127 ? 8 : 0) + 4;
    // Players' frames are always masked, and no extension was agreed on.
    if (!(head[1] & 0x80) || head[0] & 0x70) return void link.close(1002) ?? null;
    if (have < headLength) return null;
    head = peek(headLength);
    const length = short === 126 ? head.readUInt16BE(2) : short === 127 ? Number(head.readBigUInt64BE(2)) : short;
    const opcode = head[0] & 0x0f, fin = Boolean(head[0] & 0x80);
    if (length > STATE_MAX) return void link.close(1009) ?? null;
    if (opcode >= 8 && (!fin || length > 125)) return void link.close(1002) ?? null;
    if (have < headLength + length) return null;
    const all = chunks.length > 1 ? Buffer.concat(chunks) : chunks[0];
    const mask = all.subarray(headLength - 4, headLength);
    const payload = all.subarray(headLength, headLength + length);
    for (let i = 0; i < payload.length; i++) payload[i] ^= mask[i & 3];
    const rest = all.subarray(headLength + length);
    chunks = rest.length ? [rest] : [];
    have = rest.length;
    return { opcode, fin, payload };
  }

  function handle({ opcode, fin, payload }) {
    if (opcode >= 8) {
      if (!allow()) return;
      if (opcode === 8) return link.close(payload.length >= 2 && payload.readUInt16BE(0) === 1001 ? 1001 : 1000);
      if (opcode === 9) return link.write(10, payload);
      if (opcode !== 10) link.close(1002);
      return;
    }
    if (opcode === 2) return link.close(1003); // text only
    if (opcode === 1 ? parts : opcode !== 0 || !parts) return link.close(1002);
    parts ??= [];
    parts.push(payload);
    partsSize += payload.length;
    if (partsSize > STATE_MAX || parts.length > MAX_FRAGMENTS) return link.close(1009);
    if (!fin) return;
    const message = parts.length === 1 ? parts[0] : Buffer.concat(parts);
    parts = null, partsSize = 0;
    // A browser drops the whole connection on broken text, so it must not reach the friend.
    if (!isUtf8(message)) return link.close(1007);
    if (allow()) onMessage(message);
  }

  function receive(chunk) {
    if (closed || !chunk.length) return;
    link.lastSeen = Date.now();
    chunks.push(chunk);
    have += chunk.length;
    while (!closed) {
      const frame = takeFrame();
      if (!frame) break;
      handle(frame);
    }
  }

  socket.setTimeout(0);
  socket.setNoDelay(true);
  socket.on('data', receive);
  socket.on('end', () => link.destroy()); // the http server allows half open sockets
  socket.on('close', () => link.destroy());
  link.receive = receive;
  return link;
}

/** The rooms. upgrade() is the listener of the server's "upgrade" event. */
export function createCoop({ playerOf, trustProxy, log, windowMs = 10 * 60_000, ...timings }) {
  const set = { ...TIMINGS, ...timings };
  const rooms = new Map();   // code -> room
  const hosting = new Map(); // user id -> room, one room for each host
  const players = new Set(); // every open connection
  const joins = new RateLimit(set.joinsPerAddress, windowMs);
  let closing = false;
  let lastPing = Date.now();
  let lastBeat = Date.now();

  const timer = setInterval(tick, Math.max(10, Math.min(5000, set.pingMs, set.beatMs, set.silenceMs / 2, set.graceMs / 2)));
  timer.unref();

  function tick() {
    const now = Date.now();
    const ping = now - lastPing >= set.pingMs;
    if (ping) lastPing = now;
    const beat = now - lastBeat >= set.beatMs;
    if (beat) lastBeat = now;
    for (const player of players) {
      if (now - player.link.lastSeen > set.silenceMs) player.link.destroy();
      else {
        if (ping) player.link.write(9, Buffer.alloc(0));
        if (beat) player.link.send({ t: 'hb' });
      }
    }
    for (const room of rooms.values()) if (!room.host && now - room.hostGoneAt > set.graceMs) removeRoom(room);
    joins.sweep();
  }

  function removeRoom(room) {
    rooms.delete(room.code);
    if (hosting.get(room.hostId) === room) hosting.delete(room.hostId);
    if (room.guest) refuse(room.guest, 'no_room');
    log(`coop: a room ended (${rooms.size} open)`);
  }

  function refuse(player, why) {
    player.link.send({ t: 'no', why });
    player.link.close(4000);
  }

  const newCode = () => {
    for (;;) {
      const code = Array.from({ length: 5 }, () => LETTERS[randomInt(LETTERS.length)]).join('');
      if (!rooms.has(code)) return code;
    }
  };

  const friendOf = (player) => player.room?.[player.seat === 'host' ? 'guest' : 'host'] ?? null;

  /** The player left the room or lost the connection. */
  function leave(player) {
    players.delete(player);
    const { room, seat } = player;
    if (!room || room[seat] !== player) return; // refused, or replaced by a newer connection
    const friend = friendOf(player);
    room[seat] = null;
    if (seat === 'host') room.hostGoneAt = Date.now();
    friend?.link.send({ t: 'friend', on: false, name: player.name, why: player.saidBye ? 'left' : 'lost' });
    log(`coop: the ${seat} ${player.saidBye ? 'left' : 'is gone'}`);
  }

  function sit(player, room, seat) {
    const old = room[seat];
    player.room = room;
    player.seat = seat;
    room[seat] = player;
    if (seat === 'host') room.hostGoneAt = null;
    old?.link.close(4001); // the same player on a newer connection; it is no longer in the seat, so the friend hears no "off"
    const friend = friendOf(player);
    player.link.send({ t: 'room', code: room.code, role: seat, me: player.name, friend: friend?.name ?? null });
    // Sent even if the friend was on already: whoever gets it starts over with this connection.
    friend?.link.send({ t: 'friend', on: true, name: player.name });
    if (seat === 'guest' && room.state) player.link.send(room.state);
    log(`coop: the ${seat} came in (${rooms.size} open)`);
  }

  function join(player, user, role, wanted, address) {
    player.userId = user.id;
    player.name = user.username;
    if ((role !== 'host' && role !== 'guest') || (wanted && !CODE.test(wanted))) return refuse(player, 'no_room');
    if (role === 'host') {
      let room = wanted ? rooms.get(wanted) : hosting.get(user.id);
      // Asking for a code that is not one's own tells whether it is in use, so it counts like a try of a guest.
      if (wanted && room?.hostId !== user.id && !joins.take(address)) return refuse(player, 'too_many');
      if (room && room.hostId !== user.id) return refuse(player, 'full');
      if (!room) {
        const before = hosting.get(user.id);
        if (before) removeRoom(before);
        if (rooms.size >= set.maxRooms) return refuse(player, 'too_many');
        room = { code: wanted || newCode(), hostId: user.id, host: null, guest: null, state: null, hostGoneAt: null };
        rooms.set(room.code, room);
        hosting.set(user.id, room);
      } else if (!wanted) room.state = null; // a new start of the host's page: the old save is not this game's
      return sit(player, room, 'host');
    }
    if (!joins.take(address)) return refuse(player, 'too_many');
    const room = wanted && rooms.get(wanted);
    if (!room) return refuse(player, 'no_room');
    if (room.guest && room.guest.userId !== user.id) return refuse(player, 'full');
    joins.giveBack(address); // only failed tries count
    sit(player, room, 'guest');
  }

  function relay(player, message) {
    const type = TYPE.exec(message.toString('latin1', 0, 64))?.[1];
    const rule = type && Object.hasOwn(RULES, type) ? RULES[type] : null;
    const wrong = !rule ? 'unknown' : rule.from && rule.from !== player.seat ? 'not for this seat' : message.length > rule.max ? 'too big' : null;
    if (wrong) {
      // Once for each kind, so that a broken page cannot fill the log.
      const note = `${wrong} ${type ?? ''}`;
      if (!player.complaints.has(note) && player.complaints.size < 20) {
        player.complaints.add(note);
        log(`coop: ignored a message of the ${player.seat}: ${note} (${message.length} bytes)`);
      }
      return;
    }
    if (type === 'bye') {
      player.saidBye = true;
      return player.link.close(1000);
    }
    if (type === 'state') player.room.state = Buffer.from(message);
    const friend = friendOf(player);
    // An old position is worth nothing: when too many came at once, or when the friend's line is full.
    if (!friend || (type === 'pos' && (player.hurried() || friend.link.waiting > DROP_POS_ABOVE))) return;
    friend.link.send(message);
  }

  function accept(socket, head) {
    let tokens = set.burst, filled = Date.now();
    const player = { room: null, seat: null, saidBye: false, complaints: new Set(), hurried: () => tokens < 0 };
    player.link = createSocket(socket, {
      onGone: () => leave(player),
      onMessage: (message) => { if (player.room) relay(player, message); },
      // A line that stalls for a moment delivers everything at once afterwards, so a player over the share is not thrown
      // out at once: only one who goes on far beyond it.
      allow() {
        const now = Date.now();
        tokens = Math.min(set.burst, tokens + (now - filled) * set.perSecond / 1000) - 1;
        filled = now;
        if (tokens >= -set.flood) return true;
        refuse(player, 'too_many');
        return false;
      }
    });
    players.add(player);
    if (head.length) queueMicrotask(() => player.link.receive(head));
    return player;
  }

  /** Answers a request that never becomes a WebSocket. */
  function turnAway(socket, status) {
    socket.end(`HTTP/1.1 ${status}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n`);
    setTimeout(() => socket.destroy(), 1000).unref();
  }

  return {
    upgrade(req, socket, head) {
      socket.on('error', () => socket.destroy());
      try {
        if (closing) return socket.destroy();
        const url = URL.parse(req.url, 'http://server');
        if (url?.pathname !== '/ws/coop') return turnAway(socket, '404 Not Found');
        const client = describeClient(req, trustProxy);
        if (client.unsafe) return turnAway(socket, '403 Forbidden'); // the cookie must not travel in the open
        const key = req.headers['sec-websocket-key'];
        if (req.method !== 'GET' || req.headers.upgrade?.toLowerCase() !== 'websocket' || req.headers['sec-websocket-version'] !== '13'
          || !/^[A-Za-z0-9+/]{22}==$/.test(key ?? '')) return turnAway(socket, '400 Bad Request');
        const answer = createHash('sha1').update(key + WS_GUID).digest('base64');
        socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${answer}\r\n\r\n`);
        // Refusals come after the upgrade: a browser does not show the page why an upgrade failed.
        const player = accept(socket, head);
        // Browsers always send Origin. A program without one has no cookie of somebody else to use.
        const { origin, host } = req.headers;
        if (origin && URL.parse(origin)?.host !== host) return refuse(player, 'other_site');
        const user = playerOf(req);
        if (!user) return refuse(player, 'signed_out');
        join(player, user, url.searchParams.get('role'), url.searchParams.get('code')?.toUpperCase() ?? '', client.address);
      } catch (error) {
        log(`coop: ${error.stack}`);
        socket.destroy();
      }
    },

    /** Ends every connection, because the server waits for them before it stops. */
    close() {
      closing = true;
      clearInterval(timer);
      rooms.clear();
      hosting.clear();
      for (const player of [...players]) {
        player.room = null;
        player.link.close(1001);
      }
    }
  };
}
