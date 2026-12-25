const test = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const { loadPreset, usableServerMods } = require('../electron/preset.cjs');
const version = require('../package.json').version;
test('release has a unique Phoenix manifest with external providers', () => {
  const rows = loadPreset(path.join(__dirname, '../preset/phoenix_preset.html'));
  const ids = new Set(rows.map(m => m.workshopId));
  assert.equal(ids.size, rows.length);
  assert.equal(ids.size, 41);
  for (const id of ['3821631465','2806487814','2735613231','3856652292','3859059430','3860813108','2061309401']) assert.ok(ids.has(id));
  assert.equal(ids.has('730310357'), false);
});
test('Farabad uses only current, recent and complete responses', () => {
  const cached = { complete:true, at:950, mods:[{workshopId:'3821631465'}], release:version };
  const usable = changes => usableServerMods('farabad', {...cached,...changes}, version, 100, 1000);
  assert.ok(usable({}));
  for (const bad of [{release:'1.4.7'}, {release:undefined}, {mods:[]}, {at:900}, {at:1100}, {complete:false}]) assert.equal(usable(bad), false);
  assert.ok(usableServerMods('kamino', {...cached, release:undefined}, version, 100, 1000));
});

test('Farabad rejects a fresh response that silently dropped Workshop entries', () => {
  const mods = loadPreset(path.join(__dirname, '../preset/phoenix_preset.html'));
  const check = rows => usableServerMods('farabad', { complete:true, at:950, mods:rows, release:version }, version, 100, 1000, mods);
  assert.ok(check([...mods].reverse()));
  assert.equal(check(mods.slice(0, 35)), false);
  assert.equal(check([...mods.slice(0, -1),mods[0]]), false);
  assert.equal(check([...mods.slice(0, -1),{workshopId:'730310357'}]), false);
});
