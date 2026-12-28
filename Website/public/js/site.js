// Shared by every page: the language, the header and footer, and the calls to the server.
const root = document.documentElement;

/** Text in the chosen language: t('Sign in', 'ادخل') */
export const t = (english, arabic) => (root.lang === 'ar' ? arabic : english);

/** Both languages as elements, for text made by scripts. It follows the language switch by itself. */
export const both = (english, arabic) => {
  const box = document.createDocumentFragment();
  for (const [lang, text] of [['en', english], ['ar', arabic]]) {
    const span = document.createElement('span');
    span.lang = lang;
    span.textContent = text;
    box.append(span);
  }
  return box;
};

function setLanguage(lang) {
  root.lang = lang;
  root.dir = lang === 'ar' ? 'rtl' : 'ltr';
  try { localStorage.setItem('thoth.lang', lang); } catch { /* private mode */ }
  // <input data-placeholder-en data-placeholder-ar>, <button data-label-en data-label-ar>, <img data-alt-en data-alt-ar>, <title data-en data-ar>
  for (const [kind, attribute] of [['placeholder', 'placeholder'], ['label', 'aria-label'], ['alt', 'alt']])
    for (const item of document.querySelectorAll(`[data-${kind}-${lang}]`))
      item.setAttribute(attribute, item.getAttribute(`data-${kind}-${lang}`));
  const title = document.querySelector(`title[data-${lang}]`);
  if (title) document.title = title.getAttribute('data-' + lang);
  document.dispatchEvent(new CustomEvent('language', { detail: lang }));
}

/**
 * Calls the server. Returns the JSON, and throws an ApiError with a `code` from CONTRACT.md when something is wrong.
 * A server that cannot be reached has the code "offline".
 */
export class ApiError extends Error {
  constructor(code, status, detail) { super(code); this.code = code; this.status = status; this.detail = detail; }
}
export async function api(method, path, body, options = {}) {
  let response;
  try {
    response = await fetch('/api' + path, {
      method, credentials: 'same-origin', cache: 'no-store', ...options,
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body)
    });
  } catch { throw new ApiError('offline', 0); }
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new ApiError(data.error || 'server_error', response.status, data);
  return data;
}

/** What to tell the player for an error code. */
export function explain(error) {
  const texts = {
    offline: ['The server cannot be reached. Check your connection and try again.', 'السيرفر مش بيرد. اتأكد من النت وجرّب تاني.'],
    bad_login: ['The username or the password is wrong.', 'اسم المستخدم أو كلمة السر غلط.'],
    username_taken: ['This username is taken. Choose another one.', 'الاسم ده محجوز. اختار اسم تاني.'],
    bad_username: ['Use 3 to 20 letters, numbers, _ or -.', 'استخدم من 3 لـ 20 حرف أو رقم أو _ أو -.'],
    bad_password: ['Use at least 8 characters.', 'استخدم 8 حروف على الأقل.'],
    too_many: ['Too many tries. Wait a few minutes and try again.', 'محاولات كتير. استنى كام دقيقة وجرّب تاني.'],
    signed_out: ['You are signed out. Sign in to go on.', 'إنت مش مسجّل دخول. ادخل عشان تكمّل.'],
    too_big: ['This save is too big.', 'ملف الحفظ كبير زيادة.']
  };
  const [english, arabic] = texts[error?.code] || ['Something went wrong on the server. Try again.', 'حصلت مشكلة في السيرفر. جرّب تاني.'];
  return { english, arabic };
}

/** The signed-in player, or null. Asked once for a page. */
let asking;
export const me = () => (asking ??= api('GET', '/me').then((data) => data.user).catch((error) => {
  if (error.code === 'offline') asking = undefined;
  return null;
}));

export async function signOut() {
  await api('POST', '/logout').catch(() => {});
  location.href = '/';
}

function link(href, english, arabic, extra = '') {
  const item = document.createElement('a');
  item.href = href;
  if (extra) item.className = extra;
  item.append(both(english, arabic));
  if (location.pathname.replace(/\/$/, '') === href.replace(/\/$/, '')) item.setAttribute('aria-current', 'page');
  return item;
}

function drawHeader() {
  const header = document.querySelector('.site-header');
  if (!header) return;
  header.innerHTML = `<div class="wrap"><a class="brand" href="/" aria-label="Thoth &amp; Ma'at"><img src="/img/icon-180.png" width="42" height="42" alt="">
    <span lang="en">Thoth &amp; Ma'at</span><span lang="ar">تحوت وماعت</span></a><nav class="site-nav" aria-label="Main"></nav></div>`;
  const nav = header.querySelector('nav');
  const language = document.createElement('button');
  language.type = 'button';
  language.className = 'lang-switch';
  // Each language is named in itself, so it can be found from the other one.
  language.innerHTML = '<span lang="en">عربي</span><span lang="ar">English</span>';
  language.addEventListener('click', () => setLanguage(root.lang === 'ar' ? 'en' : 'ar'));
  nav.append(link('/guide', 'Guide', 'الدليل'));
  const account = document.createElement('span');
  account.style.display = 'contents';
  nav.append(account, language);
  me().then((user) => {
    if (user) account.replaceWith(link('/saves', 'My story', 'حكايتي', 'button'));
    else account.replaceWith(link('/login', 'Sign in', 'ادخل'));
  });
}

function drawFooter() {
  const footer = document.querySelector('.site-footer');
  if (!footer) return;
  footer.innerHTML = `<div class="wrap"><p><span lang="en">Made for the AI Hackathon 2026, Arab Open University, Egypt.</span><span lang="ar">اتعملت لهاكاثون الذكاء الاصطناعي 2026، الجامعة العربية المفتوحة، مصر.</span></p>
    <p><span lang="en">The strike is history. What the villagers say and feel is imagined.</span><span lang="ar">الإضراب تاريخ حقيقي. كلام أهل القرية ومشاعرهم متخيّلة.</span></p></div>`;
}

drawHeader();
drawFooter();
setLanguage(root.lang === 'ar' ? 'ar' : 'en');
