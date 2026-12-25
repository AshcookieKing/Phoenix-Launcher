const fs = require('fs');
const path = require('path');

function parsePresetHtml(html) {
  const mods = [];
  const rowRe =
    /<tr[^>]*data-type="ModContainer"[^>]*>[\s\S]*?<td[^>]*data-type="DisplayName"[^>]*>([^<]*)<\/td>[\s\S]*?filedetails\/\?id=(\d+)/gi;
  let m;
  while ((m = rowRe.exec(html)) !== null) {
    mods.push({
      name: m[1].trim(),
      workshopId: m[2],
      steamUrl: `https://steamcommunity.com/sharedfiles/filedetails/?id=${m[2]}`,
    });
  }
  return mods;
}

function loadPreset(presetPath) {
  const html = fs.readFileSync(presetPath, 'utf8');
  return parsePresetHtml(html);
}

function resolvePresetPath(appPaths) {
  const candidates = [
    path.join(appPaths.cwd, 'preset', 'phoenix_preset.html'),
    path.join(appPaths.resources, 'preset', 'phoenix_preset.html'),
    path.join(appPaths.dirname, '..', 'preset', 'phoenix_preset.html'),
  ];
  for (const p of candidates) {
    if (fs.existsSync(p)) return p;
  }
  return candidates[0];
}

// A truncated A2S_RULES response must not bring back Farabad's old loadout.
function usableServerMods(id, value, release, ttl, now = Date.now(), expected = []) {
  if (!value?.complete || !Array.isArray(value.mods) || !value.mods.length) return false;
  if (id !== 'farabad') return true;
  if (expected.length) {
    const ids = new Set(value.mods.map(m => m?.workshopId));
    if (ids.size !== value.mods.length || expected.some(m => !ids.has(m.workshopId))) return false;
    // Farabad's old server list included standalone copies of two now-bundled PBOs.
    if (ids.has('3821631465') && (ids.has('2806487814') || ids.has('3856652292'))) return false;
  }
  return value.release === release && Number.isFinite(value.at) && value.at <= now && now - value.at < ttl;
}

module.exports = { parsePresetHtml, loadPreset, resolvePresetPath, usableServerMods };
