// Run after each build of the game for the web: node Website/tools/compress-builds.js
// Puts a Brotli copy beside every .gz file. It is smaller, and the server prefers it for browsers that can read it.
import fs from 'node:fs';
import path from 'node:path';
import { promisify } from 'node:util';
import zlib from 'node:zlib';

const builds = path.resolve(import.meta.dirname, '../../Builds/Web');
const pack = promisify(zlib.brotliCompress), { constants } = zlib;

await Promise.all(['desktop', 'phone'].flatMap((kind) => {
  const folder = path.join(builds, kind, 'Build');
  return (fs.existsSync(folder) ? fs.readdirSync(folder) : []).filter((name) => name.endsWith('.gz')).map(async (name) => {
    const data = zlib.gunzipSync(fs.readFileSync(path.join(folder, name)));
    const small = await pack(data, { params: { [constants.BROTLI_PARAM_QUALITY]: 11, [constants.BROTLI_PARAM_LGWIN]: 24, [constants.BROTLI_PARAM_SIZE_HINT]: data.length } });
    const before = fs.statSync(path.join(folder, name)).size;
    fs.writeFileSync(path.join(folder, name.replace(/\.gz$/, '.br')), small);
    console.log(`${kind}/${name}: ${(before / 1048576).toFixed(1)} MB, as Brotli ${(small.length / 1048576).toFixed(1)} MB`);
  });
}));
