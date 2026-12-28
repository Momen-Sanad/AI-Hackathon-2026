// "My story": the three stones. The first half is shared with the page of the game (play.js).
import { api, both, explain, signOut } from '/js/site.js';

/** The chapters, each with a real picture of the game and the part of it to show. */
export const chapters = [
  ['The arrival', 'الوصول', 'village', '45% 48%'],
  ['The first word', 'أول كلمة', 'sunset', '50% 50%'],
  ['A word travels', 'كلمة بتسافر', 'teach', '38% 26%'],
  ['The scribe', 'الكاتب', 'library', '46% 50%'],
  ['The empty bowl', 'الطبق الفاضي', 'market', '46% 44%'],
  ['We are hungry', 'إحنا جعانين', 'strike', '44% 50%'],
  ['The stone', 'الحجر', 'touch', '10% 10%']
].map(([english, arabic, picture, position]) => ({ english, arabic, picture, position }));
const ending = { picture: 'museum', position: '92% 36%', size: '165%' };

export const chapterOf = (summary) => chapters[Math.min(Math.max(Number(summary?.chapter) || 1, 1), 7) - 1];
export function paint(element, summary) {
  const { picture, position, size } = summary?.finished ? ending : chapterOf(summary);
  element.style.backgroundImage = `url('/img/shot-${picture}.webp')`;
  // The wide scene of a stone has room for the student at the stone. The tall one of the game's page shows the stone.
  const wide = element.className === 'scene';
  element.style.backgroundPosition = size && !wide ? '46% 30%' : position;
  if (size && wide) element.style.backgroundSize = size;
}

/**
 * A story that could not be sent waits in localStorage:
 * { state, summary, playSeconds, savedAt, base, fresh }. `base` is the save on the server that it goes on from,
 * and `fresh` means a new story that replaces the one on the server.
 */
export const waiting = {
  key: (username, slot) => `thoth.pending.${username}.${slot}`,
  read(username, slot) {
    try {
      const item = JSON.parse(localStorage.getItem(this.key(username, slot)));
      return typeof item?.state === 'string' ? item : null;
    } catch { return null; }
  },
  write(username, slot, item) {
    try { localStorage.setItem(this.key(username, slot), JSON.stringify(item)); return true; } catch { return false; }
  },
  clear(username, slot) {
    try { localStorage.removeItem(this.key(username, slot)); } catch { /* storage is switched off */ }
  }
};

const noSave = (error) => { if (error.code === 'no_save' || error.status === 404) return null; throw error; };
/** Looks in the list first: asking for an empty slot is a 404, and every browser writes those down as an error. */
async function getSave(slot) {
  const { slots } = await api('GET', '/saves');
  return slots[slot - 1] ? api('GET', '/saves/' + slot).catch(noSave) : null;
}

/** Sends one save. A new story first clears the slot, so that play time and start date begin again too. */
export async function putSave(slot, item, options) {
  if (item.fresh) await api('DELETE', '/saves/' + slot).catch(noSave);
  return api('PUT', '/saves/' + slot, { state: item.state, summary: item.summary, playSeconds: Math.round(item.playSeconds || 0) }, options);
}

/** Sends what is still waiting on this device, unless the server has something newer. Returns the save of the server, or null. */
export async function reconcile(username, slot) {
  const mine = waiting.read(username, slot);
  const theirs = await getSave(slot);
  if (!mine) return theirs;
  const newer = !theirs || theirs.updatedAt === mine.base || mine.savedAt > new Date(theirs.updatedAt).getTime();
  if (theirs?.state !== mine.state && newer) {
    const result = { slot, state: mine.state, summary: mine.summary, updatedAt: theirs?.updatedAt };
    // The server will never take this one (too big, for example). It stays here, and can still be played on this device.
    const refused = (error) => { if (error.status === 400 || error.status === 413) return null; throw error; };
    const answer = await putSave(slot, mine).catch(refused);
    if (!answer) return { ...result, unsent: mine };
    waiting.clear(username, slot);
    return { ...result, updatedAt: answer.updatedAt, sent: true };
  }
  waiting.clear(username, slot);
  return theirs;
}

// ---------------------------------------------------------------- the page /saves

const $ = (id) => document.getElementById(id);
const make = (tag, className, ...content) => {
  const element = document.createElement(tag);
  if (className) element.className = className;
  element.append(...content);
  return element;
};

/** Arabic counts one, two, 3 to 10, and more in different ways. */
const arabicCount = (n, one, two, few, many) => (n === 1 ? one : n === 2 ? two : n % 100 >= 3 && n % 100 <= 10 ? `${n} ${few}` : `${n} ${many}`);
const wordCount = (n) => both(n ? String(n) : 'None yet', n ? arabicCount(n, 'كلمة واحدة', 'كلمتين', 'كلمات', 'كلمة') : 'لسه مفيش');
function playTime(seconds) {
  const minutes = Math.floor((seconds || 0) / 60);
  if (minutes < 1) return both('Under a minute', 'أقل من دقيقة');
  const hours = Math.floor(minutes / 60), rest = minutes % 60;
  const english = [hours && `${hours} h`, rest && `${rest} min`].filter(Boolean).join(' ');
  const arabic = [hours && arabicCount(hours, 'ساعة', 'ساعتين', 'ساعات', 'ساعة'), rest && arabicCount(rest, 'دقيقة', 'دقيقتين', 'دقايق', 'دقيقة')].filter(Boolean).join(' و');
  return both(english, arabic);
}
function ago(when, locale) {
  const seconds = Math.min(0, (new Date(when).getTime() - Date.now()) / 1000);
  const format = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });
  for (const [unit, size] of [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]])
    if (-seconds >= size) return format.format(Math.round(seconds / size), unit);
  return locale === 'en' ? 'just now' : 'دلوقتي';
}

function askFirst(title, text, yes, act) {
  const dialog = $('ask');
  const button = $('ask-yes');
  $('ask-title').replaceChildren(both(...title));
  $('ask-text').replaceChildren(both(...text));
  button.replaceChildren(both(...yes));
  button.removeAttribute('aria-busy');
  $('ask-error').hidden = true;
  button.onclick = async () => {
    if (button.getAttribute('aria-busy')) return;
    button.setAttribute('aria-busy', 'true');
    try { await act(); dialog.close(); } catch (error) {
      if (error.code === 'signed_out') return toLogin();
      const { english, arabic } = explain(error);
      $('ask-error').replaceChildren(both(english, arabic));
      $('ask-error').hidden = false;
      button.removeAttribute('aria-busy');
    }
  };
  $('ask-no').onclick = () => dialog.close();
  dialog.showModal();
  $('ask-no').focus();
}
const toLogin = () => location.replace('/login?next=/saves');

function row(english, arabic, value) {
  return make('div', '', make('dt', '', both(english, arabic)), make('dd', '', value));
}

function drawStone(save, slot, newest, username) {
  if (!save) {
    const link = make('a', '', make('strong', '', both('Begin here', 'ابدأ هنا')), make('span', '', both('This stone is still blank.', 'الحجر ده لسه فاضي.')));
    link.href = `/play?slot=${slot}&new=1`;
    const pair = make('a', 'together', both('Play together', 'العبوا سوا'));
    pair.href = `/play?slot=${slot}&new=1&together=1`;
    return make('li', 'stone blank', link, pair);
  }
  const summary = save.summary || {};
  const { english, arabic } = chapterOf(summary);
  const number = Math.min(Math.max(Number(summary.chapter) || 1, 1), 7);
  const scene = make('div', 'scene');
  paint(scene, summary);
  const when = make('time');
  when.dateTime = new Date(save.updatedAt).toISOString();
  when.append(both('', ''));

  const go = make('a', 'button', summary.finished ? both('See the end again', 'شوف النهاية تاني') : both('Continue', 'كمّل'));
  go.href = `/play?slot=${slot}`;
  const pair = make('a', 'button secondary', both('Play together', 'العبوا سوا'));
  pair.href = `/play?slot=${slot}&together=1`;
  const restart = make('button', 'quiet', summary.finished ? both('Play again', 'العب من الأول') : both('Start over', 'ابدأ من الأول'));
  const remove = make('button', 'quiet delete', both('Delete', 'امسح'));
  restart.type = remove.type = 'button';
  const lost = [`“${english}”`, `«${arabic}»`];
  restart.onclick = () => askFirst(['Start this story over?', 'تبدأ الحكاية دي من الأول؟'],
    [`A new story takes the place of this one. Your chapter ${number}, ${lost[0]}, the words you taught and your stone are gone as soon as the new story is saved.`,
      `حكاية جديدة هتاخد مكان دي. الفصل ${number}، ${lost[1]}، والكلمات اللي علّمتها وحجرك هيروحوا أول ما الحكاية الجديدة تتحفظ.`],
    ['Start over', 'ابدأ من الأول'], () => { location.href = `/play?slot=${slot}&new=1`; return new Promise(() => {}); });
  remove.onclick = () => askFirst(['Delete this story?', 'تمسح الحكاية دي؟'],
    [`Your chapter ${number}, ${lost[0]}, the words you taught and your stone are gone. This cannot be undone.`,
      `الفصل ${number}، ${lost[1]}، والكلمات اللي علّمتها وحجرك هيروحوا، ومش هينفع ترجّعهم.`],
    ['Delete', 'امسح'], async () => {
      await api('DELETE', '/saves/' + slot).catch(noSave);
      waiting.clear(username, slot);
      await load();
      $('stones').children[slot - 1]?.querySelector('a')?.focus();
    });

  const stone = make('li', 'stone' + (newest ? ' newest' : ''), scene, make('div', 'stone-text',
    make('p', 'number', summary.finished ? both('Finished', 'خلصت') : both(`Chapter ${number} of 7`, `الفصل ${number} من 7`)),
    make('h2', '', summary.finished ? both('The story is on the stone', 'الحكاية على الحجر') : both(english, arabic)),
    make('dl', 'facts',
      row('Words learned', 'الكلمات', wordCount(Number(summary.words) || 0)),
      row('Day in the village', 'اليوم في القرية', both(String(summary.day || 1), String(summary.day || 1))),
      row('Play time', 'وقت اللعب', playTime(save.playSeconds)),
      row('Last saved', 'آخر حفظ', when)),
    make('div', 'stone-actions', go, pair, restart, remove)));
  if (newest) stone.append(make('p', 'badge', both('Played last', 'آخر واحدة لعبتها')));
  return stone;
}

function drawTimes() {
  for (const time of document.querySelectorAll('#stones time')) {
    time.children[0].textContent = ago(time.dateTime, 'en');
    time.children[1].textContent = ago(time.dateTime, 'ar-EG-u-nu-latn');
  }
}

async function load() {
  $('trouble').hidden = true;
  try {
    const { user } = await api('GET', '/me');
    if (!user) return toLogin();
    $('name').textContent = user.username;
    $('who').hidden = $('sign-out').hidden = false;
    // Steps that were kept on this device because the server was away go first.
    let sent = false;
    for (const slot of [1, 2, 3]) if (waiting.read(user.username, slot) && (await reconcile(user.username, slot))?.sent) sent = true;
    if (sent) {
      $('notice').replaceChildren(both('The last steps that were kept on this device are saved now.', 'آخر خطوات كانت على الجهاز ده اتحفظت دلوقتي.'));
      $('notice').hidden = false;
    }
    const { slots } = await api('GET', '/saves');
    const times = slots.map((save) => (save ? new Date(save.updatedAt).getTime() : 0));
    const newest = times.filter(Boolean).length > 1 ? times.indexOf(Math.max(...times)) : -1;
    $('stones').replaceChildren(...slots.map((save, index) => drawStone(save, index + 1, index === newest, user.username)));
    $('stones').hidden = false;
    drawTimes();
  } catch (error) {
    if (error.code === 'signed_out') return toLogin();
    const { english, arabic } = explain(error);
    $('trouble-text').replaceChildren(both(english, arabic));
    $('trouble').hidden = false;
    $('stones').hidden = true;
  } finally {
    $('loading').hidden = true;
    $('stones').setAttribute('aria-busy', 'false');
  }
}

if ($('stones')) {
  $('sign-out').onclick = signOut;
  $('again').onclick = async () => {
    $('again').setAttribute('aria-busy', 'true');
    await load();
    $('again').removeAttribute('aria-busy');
  };
  addEventListener('online', () => { if (!$('trouble').hidden) load(); });
  $('join').onsubmit = (event) => {
    event.preventDefault();
    // The letters, or the whole invite link pasted in.
    const typed = $('join-code').value;
    const code = (typed.match(/join=([A-Za-z]{5})/)?.[1] ?? typed.replace(/[^A-Za-z0-9]/g, '')).toUpperCase();
    const wrong = !/^[ABCDEFGHJKMNPQRSTUVWXYZ]{5}$/.test(code);
    $('join-error').hidden = !wrong;
    $('join-code').setAttribute('aria-invalid', String(wrong));
    if (wrong) return $('join-code').focus();
    location.href = '/play?join=' + code;
  };
  // Coming back with the browser's Back button must not show old saves.
  addEventListener('pageshow', (event) => { if (event.persisted) load(); });
  setInterval(drawTimes, 30000);
  // The stones push the box down as they arrive.
  load().then(() => { if (location.hash === '#join') { $('join').scrollIntoView(); $('join-code').focus({ preventScroll: true }); } });
}
