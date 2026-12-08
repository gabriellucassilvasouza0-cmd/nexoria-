// Teste de carga: N robôs jogando ao mesmo tempo (entram, andam, correm, atacam, usam o chat de vez em quando).
// Uso: node tools/loadtest/load.mjs 50,100,200 30   (etapas de jogadores, segundos por etapa)
import { connect, auth, send, waitFor, sleep } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
import { writeFileSync } from 'node:fs';
import os from 'node:os';

const stages = (process.argv[2] || '50,100,200').split(',').map(Number);
const secs = +(process.argv[3] || 30);
const PORT = 8792, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT, extra: ['--max-registrations-per-ip-hour', '100000'] });
await srv.ready;

const bots = [];
async function addBot(i) {
  const c = await connect(URL);
  const r = await auth(c, 'register', 'Robo_' + i, 'senha-robo-' + i);
  if (!r.ok) throw new Error('cadastro ' + i + ': ' + r.code);
  await waitFor(c, m => m.t === 'welcome', 30000);
  c.inbox = [];
  const b = { c, seq: 0, dirX: 0, dirZ: 0, t: 0, snaps: 0, lastSnap: null, latest: null };
  c.fast = true;
  bots.push(b);
}

let ticking = true;
async function drive() {
  while (ticking) {
    const t0 = Date.now();
    for (const b of bots) {
      b.t -= 0.05;
      if (b.t <= 0) { const a = Math.random() * Math.PI * 2; b.dirX = Math.sin(a); b.dirZ = Math.cos(a); b.t = 1 + Math.random() * 3; b.run = Math.random() < 0.4; }
      send(b.c, { t: 'in', s: ++b.seq, x: +b.dirX.toFixed(3), z: +b.dirZ.toFixed(3), r: b.run ? 1 : 0, b: 0, d: Math.random() < 0.01 ? 1 : 0 });
      if (Math.random() < 0.05) send(b.c, { t: 'atk', y: Math.atan2(b.dirX, b.dirZ) });
      if (Math.random() < 0.0005) send(b.c, { t: 'chat', m: 'oi' });
    }
    await sleep(Math.max(0, 50 - (Date.now() - t0)));
  }
}

const results = [];
const driver = drive();
let made = 0;
for (const n of stages) {
  const t0 = Date.now();
  while (made < n) { await Promise.all(Array.from({ length: Math.min(8, n - made) }, (_, k) => addBot(made + k))); made += Math.min(8, n - made); }
  const joinS = (Date.now() - t0) / 1000;
  await sleep(6000);   // estabiliza (descarta métricas da entrada)
  const from = Date.now();
  for (const b of bots) { b.c.snaps = 0; b.bytes0 = b.c.bytesIn; }
  await sleep(secs * 1000);
  const span = (Date.now() - from) / 1000;
  const ms = srv.metrics.filter(m => m.at >= from + 1000 && m.players >= n);
  const avg = k => ms.reduce((a, m) => a + m[k], 0) / Math.max(1, ms.length);
  const max = k => Math.max(...ms.map(m => m[k]));
  const snapHz = bots.reduce((a, b) => a + (b.c.snaps || 0), 0) / bots.length / span;
  const kbPerBot = bots.reduce((a, b) => a + (b.c.bytesIn - b.bytes0), 0) / bots.length / span / 1024;
  const r = {
    jogadores: n, entradaSegundos: +joinS.toFixed(1), amostras: ms.length,
    tickMedioMs: +avg('tickAvgMs').toFixed(2), tickP95Ms: +avg('tickP95Ms').toFixed(2), tickPiorMs: +max('tickMaxMs').toFixed(2),
    cpuUmNucleoPct: +avg('cpuPctOneCore').toFixed(1), saidaKBs: +avg('kbOutPerSec').toFixed(0), entradaKBs: +avg('kbInPerSec').toFixed(0),
    memMB: +max('memMB').toFixed(0), snapshotsPorSegundoPorJogador: +snapHz.toFixed(2), kbsPorJogador: +kbPerBot.toFixed(1),
    desconectados: bots.filter(b => b.c.closed).length,
    fasesMs: ms.length && ms[0].phaseMs ? Object.fromEntries(Object.keys(ms[0].phaseMs).map(k => [k, +(ms.reduce((a, m) => a + m.phaseMs[k], 0) / ms.length).toFixed(2)])) : null,
  };
  results.push(r);
  console.log(JSON.stringify(r));
}
ticking = false; await driver;
for (const b of bots) b.c.ws.close();
await sleep(500);
await srv.stop();
const env = { cpu: os.cpus()[0].model + ' ×' + os.cpus().length, so: os.type() + ' ' + os.release(), runtime: 'Mono (Linux), robôs no mesmo computador', segundosPorEtapa: secs, data: new Date().toISOString() };
writeFileSync('build/loadtest-result.json', JSON.stringify({ env, results }, null, 2));
console.log('Resultado: build/loadtest-result.json');
process.exit(0);
