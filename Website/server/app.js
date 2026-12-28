import http from 'node:http';
import { createApi } from './api.js';
import { createCoop } from './coop.js';
import { backupDaily, openDatabase } from './database.js';
import { createBuilds, createPages } from './files.js';
import { HttpError, describeClient, sendJson } from './http.js';
import { createSaves } from './saves.js';

// No 'unsafe-eval', not even on /play: the loader and the libraries of Unity 6000.7 use neither eval nor new Function for this game.
// The loader and the audio make blob: addresses.
const CONTENT_POLICY = [
  "default-src 'self'",
  "script-src 'self' blob: 'wasm-unsafe-eval'",
  "worker-src 'self' blob:",
  "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
  "font-src 'self' https://fonts.gstatic.com",
  "img-src 'self' blob: data:",
  "media-src 'self' blob: data:",
  "connect-src 'self' blob: data:",
  "object-src 'none'", "base-uri 'self'", "form-action 'self'", "frame-ancestors 'none'"
].join('; ');

function setSecurityHeaders(res, https) {
  res.setHeader('Content-Security-Policy', CONTENT_POLICY);
  res.setHeader('X-Content-Type-Options', 'nosniff');
  res.setHeader('X-Frame-Options', 'DENY');
  res.setHeader('Referrer-Policy', 'same-origin');
  res.setHeader('Permissions-Policy', 'fullscreen=(self), autoplay=(self), camera=(), microphone=(), geolocation=()');
  if (https) res.setHeader('Strict-Transport-Security', 'max-age=31536000');
}

/** The whole website. Call listen(), and close() at the end. */
export function createApp(config) {
  const { log } = config;
  const db = openDatabase(config.dataFolder);
  const saves = createSaves(db, config.dataFolder, log);
  const builds = createBuilds(config.buildsFolder);
  const pages = createPages(config.publicFolder);
  const api = createApi({ db, saves, builds, limits: config.limits });

  const coop = createCoop({ playerOf: api.playerOf, trustProxy: config.trustProxy, log, windowMs: config.limits.windowMs, ...config.coop });

  async function handle(req, res) {
    const client = describeClient(req, config.trustProxy);
    setSecurityHeaders(res, client.https);
    const cut = req.url.indexOf('?');
    const pathname = cut < 0 ? req.url : req.url.slice(0, cut);
    const query = cut < 0 ? '' : req.url.slice(cut);
    // Passwords must not travel in the open. In the same Wi-Fi there is no proxy and no https, so nothing changes there.
    if (client.unsafe) {
      if (req.method !== 'GET' && req.method !== 'HEAD') throw new HttpError(403, 'https_only');
      return void res.writeHead(308, { Location: `https://${req.headers.host}${req.url}`, 'Cache-Control': 'no-store' }).end();
    }
    if (pathname === '/api' || pathname.startsWith('/api/')) {
      const start = performance.now();
      res.on('close', () => log(`${req.method} ${pathname.slice(0, 80)} ${res.writableFinished ? res.statusCode : 'aborted'} ${Math.round(performance.now() - start)} ms`));
      return api.handle(req, res, pathname, client);
    }
    if (req.method !== 'GET' && req.method !== 'HEAD') throw new HttpError(405, 'bad_method', { Allow: 'GET, HEAD' });
    if (pathname.startsWith('/game/')) return builds.handle(req, res, pathname, query);
    return pages(req, res, pathname, query);
  }

  const server = http.createServer(async (req, res) => {
    try { await handle(req, res); }
    catch (error) {
      const known = error instanceof HttpError;
      const gone = req.destroyed && !req.complete || res.destroyed; // the player closed the page
      if (!known && !gone) log(`error in ${req.method} ${req.url.split('?')[0].slice(0, 80)}: ${error.stack}`);
      if (res.headersSent || gone) return void res.destroy();
      for (const name of ['ETag', 'Last-Modified', 'Content-Encoding', 'Content-Length']) res.removeHeader(name);
      await sendJson(req, res, known ? error.status : 500, { error: known ? error.code : 'server_error' }, error.headers).catch(() => res.destroy());
    }
  });
  server.on('upgrade', coop.upgrade);
  server.headersTimeout = 15_000;
  server.requestTimeout = 60_000;    // for the whole request: a big save on a slow phone
  server.keepAliveTimeout = 100_000; // longer than the 90 s of cloudflared, or it could use a connection that we are just closing

  const cleanUp = () => {
    try { api.cleanUp(); } catch (error) { log(`cleaning up failed: ${error.message}`); }
    return backupDaily(db, config.dataFolder).catch((error) => log(`backup failed: ${error.message}`));
  };
  let cleaning;
  let timer;

  return {
    server,
    async listen() {
      await new Promise((resolve, reject) => {
        server.once('error', reject);
        server.listen(config.port, config.host, () => { server.off('error', reject); resolve(); });
      });
      server.on('error', (error) => log(`server error: ${error.message}`));
      cleaning = cleanUp();
      timer = setInterval(() => { cleaning = cleanUp(); }, 3600_000); // every hour, because a laptop can sleep at midnight
      return server.address().port;
    },
    /** Lets running requests end, but not longer than `patience`. */
    async close(patience = 8000) {
      clearInterval(timer);
      const closed = new Promise((resolve) => server.close(resolve));
      coop.close(); // open WebSockets would keep the server waiting for ever
      server.closeIdleConnections();
      const impatient = setTimeout(() => server.closeAllConnections(), patience);
      await closed;
      clearTimeout(impatient);
      await saves.idle();
      await cleaning;
      db.close();
    }
  };
}
