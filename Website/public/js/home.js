// The landing page: where Play leads, and the small lesson with Meryt.
import { both, me } from '/js/site.js';

me().then((user) => {
  if (user) for (const link of document.querySelectorAll('[data-play]')) link.href = '/saves';
});

/* ---------- Which sign is it? The $P point-cloud recogniser (Vatavu, Anthony and Wobbrock, 2012), as in the game ----------
   A stroke is a list of [x, y]. A cloud is 32 points without order or direction, scaled and centred. */
const POINTS = 32;
const DISTANCE_SCALE = 0.12;
// The game asks for 0.65. This page knows only the few signs of one visitor, so it can be more generous.
const SAME_SIGN = 0.58;

function toCloud(strokes) {
  const lengths = strokes.map((s) => s.slice(1).reduce((sum, p, i) => sum + Math.hypot(p[0] - s[i][0], p[1] - s[i][1]), 0));
  const total = lengths.reduce((a, b) => a + b, 0);
  // Every stroke keeps a point, so that the dot in a sun is not lost. The longest one takes what is left over.
  const counts = lengths.map((length) => Math.max(1, Math.round((length / (total || 1)) * POINTS)));
  counts[lengths.indexOf(Math.max(...lengths))] += POINTS - counts.reduce((a, b) => a + b, 0);
  const points = strokes.flatMap((stroke, i) => along(stroke, lengths[i], Math.max(1, counts[i])));
  const xs = points.map((p) => p[0]), ys = points.map((p) => p[1]);
  const size = Math.max(Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys)) || 1;
  const cx = xs.reduce((a, b) => a + b, 0) / xs.length, cy = ys.reduce((a, b) => a + b, 0) / ys.length;
  return points.map(([x, y]) => [(x - cx) / size, (y - cy) / size]);
}

/** Points at equal steps along one stroke. */
function along(stroke, length, count) {
  if (count === 1 || length === 0) return Array.from({ length: count }, () => stroke[Math.floor(stroke.length / 2)]);
  const result = [];
  let segment = 1, passed = 0;
  for (let i = 0; i < count; i++) {
    const target = (length * i) / (count - 1);
    let [a, b] = [stroke[segment - 1], stroke[segment]], step = Math.hypot(b[0] - a[0], b[1] - a[1]);
    while (passed + step < target && segment < stroke.length - 1) {
      passed += step; segment++;
      [a, b] = [stroke[segment - 1], stroke[segment]]; step = Math.hypot(b[0] - a[0], b[1] - a[1]);
    }
    const share = step ? Math.min(1, (target - passed) / step) : 0;
    result.push([a[0] + (b[0] - a[0]) * share, a[1] + (b[1] - a[1]) * share]);
  }
  return result;
}

/** Each point takes the nearest free partner. The first ones have more to choose from, so they count more. */
function match(a, b, start) {
  const n = a.length, taken = new Array(n).fill(false);
  let sum = 0;
  for (let k = 0; k < n; k++) {
    const p = a[(start + k) % n];
    let nearest = -1, shortest = Infinity;
    for (let j = 0; j < n; j++) {
      if (taken[j]) continue;
      const d = Math.hypot(p[0] - b[j][0], p[1] - b[j][1]);
      if (d < shortest) { shortest = d; nearest = j; }
    }
    taken[nearest] = true;
    sum += (1 - k / n) * shortest;
  }
  return sum / ((n + 1) / 2);
}

function likeness(a, b) {
  let best = Infinity;
  for (const degrees of [-12, 0, 12]) {
    const c = Math.cos((degrees * Math.PI) / 180), s = Math.sin((degrees * Math.PI) / 180);
    const turned = a.map(([x, y]) => [x * c - y * s, x * s + y * c]);
    for (let start = 0; start < a.length; start += 5) best = Math.min(best, match(turned, b, start), match(b, turned, start));
  }
  return Math.exp(-((best / DISTANCE_SCALE) ** 2));
}

/* ---------- What does it mean? Counts with a Dirichlet prior, with the numbers of the game ---------- */
const PRIOR = 0.25, LEARNING = 1.2, NEARBY = 1.25;
const CONCEPTS = ['water', 'bread', 'sun'];
// A sign has no meaning of its own: { strokes, clouds, weights }. Meryt only learns one from yes and no.
let signs = [];

function beliefs(sign, nearby) {
  const raw = CONCEPTS.map((c) => (sign.weights[c] + PRIOR) * (c === nearby ? NEARBY : 1));
  const sum = raw.reduce((a, b) => a + b, 0);
  return Object.fromEntries(CONCEPTS.map((c, i) => [c, raw[i] / sum]));
}

/* ---------- The words and lines, from the game's own files ---------- */
// The strokes are the hieroglyphs of concepts.json with y turned round, as on a screen.
const THINGS = {
  water: { en: 'water', ar: 'مية', egyptian: 'mw',
    signs: [20, 50, 80].map((y) => [0, 1, 2, 3, 4, 5, 6, 7, 8].map((i) => [i * 12.5, y + (i % 2 ? -7 : 7)])),
    asks: ['Water? You mean water? Like in the well?', 'مية؟ قصدك مية؟ زي اللي في البير؟'],
    knows: ['Water! Yes… water.', 'مية! أيوه… مية.'], draw: ['a sign for water', 'علامة للمية'] },
  bread: { en: 'bread', ar: 'عيش', egyptian: 't',
    signs: [[...arc(50, 74, 48, 180, 360), [2, 74]]],
    asks: ['Bread? Is that smell from the oven?', 'عيش؟ الريحة دي طالعة من الفرن؟'],
    knows: ['Bread! Yes of course, bread!', 'عيش! أيوه طبعا، عيش!'], draw: ['a sign for bread', 'علامة للعيش'] },
  sun: { en: 'sun', ar: 'شمس', egyptian: 'rʿ',
    signs: [arc(50, 50, 48, 0, 360), [[50, 50], [50.1, 50]]],
    asks: ['Sun? The one up there?', 'شمس؟ اللي فوق دي؟'],
    knows: ['Yes, yes, the sun! I know it.', 'أيوه أيوه، الشمس! عرفتها.'], draw: ['a sign for the sun', 'علامة للشمس'] }
};
const SAMPLES = [
  { label: ['A wave', 'موجة'], strokes: [Array.from({ length: 49 }, (_, i) => [i * 2.08, 50 - 20 * Math.sin((i / 48) * Math.PI * 6)])] },
  { label: ['A half circle, like a loaf', 'نص دايرة، زي الرغيف'], strokes: [[...arc(50, 72, 44, 180, 360), [6, 72]]] },
  { label: ['A circle with rays', 'دايرة ليها شعاع'], strokes: [arc(50, 50, 26, 0, 360), ...[0, 60, 120, 180, 240, 300].map((d) => [at(50, 50, 36, d), at(50, 50, 50, d)])] }
];
function at(x, y, r, degrees) { const a = (degrees * Math.PI) / 180; return [x + r * Math.cos(a), y + r * Math.sin(a)]; }
function arc(x, y, r, from, to) { return Array.from({ length: 25 }, (_, i) => at(x, y, r, from + ((to - from) * i) / 24)); }

/* ---------- The page ---------- */
const $ = (id) => document.getElementById(id);
const pad = $('pad'), pen = pad.getContext('2d');
const calm = matchMedia('(prefers-reduced-motion: reduce)');
let strokes = [];        // in parts of the height of the pad, so that a drawing survives a change of size
let drawing = null;      // the finger that draws
let phase = 'draw';      // draw, think, ask
let sign, guess, refused, known, before;
let round = 0;           // a new number for every try, so that a late timer cannot answer an old one
const taught = { water: 0, bread: 0, sun: 0 };
const percent = (p) => Math.round(p * 100) + '%';

/** Meryt stands beside the thing that comes next: a word needs two examples, as in the game. */
const nearby = () => CONCEPTS.find((c) => taught[c] < 2) || 'sun';

function picture(lines) {
  const xs = lines.flat().map((p) => p[0]), ys = lines.flat().map((p) => p[1]);
  const w = Math.max(...xs) - Math.min(...xs) || 1, h = Math.max(...ys) - Math.min(...ys) || 1;
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', `${Math.min(...xs)} ${Math.min(...ys)} ${w} ${h}`);
  svg.setAttribute('class', 'sign');
  svg.setAttribute('aria-hidden', 'true');
  for (const line of lines) {
    const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
    path.setAttribute('d', 'M' + (line.length > 1 ? line : [line[0], line[0]]).map((p) => p.map((n) => +n.toFixed(3)).join(' ')).join('L'));
    svg.append(path);
  }
  return svg;
}

function paint(share = 1) {
  const scale = Math.min(devicePixelRatio || 1, 2), w = pad.clientWidth, h = pad.clientHeight;
  if (pad.width !== Math.round(w * scale) || pad.height !== Math.round(h * scale)) { pad.width = Math.round(w * scale); pad.height = Math.round(h * scale); }
  pen.setTransform(scale, 0, 0, scale, 0, 0);
  pen.clearRect(0, 0, w, h);
  pen.lineWidth = 5; pen.lineCap = pen.lineJoin = 'round'; pen.strokeStyle = '#24150D';
  let left = Math.ceil(strokes.reduce((n, s) => n + s.length, 0) * share);
  for (const stroke of strokes) {
    if (left <= 0) break;
    pen.beginPath();
    stroke.slice(0, left).forEach(([x, y], i) => (i ? pen.lineTo(w / 2 + x * h, y * h) : pen.moveTo(w / 2 + x * h, y * h)));
    if (stroke.length === 1) pen.lineTo(w / 2 + stroke[0][0] * h + 0.1, stroke[0][1] * h);
    pen.stroke();
    left -= stroke.length;
  }
}

const inked = () => strokes.length > 0 && toInk() > 0.05;
const toInk = () => strokes.reduce((sum, s) => sum + s.slice(1).reduce((n, p, i) => n + Math.hypot(p[0] - s[i][0], p[1] - s[i][1]), 0), 0);

function say(line, aside) {
  const box = $('says');
  box.replaceChildren();
  for (const [text, name] of [[line, 'line'], [aside, 'aside']]) {
    if (!text) continue;
    const p = document.createElement('p');
    p.className = name;
    p.append(both(...text));
    box.append(p);
  }
}
const write = (id, texts) => $(id).replaceChildren(...(texts ? [both(...texts)] : []));

function showBeliefs(now) {
  for (const c of CONCEPTS) {
    const row = $('bars').querySelector(`[data-concept="${c}"]`), value = now ? now[c] : 0, fill = row.querySelector('.fill');
    fill.style.transform = `scaleX(${value})`;
    fill.className = 'fill' + (value >= 0.8 ? ' gold' : value >= 0.65 ? ' amber' : '');
    row.querySelector('.share').textContent = now ? percent(value) : '–';
  }
}

function showReal(concept) {
  $('real').hidden = !concept;
  if (concept) $('real').replaceChildren(picture(THINGS[concept].signs), THINGS[concept].egyptian);
}

function showWords() {
  const words = CONCEPTS.map((c) => {
    const best = signs.filter((s) => s.weights[c] >= LEARNING).sort((a, b) => b.weights[c] - a.weights[c])[0];
    return { c, best };
  });
  $('words').replaceChildren(...words.map(({ c, best }) => {
    const item = document.createElement('li'), slot = document.createElement('span');
    slot.className = 'slot';
    if (best) { item.className = 'known'; slot.append(picture(best.strokes)); }
    item.append(slot);
    if (best) item.append(both(THINGS[c].en, THINGS[c].ar));
    else {
      const empty = document.createElement('span');
      empty.className = 'muted';
      empty.append(both('not yet', 'لسه'));
      item.append(empty);
    }
    return item;
  }));
  // The same signs stand on the stone at the end of the page.
  const carved = words.filter((w) => w.best);
  $('carved').hidden = !carved.length;
  $('carved').replaceChildren(...carved.map(({ c, best }) => {
    const item = document.createElement('li');
    item.append(picture(best.strokes), both(THINGS[c].en, THINGS[c].ar));
    return item;
  }));
  $('ending-title').replaceChildren(carved.length
    ? both('Your first signs are on the stone', 'أول علاماتك بقت على الحجر')
    : both('The stone is still empty', 'الحجر لسه فاضي'));
  $('restart').hidden = !signs.length;
}

function enter(next) {
  const focused = $('answer-actions').contains(document.activeElement) || document.activeElement === $('show');
  phase = next;
  $('drawing-actions').hidden = phase === 'ask';
  $('answer-actions').hidden = phase !== 'ask';
  $('show').disabled = $('clear').disabled = phase !== 'draw' || !strokes.length;
  for (const button of $('samples').children) button.disabled = phase !== 'draw';
  $('sheet-hint').hidden = strokes.length > 0;
  pad.classList.toggle('waiting', phase !== 'draw');
  // Buttons that disappear must not take the keyboard with them.
  if (phase === 'ask' && (focused || document.activeElement === document.body)) $('yes').focus({ preventScroll: true });
  else if (phase === 'draw' && focused) $('samples').firstChild.focus({ preventScroll: true });
}

function setTask() {
  const c = nearby(), thing = THINGS[c];
  $('look').dataset.at = c;
  if (CONCEPTS.every((x) => taught[x] >= 2)) write('task', ['Draw any of your three signs. She knows them now.', 'ارسم أي علامة من التلاتة. بقت عارفاهم.']);
  else if (taught[c] === 1) write('task', [`Draw the same sign again. Does she remember?`, 'ارسم نفس العلامة تاني. يا ترى فاكراها؟']);
  else write('task', [`Draw ${thing.draw[0]}.`, `ارسم ${thing.draw[1]}.`]);
}

function clearPad() {
  strokes = [];
  paint();
  enter('draw');
}

/** On a phone the ready signs and the buttons can be a screen away from what Meryt says. */
function bringMerytIntoSight() {
  const box = $('says').parentElement, { top, bottom } = box.getBoundingClientRect();
  if (top < 60 || bottom > innerHeight) box.scrollIntoView();
}

/** Meryt looks at the drawing: first the shape, then the meaning. */
function show() {
  if (phase !== 'draw' || !strokes.length) return;
  if (!inked()) { say(['That is only a dot. Draw a little more?', 'دي نقطة بس. ترسم كمان شوية؟']); clearPad(); return; }
  enter('think');
  showReal(null);
  bringMerytIntoSight();
  say(['Hmm…', 'امم…']);
  const cloud = toCloud(strokes);
  const ranked = signs.map((s) => ({ s, score: Math.max(...s.clouds.map((c) => likeness(cloud, c))) })).sort((a, b) => b.score - a.score);
  known = ranked[0]?.score >= SAME_SIGN ? ranked[0] : null;
  sign = known ? known.s : { strokes, clouds: [], weights: { water: 0, bread: 0, sun: 0 } };
  sign.last = { cloud, strokes };
  refused = [];
  write('note', known
    ? [`She has seen this sign before: ${percent(known.score)} alike.`, `شافت العلامة دي قبل كده: شبهها بنسبة ${percent(known.score)}.`]
    : taught[nearby()] === 1 ? ['To her this is a new sign. She does not see your first one in it.', 'دي بالنسبالها علامة جديدة. مش شايفة فيها علامتك الأولى.']
    : ['A sign she has never seen. She can only guess from what is beside her.', 'علامة عمرها ما شافتها. مفيش قدامها غير تخمّن من اللي جنبها.']);
  const mine = ++round;
  setTimeout(() => { if (mine === round) ask(); }, calm.matches ? 0 : 600);
}

function ask() {
  const now = beliefs(sign, nearby());
  showBeliefs(now);
  const open = CONCEPTS.filter((c) => !refused.includes(c));
  guess = open.reduce((a, b) => (now[b] > now[a] + 1e-9 ? b : a));
  before = now[guess];
  $('look').dataset.at = guess;
  showReal(guess);
  const sure = before >= 0.6 && !refused.length;
  say(sure ? THINGS[guess].knows : THINGS[guess].asks, sure
    ? [`She is ${percent(before)} sure. Is she right?`, `متأكدة بنسبة ${percent(before)}. صح كده؟`]
    : [`She is not sure: ${percent(before)}. Did you mean ${THINGS[guess].en}?`, `مش متأكدة: ${percent(before)}. قصدك ${THINGS[guess].ar}؟`]);
  sign.sure = sure;
  enter('ask');
}

function answer(yes) {
  if (phase !== 'ask') return;
  const thing = THINGS[guess];
  if (!yes) {
    // A refused guess fades, and the other meanings gain a little.
    sign.weights[guess] *= 0.7;
    for (const c of CONCEPTS) if (c !== guess) sign.weights[c] += 0.1 * LEARNING;
    refused.push(guess);
    write('note', [`Your no made “${thing.en}” less likely.`, `لما قلت لأ، «${thing.ar}» بقت احتمالها أقل.`]);
    if (refused.length < CONCEPTS.length) { ask(); bringMerytIntoSight(); return; }
    showBeliefs(beliefs(sign, nearby()));
    showReal(null);
    say(['Then what is it? I\'m all mixed up.', 'طب إيه ده؟ اتلخبطت خالص.'], ['On this page she knows only water, bread and sun. Try another sign.', 'في الصفحة دي هي عارفة المية والعيش والشمس بس. جرّب علامة تانية.']);
    write('note', null);
    setTask();
    clearPad();
    return;
  }
  sign.weights[guess] += LEARNING * (sign.sure ? 1.6 : 1);
  if (!signs.includes(sign)) signs.push(sign);
  // She gets used to the visitor's hand, and keeps the newest five drawings of a sign.
  sign.clouds = [...sign.clouds, sign.last.cloud].slice(-5);
  sign.strokes = sign.last.strokes;
  const now = beliefs(sign, nearby());
  taught[guess]++;
  showBeliefs(now);
  write('note', [`Your yes took “${thing.en}” from ${percent(before)} to ${percent(now[guess])}.`, `لما قلت أيوه، «${thing.ar}» طلعت من ${percent(before)} لـ ${percent(now[guess])}.`]);
  const all = CONCEPTS.every((c) => taught[c] >= 2);
  say(sign.sure ? ['I won\'t forget it.', 'مش هنساها.'] : thing.knows, all
    ? ['Three words, learned from you. In the game, this is where they start to travel.', 'تلات كلمات اتعلمتهم منك. وفي اللعبة، من هنا بيبدأوا يسافروا.']
    : taught[guess] === 1 ? ['Now draw the same sign again.', 'دلوقتي ارسم نفس العلامة تاني.'] : null);
  showWords();
  setTask();
  clearPad();
}

/** A ready sign, never drawn twice in exactly the same way. */
function useSample(sample) {
  if (phase !== 'draw') return;
  const wobble = () => (Math.random() - 0.5) * 0.05;
  const turn = wobble() * 2, sx = 1 + wobble() * 2, sy = 1 + wobble() * 2;
  strokes = sample.strokes.map((line) => {
    const dx = wobble() * 0.4, dy = wobble() * 0.4;
    return line.map(([x, y]) => {
      const a = ((x - 50) / 100) * sx * 0.75, b = ((y - 50) / 100) * sy * 0.75;
      return [a - b * turn + dx, 0.5 + b + a * turn + dy];
    });
  });
  $('sheet-hint').hidden = true;
  if (!calm.matches) {
    const start = performance.now(), mine = strokes;
    const step = (time) => {
      if (mine !== strokes) return;
      const share = Math.min(1, Math.max(0, (time - start) / 550));
      paint(share);
      if (share < 1) requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  } else paint();
  show();
}

function restart() {
  round++;
  signs = [];
  for (const c of CONCEPTS) taught[c] = 0;
  showReal(null);
  showBeliefs(null);
  write('note', null);
  greet();
  setTask();
  showWords();
  clearPad();
}
const greet = () => say(['Hm? I don\'t understand you. Show me.', 'هه؟ مش فاهماك. ورّيني.']);

/* ---------- Drawing with a finger, a pen or the mouse ---------- */
function place(event) {
  const box = pad.getBoundingClientRect(), edge = pad.clientLeft;
  return [(event.clientX - box.left - edge - pad.clientWidth / 2) / pad.clientHeight, (event.clientY - box.top - edge) / pad.clientHeight];
}
pad.addEventListener('pointerdown', (event) => {
  if (phase !== 'draw' || drawing !== null || event.button > 0) return;
  event.preventDefault();
  drawing = event.pointerId;
  pad.setPointerCapture(event.pointerId);
  strokes.push([place(event)]);
  $('sheet-hint').hidden = true;
  paint();
});
pad.addEventListener('pointermove', (event) => {
  if (event.pointerId !== drawing) return;
  const stroke = strokes[strokes.length - 1];
  for (const part of event.getCoalescedEvents?.().length ? event.getCoalescedEvents() : [event]) {
    const p = place(part), last = stroke[stroke.length - 1];
    if (Math.hypot(p[0] - last[0], p[1] - last[1]) > 0.004) stroke.push(p);
  }
  paint();
});
for (const kind of ['pointerup', 'pointercancel']) pad.addEventListener(kind, (event) => {
  if (event.pointerId !== drawing) return;
  drawing = null;
  enter('draw');
});

// The browser must not see a swipe in a fast stroke: it would scroll, or swallow the next tap on "Show Meryt".
for (const kind of ['touchstart', 'touchmove', 'touchend']) pad.addEventListener(kind, (event) => { if (event.cancelable) event.preventDefault(); }, { passive: false });

/* ---------- Start ---------- */
for (const c of CONCEPTS) {
  const row = document.createElement('li');
  row.dataset.concept = c;
  const name = document.createElement('span');
  name.append(both(THINGS[c].en, THINGS[c].ar));
  row.append(name);
  row.insertAdjacentHTML('beforeend', '<span class="track" aria-hidden="true"><span class="fill"></span></span><span class="share"></span>');
  $('bars').append(row);
}
for (const sample of SAMPLES) {
  const button = document.createElement('button');
  button.type = 'button';
  const [en, ar] = sample.label;
  button.dataset.labelEn = en;
  button.dataset.labelAr = ar;
  button.setAttribute('aria-label', document.documentElement.lang === 'ar' ? ar : en);
  button.append(picture(sample.strokes));
  button.addEventListener('click', () => useSample(sample));
  $('samples').append(button);
}
$('show').addEventListener('click', show);
$('clear').addEventListener('click', clearPad);
$('yes').addEventListener('click', () => answer(true));
$('no').addEventListener('click', () => answer(false));
$('restart').addEventListener('click', restart);
$('lesson').hidden = false;
restart();
new ResizeObserver(() => paint()).observe(pad);
