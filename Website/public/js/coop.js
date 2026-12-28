// Two players, one village: the page's end of the connection, and window.ThothCoop for the game (see COOP.md).
// The game pulls messages with next() and gives its own to send(). The page keeps the host's saves to itself.

export const CODE = /^[ABCDEFGHJKMNPQRSTUVWXYZ]{5}$/;
/** A player's name inside a sentence. It keeps its own order there: in Arabic "zz_" would else be read as "_zz". */
export const isolate = (name) => `\u2068${name}\u2069`;
const EVERY = 5000;               // the host's state (large) goes out at most this often, a new chapter at once
const LARGEST = 2.4e6;            // the largest state the server takes
const SILENCE = 50_000;           // the server says "hb" every 20 s: this long without a word, and the line is dead
// Nothing at all is heard while a save is coming down, so a guest waits longer: this long for the first one,
// and after that the time the last one needs on a very slow line (SLOWEST bytes each millisecond).
const FIRST_STATE = 300_000, SLOWEST = 10;
const FOR_GAME = ['room', 'friend', 'away', 'pos', 'talk', 'did', 'ask', 'scene', 'world'];

const socketAddress = (role, code) =>
  `${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws/coop?role=${role}${code ? '&code=' + code : ''}`;

/** A newer world over an older one. signs, teachers and book hold only what changed, so they are joined, not replaced. */
function overlay(older, newer) {
  const world = { ...older, ...newer };
  for (const key of ['signs', 'teachers']) if (older[key] && newer[key]) world[key] = { ...older[key], ...newer[key] };
  if (older.book && newer.book) world.book = [...new Map([...older.book, ...newer.book].map((page) => [page.concept, page])).values()];
  return world;
}

/**
 * role: 'host' or 'guest'. code: the room to open or to join (a host may have none).
 * changed(): something that the page shows is different. refused(why): the server said no, and the page has to act.
 */
export function openCoop({ role, code, changed = () => {}, refused = () => {} }) {
  const host = role === 'host';
  const link = { role, code: code || '', friend: null, away: false, connected: false, joined: false };
  let socket, timer, stateTimer, tries = 0, openedAt = 0, heardAt = 0, stopped = false;
  let latest = null, sentState = null, sentChapter = null, sentAt = 0;
  let firstState;
  const first = new Promise((resolve) => { firstState = resolve; });
  let saved = null;               // the host's last save, on the guest's page

  // ---------------------------------------------------------------- for the game
  let queue = [];
  function push(type, text) {
    if (type === 'pos' || type === 'state') queue = queue.filter((item) => item.type !== type);
    if (type === 'world') {
      // A field that is missing means "leave it alone", so a newer world is laid over the older one.
      const older = queue.find((item) => item.type === 'world');
      if (older) {
        queue = queue.filter((item) => item !== older);
        text = JSON.stringify(overlay(JSON.parse(older.text), JSON.parse(text)));
      }
    }
    queue.push({ type, text });
    if (queue.length > 500) queue.shift();
  }

  function friendGone(why) {
    if (link.friend === null) return;
    link.why = why;
    link.friend = null;
    link.away = false;
    queue = queue.filter((item) => item.type !== 'pos');
    push('friend', JSON.stringify({ t: 'friend', on: false, name: null, why }));
  }

  // ---------------------------------------------------------------- the socket
  const open = () => socket?.readyState === WebSocket.OPEN && link.connected;

  function write(text) {
    if (socket?.readyState === WebSocket.OPEN) socket.send(text);
  }

  function connect() {
    clearTimeout(timer);
    if (stopped || (socket && socket.readyState <= WebSocket.OPEN)) return;
    const mine = new WebSocket(socketAddress(role, link.code));
    socket = mine;
    heardAt = Date.now();
    mine.onopen = () => { openedAt = heardAt = Date.now(); };
    mine.onmessage = (event) => { if (socket !== mine) return; heardAt = Date.now(); receive(event.data); };
    mine.onclose = (event) => { if (socket === mine) dropped(event.code); };
  }

  function dropped(code) {
    socket = null;
    link.connected = false;
    clearTimeout(stateTimer);
    // Only a connection that held for a while starts the waiting again from one second.
    if (openedAt && Date.now() - openedAt > 10000) tries = 0;
    openedAt = 0;
    // The same player opened the room in another window: that one has the seat now, and this one must not take it back.
    if (code === 4001) stopped = link.elsewhere = true;
    friendGone('lost');
    changed();
    if (!stopped) timer = setTimeout(connect, Math.min(15, 2 ** tries++) * 1000);
  }

  /** A network can die without a word, and the browser then calls the line open for minutes. */
  function listen() {
    const patience = host || !link.connected ? SILENCE : saved ? SILENCE + saved.state.length / SLOWEST : FIRST_STATE;
    if (stopped || !socket || Date.now() - heardAt < patience) return;
    const dead = socket;
    dropped();   // at once: closing a dead line waits for an answer that never comes
    dead.close();
  }

  function receive(data) {
    if (typeof data !== 'string') return;
    let message;
    try { message = JSON.parse(data); } catch (error) { return console.warn('co-op: not JSON', error); }
    const type = message?.t;
    if (type === 'hb') return;   // only says that the line is alive
    if (type === 'room') {
      link.code = String(message.code || link.code);
      link.friend = message.friend ?? null;
      link.away = false;
      link.connected = link.joined = true;
      sentState = sentChapter = null;
      push(type, data);
      flush();
      if (document.hidden) write(JSON.stringify({ t: 'away', on: true }));
    } else if (type === 'friend') {
      link.friend = message.on ? message.name ?? '' : null;
      link.why = message.why;
      link.away = false;
      if (!message.on) queue = queue.filter((item) => item.type !== 'pos');
      push(type, data);
      if (message.on && document.hidden) write(JSON.stringify({ t: 'away', on: true }));
    } else if (type === 'away') {
      link.away = Boolean(message.on);
      push(type, data);
    } else if (type === 'state') {
      if (host || typeof message.state !== 'string') return;
      saved = { state: message.state, summary: message.summary || {} };
      push(type, JSON.stringify({ t: 'state', chapter: Number(saved.summary.chapter) || 1 }));
      firstState(saved);
    } else if (type === 'no') {
      return no(String(message.why || ''));
    } else if (FOR_GAME.includes(type)) {
      return push(type, data);
    } else {
      return console.warn('co-op: unknown message', type);
    }
    changed();
  }

  function no(why) {
    // A host that cannot have its old code back takes a new one.
    if (host && link.code && (why === 'no_room' || why === 'full')) { link.code = ''; return; }
    // A guest who was in the room waits for the host to come back.
    if (!host && link.joined && (why === 'no_room' || why === 'full')) return;
    if (why === 'too_many') { tries = 4; return; }
    stopped = true;
    refused(why);
  }

  // ---------------------------------------------------------------- the host's saves
  /** `now` sends without waiting, when the page may be about to close. */
  function flush(now = false) {
    clearTimeout(stateTimer);
    if (!host || !open() || !latest || latest.state === sentState) return;
    const chapter = latest.summary?.chapter ?? null;
    const wait = now || sentState === null || chapter !== sentChapter ? 0 : sentAt + EVERY - Date.now();
    if (wait > 0) { stateTimer = setTimeout(flush, wait); return; }
    const text = JSON.stringify({ t: 'state', state: latest.state, summary: latest.summary });
    sentState = latest.state;
    sentChapter = chapter;
    sentAt = Date.now();
    if (new Blob([text]).size > LARGEST) return console.warn('co-op: the save is too big to share');
    write(text);
  }

  // ---------------------------------------------------------------- what the page and the game use
  window.ThothCoop = {
    isHost: () => host,
    next: () => queue.shift()?.text ?? '',
    send: (text) => {
      if (!open()) return;
      // Where somebody stood a moment ago is worth nothing when the line is full.
      if (socket.bufferedAmount > 65536 && String(text).startsWith('{"t":"pos"')) return;
      write(String(text));
    }
  };

  link.offer = (state, summary) => {
    if (!host || !state) return;
    latest = { state, summary: summary || {} };
    flush();
  };
  link.flush = () => flush(true);
  /** The guest: resolves with the first save of the host. */
  link.firstState = () => first;
  /** The guest: what the game loads. */
  link.state = () => saved?.state ?? '';
  link.summary = () => saved?.summary ?? null;
  /** Says goodbye, so that the friend knows that nothing broke. */
  link.bye = () => {
    flush(true);
    write(JSON.stringify({ t: 'bye' }));
    stopped = true;
    clearTimeout(timer);
    clearTimeout(stateTimer);
    clearInterval(watch);
    socket?.close(1000);
  };
  /** After signing in again. */
  link.again = () => { stopped = link.elsewhere = false; tries = 0; clearInterval(watch); watch = setInterval(listen, 5000); connect(); };

  let watch = setInterval(listen, 5000);
  const wake = () => { if (!stopped) { tries = 0; listen(); connect(); } };
  addEventListener('online', wake);
  addEventListener('offline', () => socket?.close());
  document.addEventListener('visibilitychange', () => {
    if (!stopped && open()) write(JSON.stringify({ t: 'away', on: document.hidden }));
    if (!document.hidden) wake();
  });
  connect();
  return link;
}
