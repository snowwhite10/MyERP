#!/usr/bin/env node
// Renumbers MyERP requirement identifiers so that every level is contiguous (no gaps):
//   SRS modules, sub-functions, REQ_F sequences, interfaces, REQ_IO items and REQ_DS43 numbers.
// The mapping is computed from the current definitions in docs/02-modules/*/ and then applied to every
// tracked text file, to section references (4.1.1.M.S, 4.4.1/4.5.1/4.2.1.M.I), interface keys
// (screenshot names, "Interface M.I", capture keys) and to tracked file names that start with an interface key.
//
// Usage (repo root, portable Node):
//   .tools/node-v24.21.0-win-x64/node.exe tools/scripts/renumber-requirements.mjs            # dry run: writes the plan only
//   .tools/node-v24.21.0-win-x64/node.exe tools/scripts/renumber-requirements.mjs --apply
//   --internal 8.30=DEV-SEED   moves a development-only sub-function out of the requirement set: its REQ_F IDs
//                              become DEV-SEED-<n> and it no longer receives an SRS number.
//   --plan <file>              where to write the mapping (default .tools/renumber-plan.md).
//   --order 1,2,4,5,6,7,8,3    new module order by current number: the first listed becomes module 1, and so on;
//                              modules not listed keep their relative order after the listed ones.
//   --sub-last 5.13,5.20       moves these sub-functions (current numbers) to the end of their module, in the order
//                              listed, so that undeveloped sub-functions can be left out of the documents without a gap.
//   --iface-last 7.69          the same for interfaces (current numbers).
//   --ds-last 150,151          the same for data structures (current REQ_DS43 numbers).
//
// Not touched: MASTER_PROMPT.md (examples), docs/reference/, docs/99-output/ (regenerated),
// DocGen unit-test fixtures (synthetic IDs). In docs/00-management/reference-notes.md only the MyERP columns change.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..', '..');
const args = process.argv.slice(2);
const apply = args.includes('--apply');
const internal = new Map(); // "m.s" -> prefix
let planFile = path.join(root, '.tools', 'renumber-plan.md');
let order = [];
const subLast = []; const ifaceLast = []; const dsLast = [];
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--internal') { const [k, v] = args[++i].split('='); internal.set(k, v); }
  if (args[i] === '--plan') planFile = path.resolve(root, args[++i]);
  if (args[i] === '--order') order = args[++i].split(',').map(Number);
  if (args[i] === '--sub-last') subLast.push(...args[++i].split(','));
  if (args[i] === '--iface-last') ifaceLast.push(...args[++i].split(','));
  if (args[i] === '--ds-last') dsLast.push(...args[++i].split(',').map(Number));
}

const read = f => fs.readFileSync(path.join(root, f), 'utf8');
const tracked = execFileSync('git', ['ls-files', '-z'], { cwd: root, maxBuffer: 1 << 28 }).toString('utf8').split('\0').filter(Boolean);
const moduleDocs = tracked.filter(f => /^docs\/02-modules\/[^/]+\/[^/]+\.md$/.test(f));
const cells = line => line.split('|').slice(1, -1).map(c => c.trim());

// ---------- 1. collect definitions ----------
const subFns = new Map();   // module -> Set(sub)
const fDefs = new Map();    // "m.s" -> Set(seq)
const ifaces = new Map();   // module -> Set(iface)
const dsDefs = new Set();
const add = (map, k, v) => { if (!map.has(k)) map.set(k, new Set()); map.get(k).add(v); };

function tableRows(text, headerTest) {
  const out = []; const lines = text.split(/\r?\n/);
  for (let i = 0; i < lines.length; i++) {
    if (!lines[i].startsWith('|') || !headerTest(cells(lines[i]))) continue;
    for (let j = i + 2; j < lines.length && lines[j].startsWith('|'); j++) out.push(cells(lines[j]));
  }
  return out;
}
for (const f of moduleDocs) {
  const t = read(f);
  for (const r of tableRows(t, h => h[0] === 'Sub-function No.')) { const m = /^(\d+)\.(\d+)$/.exec(r[0]); if (m) add(subFns, +m[1], +m[2]); }
  for (const r of tableRows(t, h => h[0] === 'Interface No.')) { const m = /^(\d+)\.(\d+)$/.exec(r[0]); if (m) add(ifaces, +m[1], +m[2]); }
  for (const m of t.matchAll(/^\|\s*REQ_F411(\d+)\.(\d+)\.(\d+)\s*\|/gm)) { add(subFns, +m[1], +m[2]); add(fDefs, `${m[1]}.${m[2]}`, +m[3]); }
  for (const m of t.matchAll(/^\|\s*REQ_IO_A(\d+)\.(\d+)\.(\d+)\s*\|/gm)) add(ifaces, +m[1], +m[2]);
  for (const m of t.matchAll(/^\|\s*REQ_DS43\.(\d+)\s*\|/gm)) dsDefs.add(+m[1]);
}
const planned = 'docs/05-doc-sources/ui-shots/planned-interfaces.md';
if (tracked.includes(planned)) for (const r of tableRows(read(planned), h => h[0] === 'Interface')) { const m = /^(\d+)\.(\d+)$/.exec(r[0]); if (m) add(ifaces, +m[1], +m[2]); }

// ---------- 2. build maps ----------
const sorted = s => [...s].sort((a, b) => a - b);
// current numbers of one module's entries, with the ones named in `last` moved to the end in the listed order
const arranged = (m, s, last) => {
  const all = sorted(s);
  const tail = last.filter(k => +k.split('.')[0] === m).map(k => +k.split('.')[1]);
  for (const k of tail) if (!all.includes(k)) throw new Error(`${m}.${k} is not defined`);
  return [...all.filter(x => !tail.includes(x)), ...tail];
};
const modules = sorted(new Set([...subFns.keys(), ...ifaces.keys()]));
for (const m of order) if (!modules.includes(m)) throw new Error(`--order names module ${m}, which has no definitions`);
const ordered = [...new Set(order), ...modules.filter(m => !order.includes(m))];
const modMap = new Map(ordered.map((m, i) => [m, i + 1]));
const subMap = new Map();   // "m.s" -> new sub (number) | {internal: prefix}
for (const m of modules) {
  let n = 0;
  for (const s of arranged(m, subFns.get(m) ?? [], subLast)) {
    const key = `${m}.${s}`;
    subMap.set(key, internal.has(key) ? { internal: internal.get(key) } : ++n);
  }
}
const fMap = new Map();     // "m.s.q" -> new full id string (without REQ_ prefix for REQ_F: "F411M.S.Q") or DEV id
for (const [key, seqs] of fDefs) {
  const [m, s] = key.split('.').map(Number); const ns = subMap.get(key);
  sorted(seqs).forEach((q, i) => {
    fMap.set(`${m}.${s}.${q}`, typeof ns === 'object' ? `${ns.internal}-${i + 1}` : `REQ_F411${modMap.get(m)}.${ns}.${i + 1}`);
  });
}
const ifMap = new Map();    // "m.i" -> "M.I"
for (const m of modules) arranged(m, ifaces.get(m) ?? [], ifaceLast).forEach((i, k) => ifMap.set(`${m}.${i}`, `${modMap.get(m)}.${k + 1}`));
for (const d of dsLast) if (!dsDefs.has(d)) throw new Error(`REQ_DS43.${d} is not defined`);
const dsMap = new Map([...sorted(dsDefs).filter(d => !dsLast.includes(d)), ...dsLast].map((d, i) => [d, i + 1]));

// ---------- 3. replacement functions ----------
const unknown = new Map();
const miss = (what) => unknown.set(what, (unknown.get(what) ?? 0) + 1);
const DASH = '(\\s?(?:–|—|～|~| to )\\s?)';
const DASHC = '\\s?(?:–|—|～|~)\\s?';
// shorthand list after an ID: "REQ_F4118.41.1–4、42.1–4", "REQ_IO_A6.17.1–6.19.3, 6.20.1"
const LIST = `((?:(?:、|／|/|,\\s?)\\d+(?:\\.\\d+){1,2}(?:${DASHC}\\d+)?(?![\\d]|\\.\\d))*)`;
const fFull = (m, s, q) => fMap.get(`${m}.${s}.${q}`);
const fSub = (m, s) => { const v = subMap.get(`${m}.${s}`); return typeof v === 'number' ? `${modMap.get(m)}.${v}` : null; };

function fRangeTail(m, parts, t) {
  if (parts.length === 2) {
    if (t.length === 1) return fFull(m, parts[0], t[0])?.split('.').pop();
    if (t.length === 2) { const id = fFull(m, t[0], t[1]); return id && id.replace(/^REQ_F411\d+\./, ''); }
    const id = fFull(t[0], t[1], t[2]); return id && id.replace(/^REQ_F411/, '');
  }
  if (parts.length === 1) {
    if (t.length === 1) return fSub(m, t[0])?.split('.').pop();
    if (t.length === 2) return fSub(t[0], t[1]);
  }
  return null;
}
function replaceF(text) {
  return text.replace(new RegExp(`REQ_F411(\\d+)((?:\\.\\d+){0,2})(?:${DASH}((?:\\d+\\.){0,2}\\d+)(?![\\d.]\\d))?${LIST}`, 'g'), (all, m, rest, dash, tail, list) => {
    const parts = rest ? rest.slice(1).split('.').map(Number) : [];
    m = +m; let head;
    if (parts.length === 2) head = fFull(m, parts[0], parts[1]);
    else if (parts.length === 1) { const v = fSub(m, parts[0]); head = v && `REQ_F411${v}`; }
    else head = modMap.has(m) ? `REQ_F411${modMap.get(m)}` : null;
    if (!head) { miss(`REQ_F411${m}${rest}`); return all; }
    let out = head;
    if (dash) {
      const tv = fRangeTail(m, parts, tail.split('.').map(Number));
      if (tv == null || /^[A-Z]/.test(tv)) { miss(`range ${all}`); out += dash + tail; } else out += dash + tv;
    }
    if (list) {
      out += list.replace(new RegExp(`(、|／|/|,\\s?)(\\d+(?:\\.\\d+){1,2})(?:(${DASHC})(\\d+))?`, 'g'), (el, sep, id, d2, q2) => {
        const p = id.split('.').map(Number); let full;
        if (parts.length === 2 && p.length === 2) full = fFull(m, p[0], p[1]);
        else if (p.length === 3) full = fFull(p[0], p[1], p[2]);
        else if (parts.length === 1 && p.length === 2) { const v = fSub(p[0], p[1]); full = v && `REQ_F411${v}`; }
        if (!full || /^[A-Z]+-/.test(full)) { miss(`list ${all}`); return el; }
        let s = p.length === 3 ? full.replace(/^REQ_F411/, '') : (parts.length === 2 ? full.replace(/^REQ_F411\d+\./, '') : full.replace(/^REQ_F411/, ''));
        if (d2) { const e = parts.length === 2 || p.length === 3 ? fFull(p.length === 3 ? p[0] : m, p.length === 3 ? p[1] : p[0], +q2) : null; s += d2 + (e ? e.split('.').pop() : q2); if (!e) miss(`list ${all}`); }
        return sep + s;
      });
    }
    return out;
  });
}
function replaceIO(text) {
  return text.replace(new RegExp(`REQ_IO_A(\\d+)((?:\\.\\d+){0,2})(?:${DASH}((?:\\d+\\.){0,2}\\d+)(?![\\d.]\\d))?${LIST}`, 'g'), (all, m, rest, dash, tail, list) => {
    const parts = rest ? rest.slice(1).split('.').map(Number) : [];
    m = +m; let head;
    if (parts.length >= 1) { const k = ifMap.get(`${m}.${parts[0]}`); head = k && `REQ_IO_A${k}${parts.length === 2 ? '.' + parts[1] : ''}`; }
    else head = modMap.has(m) ? `REQ_IO_A${modMap.get(m)}` : null;
    if (!head) { miss(`REQ_IO_A${m}${rest}`); return all; }
    let out = head;
    if (dash) {
      const t = tail.split('.').map(Number); let tv = null;
      if (parts.length === 2) {
        if (t.length === 1) tv = String(t[0]);
        else if (t.length === 2) { const k = ifMap.get(`${m}.${t[0]}`); tv = k && `${k.split('.')[1]}.${t[1]}`; }
        else { const k = ifMap.get(`${t[0]}.${t[1]}`); tv = k && `${k}.${t[2]}`; }
      } else if (parts.length === 1) {
        if (t.length === 1) tv = ifMap.get(`${m}.${t[0]}`)?.split('.')[1];
        else if (t.length === 2) tv = ifMap.get(`${t[0]}.${t[1]}`);
      }
      if (tv == null) { miss(`range ${all}`); out += dash + tail; } else out += dash + tv;
    }
    if (list) {
      out += list.replace(new RegExp(`(、|／|/|,\\s?)(\\d+(?:\\.\\d+){1,2})((?:${DASHC})\\d+)?`, 'g'), (el, sep, id, rng) => {
        const p = id.split('.').map(Number); let s = null;
        if (p.length === 3) { const k = ifMap.get(`${p[0]}.${p[1]}`); s = k && `${k}.${p[2]}`; }
        else if (parts.length === 2) { const k = ifMap.get(`${m}.${p[0]}`); s = k && `${k.split('.')[1]}.${p[1]}`; }
        else { s = ifMap.get(`${p[0]}.${p[1]}`) ?? null; }
        if (!s) { miss(`list ${all}`); return el; }
        return sep + s + (rng ?? '');
      });
    }
    return out;
  });
}
function replaceDS(text) {
  return text.replace(new RegExp(`REQ_DS43\\.(\\d+)(?:${DASH}(?:43\\.)?(\\d+)(?![\\d.]\\d))?`, 'g'), (all, d, dash, tail) => {
    const h = dsMap.get(+d); if (!h) { miss(`REQ_DS43.${d}`); return all; }
    if (!dash) return `REQ_DS43.${h}`;
    const t = dsMap.get(+tail); if (!t) { miss(`range ${all}`); return `REQ_DS43.${h}${dash}${tail}`; }
    return `REQ_DS43.${h}${dash}${all.includes(dash + '43.') ? '43.' : ''}${t}`;
  });
}
// A reference may continue as a range or list: "4.4.1.7.20–21", "interfaces 6.8 Create / 6.9 Edit", "介面 2.4、2.5".
// A bare number continues it only after a dash; after a list separator the item must be M.N.
const CHAIN = '((?:\\s?(?:–|—|～|~|至)\\s?`?\\d+(?:\\.\\d+)?(?![\\d]|\\.\\d)|\\s*(?:,|/|／|and|or|&|、|及|和)\\s*`?\\d+\\.\\d+(?![\\d]|\\.\\d)|\\s+(?:Create|Edit|View|Detail)\\b)*)';
function mapChain(chain, m, kind, all) {
  if (!chain) return '';
  return chain.replace(/(`?)(\d+)(?:\.(\d+))?(?![\d]|\.\d)/g, (el, tick, a, b) => {
    let v;
    if (b === undefined) { v = kind === 'sub' ? fSub(m, +a) : ifMap.get(`${m}.${a}`); v = v && v.split('.')[1]; }
    else v = kind === 'sub' ? fSub(+a, +b) : ifMap.get(`${a}.${b}`);
    if (!v) { miss(`chain ${all}`); return el; }
    return tick + v;
  });
}
// SRS / SDS section references
function replaceSections(text) {
  return text.replace(new RegExp(`(?<![\\d.])(4\\.1\\.1|4\\.4\\.1|4\\.5\\.1|4\\.2\\.1)\\.(\\d+)(?:\\.(\\d+))?(?![\\d]|\\.\\d)${CHAIN}`, 'g'), (all, p, m, n, chain) => {
    m = +m;
    if (n === undefined) { if (p === '4.2.1' || !modMap.has(m)) return all; return `${p}.${modMap.get(m)}${chain}`; }
    const kind = p === '4.1.1' ? 'sub' : 'if';
    const v = kind === 'sub' ? fSub(m, +n) : ifMap.get(`${m}.${n}`);
    if (!v) { miss(`section ${all}`); return all; }
    return `${p}.${v}${mapChain(chain, m, kind, all)}`;
  });
}
const ifKey = (m, i, all) => { const v = ifMap.get(`${+m}.${+i}`); if (!v) { miss(`key ${all}`); return null; } return v; };
function replaceKeys(text, file) {
  // screenshot names such as 6.15-normal-dark-en
  text = text.replace(/(?<![\w.])(\d{1,2})\.(\d{1,3})(?=-[a-z][a-zA-Z-]*-(?:light|dark)\b)/g, (all, m, i) => ifKey(m, i, all) ?? all);
  // prose: "Interface 2.4", "interfaces 2.4 and 2.5", "介面 8.65", "介面 2.4–2.6、2.9"
  text = text.replace(new RegExp(`(\\b[Ii]nterfaces?\\s|介面\\s?[：:]?\\s?)(\`?)(\\d{1,2})\\.(\\d{1,3})(?![\\d]|\\.\\d)${CHAIN}`, 'g'), (all, w, tick, m, i, chain) => {
    const v = ifKey(m, i, all); return v ? `${w}${tick}${v}${mapChain(chain, +m, 'if', all)}` : all;
  });
  // capture script keys: capture('8.62', ... and ['1.2', ...
  if (file.endsWith("capture-doc-ui.mjs")) text = text.replace(/((?:capture\(|\[)\s*')(\d{1,2})\.(\d{1,3})'/g, (all, pre, m, i) => { const v = ifKey(m, i, all); return v ? `${pre}${v}'` : all; });
  return text;
}
// first column of sub-function / interface tables, planned-interfaces and the screenshot inventory
function replaceTables(text, file) {
  const lines = text.split('\n'); let mode = null;
  for (let i = 0; i < lines.length; i++) {
    const l = lines[i];
    if (!l.startsWith('|')) { mode = null; continue; }
    const c = cells(l);
    if (c[0] === 'Sub-function No.') { mode = 'sub'; continue; }
    if (c[0] === 'Interface No.' || (c[0] === 'Interface' && /planned-interfaces|ui-shots-inventory/.test(file))) { mode = 'if'; continue; }
    if (!mode || /^-+$/.test(c[0].replace(/[:\s]/g, ''))) continue;
    const m = /^(\d+)\.(\d+)$/.exec(c[0]); if (!m) continue;
    let v;
    if (mode === 'sub') { const s = subMap.get(`${+m[1]}.${+m[2]}`); v = typeof s === 'number' ? `${modMap.get(+m[1])}.${s}` : (s ? `${s.internal}` : null); }
    else v = ifMap.get(`${+m[1]}.${+m[2]}`);
    if (!v) { miss(`table ${file} ${c[0]}`); continue; }
    lines[i] = l.replace(/^(\|\s*)\d+\.\d+(\s*\|)/, `$1${v}$2`);
  }
  return lines.join('\n');
}
const transformBlock = (t, file) => replaceKeys(replaceSections(replaceDS(replaceIO(replaceF(replaceTables(t, file))))), file);
const blueWhaleLines = [];
// Lines that name the reference system may quote its IDs: never rewrite them automatically, list them for review.
// A clause that names the reference system ("BlueWhale 4.1.1.8.17–19", "BlueWhale REQ_DS43.55") quotes its IDs:
// mask it up to the next punctuation, rewrite the rest of the line, and list the line for review.
function transform(t, file) {
  const masks = [];
  const masked = t.replace(/BlueWhale[^；。，）)|\n]*/gi, m => { masks.push(m); return `\u0001${masks.length - 1}\u0002`; });
  const out = transformBlock(masked, file).replace(/\u0001(\d+)\u0002/g, (_, i) => masks[+i]);
  if (masks.length && out !== t) {
    const a = t.split("\n"), b = out.split("\n");
    for (let i = 0; i < a.length; i++) if (/bluewhale/i.test(a[i]) && a[i] !== b[i]) blueWhaleLines.push(`${file}:${i + 1}`);
  }
  return out;
}

// reference-notes: only the MyERP columns (section 5: col 5, section 6: col 4, section 7: col 5)
function transformReferenceNotes(text) {
  const lines = text.split('\n'); let section = 0;
  for (let i = 0; i < lines.length; i++) {
    const h = /^## (\d+)\./.exec(lines[i]); if (h) { section = +h[1]; continue; }
    const col = { 5: 4, 6: 3, 7: 4 }[section];
    if (col === undefined || !lines[i].startsWith('|')) continue;
    const parts = lines[i].split('|');
    if (parts.length < col + 3) continue;
    parts[col + 1] = transform(parts[col + 1], 'reference-notes');
    lines[i] = parts.join('|');
  }
  return lines.join('\n');
}

// ---------- 4. apply ----------
const textExt = /\.(md|cs|ts|mjs|js|cjs|json|ps1|psm1|html|scss|css|sql|txt|yml|yaml|xml|csv)$/i;
const skip = f => f === 'MASTER_PROMPT.md' || f.startsWith('docs/reference/') || f.startsWith('docs/99-output/')
  || f.startsWith('tests/backend.unit/MyERP.DocGen.Tests/') || f.endsWith('package-lock.json') || f === 'tools/scripts/renumber-requirements.mjs';
let changedFiles = 0;
for (const f of tracked) {
  if (!textExt.test(f) || skip(f)) continue;
  const full = path.join(root, f);
  if (!fs.existsSync(full)) continue;
  const before = fs.readFileSync(full, 'utf8');
  const after = f === 'docs/00-management/reference-notes.md' ? transformReferenceNotes(before) : transform(before, f);
  if (after !== before) { changedFiles++; if (apply) fs.writeFileSync(full, after, 'utf8'); }
}
// tracked files whose name starts with an interface key (screenshots, layouts)
const renames = [];
for (const f of tracked) {
  if (skip(f)) continue;
  const m = /^(.*\/)(\d{1,2})\.(\d{1,3})((?:-[^/]*)?\.(?:png|json))$/.exec(f);
  if (!m || !/(ui-shots\/(system|layout)|\/screenshots)\//.test(f)) continue;
  const v = ifMap.get(`${+m[2]}.${+m[3]}`); if (!v) { miss(`file ${f}`); continue; }
  const to = `${m[1]}${v}${m[4]}`; if (to !== f) renames.push([f, to]);
}
if (apply && renames.length) {
  const tmp = renames.map(([from], i) => [from, `${from}.renum${i}`]);
  for (const [from, t] of tmp) fs.renameSync(path.join(root, from), path.join(root, t));
  renames.forEach(([, to], i) => fs.renameSync(path.join(root, tmp[i][1]), path.join(root, to)));
}

// ---------- 5. plan ----------
const plan = ['# Requirement renumbering plan', '', `Applied: ${apply}`, `Changed text files: ${changedFiles}`, `Renamed files: ${renames.length}`, '',
  '## Modules', '', '| Old | New |', '|---|---|', ...[...modMap].map(([o, n]) => `| ${o} | ${n} |`), '',
  '## Sub-functions (changed only)', '', '| Old | New |', '|---|---|',
  ...[...subMap].filter(([o, n]) => typeof n === 'object' || `${modMap.get(+o.split('.')[0])}.${n}` !== o).map(([o, n]) => `| ${o} | ${typeof n === 'object' ? n.internal + ' (internal)' : modMap.get(+o.split('.')[0]) + '.' + n} |`), '',
  '## Interfaces (changed only)', '', '| Old | New |', '|---|---|', ...[...ifMap].filter(([o, n]) => o !== n).map(([o, n]) => `| ${o} | ${n} |`), '',
  '## REQ_DS43 (changed only)', '', '| Old | New |', '|---|---|', ...[...dsMap].filter(([o, n]) => o !== n).map(([o, n]) => `| ${o} | ${n} |`), '',
  '## Lines naming the reference system (left unchanged, review by hand)', '', ...blueWhaleLines.map(l => `- ${l}`), '',
  '## Unresolved references (left unchanged)', '', '| Reference | Count |', '|---|---|', ...[...unknown].sort().map(([k, v]) => `| ${k.replace(/\|/g, '\\|')} | ${v} |`), ''];
fs.mkdirSync(path.dirname(planFile), { recursive: true });
fs.writeFileSync(planFile, plan.join('\n'), 'utf8');
console.log(`modules ${modules.length}, sub-functions ${subMap.size}, REQ_F ${fMap.size}, interfaces ${ifMap.size}, REQ_DS ${dsMap.size}`);
console.log(`${apply ? 'changed' : 'would change'} ${changedFiles} files, ${apply ? 'renamed' : 'would rename'} ${renames.length} files, unresolved ${unknown.size} distinct references`);
console.log(`plan: ${planFile}`);
