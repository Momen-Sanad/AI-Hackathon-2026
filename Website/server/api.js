import { BusyError, SESSION_SECONDS, cleanUsername, createAccounts, isGoodPassword } from './accounts.js';
import { HttpError, readCookie, readJson, refuseOtherSites, sendJson } from './http.js';
import { RateLimit } from './limits.js';
import { checkSave } from './saves.js';

const COOKIE = 'thoth_session';
const LOGIN_BODY = 4 * 1024;
const SAVE_BODY = 2400 * 1024;

/** The calls under /api, as in CONTRACT.md. */
export function createApi({ db, saves, builds, limits }) {
  const accounts = createAccounts(db);
  const registrations = new RateLimit(limits.registrationsPerAddress, limits.windowMs);
  const loginsOfAddress = new RateLimit(limits.failedLoginsPerAddress, limits.windowMs);
  const loginsOfUsername = new RateLimit(limits.failedLoginsPerUsername, limits.windowMs);

  const cookie = (token, https, seconds) =>
    ({ 'Set-Cookie': `${COOKIE}=${token}; Path=/; HttpOnly; SameSite=Lax; Max-Age=${seconds}${https ? '; Secure' : ''}` });

  function signIn({ req, client }, status, user) {
    accounts.endSession(readCookie(req, COOKIE)); // the cookie is replaced, so nobody can use the old session any more
    return [status, { user: { username: user.username } }, cookie(accounts.startSession(user), client.https, SESSION_SECONDS)];
  }

  const calls = {
    async 'POST /register'(call) {
      const { username, password } = await readJson(call.req, LOGIN_BODY);
      const name = cleanUsername(username);
      if (!name) throw new HttpError(400, 'bad_username');
      if (!isGoodPassword(password)) throw new HttpError(400, 'bad_password');
      if (accounts.find(name)) throw new HttpError(409, 'username_taken');
      // Counted before the slow part, so that many calls at once cannot slip through.
      if (!registrations.take(call.client.address)) throw new HttpError(429, 'too_many');
      let user;
      try { user = await accounts.register(name, password); }
      finally { if (!user) registrations.giveBack(call.client.address); }
      if (!user) throw new HttpError(409, 'username_taken'); // somebody else was faster
      return signIn(call, 201, user);
    },

    async 'POST /login'(call) {
      const { username, password } = await readJson(call.req, LOGIN_BODY);
      const { address } = call.client;
      const name = cleanUsername(username);
      const user = name && accounts.find(name);
      // With the end of the stored hash in the key, a password reset by admin.js also ends the waiting time.
      const nameKey = name && `${name.toLowerCase()} ${user?.password.slice(-12) ?? ''}`;
      if (!loginsOfAddress.take(address)) throw new HttpError(429, 'too_many');
      if (!name || !isGoodPassword(password)) throw new HttpError(401, 'bad_login');
      if (!loginsOfUsername.take(nameKey)) throw new HttpError(429, 'too_many');
      let right;
      try { right = await accounts.checkPassword(user, password); }
      catch (error) { // too busy to check: that is not the player's mistake
        loginsOfAddress.giveBack(address);
        loginsOfUsername.giveBack(nameKey);
        throw error;
      }
      if (!right || !user) throw new HttpError(401, 'bad_login');
      loginsOfAddress.giveBack(address); // only failed logins count
      loginsOfUsername.clear(nameKey);
      return signIn(call, 200, user);
    },

    'POST /logout'({ req, client }) {
      accounts.endSession(readCookie(req, COOKIE));
      return [204, undefined, cookie('', client.https, 0)];
    },

    'GET /me': ({ player }) => [200, { user: player && { username: player.username } }],
    'GET /health': () => [200, { ok: true }],
    'GET /build': async () => [200, await builds.describe()],

    'GET /saves': ({ needPlayer }) => [200, { slots: saves.list(needPlayer()) }],

    async 'GET /saves/:slot'({ needPlayer, slot }) {
      const save = await saves.load(needPlayer(), slot);
      if (!save) throw new HttpError(404, 'no_save');
      return [200, save];
    },

    async 'PUT /saves/:slot'({ req, needPlayer, slot }) {
      const player = needPlayer();
      const { save, error } = checkSave(await readJson(req, SAVE_BODY));
      if (error) throw new HttpError(error === 'too_big' ? 413 : 400, error);
      return [200, await saves.store(player, slot, save)];
    },

    async 'DELETE /saves/:slot'({ needPlayer, slot }) {
      await saves.remove(needPlayer(), slot);
      return [204];
    }
  };

  return {
    /** The signed-in player of a request, or null. */
    playerOf: (req) => accounts.playerOf(readCookie(req, COOKIE)),

    async handle(req, res, pathname, client) {
      const method = req.method === 'HEAD' ? 'GET' : req.method;
      const [, slot] = pathname.match(/^\/api\/saves\/([1-3])$/) ?? [];
      const route = slot ? '/saves/:slot' : pathname.slice('/api'.length).replace(':', ' '); // ":slot" itself is no address
      const call = Object.hasOwn(calls, `${method} ${route}`) && calls[`${method} ${route}`];
      if (!call) {
        const others = Object.keys(calls).filter((name) => name.endsWith(' ' + route)).map((name) => name.split(' ')[0]);
        throw others.length ? new HttpError(405, 'bad_method', { Allow: others.join(', ') }) : new HttpError(404, 'not_found');
      }
      if (method !== 'GET') refuseOtherSites(req);
      const player = accounts.playerOf(readCookie(req, COOKIE));
      const needPlayer = () => {
        if (!player) throw new HttpError(401, 'signed_out');
        return player;
      };
      try {
        const [status, value, headers] = await call({ req, client, player, needPlayer, slot: Number(slot) });
        await sendJson(req, res, status, value, headers);
      } catch (error) {
        throw error instanceof BusyError ? new HttpError(429, 'too_many') : error;
      }
    },

    cleanUp() {
      accounts.endExpiredSessions();
      for (const limit of [registrations, loginsOfAddress, loginsOfUsername]) limit.sweep();
    }
  };
}
