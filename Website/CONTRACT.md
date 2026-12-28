# Website contract

How the parts of the website fit together. If your part needs something else, don't change this file: say so in your report.

One Node 24 process serves everything, with **no npm packages** (`node:http`, `node:sqlite`, `node:crypto`, `node:zlib`).
It runs on a laptop now, behind a Cloudflare tunnel, and may move to a VPS. No framework, no build step: plain HTML, CSS, ES modules.

## Folders
| Path | What | Owner |
|---|---|---|
| `Website/server/` | The server and its tests | server agent |
| `Website/public/css/base.css`, `js/site.js` | Tokens, components, header, footer, language, `api()` | shared, read only |
| `Website/public/index.html`, `css/home.css`, `js/home.js` | Landing page | landing agent |
| `Website/public/guide.html`, `css/guide.css`, `js/guide.js` | Guide: story, how to play, the AI, history | guide agent |
| `login.html`, `register.html`, `saves.html`, `play.html`, `404.html` + `css/app.css`, `css/play.css`, `js/login.js`, `js/register.js`, `js/saves.js`, `js/play.js` | Accounts, saves, the page with the game | app agent |
| `Assets/_project/AI/**` (C#, .jslib) | Saving and loading in the game | game agent |
| `Builds/Web/desktop`, `Builds/Web/phone` | The Unity builds, served under `/game/desktop/` and `/game/phone/` | main |
| `PlayerData/` (git ignores it) | `thoth.db` and `saves/<username>/slot<n>.json` | server at run time |

Clean URLs: `/`, `/guide`, `/login`, `/register`, `/saves`, `/play`.

## Every page
```html
<!doctype html>
<html lang="en" dir="ltr">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
  <title data-en="Guide – Thoth & Ma'at" data-ar="الدليل – تحوت وماعت">Guide – Thoth & Ma'at</title>
  <meta name="description" content="..."><meta name="theme-color" content="#FBF4E4">
  <link rel="icon" href="/img/icon-180.png"><link rel="apple-touch-icon" href="/img/icon-180.png">
  <script src="/js/language.js"></script>            <!-- sets the saved language before anything is drawn -->
  <link rel="stylesheet" href="/css/base.css"><link rel="stylesheet" href="/css/guide.css">
</head>
<body>
  <a class="skip-link" href="#main"><span lang="en">Skip to content</span><span lang="ar">روح للمحتوى</span></a>
  <header class="site-header"></header>
  <main id="main">...</main>
  <footer class="site-footer"></footer>
  <script type="module" src="/js/guide.js"></script>  <!-- imports from /js/site.js, which draws header and footer -->
</body></html>
```
- **No inline scripts** and no inline event handlers: the server's Content-Security-Policy forbids them. Inline `style` attributes are allowed.
- **Every visible text is there twice**, `<span lang="en">` and `<span lang="ar">` side by side. The Arabic is simple **Egyptian Arabic**, as in the game.
  Attributes: `data-placeholder-en/-ar`, `data-label-en/-ar` (aria-label), `data-alt-en/-ar`. Use `.keep` on an element that stays in its language always.
- Use logical CSS (`margin-inline-start`, `inset-inline-end`), so that Arabic mirrors by itself. Icons that point get the class `flip`.
- Phone first, 360 px wide and up, no sideways scrolling, touch targets of 44 px and more. No emoji as icons: inline SVG.
- Respect `prefers-reduced-motion`. Contrast of 4.5:1. Reserve the space of images with `width` and `height`; lazy loading below the fold.

## The look
The page is a painted temple wall, by day. The colours are pigments (see `base.css`), and the one strong shape is the **stela**: the stone
with an arched top that the game begins and ends with. Use the arch for the one important thing on a page and nowhere else.
Headings `El Messiri`, text `Readex Pro`, hieroglyphs `.glyph`. Real game pictures, not decoration.
Avoid: black pages with thin gold lines, gradients on text, glass effects, rows of three equal icon cards, invented hieroglyphic "text".
Plain words. No marketing slang, no invented numbers, quotes or reviews.

Pictures in `/img`: `stela.webp` (the logo stone, 900x944), `temple-wall.webp` (1920 wide, reliefs under a blue sky), `temple-wall-small.webp`, and at 1280x720
`shot-draw` (drawing a wave for Meryt), `shot-teach` (Meryt teaches Amennakht), `shot-scribe` (Amennakht asks), `shot-strike`, `shot-official` (the four answers),
`shot-museum` (the student at the stone), `shot-touch` (the hand at the stone), `shot-stone`, `shot-library`, `shot-market`, `shot-sunset`, `shot-night`, `shot-village`, all `.webp`.
The papyrus scene is part of the web version. Its source, AKU-PAL, must stay named on its screen.

## API
JSON in and out, under `/api`. Session: cookie `thoth_session`, HttpOnly, SameSite=Lax, Secure behind https, 30 days. An error is `{ "error": "<code>" }`.

| Call | Body | Answer |
|---|---|---|
| `POST /register` | `{username, password}` | 201 `{user:{username}}` and signed in. `bad_username`, `bad_password` (400), `username_taken` (409) |
| `POST /login` | `{username, password}` | 200 `{user}`. `bad_login` (401), `too_many` (429) |
| `POST /logout` | | 204 |
| `GET /me` | | 200 `{user:{username}}`, or `{user:null}` |
| `GET /saves` | | `{slots:[ {slot, summary, updatedAt, startedAt, playSeconds} or null, x3 ]}` |
| `GET /saves/:slot` | | `{slot, state, summary, updatedAt}`; 404 `no_save` |
| `PUT /saves/:slot` | `{state, summary, playSeconds}` | 200 `{updatedAt}`. `too_big` (413). `playSeconds` is the time since the last save and is added up |
| `DELETE /saves/:slot` | | 204 |
| `GET /health` | | `{ok:true}` |
| `GET /build` | | `{desktop:{version,bytes,ready}, phone:{...}}`, for the download and its address |

Usernames: `^[A-Za-z0-9_-]{3,20}$` or Arabic letters in place of Latin ones, unique without regard to case. Passwords: 8 to 200 characters. No e-mail is asked, so a lost
password cannot be reset by the player; the pages say so. Slots 1 to 3. `state` is text of at most 2 MB that only the game understands.
`signed_out` (401) when a call needs a player.

`summary`, for lists: `{ "chapter": 1..7, "chapterId": "FirstWord", "day": 1, "words": 2, "finished": false, "difficulty": "Normal" }`
Chapters: 1 The arrival الوصول, 2 The first word أول كلمة, 3 A word travels كلمة بتسافر, 4 The scribe الكاتب, 5 The empty bowl الطبق الفاضي, 6 We are hungry إحنا جعانين, 7 The stone الحجر.

## The page and the game
`/play?slot=1` goes on with that slot, `/play?slot=1&new=1` starts it anew (the old one is replaced at the first save).
Without a signed-in player: to `/login?next=...`. `next` may only be a path on this site.

The page puts this object there **before** it starts Unity, with the save already loaded:
```js
window.ThothHost = {
  loadState: () => string,          // the saved state, "" for a new story
  save: (state, summaryJson) => {}, // the game calls it at every step; the page sends it and shows "Saved"
  ready: () => {},                  // the first scene of the game is on screen
  leave: () => {}                   // the game's own Menu button: save and go to /saves
};
```
The game reaches it through `Assets/_project/AI/Unity/Plugins/ThothHost.jslib`. Without `window.ThothHost` the game runs as before, with no saves.
The page can ask the game to save at once: `unity.SendMessage('ThothHost', 'SaveNow')`. The game answers through `save`.
The last state is sent with `fetch(..., {keepalive:true})` when the page is hidden, if it is under 60 KB. When the server cannot be reached, the page keeps the
state in `localStorage` (`thoth.pending.<username>.<slot>`), says so, and sends it later. The newer one wins.

Unity's files are `/game/<desktop|phone>/Build/<name>.loader.js`, `.data.gz`, `.framework.js.gz`, `.wasm.gz`, where `<name>` is `desktop` or `phone`,
and `StreamingAssets/` beside `Build/`. The server sends `Content-Encoding: gzip` for `.gz`, and `application/wasm` for `.wasm.gz`.
