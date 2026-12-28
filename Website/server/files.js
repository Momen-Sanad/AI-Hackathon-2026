import { createHash } from 'node:crypto';
import fs from 'node:fs/promises';
import path from 'node:path';
import { pipeline } from 'node:stream/promises';
import { promisify } from 'node:util';
import zlib from 'node:zlib';
import { HttpError, accepts } from './http.js';
import { isWindowsDevice } from './saves.js';

const TYPES = {
  html: 'text/html; charset=utf-8', css: 'text/css; charset=utf-8', js: 'application/javascript; charset=utf-8', mjs: 'application/javascript; charset=utf-8',
  json: 'application/json; charset=utf-8', webmanifest: 'application/manifest+json', txt: 'text/plain; charset=utf-8', xml: 'application/xml; charset=utf-8',
  svg: 'image/svg+xml', png: 'image/png', jpg: 'image/jpeg', jpeg: 'image/jpeg', webp: 'image/webp', avif: 'image/avif', gif: 'image/gif', ico: 'image/x-icon',
  woff: 'font/woff', woff2: 'font/woff2', ttf: 'font/ttf', otf: 'font/otf',
  mp4: 'video/mp4', webm: 'video/webm', mp3: 'audio/mpeg', ogg: 'audio/ogg', wav: 'audio/wav', pdf: 'application/pdf',
  wasm: 'application/wasm', data: 'application/octet-stream'
};
const COMPRESS = new Set(['html', 'css', 'js', 'mjs', 'json', 'webmanifest', 'txt', 'xml', 'svg', 'ttf', 'otf']);
const REVALIDATE = new Set(['html', 'css', 'js', 'mjs', 'json', 'webmanifest', 'txt', 'xml']);
const extensionOf = (file) => path.extname(file).slice(1).toLowerCase();

const brotli = promisify(zlib.brotliCompress);
const gzip = promisify(zlib.gzip);

/** The parts of a URL path as safe file names, or null. Refuses everything that means something else to Windows. */
export function safeParts(pathname) {
  let parts;
  try { parts = pathname.split('/').slice(1).map(decodeURIComponent); } catch { return null; }
  const safe = (part) => part && !/^\.|[. ]$|[\\/:*?"<>|~\u0000-\u001f]/.test(part) && !isWindowsDevice(part);
  return parts.every(safe) ? parts : null;
}

/** An open file with its size and date, or null. Open first and measure then: a build can be replaced at any moment. */
async function openFile(file) {
  let handle;
  try {
    handle = await fs.open(file, 'r');
    const stats = await handle.stat();
    if (stats.isFile()) return { handle, stats };
  } catch (error) {
    if (!['ENOENT', 'ENOTDIR', 'EISDIR', 'EPERM', 'EACCES', 'EBUSY', 'ENAMETOOLONG'].includes(error.code)) { await handle?.close(); throw error; }
  }
  await handle?.close();
  return null;
}

/** {start, end} of a Range header, null for the whole file, 'bad' when it lies outside. Several ranges at once get the whole file. */
export function parseRange(header, size) {
  const match = /^bytes=(\d*)-(\d*)$/.exec(header ?? '');
  if (!match || (!match[1] && !match[2])) return null;
  const start = match[1] ? Number(match[1]) : Math.max(0, size - Number(match[2]));
  const end = match[1] && match[2] ? Math.min(Number(match[2]), size - 1) : size - 1;
  if (match[1] && match[2] && Number(match[2]) < start) return null;
  return start >= size || (!match[1] && Number(match[2]) === 0) ? 'bad' : { start, end };
}

function isUnchanged(req, etag, modified) {
  const known = req.headers['if-none-match'];
  if (known) return known === '*' || known.split(',').some((one) => one.trim().replace(/^W\//, '') === etag);
  const since = Date.parse(req.headers['if-modified-since'] ?? '');
  return since >= Math.floor(modified / 1000) * 1000;
}

/** Sends a file with ETag, 304 and ranges. `squeeze` gives a compressed copy, when there should be one. */
async function sendFile(req, res, { handle, stats }, { type, encoding, cache, status = 200, squeeze }) {
  try {
    let etag = `"${stats.size.toString(36)}-${Math.round(stats.mtimeMs).toString(36)}"`;
    let body;
    if (squeeze) {
      res.setHeader('Vary', 'Accept-Encoding');
      encoding = req.headers.range ? undefined : ['br', 'gzip'].find((name) => accepts(req, name));
      if (encoding) {
        body = await squeeze(encoding, etag, handle);
        etag = etag.replace(/"$/, `-${encoding}"`);
      }
    }
    res.setHeader('ETag', etag);
    res.setHeader('Last-Modified', stats.mtime.toUTCString());
    res.setHeader('Cache-Control', cache);
    if (status === 200 && isUnchanged(req, etag, stats.mtimeMs)) return void res.writeHead(304).end();

    res.setHeader('Content-Type', type);
    if (encoding) res.setHeader('Content-Encoding', encoding);
    if (body) {
      res.writeHead(status, { 'Content-Length': body.length });
      return void res.end(req.method === 'HEAD' ? undefined : body);
    }

    res.setHeader('Accept-Ranges', 'bytes');
    const ifRange = req.headers['if-range'];
    const sameFile = !ifRange || ifRange === etag || ifRange === stats.mtime.toUTCString();
    const range = status === 200 && sameFile ? parseRange(req.headers.range, stats.size) : null;
    if (range === 'bad') return void res.writeHead(416, { 'Content-Range': `bytes */${stats.size}` }).end();
    const { start, end } = range ?? { start: 0, end: stats.size - 1 };
    res.setHeader('Content-Length', end - start + 1);
    if (range) res.setHeader('Content-Range', `bytes ${start}-${end}/${stats.size}`);
    res.writeHead(range ? 206 : status);
    if (req.method === 'HEAD' || stats.size === 0) return void res.end();
    await pipeline(handle.createReadStream({ start, end, autoClose: false, highWaterMark: 256 * 1024 }), res);
  } finally {
    await handle.close();
  }
}

/** The pages in Website/public. */
export function createPages(folder) {
  const compressed = new Map(); // "file encoding" -> { etag, body: Promise }

  function squeezer(file) {
    return (encoding, etag, handle) => {
      const key = `${file} ${encoding}`;
      let entry = compressed.get(key);
      if (entry?.etag !== etag) {
        const body = handle.readFile().then((data) => (encoding === 'gzip' ? gzip(data)
          : brotli(data, { params: { [zlib.constants.BROTLI_PARAM_QUALITY]: 9, [zlib.constants.BROTLI_PARAM_SIZE_HINT]: data.length } })));
        body.catch(() => compressed.delete(key));
        compressed.set(key, entry = { etag, body });
      }
      return entry.body;
    };
  }

  async function send(req, res, name, status) {
    const extension = extensionOf(name);
    if (!TYPES[extension]) return false; // only known kinds of files are public
    const file = path.join(folder, name);
    const opened = await openFile(file);
    if (!opened) return false;
    await sendFile(req, res, opened, {
      type: TYPES[extension], status,
      cache: REVALIDATE.has(extension) ? 'no-cache' : 'public, max-age=86400',
      squeeze: COMPRESS.has(extension) && opened.stats.size > 1000 ? squeezer(file) : undefined
    });
    return true;
  }

  return async function handle(req, res, pathname, query) {
    const parts = pathname === '/' ? ['index.html'] : safeParts(pathname.replace(/\/$/, ''));
    if (parts) {
      // One address for each page: /guide/ and /guide.html lead to /guide.
      const clean = pathname.replace(/\/$/, '').replace(/(^|\/)index\.html$/, '$1').replace(/\.html$/, '') || '/';
      if (pathname !== '/' && clean !== pathname) return void res.writeHead(308, { Location: clean + query, 'Cache-Control': 'no-cache' }).end();
      const name = parts.join('/');
      if (await send(req, res, path.extname(name) ? name : name + '.html')) return;
    }
    if (await send(req, res, '404.html', 404)) return;
    res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' }).end('Not found');
  };
}

/** The Unity builds: /game/desktop/... and /game/phone/... */
export function createBuilds(folder) {
  const NAMES = ['desktop', 'phone'];

  async function describeOne(name) {
    const missing = { version: null, bytes: 0, ready: false };
    const hash = createHash('sha256');
    let bytes = 0;
    for (const end of ['loader.js', 'data.gz', 'framework.js.gz', 'wasm.gz']) {
      const stats = await fs.stat(path.join(folder, name, 'Build', `${name}.${end}`)).catch(() => null);
      if (!stats?.isFile() || !stats.size) return missing;
      hash.update(`${end} ${stats.size} ${stats.mtimeMs};`);
      if (end !== 'loader.js') bytes += stats.size;
    }
    return { version: hash.digest('hex').slice(0, 12), bytes, ready: true };
  }

  return {
    async describe() {
      const [desktop, phone] = await Promise.all(NAMES.map(describeOne));
      return { desktop, phone };
    },

    async handle(req, res, pathname, query) {
      const parts = safeParts(pathname.slice('/game'.length));
      let opened = parts && NAMES.includes(parts[0]) && parts.length > 1 ? await openFile(path.join(folder, ...parts)) : null;
      if (!opened) throw new HttpError(404, 'not_found');
      const file = parts.at(-1);
      const zipped = /\.gz$/i.test(file);
      let encoding = zipped ? 'gzip' : undefined;
      if (zipped) {
        res.setHeader('Vary', 'Accept-Encoding');
        // tools/compress-builds.js puts a smaller Brotli copy beside each file. An old one, from the build before, doesn't count.
        const smaller = accepts(req, 'br') && !req.headers.range ? await openFile(path.join(folder, ...parts).replace(/\.gz$/i, '.br')) : null;
        if (smaller && smaller.stats.mtimeMs >= opened.stats.mtimeMs) {
          await opened.handle.close();
          opened = smaller;
          encoding = 'br';
        } else await smaller?.handle.close();
      }
      // Kept for a year only when it is asked for by its present version: during a new build the files of two builds could mix.
      const wanted = new URLSearchParams(query).get('v');
      const current = wanted && wanted === (await describeOne(parts[0])).version;
      await sendFile(req, res, opened, {
        type: TYPES[extensionOf(zipped ? file.slice(0, -3) : file)] ?? 'application/octet-stream',
        encoding,
        // no-transform: Cloudflare must not pack the files again.
        cache: current ? 'public, max-age=31536000, immutable, no-transform' : 'no-cache, no-transform'
      });
    }
  };
}
