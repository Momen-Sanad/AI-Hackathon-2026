// The sign-in form. register.js uses the same code with its own rules.
import { api, both, explain } from '/js/site.js';

/** Where to go after signing in: only a page of this site, never //evil or /\evil. */
export function nextPage() {
  const wanted = new URLSearchParams(location.search).get('next') || '';
  try {
    const url = new URL(wanted, location.origin);
    if (wanted.startsWith('/') && url.origin === location.origin && !/^\/[/\\]/.test(url.pathname) && !/^\/(login|register)\b/.test(url.pathname)) return url.href;
  } catch { /* not an address */ }
  return location.origin + '/saves';
}

const empty = {
  username: { english: 'Enter your username.', arabic: 'اكتب اسم المستخدم.' },
  password: { english: 'Enter your password.', arabic: 'اكتب كلمة السر.' }
};
/** `rules` holds a check for each field that returns an error code, or nothing when it is fine. */
export function accountForm(path, rules = {}) {
  const form = document.querySelector('#account');
  const { username, password } = form.elements;
  const button = form.querySelector('[type=submit]');
  const formError = document.querySelector('#form-error');
  const show = document.querySelector('#show-password');

  for (const link of document.querySelectorAll('[data-keep-next]')) link.search = location.search;
  const invited = new URL(nextPage()).searchParams.get('join');
  if (/^[A-Za-z]{5}$/.test(invited ?? '')) document.querySelector('.account .lead').replaceChildren(both(
    `Your friend invited you to their village (${invited.toUpperCase()}). One account, and you are there.`,
    `صاحبك عازمك على قريته (${invited.toUpperCase()}). حساب واحد وتبقى معاه هناك.`));
  api('GET', '/me').then(({ user }) => { if (user) location.replace(nextPage()); }).catch(() => {});

  const tell = (field, text) => {
    const box = document.getElementById(field.id + '-error');
    box.replaceChildren(...(text ? [both(text.english, text.arabic)] : []));
    box.hidden = !text;
    field.setAttribute('aria-invalid', String(Boolean(text)));
    // The error takes the place of the hint, so the button below does not move away from under a click.
    const hint = document.getElementById(field.id + '-hint');
    if (hint) hint.hidden = Boolean(text);
  };
  const value = (field) => (field === username ? field.value.trim() : field.value);
  const check = (field) => {
    const code = value(field) && rules[field.name]?.(value(field));
    const text = !value(field) ? empty[field.name] : code ? explain({ code }) : null;
    tell(field, text);
    return !text;
  };
  for (const field of [username, password]) {
    // Leaving an empty field is no mistake yet: the player may only be looking around.
    field.addEventListener('blur', () => { if (field.value) check(field); });
    field.addEventListener('input', () => { if (field.getAttribute('aria-invalid') === 'true') check(field); });
  }

  show.addEventListener('click', () => {
    const visible = password.type === 'password';
    password.type = visible ? 'text' : 'password';
    show.classList.toggle('is-on', visible);
    password.focus();
  });

  let busy = false;
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (busy) return;
    formError.hidden = true;
    const wrong = [username, password].filter((field) => !check(field));
    if (wrong.length) return wrong[0].focus();
    busy = true;
    button.setAttribute('aria-busy', 'true');
    try {
      await api('POST', path, { username: value(username), password: password.value });
      password.type = 'password'; // so that the browser offers to keep it
      location.replace(nextPage());
    } catch (error) {
      const field = { username_taken: username, bad_username: username, bad_password: password }[error.code];
      const text = explain(error);
      if (field) tell(field, text);
      else {
        formError.replaceChildren(both(text.english, text.arabic));
        formError.hidden = false;
      }
      busy = false;
      button.removeAttribute('aria-busy');
      if (field) field.focus();
      else if (error.code === 'bad_login') { password.focus(); password.select(); }
    }
  });
  addEventListener('pageshow', (event) => { if (event.persisted) location.reload(); });
}

if (location.pathname.startsWith('/login')) accountForm('/login');
