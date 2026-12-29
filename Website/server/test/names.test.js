import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { isolate } from '../../public/js/coop.js';

test('a player name keeps its own order inside an Arabic sentence', async () => {
  assert.equal(isolate('zz_'), '\u2068zz_\u2069');
  // Without the marks a name such as "zz_" or "12_ab" is shown reordered in a right-to-left line.
  const page = await readFile(new URL('../../public/js/play.js', import.meta.url), 'utf8');
  assert.deepEqual(page.match(/\$\{(name|friendName|coop\.friend)\}/g), null, 'every name in a sentence goes through isolate');
});
