import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import fs from 'node:fs/promises';
import path from 'node:path';
import { after, before, test } from 'node:test';
import zlib from 'node:zlib';
import { backupDaily, openDatabase } from '../database.js';
import { parseRange } from '../files.js';
import { request, startServer } from './helpers.js';

let server, builds;
const css = '/* long enough to be packed */ body { color: red }\n'.repeat(100);
const film = Buffer.from(Array.from({ length: 5000 }, (_, i) => i % 251));

before(async () => {
  // Own pages, because others are working on the real ones.
  server = await startServer({ ownPages: true });
  const pages = server.config.publicFolder;
  builds = server.config.buildsFolder;
  const files = {
    'index.html': '<h1>Home</h1>', 'guide.html': '<h1>Guide</h1>', '404.html': '<h1>Lost</h1>', 'css/base.css': css, 'img/a b.webp': film,
    '.env': 'secret', '.git/config': 'secret', 'notes.meta': 'secret', '../outside.txt': 'secret'
  };
  for (const [name, content] of Object.entries(files)) {
    await fs.mkdir(path.dirname(path.join(pages, name)), { recursive: true });
    await fs.writeFile(path.join(pages, name), content);
  }
});
after(() => server.stop());

const get = (url, headers) => request(server.port, 'GET', url, { headers });

test('pages, clean addresses and 404', async () => {
  const home = await get('/');
  assert.deepEqual([home.status, home.data.toString(), home.headers['content-type'], home.headers['cache-control']],
    [200, '<h1>Home</h1>', 'text/html; charset=utf-8', 'no-cache']);
  assert.equal((await get('/guide?x=1')).data.toString(), '<h1>Guide</h1>');
  for (const [from, to] of [['/guide.html?a=1', '/guide?a=1'], ['/guide/', '/guide'], ['/index.html', '/']]) {
    const moved = await get(from);
    assert.deepEqual([moved.status, moved.headers.location], [308, to]);
  }
  const lost = await get('/nothing');
  assert.deepEqual([lost.status, lost.data.toString()], [404, '<h1>Lost</h1>']);
  const head = await request(server.port, 'HEAD', '/guide');
  assert.deepEqual([head.status, head.data.length, head.headers['content-length']], [200, 0, '14']);
  assert.equal((await request(server.port, 'POST', '/guide')).status, 405);
});

test('security headers', async () => {
  const { headers } = await get('/');
  const policy = headers['content-security-policy'];
  assert.match(policy, /script-src 'self' blob: 'wasm-unsafe-eval';/);
  assert.match(policy, /connect-src 'self' blob: data:;/);
  assert.match(policy, /frame-ancestors 'none'/);
  assert.equal(headers['x-content-type-options'], 'nosniff');
  assert.ok(headers['referrer-policy']);
  assert.match(headers['permissions-policy'], /fullscreen=\(self\), autoplay=\(self\)/);
});

test('nothing outside the folder, no dotfiles, no tricks of Windows', async () => {
  for (const url of ['/.env', '/.git/config', '/../outside.txt', '/%2e%2e/outside.txt', '/..%2foutside.txt', '/..%5coutside.txt', '/css/..%5c..%5coutside.txt',
    '/css/../../outside.txt', '//evil.example/', '/\\evil.example/', '/notes.meta', '/index.html::$DATA', '/index.html%20', '/index.html.', '/C:/Windows/win.ini', '/con', '/nul.html',
    '/%00', '/%zz', '/css', '/guide.html/x', '/GUIDE~1.HTM', '/game/../outside.txt', '/game/desktop/../../PlayerData/thoth.db', '/game/desktop/..%2f..%2fPlayerData%2fthoth.db',
    '/game/other/x', '/game/desktop', '/game/desktop/', '/game/desktop/con']) {
    const answer = await get(url);
    assert.equal(answer.status, 404, url);
    assert.ok(!answer.data.includes('secret'), url);
    assert.equal(answer.headers.location, undefined, url);
  }
});

test('packed text, ETag and 304', async () => {
  for (const [encoding, unpack] of [['br', zlib.brotliDecompressSync], ['gzip', zlib.gunzipSync]]) {
    const packed = await get('/css/base.css', { 'Accept-Encoding': encoding });
    assert.deepEqual([packed.headers['content-encoding'], packed.headers.vary], [encoding, 'Accept-Encoding']);
    assert.ok(packed.data.length < 300);
    assert.equal(unpack(packed.data).toString(), css);
    const same = await get('/css/base.css', { 'Accept-Encoding': encoding, 'If-None-Match': 'W/' + packed.headers.etag });
    assert.deepEqual([same.status, same.data.length, same.headers.etag], [304, 0, packed.headers.etag]);
  }
  const plain = await get('/css/base.css', { 'Accept-Encoding': 'br;q=0' });
  assert.deepEqual([plain.headers['content-encoding'], plain.data.toString()], [undefined, css]);
  assert.equal((await get('/css/base.css', { 'If-Modified-Since': plain.headers['last-modified'] })).status, 304);
  assert.equal((await get('/css/base.css', { 'If-None-Match': '"other"' })).status, 200);
  // A changed file must not come from the memory.
  await fs.writeFile(path.join(server.folder, 'public/css/base.css'), css + 'p{}');
  assert.ok(zlib.gunzipSync((await get('/css/base.css', { 'Accept-Encoding': 'gzip' })).data).toString().endsWith('p{}'));
});

test('images: a day in the cache, and ranges', async () => {
  const image = await get('/img/a%20b.webp');
  assert.deepEqual([image.headers['content-type'], image.headers['cache-control'], image.headers['accept-ranges']], ['image/webp', 'public, max-age=86400', 'bytes']);
  assert.ok(image.data.equals(film));
});

test('builds that are not there yet', async () => {
  const missing = { version: null, bytes: 0, ready: false };
  assert.deepEqual((await get('/api/build')).json, { desktop: missing, phone: missing });
  const file = await get('/game/desktop/Build/desktop.wasm.gz');
  assert.deepEqual([file.status, file.json], [404, { error: 'not_found' }]);
});

test('a build: types, encoding, versions, film', async () => {
  const folder = path.join(builds, 'desktop');
  await fs.mkdir(path.join(folder, 'Build'), { recursive: true });
  await fs.mkdir(path.join(folder, 'StreamingAssets'));
  const wasm = zlib.gzipSync('wasm'.repeat(1000));
  for (const [name, content] of Object.entries({ 'loader.js': 'loader', 'data.gz': zlib.gzipSync('data'), 'framework.js.gz': zlib.gzipSync('framework'), 'wasm.gz': wasm }))
    await fs.writeFile(path.join(folder, 'Build', 'desktop.' + name), content);
  await fs.writeFile(path.join(folder, 'StreamingAssets/intro.mp4'), film);

  const { desktop, phone } = (await get('/api/build')).json;
  assert.deepEqual([desktop.ready, phone.ready], [true, false]);
  assert.equal(desktop.bytes, wasm.length + zlib.gzipSync('data').length + zlib.gzipSync('framework').length);

  for (const [name, type] of [['wasm.gz', 'application/wasm'], ['framework.js.gz', 'application/javascript; charset=utf-8'], ['data.gz', 'application/octet-stream']]) {
    const answer = await get(`/game/desktop/Build/desktop.${name}?v=${desktop.version}`, { 'Accept-Encoding': 'gzip, br' });
    assert.deepEqual([answer.status, answer.headers['content-type'], answer.headers['content-encoding'], answer.headers['cache-control']],
      [200, type, 'gzip', 'public, max-age=31536000, immutable, no-transform']);
    assert.equal(Number(answer.headers['content-length']), answer.data.length);
  }
  assert.ok((await get('/game/desktop/Build/desktop.wasm.gz')).data.equals(wasm), 'not packed again');
  const loader = await get('/game/desktop/Build/desktop.loader.js');
  assert.deepEqual([loader.headers['content-encoding'], loader.headers['cache-control']], [undefined, 'no-cache, no-transform']);

  // A new build under the same names has a new version, and the old version is not kept for a year.
  // A Brotli copy is taken when it belongs to this build, and only by browsers that can read it.
  const copy = path.join(folder, 'Build/desktop.wasm.br'), packed = zlib.brotliCompressSync('wasm'.repeat(1000));
  await fs.writeFile(copy, packed);
  const asked = (encodings) => get('/game/desktop/Build/desktop.wasm.gz', { 'Accept-Encoding': encodings }).then((answer) => answer.headers['content-encoding']);
  assert.deepEqual([await asked('gzip, br'), await asked('gzip')], ['br', 'gzip']);
  await fs.utimes(copy, 1, 1);
  assert.equal(await asked('gzip, br'), 'gzip');

  await fs.writeFile(path.join(folder, 'Build/desktop.data.gz'), zlib.gzipSync('other data'));
  const next = (await get('/api/build')).json.desktop;
  assert.notEqual(next.version, desktop.version);
  assert.equal((await get('/game/desktop/Build/desktop.data.gz?v=' + desktop.version)).headers['cache-control'], 'no-cache, no-transform');

  const url = '/game/desktop/StreamingAssets/intro.mp4';
  const whole = await get(url);
  assert.deepEqual([whole.status, whole.headers['content-type']], [200, 'video/mp4']);
  for (const [range, start, end] of [['bytes=0-1', 0, 1], ['bytes=100-', 100, 4999], ['bytes=-10', 4990, 4999], ['bytes=4000-99999', 4000, 4999]]) {
    const part = await get(url, { Range: range });
    assert.deepEqual([part.status, part.headers['content-range'], part.headers['content-length']], [206, `bytes ${start}-${end}/5000`, String(end - start + 1)]);
    assert.ok(part.data.equals(film.subarray(start, end + 1)));
  }
  const outside = await get(url, { Range: 'bytes=5000-' });
  assert.deepEqual([outside.status, outside.headers['content-range']], [416, 'bytes */5000']);
  assert.equal((await get(url, { Range: 'bytes=0-1', 'If-Range': '"old"' })).status, 200);
  assert.equal((await get(url, { Range: 'bytes=0-1', 'If-Range': whole.headers.etag })).status, 206);
  assert.equal(parseRange('bytes=0-1,5-6', 100), null);
  assert.equal(parseRange('bytes=5-2', 100), null);
});

test('a player who leaves in the middle of a download does no harm', async () => {
  await fs.writeFile(path.join(builds, 'desktop/StreamingAssets/big.bin'), Buffer.alloc(30_000_000));
  const controller = new AbortController();
  const response = await fetch(`http://127.0.0.1:${server.port}/game/desktop/StreamingAssets/big.bin`, { signal: controller.signal });
  await response.body.getReader().read();
  controller.abort();
  assert.equal((await get('/api/health')).status, 200);
  assert.ok(!server.lines.some((line) => line.startsWith('error')), server.lines.join('\n'));
});

test('a mistake in the server answers 500 and the server goes on', async () => {
  const broken = await startServer();
  await fs.rm(path.join(broken.folder, 'PlayerData/saves'), { recursive: true, force: true });
  await fs.writeFile(path.join(broken.folder, 'PlayerData/saves'), 'a file where the folder should be');
  const { signedUp, saveOf } = await import('./helpers.js');
  const player = await signedUp(broken.port, 'Broken');
  const answer = await player.call('PUT', '/saves/1', saveOf('x'));
  assert.deepEqual([answer.status, answer.json], [500, { error: 'server_error' }]);
  assert.equal((await player.call('GET', '/health')).status, 200);
  await broken.stop();
});

test('a copy of the database every day, seven are kept', async () => {
  const folder = path.join(server.folder, 'backup-test');
  const db = openDatabase(folder);
  await fs.mkdir(path.join(folder, 'backups'));
  for (let day = 1; day <= 9; day++) await fs.writeFile(path.join(folder, `backups/thoth-2020-01-0${day}.db`), '');
  assert.equal(await backupDaily(db, folder), true);
  assert.equal(await backupDaily(db, folder), false);
  db.close();
  const copies = (await fs.readdir(path.join(folder, 'backups'))).sort();
  assert.equal(copies.length, 7);
  assert.equal(copies.at(-1), `thoth-${new Date().toISOString().slice(0, 10)}.db`);
  assert.ok((await fs.stat(path.join(folder, 'backups', copies.at(-1)))).size > 4096);
});

test('index.js starts with settings from the environment', async () => {
  const child = spawn(process.execPath, [path.join(import.meta.dirname, '../index.js')],
    { env: { ...process.env, PORT: '0', PLAYER_DATA: path.join(server.folder, 'child') } });
  child.stderr.resume();
  let output = '';
  for await (const chunk of child.stdout) if (/on http:\/\/127\.0\.0\.1:\d+/.test(output += chunk)) break;
  const port = output.match(/127\.0\.0\.1:(\d+)/)?.[1];
  assert.equal(port === undefined, false, output);
  child.kill('SIGTERM');
  const [code] = await once(child, 'exit');
  // Windows ends a program without asking it; elsewhere it must stop by itself.
  if (process.platform !== 'win32') assert.equal(code, 0);
});
