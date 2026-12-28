// The guide: the contents, the computer/phone switch, and two small figures that use the game's own numbers.
import { both } from '/js/site.js';

const $ = (id) => document.getElementById(id);
const root = document.documentElement;

// ---------------------------------------------------------------- Contents

const contents = $('contents'), button = contents.querySelector('button'), now = $('contents-now');
const links = [...contents.querySelectorAll('a')];
const parts = links.map((link) => document.querySelector(link.hash));

function openContents(on) {
  contents.classList.toggle('open', on);
  button.setAttribute('aria-expanded', String(on));
}
button.addEventListener('click', () => openContents(!contents.classList.contains('open')));
contents.addEventListener('click', (event) => { if (event.target.closest('a')) openContents(false); });
document.addEventListener('click', (event) => { if (!contents.contains(event.target)) openContents(false); });
contents.addEventListener('keydown', (event) => {
  if (event.key !== 'Escape' || !contents.classList.contains('open')) return;
  openContents(false);
  button.focus();
});

let current = -1;
function markPart() {
  const line = innerHeight * .35;
  let index = 0;
  parts.forEach((part, i) => { if (part.getBoundingClientRect().top <= line) index = i; });
  if (index === current) return;
  current = index;
  links.forEach((link, i) => (i === index ? link.setAttribute('aria-current', 'true') : link.removeAttribute('aria-current')));
  now.replaceChildren(...[...links[index].childNodes].map((node) => node.cloneNode(true)));
}
let waiting = false;
addEventListener('scroll', () => {
  if (waiting) return;
  waiting = true;
  requestAnimationFrame(() => { waiting = false; markPart(); });
}, { passive: true });
markPart();

// The header's real height, so that a linked heading never ends up behind it.
const header = document.querySelector('.site-header');
new ResizeObserver(() => root.style.setProperty('--header', header.offsetHeight + 'px')).observe(header);

// A link to a question opens it.
function openLinked() {
  const item = location.hash.length > 1 && document.getElementById(decodeURIComponent(location.hash.slice(1)));
  if (item && item.tagName === 'DETAILS') item.open = true;
}
addEventListener('hashchange', openLinked);
openLinked();

// ---------------------------------------------------------------- Computer or phone

const steps = $('steps'), devices = [...document.querySelectorAll('input[name="device"]')];
function showDevice(device) {
  steps.dataset.device = device;
  $('keys').hidden = device === 'phone';
  for (const input of devices) input.checked = input.value === device;
}
for (const input of devices) input.addEventListener('change', () => showDevice(input.value));
showDevice(matchMedia('(hover: none) and (pointer: coarse)').matches ? 'phone' : 'computer');

// ---------------------------------------------------------------- Figures

function choice(english, arabic, clicked, kind = '') {
  const item = document.createElement('button');
  item.type = 'button';
  item.className = 'button ' + kind;
  item.append(both(english, arabic));
  item.addEventListener('click', clicked);
  return item;
}
/** New buttons in the place of the old ones. The keyboard stays there. */
function setChoices(box, ...items) {
  const had = box.contains(document.activeElement);
  box.replaceChildren(...items);
  if (had) items[0].focus();
}

// What Meryt believes. The same rules as Lexicon.cs, Pragmatics.cs and VillagerBrain.cs, with her numbers from
// villagers.json and tuning.json.
const WORDS = [
  ['water', '𓈗', 'water', 'مية'], ['bread', '𓏏', 'bread', 'عيش'], ['sun', '𓇳', 'sun', 'شمس'],
  ['hungry', '𓀁', 'hungry', 'جعان'], ['many', '𓏥', 'many', 'كتير'], ['jar', '𓎿', 'jar', 'جرة'],
  ['house', '𓉐', 'house', 'بيت'], ['book', '𓏛', 'book', 'كتاب'], ['walk', '𓂻', 'walk', 'امشي'],
  ['road', '𓈐', 'road', 'طريق'], ['door', '𓉿', 'door', 'باب'], ['field', '𓇏', 'field', 'غيط'],
  ['see', '𓁹', 'see', 'شوف']
];
const PRIOR = .25, TEACH = 1, SUCCESS = .6, FAILURE = .3, SPREAD = .1, NEARBY = 1.25, POINTED = 2, ACT = .6, TRIES = 2;
const MERYT = { learningRate: 1.2, rationality: 1.5 };

let counts = WORDS.map(() => 0), ruledOut = new Set(), guess = 0, confident = false;
const point = $('belief-point'), says = $('belief-says'), choices = $('belief-buttons'), bars = $('belief-bars');

const columns = WORDS.map(([, glyph, english, arabic]) => {
  const column = document.createElement('div');
  column.className = 'belief';
  column.innerHTML = `<span class="percent"></span><span class="track"><span class="fill"></span></span><b class="glyph">${glyph}</b><small></small>`;
  column.querySelector('small').append(both(english, arabic));
  bars.append(column);
  return column;
});

function beliefs() {
  const total = counts.reduce((sum, count) => sum + count + PRIOR, 0);
  const scores = counts.map((count, i) => ruledOut.has(i) ? 0
    : ((count + PRIOR) / total) ** MERYT.rationality * (i === 0 ? (point.checked ? POINTED : NEARBY) : 1));
  const all = scores.reduce((sum, score) => sum + score, 0);
  return scores.map((score) => score / all);
}

function drawBeliefs() {
  const values = beliefs();
  columns.forEach((column, i) => {
    const percent = Math.round(values[i] * 100);
    column.querySelector('.fill').style.height = values[i] * 100 + '%';
    column.querySelector('.percent').textContent = percent + '%';
    column.classList.toggle('best', i === guess);
  });
  return values;
}

function hear() {
  ruledOut.clear();
  propose();
}
function propose() {
  const values = beliefs();
  guess = values.indexOf(Math.max(...values));
  confident = values[guess] >= ACT;
  drawBeliefs();
  const [, , english, arabic] = WORDS[guess], percent = Math.round(values[guess] * 100);
  says.replaceChildren(confident
    ? both(`Meryt knows this one: ${english}. She is ${percent}% sure.`, `ميريت عارفاها: ${arabic}. متأكدة ${percent}%.`)
    : both(`Meryt asks: ${english}? She is only ${percent}% sure.`, `ميريت بتسأل: ${arabic}؟ متأكدة ${percent}% بس.`));
  setChoices(choices, choice('Yes', 'أيوه', () => answer(true)), choice('No', 'لأ', () => answer(false), 'secondary'));
}
function answer(yes) {
  const [, , english, arabic] = WORDS[guess];
  if (yes) {
    counts[guess] += MERYT.learningRate * (TEACH + (confident ? SUCCESS : 0));
    ruledOut.clear();
    const percent = Math.round(drawBeliefs()[guess] * 100);
    says.replaceChildren(both(`She counts your yes. Now she is ${percent}% sure that the wave means ${english}.`,
      `حسبت الـ«أيوه» بتاعتك. دلوقتي متأكدة ${percent}% إن الموجة معناها ${arabic}.`));
  } else {
    ruledOut.add(guess);
    counts[guess] *= 1 - FAILURE;
    // After a no it is probably something else in view. Only the well is, so either water or anything.
    const others = ruledOut.has(0) ? WORDS.map((_, i) => i).filter((i) => !ruledOut.has(i)) : [0];
    for (const i of others) counts[i] += MERYT.learningRate * SPREAD;
    if (ruledOut.size < TRIES) return propose();
    ruledOut = new Set(ruledOut);
    drawBeliefs();
    says.replaceChildren(both('Two wrong guesses. She is confused, and asks you to show the sign again.', 'تخمينين غلط. اتلخبطت، وبتطلب منك توريها العلامة تاني.'));
  }
  setChoices(choices, choice('Draw the wave again', 'ارسم الموجة تاني', hear), choice('Start again', 'من الأول', () => { counts = counts.map(() => 0); hear(); }, 'secondary'));
}
point.addEventListener('change', hear);
hear();

// How many of the other four must have stopped before somebody may stop, too: the thresholds of villagers.json.
// The news needs the words "hungry" and "many". Without them an empty place is noticed after 4 days.
const PEOPLE = [
  ['The tomb worker', 'عامل المقابر', 0, false], ['Meryt', 'ميريت', .25, true], ['The water carrier', 'السقّا', .25, false],
  ['The gardener', 'الجنايني', .5, false], ['Amennakht', 'أمون نخت', .75, false]
];
const NOTICED = 4;
let day = 0, stopped = PEOPLE.map(() => 0);
const words = $('strike-words'), list = $('strikers'), news = $('strike-says'), dayBox = $('strike-buttons');

const rows = PEOPLE.map(([english, arabic, threshold, woman]) => {
  const row = document.createElement('li'), name = document.createElement('strong'), waits = document.createElement('span'), state = document.createElement('em');
  const others = threshold * (PEOPLE.length - 1);
  name.append(both(english, arabic));
  waits.append(others === 0 ? both('may stop first', 'ممكن يقف أول واحد')
    : both(`waits for ${others} of the other 4`, `${woman ? 'بتستنى' : 'بيستنى'} ${others} من الأربعة التانيين`));
  row.append(name, waits, state);
  list.append(row);
  return { row, state, woman };
});

function drawStrike(fresh = 0) {
  rows.forEach(({ row, state, woman }, i) => {
    row.classList.toggle('stopped', stopped[i] > 0);
    state.replaceChildren(stopped[i] ? both(`stopped on day ${stopped[i]}`, `${woman ? 'وقفت' : 'وقف'} يوم ${stopped[i]}`) : both('still working', woman ? 'لسه بتشتغل' : 'لسه بيشتغل'));
  });
  const count = stopped.filter(Boolean).length;
  news.replaceChildren(day === 0 ? both('The wages are late. Everybody is still working.', 'المرتب اتأخر، والكل لسه بيشتغل.')
    : count === PEOPLE.length ? both(`Day ${day}: all five have stopped. Nobody gave an order.`, `يوم ${day}: الخمسة وقفوا. ومحدش إدّى أمر.`)
    : fresh ? both(`Day ${day}: ${count} of 5 have stopped.`, `يوم ${day}: ${count} من 5 وقفوا.`)
    : both(`Day ${day}: nothing changes. The others don't know yet who has stopped.`, `يوم ${day}: مفيش جديد. الباقيين لسه مايعرفوش مين وقف.`));
  const again = choice('Start again', 'من الأول', startStrike, 'secondary');
  if (count === PEOPLE.length) setChoices(dayBox, again);
  else setChoices(dayBox, choice('Next day', 'اليوم اللي بعده', nextDay), ...(day ? [again] : []));
}
function nextDay() {
  day++;
  // Decided with what everybody knew in the morning.
  const known = stopped.map((since) => since > 0 && (words.checked || day - since > NOTICED));
  const joins = PEOPLE.map(([, , threshold], i) => !stopped[i] && known.filter((is, other) => is && other !== i).length / (PEOPLE.length - 1) >= threshold);
  joins.forEach((is, i) => { if (is) stopped[i] = day; });
  drawStrike(joins.filter(Boolean).length);
}
function startStrike() {
  day = 0;
  stopped = PEOPLE.map(() => 0);
  drawStrike();
}
words.addEventListener('change', startStrike);
startStrike();
