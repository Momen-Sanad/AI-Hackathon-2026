// The page with the game: finds the save, loads the Unity build, and keeps every step safe.
import { api, both, explain } from '/js/site.js';
import { chapterOf, paint, putSave, reconcile, waiting } from '/js/saves.js';
import { CODE, isolate, openCoop } from '/js/coop.js';

const $ = (id) => document.getElementById(id);
const say = (element, english, arabic) => element.replaceChildren(both(english, arabic));
const address = new URL(location.href);
const slot = Number(address.searchParams.get('slot'));
const touchOnly = matchMedia('(hover: none) and (pointer: coarse)').matches;
const canvas = $('game');
let player, unity, saver, entered = false, over = false;
// Playing together: ?together=1 opens a village for a friend, ?join=ABCDE comes into one.
const join = (address.searchParams.get('join') || '').trim().toUpperCase();
const together = !join && address.searchParams.get('together') === '1';
let coop, friendName = null, coopBefore = {};

// ---------------------------------------------------------------- sound
// iPhones start sound only inside a tap, so every AudioContext that Unity makes is remembered and woken by the player's taps.
const sounds = new Set();
for (const name of ['AudioContext', 'webkitAudioContext']) {
  const Original = window[name];
  if (Original) window[name] = class extends Original { constructor(...options) { super(...options); sounds.add(this); } };
}
const wakeSound = () => { if (entered) for (const sound of sounds) if (sound.state !== 'running' && sound.state !== 'closed') sound.resume().catch(() => {}); };
for (const kind of ['pointerup', 'touchend', 'keydown']) addEventListener(kind, wakeSound, true);

// ---------------------------------------------------------------- keys
// Unity listens to every key of the window. This was here first, so keys pressed inside the page's own controls stay there,
// and all others (Tab too) go to the game.
for (const kind of ['keydown', 'keypress', 'keyup']) addEventListener(kind, (event) => {
  if (!event.target.closest?.('#corner, #gate, dialog')) return;
  event.stopImmediatePropagation();
  if (kind === 'keydown' && event.key === 'Escape' && event.target.closest('#corner')) { fold(false); canvas.focus(); }
}, true);

// ---------------------------------------------------------------- something worth reading
const facts = [
  ['The strike in this story is real. In year 29 of Ramesses III, the workmen of Deir el-Medina stopped work because their grain was late. A papyrus in Turin tells of it.',
    'الإضراب اللي في الحكاية حقيقي. سنة 29 من حكم رمسيس التالت، عمال دير المدينة وقفوا الشغل عشان القمح اتأخر. ده مكتوب في بردية في تورينو.'],
  ['You make up your own signs. When somebody does not understand, click the thing you mean first, then draw again.',
    'إنت اللي بتخترع العلامات. لو حد مافهمكش، دوس الأول على الحاجة اللي تقصدها، وبعدين ارسم تاني.'],
  ['The workmen really had marks of their own, beside the hieroglyphs that the scribes wrote.',
    'العمال كان عندهم فعلًا علامات خاصة بيهم، جنب الهيروغليفي اللي الكتبة بيكتبوه.'],
  ['The real village had no well. Donkeys and water carriers brought the water. The well is in the game so that you can point at it.',
    'القرية الحقيقية ماكانش فيها بير. المية كانت بتيجي على الحمير ومع السقّايين. البير في اللعبة عشان تعرف تشاور عليه.'],
  ['Nobody in the village is told to join the strike. Everyone decides alone, and you can see why.',
    'محدش في القرية حد بيقوله يضرب. كل واحد بيقرر لوحده، وإنت تقدر تشوف ليه.']
];
let fact = Math.floor(Math.random() * facts.length), factTimer;
function nextFact() {
  fact = (fact + 1) % facts.length;
  say($('fact'), ...facts[fact]);
  clearTimeout(factTimer);
  factTimer = setTimeout(nextFact, 14000);
}
$('next-fact').onclick = nextFact;
nextFact();

// ---------------------------------------------------------------- when something is wrong
const problems = {
  build: ['The game is not here yet', 'اللعبة لسه مش موجودة', 'The game file is being put on the server. Try again in a few minutes.', 'ملف اللعبة بيتحط على السيرفر. جرّب تاني كمان كام دقيقة.'],
  memory: ['Not enough memory', 'الذاكرة مش كفاية', 'Close other tabs and apps, then try again. On an older phone, a computer works better.', 'اقفل الصفحات والتطبيقات التانية وجرّب تاني. لو الموبايل قديم، الكمبيوتر أحسن.'],
  webgl: ['This browser cannot show the game', 'المتصفح ده مش بيعرف يعرض اللعبة', 'The game needs WebGL 2. Update your browser, or open this page in a new Chrome, Edge, Firefox or Safari.', 'اللعبة محتاجة WebGL 2. حدّث المتصفح، أو افتح الصفحة في Chrome أو Edge أو Firefox أو Safari جديد.'],
  download: ['The download stopped', 'التحميل وقف', 'Check your connection and try again.', 'اتأكد من النت وجرّب تاني.'],
  crash: ['The game stopped', 'اللعبة وقفت', 'Something broke inside the game. Try again to go on from your last save.', 'حاجة اتكسرت جوه اللعبة. جرّب تاني عشان تكمّل من آخر حفظ.'],
  no_room: ['No village with this code', 'مفيش قرية بالكود ده', 'Check the five letters with your friend. Their game has to be open.', 'راجع الخمس حروف مع صاحبك. لازم اللعبة تكون مفتوحة عنده.'],
  full: ['The village is full', 'القرية مليانة', 'Two players are already in it.', 'فيها اتنين لاعبين خلاص.'],
  other_site: ['You cannot play together from here', 'ماينفعش تلعبوا سوا من هنا', 'Open the game at its own address and try again.', 'افتح اللعبة من عنوانها وجرّب تاني.']
};
function fail(kind, error) {
  if (over) return;
  over = true;
  coop?.bye();
  if (error) console.warn('The game could not go on:', error);
  let [title, titleArabic, text, textArabic] = problems[kind] || ['Your story did not load', 'حكايتك ماتحمّلتش'];
  if (!problems[kind]) ({ english: text, arabic: textArabic } = explain(error));
  say($('problem-title'), title, titleArabic);
  say($('problem-text'), text, textArabic);
  $('problem-kept').hidden = !entered || kind === 'webgl';
  $('loading').hidden = $('gate-back').hidden = true;
  $('gate').hidden = $('problem').hidden = false;
  $('corner').hidden = true;
  document.body.classList.remove('playing');
  clearTimeout(factTimer);
  $('problem-title').focus();
}
$('retry').onclick = () => { $('retry').setAttribute('aria-busy', 'true'); location.reload(); };
const kindOf = (message) => (/memory|allocat|OOM/i.test(message) ? 'memory' : /webgl|graphics/i.test(message) ? 'webgl' : 'crash');

// ---------------------------------------------------------------- saving
/** One request at a time, the newest state wins, and until the server has it a copy stays on this device. */
class Saver {
  constructor(save, fresh) {
    this.base = save?.updatedAt;
    this.fresh = fresh && Boolean(save);
    this.state = fresh ? '' : save?.state ?? '';
    this.sent = save?.unsent || fresh ? null : this.state;
    this.seconds = 0;    // played and not yet counted by the server
    this.item = null;    // not yet on the server
    this.tries = 0;
    this.count = 0;      // how often the game has saved
    this.clock = 0;      // how far the clock of the server is ahead of this device
    if (save?.unsent) { this.item = save.unsent; this.seconds = save.unsent.playSeconds || 0; }
  }

  add(state, summary) {
    if (!state) return;
    this.count++;
    this.state = state;
    if (state === this.sent && !this.item && this.seconds < 30) return show('saved');
    this.item = { state, summary };
    this.keep();
    // From here on the new story is the one to go on with.
    if (address.searchParams.has('new')) {
      address.searchParams.delete('new');
      history.replaceState(null, '', address);
    }
    this.tries = 0;
    this.send();
  }

  keep() {
    this.kept = waiting.write(player, slot, { ...this.item, playSeconds: Math.round(this.seconds), savedAt: Date.now() + this.clock, base: this.base, fresh: this.fresh });
  }

  async send() {
    clearTimeout(this.timer);
    if (!this.item) return;
    if (this.busy) return;
    const item = this.item, seconds = Math.round(this.seconds), hidden = document.hidden;
    this.busy = item;
    show('saving');
    try {
      // A small save outlives the page (keepalive). When the page may be closing there is time for one request only.
      const { updatedAt } = await putSave(slot, { ...item, playSeconds: seconds, fresh: this.fresh && !hidden }, { keepalive: JSON.stringify(item).length < 56000 && (hidden || !this.tries) });
      this.base = updatedAt;
      this.clock = (new Date(updatedAt).getTime() - Date.now()) || 0;
      this.fresh = false;
      this.sent = item.state;
      this.seconds = Math.max(0, this.seconds - seconds);
      this.tries = 0;
      this.busy = null;
      if (this.item === item) {
        this.item = null;
        waiting.clear(player, slot);
        show('saved');
      } else { this.keep(); this.send(); }
    } catch (error) {
      this.busy = null;
      this.tries++;
      if (this.item !== item) this.tries = 1;
      if (error.code === 'signed_out') show('signed-out');
      else if (error.status === 400 || error.status === 413) show('refused');
      else {
        show(this.kept ? 'kept' : 'lost');
        this.timer = setTimeout(() => this.send(), Math.min(60, 2 ** this.tries) * 1000);
      }
    }
    this.settle?.();
  }

  retry() { this.tries = 0; return this.send(); }

  /** Waits until everything is sent or has failed, but not longer than `limit`. */
  async done(limit) {
    const end = Date.now() + limit;
    while (this.busy && Date.now() < end)
      await Promise.race([new Promise((resolve) => { this.settle = resolve; }), new Promise((resolve) => setTimeout(resolve, 200))]);
  }
}

const askGame = () => { try { if (entered && !over) unity?.SendMessage('ThothHost', 'SaveNow'); } catch (error) { console.warn(error); } };

function hidePage() {
  if (!saver) return;
  askGame();
  saver.retry();
  coop?.flush();
}
addEventListener('pagehide', hidePage);
addEventListener('pagehide', () => coop?.bye());
document.addEventListener('visibilitychange', () => {
  if (document.hidden) return hidePage();
  keepAwake();
  if (saver) checkPlayer();
});
addEventListener('online', () => saver?.retry());
addEventListener('pageshow', (event) => { if (event.persisted) location.reload(); });
addEventListener('beforeunload', (event) => { if (saver?.item && !saver.kept) event.preventDefault(); });

let lastTick = performance.now();
setInterval(() => {
  const now = performance.now(), step = (now - lastTick) / 1000;
  lastTick = now;
  // A long step means that the device was asleep.
  if (saver && entered && !over && !document.hidden && step < 5) saver.seconds += step;
}, 1000);

/** Someone else may have signed in here in another tab: their account must not get this story. */
async function checkPlayer() {
  const user = await api('GET', '/me').then((data) => data.user).catch(() => undefined);
  if (user === undefined) return;
  if (user?.username !== player) { if (saver.item) saver.keep(); show('signed-out'); } else if (saver.item) saver.retry();
}

// ---------------------------------------------------------------- the control at the edge
const states = {
  idle: ['Nothing to save yet', 'لسه مفيش حاجة تتحفظ'],
  saving: ['Saving', 'بنحفظ'],
  saved: ['Saved', 'اتحفظت'],
  kept: ['Not saved, kept on this device', 'ماتحفظتش، بس موجودة على الجهاز ده'],
  guest: ["Your friend's game keeps the story", 'الحكاية محفوظة عند صاحبك'],
  'guest-out': ['You are signed out. Sign in to go on together', 'خرجت من حسابك. ادخل عشان تكمّلوا سوا'],
  lost: ['Not saved. Keep this page open', 'ماتحفظتش. ماتقفلش الصفحة'],
  refused: ['This step is kept on this device only', 'الخطوة دي على الجهاز ده بس'],
  'signed-out': ['You are signed out. Your story is kept on this device', 'خرجت من حسابك. حكايتك موجودة على الجهاز ده']
};
let toastTimer;
function toast(english, arabic, time) {
  say($('toast'), english, arabic);
  $('toast').classList.add('is-on');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $('toast').classList.remove('is-on'), time);
}
function show(state) {
  const corner = $('corner'), before = corner.dataset.state;
  // A guest keeps no story, so there is nothing of it on this device.
  const [english, arabic] = states[state === 'signed-out' && !saver ? 'guest-out' : state];
  // Trying again is no news: the warning stays until it works.
  if (state === 'saving' && ['kept', 'lost', 'signed-out'].includes(before)) return;
  corner.dataset.state = state;
  say($('save-text'), english, arabic);
  $('sign-in-again').hidden = state !== 'signed-out';
  $('save-now').hidden = state === 'signed-out' || state === 'guest';
  if (state === 'saved') toast(english, arabic, 1800);
  else if (state !== 'saving' && state !== 'idle' && state !== before) {
    toast(english, arabic, 6000);
    if (state === 'signed-out') fold(true);
  }
  // What shows of the room depends on being signed in.
  if ([before, state].includes('signed-out')) drawCoop();
}
function fold(open) {
  $('panel').hidden = !open;
  $('fold').setAttribute('aria-expanded', String(open));
  if (open) $('toast').classList.remove('is-on');
}
$('fold').onclick = (event) => {
  const open = $('panel').hidden;
  fold(open);
  if (event.detail) canvas.focus(); // a click, not the keyboard
  else if (open) $('panel').querySelector('button:not([hidden])').focus();
};
canvas.addEventListener('pointerdown', () => { fold(false); canvas.focus(); });
$('save-now').onclick = () => {
  const before = saver.count;
  askGame();
  setTimeout(() => {
    if (saver.count !== before) return;
    if (saver.item) saver.retry(); else toast('There is nothing new to save yet', 'لسه مفيش حاجة جديدة تتحفظ', 2500);
  }, 600);
  fold(false);
  canvas.focus();
};

async function leave() {
  if (leave.going) return;
  leave.going = true;
  document.body.classList.add('leaving');
  askGame();
  if (saver?.item) saver.retry();
  coop?.bye();
  await saver?.done(5000);
  location.href = '/saves';
}
$('leave').onclick = leave;

const screenRoot = document.documentElement;
const goFull = screenRoot.requestFullscreen || screenRoot.webkitRequestFullscreen;
const isFull = () => Boolean(document.fullscreenElement || document.webkitFullscreenElement);
async function enterFull() {
  try {
    await goFull?.call(screenRoot, { navigationUI: 'hidden' });
    if (!touchOnly) await navigator.keyboard?.lock?.(['Escape']); // Esc closes the drawing pad; holding it leaves the full screen
  } catch { /* not possible on this device: the game goes on without */ }
}
$('full').hidden = !goFull;
$('full').onclick = () => {
  if (isFull()) (document.exitFullscreen || document.webkitExitFullscreen).call(document); else enterFull();
  fold(false);
  canvas.focus();
};
for (const kind of ['fullscreenchange', 'webkitfullscreenchange']) document.addEventListener(kind, () => $('full').classList.toggle('is-on', isFull()));

let awake;
async function keepAwake() {
  if (!entered || over || document.hidden) return;
  try { if (!awake || awake.released) awake = await navigator.wakeLock?.request('screen'); } catch { /* low battery */ }
}

// ---------------------------------------------------------------- signing in again without leaving the game
$('sign-in-again').onclick = () => {
  if (!saver) say($('sign-in-text'), 'Sign in and you are back in the village with your friend.', 'ادخل وهترجع القرية مع صاحبك.');
  $('again-name').value = player;
  $('sign-in-error').hidden = true;
  $('sign-in').showModal();
  $('again-password').focus();
};
$('sign-in-later').onclick = () => $('sign-in').close();
$('sign-in').addEventListener('close', () => { $('again-password').value = ''; canvas.focus(); });
$('sign-in-form').onsubmit = async (event) => {
  event.preventDefault();
  const button = $('sign-in-go');
  if (button.getAttribute('aria-busy')) return;
  if (!$('again-password').value) return $('again-password').focus();
  button.setAttribute('aria-busy', 'true');
  try {
    await api('POST', '/login', { username: player, password: $('again-password').value });
    $('sign-in').close();
    fold(false);
    $('corner').dataset.state = 'idle';
    coop?.again();
    if (!saver) show('guest'); else if (saver.item) saver.retry(); else show('saved');
  } catch (error) {
    const { english, arabic } = explain(error);
    say($('sign-in-error'), english, arabic);
    $('sign-in-error').hidden = false;
    $('again-password').focus();
    $('again-password').select();
  }
  button.removeAttribute('aria-busy');
};

// ---------------------------------------------------------------- phones
for (const kind of ['gesturestart', 'contextmenu']) document.addEventListener(kind, (event) => { if (entered && !event.target.closest('dialog')) event.preventDefault(); });
document.addEventListener('touchmove', (event) => { if (entered && !over && !event.target.closest('dialog, #panel')) event.preventDefault(); }, { passive: false });
document.body.classList.toggle('touch', touchOnly);
// The game lays itself out upright only on what Unity takes for a phone. A tablet that calls itself a computer (iPad) keeps
// the wide picture, so there the control must stay at the edge. The game's own answer comes when it is loaded.
document.body.classList.toggle('phone', /Mobile|Android|iP(ad|hone)/.test(navigator.userAgent));

// ---------------------------------------------------------------- loading
/** Which build suits this device: { webgl, kind }. */
function look() {
  const gl = document.createElement('canvas').getContext('webgl2');
  if (!gl) return { webgl: false };
  const s3tc = gl.getExtension('WEBGL_compressed_texture_s3tc');
  gl.getExtension('WEBGL_lose_context')?.loseContext();
  return { webgl: true, kind: touchOnly || !s3tc ? 'phone' : 'desktop' };
}

function drawProgress(part, bytes) {
  const percent = Math.round(part * 100);
  $('wave').style.strokeDashoffset = 100 - part * 100;
  $('progress').setAttribute('aria-valuenow', percent);
  if (part >= 1) return say($('amount'), 'Downloaded. The village is opening, this can take a minute.', 'اتحمّلت. القرية بتفتح، ممكن تاخد دقيقة.');
  const all = bytes / 1048576, digits = all < 10 ? 1 : 0;
  if (all) say($('amount'), `${(all * part).toFixed(digits)} of ${all.toFixed(digits)} MB`, `${(all * part).toFixed(digits)} من ${all.toFixed(digits)} ميجا`);
  else say($('amount'), `${percent}%`, `${percent}%`);
}

// ---------------------------------------------------------------- downloading ahead
// A guest's game can start only when the host's first save is there, which may be long after: the host watches the film first.
// Its files are fetched meanwhile, kept aside (Unity's own cache cannot be filled from here), and handed to the loader when it asks.
const AHEAD = 'thoth-ahead';
const gameFile = (kind, version, end) => `/game/${kind}/Build/${kind}.${end}?v=${encodeURIComponent(version)}`;
const kept = async (url) => window.caches?.match(url, { cacheName: AHEAD, ignoreVary: true }).catch(() => undefined);

async function fetchAhead(kind, { version }) {
  let got = 0, shown = -1, quiet;
  try {
    const store = await caches.open(AHEAD);       // no `caches` without https: then the game downloads as usual
    for (const old of await store.keys()) if (!old.url.endsWith('?v=' + encodeURIComponent(version))) await store.delete(old);
    for (const end of ['data.gz', 'framework.js.gz', 'wasm.gz']) {
      const url = gameFile(kind, version, end);
      if (await caches.match(url, { ignoreVary: true })) continue;   // here already, or Unity has it from the last visit
      const stop = new AbortController();
      const wait = () => { clearTimeout(quiet); quiet = setTimeout(() => stop.abort(), 60000); };
      wait();
      const response = await fetch(url, { signal: stop.signal });
      if (!response.ok) return say($('amount'), '', '');
      const counted = response.body.pipeThrough(new TransformStream({
        transform(chunk, out) {
          if (over) return stop.abort();
          wait();
          out.enqueue(chunk);
          got += chunk.byteLength;
          const all = Math.floor(got / 1048576);
          if (all !== shown) say($('amount'), `Getting the village meanwhile: ${shown = all} MB`, `بنحمّل القرية في الوقت ده: ${all} ميجا`);
        }
      }));
      await store.put(url, new Response(counted, response));
    }
    if (got && !over) say($('amount'), 'The village is downloaded', 'القرية اتحمّلت');
  } catch (error) {
    console.warn('download ahead', error);   // whatever is missing, the loader fetches
    if (!over) say($('amount'), '', '');
  }
  finally { clearTimeout(quiet); }
}

/** Unity's loader reports a broken download only to the console, and then waits for ever. This finds out. */
function watchDownload(folder) {
  const original = { fetch: window.fetch, error: console.error };
  let stop;
  const broken = new Promise((_, reject) => {
    stop = (error) => reject(Object.assign(error, { kind: 'download' }));
    window.fetch = async (...request) => {
      const ours = String(request[0]?.url || request[0]).includes(folder);
      try {
        const response = (ours && await kept(String(request[0]?.url || request[0]))) || await original.fetch.apply(window, request);
        if (ours && !response.ok) stop(new Error(`${response.status} ${response.url}`));
        return response;
      } catch (error) { if (ours) stop(error); throw error; }
    };
    console.error = (...words) => {
      original.error.apply(console, words);
      if (/failed to download|unable to (load|parse)|network ?error/i.test(words.join(' '))) stop(new Error(words.join(' ')));
    };
  });
  broken.catch(() => {});
  return { broken, stop, end() { window.fetch = original.fetch; console.error = original.error; } };
}

const script = (source) => new Promise((resolve, reject) => {
  const element = document.createElement('script');
  element.src = source;
  element.onload = resolve;
  element.onerror = () => reject(Object.assign(new Error('Could not load ' + source), { kind: 'download' }));
  document.head.append(element);
});

async function loadGame(kind, { version, bytes }) {
  const place = `/game/${kind}/`, file = (end) => gameFile(kind, version, end);
  const watch = watchDownload(place + 'Build/');
  let furthest = 0, moved = Date.now();
  const report = (progress) => {
    // Unity counts the download as the first nine tenths.
    const part = Math.min(1, progress / 0.9);
    if (part <= furthest) return;
    furthest = part;
    moved = Date.now();
    $('slow').hidden = true;
    drawProgress(part, bytes);
  };
  drawProgress(0, bytes);
  const clock = setInterval(() => {
    if (furthest >= 1) return;
    const still = Date.now() - moved;
    $('slow').hidden = still < 15000;
    if (still > 90000) watch.stop(new Error('Nothing arrived for 90 seconds'));
  }, 1000);
  try {
    await script(file('loader.js'));
    const game = createUnityInstance(canvas, {
      dataUrl: file('data.gz'), frameworkUrl: file('framework.js.gz'), codeUrl: file('wasm.gz'), streamingAssetsUrl: place + 'StreamingAssets',
      companyName: 'THOTH', productName: "Thoth & Ma'at", productVersion: String(version),
      // The version is in the address, so a file never changes.
      cacheControl: () => 'immutable',
      devicePixelRatio: Math.min(devicePixelRatio || 1, kind === 'phone' ? 1.5 : 2),
      matchWebGLToCanvasSize: true,
      showBanner: (message, type) => { if (type === 'error') watch.stop(new Error(message)); else console.warn(message); },
      errorHandler: (message) => {
        // Before the game runs every error ends it. Later only those after which Unity stands still.
        if (!unity || /memory|allocat|OOM|abort|RuntimeError|unreachable|out of bounds/i.test(message)) fail(kindOf(message), message);
        return true;
      }
    }, report);
    return await Promise.race([game, watch.broken]);
  } finally {
    clearInterval(clock);
    watch.end();
    window.caches?.delete(AHEAD).catch(() => {});
  }
}

// ---------------------------------------------------------------- playing together
const invitation = () => `${location.origin}/play?join=${coop.code}`;
const roomKey = () => `thoth.coop.${player}.${slot}`;

/** What the page shows of the room: the code, and whether the friend is there. */
function drawCoop() {
  if (!coop) return;
  const hosting = coop.role === 'host', name = coop.friend, here = name !== null;
  if (hosting && coop.code) try { sessionStorage.setItem(roomKey(), coop.code); } catch { /* storage is switched off */ }
  const words = coop.elsewhere ? ['The village is open in another window', 'القرية مفتوحة في شباك تاني']
    : !coop.connected ? (coop.joined ? ['No connection. Trying again', 'مفيش اتصال. بنحاول تاني'] : ['Connecting', 'بنوصل'])
    : !here ? (hosting ? ['Waiting for your friend', 'مستنيين صاحبك']
      : friendName ? [`${isolate(friendName)} is not there. The story waits`, `${isolate(friendName)} مش موجود. الحكاية مستنية`] : ['Your friend is not there yet', 'صاحبك لسه مش موجود'])
      : coop.away ? [`${isolate(name)} is looking at something else`, `${isolate(name)} بيبص على حاجة تانية`]
        : [`Playing with ${isolate(name)}`, `بتلعب مع ${isolate(name)}`];
  say($('coop-friend'), ...words);
  // Before the game is on screen, the stone says it too.
  say($('gate-friend'), ...(here && !entered && coop.connected && !coop.away ? [`${isolate(name)} is in the village`, `${isolate(name)} في القرية`] : words));
  // Signed out, nothing is being tried: the line above "Sign in again" says all of it.
  // A host whose save was refused may still be connected, and keeps the code and the friend.
  const out = $('corner').dataset.state === 'signed-out' && !coop.connected;
  $('gate-friend').hidden = out;
  $('coop').hidden = out;
  $('coop-code').textContent = $('invite-code').textContent = coop.code;
  $('coop-invite').hidden = $('invite').hidden = !hosting || !coop.code;
  $('coop-badge').hidden = !coop.code;
  $('coop-badge').textContent = here ? name : hosting ? coop.code : '…';
  $('coop-badge').classList.toggle('is-here', here && coop.connected && !coop.away);
  if (entered && !out) tell(name, hosting);
  // Kept when my own line drops, so that the friend is still named.
  if (here) friendName = name;
  coopBefore = { connected: coop.connected, here, away: coop.away, elsewhere: coop.elsewhere };
}

/** What changed, said once beside the game. */
function tell(name, hosting) {
  const before = coopBefore, here = name !== null;
  if (coop.elsewhere) { if (!before.elsewhere) toast('The village is open in another window', 'القرية مفتوحة في شباك تاني', 8000); }
  else if (!coop.connected) { if (before.connected) toast('No connection. Trying again', 'مفيش اتصال. بنحاول تاني', 6000); }
  else if (here && (!before.here || !before.connected)) toast(`${isolate(name)} is in the village`, `${isolate(name)} في القرية`, 4000);
  else if (!here && before.here && friendName) {
    if (coop.why === 'left') toast(`${isolate(friendName)} left the village`, `${isolate(friendName)} مشي من القرية`, 6000);
    else toast(`${isolate(friendName)} lost the connection`, `النت قطع عند ${isolate(friendName)}`, 6000);
  } else if (here && !hosting && coop.away && !before.away) toast(`${isolate(name)} switched away. The story waits`, `${isolate(name)} فتح حاجة تانية. الحكاية مستنية`, 6000);
}

function refused(why) {
  if (why === 'signed_out') {
    if (entered) return show('signed-out');
    return location.replace('/login?next=' + encodeURIComponent(location.pathname + location.search));
  }
  fail(problems[why] ? why : 'server', { code: why });
  // A wrong code is typed again where codes are typed.
  if (join && (why === 'no_room' || why === 'full')) {
    const back = $('problem').querySelector('a');
    back.href = '/saves#join';
    say(back, 'Type another code', 'اكتب كود تاني');
  }
}

// A phone sends the link with its own list of apps; a computer copies it.
const canShare = touchOnly && Boolean(navigator.share);
const inviteWords = () => (canShare ? ['Send the invite link', 'ابعت لينك الدعوة'] : ['Copy the invite link', 'انسخ لينك الدعوة']);
for (const button of [$('invite-copy'), $('coop-copy')]) say(button, ...inviteWords());
let copiedTimer;
async function copyInvitation() {
  if (canShare) {
    try { return await navigator.share({ title: "Thoth & Ma'at", url: invitation() }); }
    catch (error) { if (error.name === 'AbortError') return; }
  }
  try {
    await navigator.clipboard.writeText(invitation());
    if (entered) return toast('Link copied', 'اللينك اتنسخ', 2500);
    say($('invite-copy'), 'Link copied', 'اللينك اتنسخ');
    clearTimeout(copiedTimer);
    copiedTimer = setTimeout(() => say($('invite-copy'), ...inviteWords()), 2500);
  } catch { prompt(document.documentElement.lang === 'ar' ? 'انسخ اللينك ده' : 'Copy this link', invitation()); }
}
$('invite-copy').onclick = copyInvitation;
$('coop-copy').onclick = () => { copyInvitation(); fold(false); canvas.focus(); };

function openRoom(role, code) {
  coop = openCoop({ role, code, changed: drawCoop, refused });
  drawCoop();
}

async function start() {
  if (join ? !CODE.test(join) : ![1, 2, 3].includes(slot)) return location.replace('/saves');
  const device = look();
  if (!device.webgl) return fail('webgl');
  const fresh = address.searchParams.get('new') === '1';
  let save, builds;
  try {
    const { user } = await api('GET', '/me');
    if (!user) return location.replace('/login?next=' + encodeURIComponent(location.pathname + location.search));
    player = user.username;
    // A guest has no slot: the story is the host's.
    [save, builds] = await Promise.all([join ? null : reconcile(player, slot), api('GET', '/build')]);
  } catch (error) {
    if (error.code === 'signed_out') return location.replace('/login?next=' + encodeURIComponent(location.pathname + location.search));
    return fail(error.status === 404 ? 'build' : 'server', error);
  }
  if (!join) saver = new Saver(save, fresh);

  const picture = (old) => {
    paint($('picture'), old);
    $('picture').classList.add('is-on');
    if (old?.finished) say($('chapter'), 'The end of your story', 'نهاية حكايتك');
    else if (old) say($('chapter'), `Chapter ${old.chapter || 1}: ${chapterOf(old).english}`, `الفصل ${old.chapter || 1}: ${chapterOf(old).arabic}`);
    else say($('chapter'), 'A new story', 'حكاية جديدة');
  };
  picture(save && !fresh ? save.summary : null);

  const wanted = address.searchParams.get('build');
  const kind = [wanted, device.kind, 'desktop', 'phone'].find((name) => ['desktop', 'phone'].includes(name) && builds[name]?.ready);
  if (!kind) return fail('build');
  if (join) {
    say($('chapter'), `Joining ${join}`, `بتدخل ${join}`);
    say($('gate-title'), 'Waiting for your friend to begin', 'مستنيين صاحبك يبدأ');
    $('progress').hidden = true;
    openRoom('guest', join);
    // A host who is already playing answers at once, and then there is nothing to do ahead.
    let ahead, summary;
    const early = setTimeout(() => { if (!over) ahead = fetchAhead(kind, builds[kind]); }, 2000);
    ({ summary } = await coop.firstState());
    clearTimeout(early);
    if (over) return;
    picture(summary);
    say($('gate-title'), 'Getting the village ready', 'بنجهّز القرية');
    await ahead;
    if (over) return;
    $('progress').hidden = false;
  } else if (together) {
    // A reload keeps the code, so that the friend finds the same village. A new story gets a new one.
    let code = '';
    try { if (!fresh) code = sessionStorage.getItem(roomKey()) || ''; } catch { /* storage is switched off */ }
    openRoom('host', CODE.test(code) ? code : '');
    coop.offer(saver.state, save?.summary);
  }
  say($('gate-title'), 'Getting the village ready', 'بنجهّز القرية');

  let onScreen;
  const firstScene = new Promise((resolve) => { onScreen = resolve; });
  window.ThothHost = {
    // The guest's game loads the host's last save, also each time it starts a chapter again.
    loadState: () => (saver ? saver.state : coop.state()),
    save: (state, summaryJson) => {
      if (!saver) return;
      let summary = {};
      try { summary = JSON.parse(summaryJson); } catch { /* the save itself matters more */ }
      saver.add(String(state), summary);
      coop?.offer(String(state), summary);
    },
    ready: () => onScreen(),
    leave: () => { setTimeout(leave, 0); }
  };
  canvas.addEventListener('webglcontextlost', () => fail('memory', 'The WebGL context was lost'));

  try { unity = await loadGame(kind, builds[kind]); } catch (error) { return fail(error?.kind || kindOf(String(error?.message || error)), error); }
  // A game that never says "ready" must not lock the player out.
  await Promise.race([firstScene, new Promise((resolve) => setTimeout(resolve, 12000))]);
  if (over) return;
  const isPhone = unity.Module?.SystemInfo?.mobile;
  if (typeof isPhone === 'boolean') document.body.classList.toggle('phone', isPhone);

  say($('gate-title'), 'The village is ready', 'القرية جاهزة');
  $('progress').hidden = $('amount').hidden = $('slow').hidden = true;
  $('enter').hidden = false;
  $('enter').focus({ preventScroll: true });
  $('enter').onclick = () => {
    entered = true;
    lastTick = performance.now();
    wakeSound();
    if (touchOnly) enterFull();
    keepAwake();
    clearTimeout(factTimer);
    document.body.classList.add('playing');
    $('gate').hidden = true;
    $('corner').hidden = false;
    show(!saver ? 'guest' : saver.item ? 'kept' : 'idle');
    if (saver?.item) saver.retry();
    if (coop?.role === 'host' && coop.friend === null && coop.code) toast(`Your friend joins with ${coop.code}`, `صاحبك يدخل بالكود ${coop.code}`, 8000);
    canvas.focus();
  };
}
start();
