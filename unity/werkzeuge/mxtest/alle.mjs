// Der ganze mxtest auf mehrere Prozesse verteilt: node unity/werkzeuge/mxtest/alle.mjs [Teile, sonst 4] [--vergleich]
// Baut einmal, zeigt jeden Fehler und meldet nur dann „ALLES GRÜN“, wenn jeder Teil grün ist und jedes Stück genau einmal lief.
// --vergleich lässt danach alles am Stück laufen: Es müssen gleich viele Prüfungen sein
import { spawn } from 'node:child_process';
import { dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const hier = dirname(fileURLToPath(import.meta.url)), teile = Number(process.argv.slice(2).find(a => /^[1-9]\d?$/.test(a)) ?? 4), start = Date.now();
const laufe = args => new Promise(fertig => {
  let text = '';
  const p = spawn('dotnet', args, { cwd: hier, stdio: ['ignore', 'pipe', 'pipe'] });
  p.stdout.setEncoding('utf8').on('data', d => { text += d; });
  p.stderr.setEncoding('utf8').on('data', d => { text += d; });
  p.on('error', e => fertig({ code: 1, text: `${text}\n${e.message}` }));
  p.on('close', code => fertig({ code: code ?? 1, text }));
});
const test = (...a) => laufe(['run', '--no-build', '-c', 'Release', '--', ...a]);
const zahl = t => Number(t.match(/^(\d+) Prüfungen in /m)?.[1] ?? 0);
const stuecke = t => [...t.matchAll(/^ +\[(.+): [\d.,]+ s\]$/gm)].map(m => m[1]);

const bau = await laufe(['build', '-c', 'Release', '-v', 'q', '--nologo']);
if (bau.code) { console.log(bau.text.trim()); console.log('FEHLER: baut nicht'); process.exit(1); }

const soll = (await test('liste')).text.split('\n').map(z => z.trim()).filter(Boolean);
const lauf = await Promise.all(Array.from({ length: teile }, async (_, i) => { const t0 = Date.now(), r = await test('teil', `${i + 1}/${teile}`); return { ...r, sek: (Date.now() - t0) / 1000 }; }));
let fehler = 0, summe = 0;
const klage = t => { fehler++; console.log(`FEHLER  ${t}`); };
lauf.forEach((r, i) => {
  const rot = r.text.split('\n').filter(z => z.startsWith('FEHLER'));
  rot.forEach(z => klage(z.slice(6).trim()));
  // grün ist ein Teil nur mit Schlusszeile und Rückgabe 0: Ein Absturz zählt nie als grün
  const gruen = r.code === 0 && /^ALLES GRÜN$/m.test(r.text);
  if (!gruen && !rot.length) klage(`Teil ${i + 1} brach ab (Rückgabe ${r.code}):\n${r.text.trim().split('\n').slice(-12).join('\n')}`);
  summe += zahl(r.text);
  console.log(`Teil ${i + 1}/${teile}: ${zahl(r.text)} Prüfungen, ${r.sek.toFixed(0)} s, ${gruen ? 'grün' : 'ROT'}`);
});
const da = lauf.flatMap(r => stuecke(r.text));
for (const s of new Set([...soll, ...da])) { const n = da.filter(d => d === s).length; if (n !== 1 || !soll.includes(s)) klage(`Stück „${s}“ lief ${n}-mal`); }
if (!soll.length) klage('Die Liste der Stücke ist leer');
if (process.argv.includes('--vergleich')) {
  const g = await test();
  if (zahl(g.text) !== summe) klage(`Am Stück sind es ${zahl(g.text)} Prüfungen, verteilt ${summe}`);
  if (g.code) klage('Am Stück ist er nicht grün');
  console.log(`Am Stück: ${zahl(g.text)} Prüfungen`);
}
console.log(`${summe} Prüfungen in ${da.length} Stücken, ${((Date.now() - start) / 1000).toFixed(0)} s`);
console.log(fehler ? `${fehler} FEHLER` : 'ALLES GRÜN');
process.exit(fehler ? 1 : 0);
