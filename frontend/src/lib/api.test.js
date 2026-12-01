import test from 'node:test';
import assert from 'node:assert/strict';

test('api client contract is not yet demo-backed', async () => {
  const source = await import('node:fs/promises').then(fs =>
    fs.readFile(new URL('./api.js', import.meta.url), 'utf8'));

  assert.doesNotMatch(source, /mockApiFetch/);
  assert.doesNotMatch(source, /isDemoMode\s*=/);
  assert.match(source, /localhost:5089/);
  assert.match(source, /Authorization/);
});
