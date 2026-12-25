// תרגום מקומי: מקבל שורות JSON בקלט ומחזיר שורות JSON בפלט
const fs = require('fs'), rl = require('readline');
const { Translator } = require('./fxtranslate_wasm.js');
const cache = new Map();
function engine(l) {
  let e = cache.get(l.model);
  if (!e) {
    if (cache.size > 3) { const k = cache.keys().next().value; cache.get(k).free(); cache.delete(k); }
    const r = p => new Uint8Array(fs.readFileSync(p)), s = r(l.src);
    e = new Translator(r(l.model), s, l.trg === l.src ? s : r(l.trg)); cache.set(l.model, e);
  }
  return e;
}
const seen = new Map();
rl.createInterface({ input: process.stdin }).on('line', line => {
  let q; try { q = JSON.parse(line); } catch { return; }
  let a;
  try {
    const tag = q.legs.map(l => l.model).join('|');
    a = { id: q.id, out: q.texts.map(t => {
      const k = tag + '\n' + t; if (seen.has(k)) return seen.get(k);
      let v = t; for (const l of q.legs) v = engine(l).translate_long(v);
      if (seen.size > 5000) seen.clear(); seen.set(k, v); return v;
    }) };
  } catch (e) { a = { id: q.id, error: String(e && e.message || e) }; }
  process.stdout.write(JSON.stringify(a) + '\n');
}).on('close', () => process.exit(0));
