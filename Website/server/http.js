// Small helpers for requests and answers.
import { isIP } from 'node:net';
import { promisify } from 'node:util';
import zlib from 'node:zlib';

const gzip = promisify(zlib.gzip);

/** An error that the page can explain: { "error": code }. */
export class HttpError extends Error {
  constructor(status, code, headers = {}) { super(code); this.status = status; this.code = code; this.headers = headers; }
}

/** The address of the player and whether the page is on https. The proxy's headers count only when they come from this machine. */
export function describeClient(req, trustProxy) {
  const peer = (req.socket.remoteAddress ?? '').replace(/^::ffff:/, '');
  const proxied = trustProxy && (peer === '::1' || peer.startsWith('127.'));
  const told = req.headers['cf-connecting-ip'];
  const scheme = proxied ? req.headers['x-forwarded-proto']?.split(',')[0].trim() : undefined;
  return {
    address: networkOf(proxied && isIP(told ?? '') ? told : peer),
    https: scheme === 'https',
    unsafe: scheme === 'http' // from the internet without https
  };
}

/** One home has a whole /64 of IPv6 addresses, so they count as one. */
function networkOf(address) {
  if (isIP(address) !== 6) return address;
  const [start, end] = address.split('::');
  const first = start ? start.split(':') : [];
  const last = end ? end.split(':') : [];
  if (end !== undefined) while (first.length + last.length < 8) first.push('0');
  return [...first, ...last].slice(0, 4).map((part) => parseInt(part, 16).toString(16)).join(':') + '::/64';
}

/** Refuses calls that another website makes with the player's cookie. Programs send neither header and have no cookie to steal. */
export function refuseOtherSites(req) {
  const site = req.headers['sec-fetch-site'];
  if (site) {
    if (site !== 'same-origin' && site !== 'none') throw new HttpError(403, 'other_site');
    return;
  }
  const { origin, host } = req.headers;
  if (origin && URL.parse(origin)?.host !== host) throw new HttpError(403, 'other_site');
}

const DRAIN = 4 * 1024 * 1024;

/** The JSON object in the body. */
export async function readJson(req, maxBytes) {
  if (!/^application\/json\s*(;|$)/i.test(req.headers['content-type'] ?? '')) throw new HttpError(415, 'not_json');
  if (Number(req.headers['content-length']) > DRAIN) throw new HttpError(413, 'too_big', { Connection: 'close' });
  let chunks = [];
  let size = 0;
  // A body that is a bit too big is read to its end without keeping it, else the browser reports a lost connection and not our answer.
  for await (const chunk of req) {
    size += chunk.length;
    if (size > DRAIN) throw new HttpError(413, 'too_big', { Connection: 'close' });
    if (size > maxBytes) chunks = []; else chunks.push(chunk);
  }
  if (size > maxBytes) throw new HttpError(413, 'too_big');
  let value;
  try { value = JSON.parse(Buffer.concat(chunks).toString('utf8')); } catch { /* answered below */ }
  if (!value || typeof value !== 'object' || Array.isArray(value)) throw new HttpError(400, 'bad_request');
  return value;
}

/** Does the browser take this encoding? ("br;q=0" means no) */
export const accepts = (req, encoding) =>
  (req.headers['accept-encoding'] ?? '').split(',').some((part) => {
    const [name, q] = part.split(';');
    return name.trim().toLowerCase() === encoding && !/^\s*q=0(\.0*)?\s*$/i.test(q ?? '');
  });

export async function sendJson(req, res, status, value, headers = {}) {
  let body = value === undefined ? null : Buffer.from(JSON.stringify(value));
  res.setHeader('Cache-Control', 'no-store');
  for (const [name, content] of Object.entries(headers)) res.setHeader(name, content);
  if (body) {
    res.setHeader('Content-Type', 'application/json; charset=utf-8');
    res.setHeader('Vary', 'Accept-Encoding');
    if (body.length > 2048 && accepts(req, 'gzip')) {
      body = await gzip(body);
      res.setHeader('Content-Encoding', 'gzip');
    }
    res.setHeader('Content-Length', body.length);
  }
  res.writeHead(status);
  res.end(req.method === 'HEAD' ? undefined : body ?? undefined);
}

export function readCookie(req, name) {
  for (const part of (req.headers.cookie ?? '').split(';')) {
    const [key, value] = part.trim().split('=');
    if (key === name) return value;
  }
  return undefined;
}
