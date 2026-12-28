import path from 'node:path';

const repo = path.resolve(import.meta.dirname, '../..');

/** Everything that differs between the laptop, a VPS and the tests. */
export function readConfig(env = process.env) {
  return {
    port: Number(env.PORT || 8080),
    host: env.HOST || '127.0.0.1',
    dataFolder: path.resolve(env.PLAYER_DATA || path.join(repo, 'PlayerData')),
    buildsFolder: path.resolve(env.GAME_BUILDS || path.join(repo, 'Builds/Web')),
    publicFolder: path.resolve(import.meta.dirname, '../public'),
    // Only ever trusted from this machine itself (cloudflared). TRUST_PROXY=0 switches it off.
    trustProxy: !['0', 'false', 'off'].includes((env.TRUST_PROXY || '').toLowerCase()),
    limits: {
      windowMs: 10 * 60_000,
      // A whole hall can share one address, so the limits for an address are high.
      registrationsPerAddress: Number(env.LIMIT_REGISTRATIONS || 60),
      failedLoginsPerAddress: Number(env.LIMIT_LOGINS || 100),
      failedLoginsPerUsername: 10
    },
    log: (line) => console.log(new Date().toISOString(), line)
  };
}
