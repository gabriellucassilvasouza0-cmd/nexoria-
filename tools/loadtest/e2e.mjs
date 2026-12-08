// Teste ponta a ponta do servidor: dois aparelhos na mesma conta, autoridade do servidor, combate e persistência.
import { connect, auth, send, waitFor, sleep, PV } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';

let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const PORT = 8791, URL = `ws://127.0.0.1:${PORT}/ws`, HTTP = `http://127.0.0.1:${PORT}`;
const lastSnap = c => c.inbox.filter(m => m.t === 's').pop();

let srv = startServer({ port: PORT });
await srv.ready;
try {
  // ---------- HTTP ----------
  const idx = await (await fetch(HTTP + '/')).text();
  check(idx.includes('window.NX_SERVER=1') && !idx.includes('<!--NX_SERVER-->'), 'index.html servido com a marca do servidor');
  for (const p of ['/../accounts.json', '/%2e%2e/accounts.json', '/js/..%2f..%2fdados', '/C:/Windows/win.ini']) {
    const r = await fetch(HTTP + p);
    check(r.status === 400 || r.status === 404, 'caminho bloqueado: ' + p + ' → ' + r.status);
  }
  check((await fetch(HTTP + '/', { method: 'POST' })).status === 405, 'POST recusado');

  // ---------- protocolo ----------
  const raw = await connect(URL);
  send(raw, { t: 'in', x: 1, z: 0 });
  check((await waitFor(raw, m => m.t === 'auth')).code === 'NotLoggedIn', 'jogo antes do login é recusado');
  send(raw, { t: 'login', name: 'x', pass: 'y', pv: 999 });
  check((await waitFor(raw, m => m.t === 'auth')).code === 'OldClient', 'cliente de versão antiga avisado');
  raw.ws.send('{isso não é json');
  await sleep(300);
  check(raw.closed === 1007, 'JSON inválido derruba a conexão (1007)');
  const big = await connect(URL);
  big.ws.send(JSON.stringify({ t: 'chat', m: 'x'.repeat(20000) }));
  await sleep(300);
  check(big.closed === 1009, 'mensagem acima de 16 KB derruba a conexão (1009)');

  // ---------- PC cria a conta ----------
  const pc = await connect(URL);
  const reg = await auth(pc, 'register', 'Mestre_PC', 'senha-do-mestre');
  check(reg.ok && reg.token, 'cadastro pelo PC');
  const w = await waitFor(pc, m => m.t === 'welcome');
  check(w.created && w.save.level === 1 && ['Human', 'Elf', 'Orc', 'BeastHumanoid', 'Vampire', 'Angel', 'Demon', 'Dragon'].includes(w.save.race), 'personagem nasce com raça sorteada pelo servidor: ' + w.save.race);
  await waitFor(pc, m => m.t === 's'); await sleep(250);

  // autoridade: direção gigante não acelera
  const a0 = lastSnap(pc).y;
  for (let i = 1; i <= 20; i++) { send(pc, { t: 'in', s: i, x: 1000, z: 0, r: 0, b: 0, d: 0 }); await sleep(50); }
  send(pc, { t: 'in', s: 21, x: 0, z: 0, r: 0, b: 0, d: 0 });
  await sleep(250);
  const a1 = lastSnap(pc).y;
  const walked = Math.hypot(a1[0] - a0[0], a1[1] - a0[1]);
  check(walked > 4 && walked < 8, `velocidade decidida pelo servidor (${walked.toFixed(2)} m em ~1 s, máx. 6 m/s)`);

  // autoridade: ataque em rajada respeita recarga e stamina
  const st0 = lastSnap(pc).y[5];
  for (let i = 0; i < 30; i++) send(pc, { t: 'atk', y: 0 });
  await sleep(150);
  const spent = st0 - lastSnap(pc).y[5];
  check(spent <= 25, `30 ataques de uma vez gastam no máximo 1–2 golpes de stamina (${spent.toFixed(1)})`);

  // ações de menu pelo servidor
  send(pc, { t: 'act', a: 'add', i: 0, n: 999 });
  check((await waitFor(pc, m => m.t === 'actr')).r === 'ok', 'distribuir pontos');
  await sleep(200);
  let me = pc.inbox.filter(m => m.t === 'me').pop();
  check(me.save.attrs[0] === 5, 'servidor limita aos pontos livres (pediu 999, ficou 5)');
  send(pc, { t: 'act', a: 'reset' });
  check((await waitFor(pc, m => m.t === 'actr')).r === 'rubies', 'resetar sem rubis é recusado');

  // combate real: anda até um inimigo e luta
  let killed = null;
  const t0 = Date.now();
  let seq = 100;
  pc.onmsg = m => { if (m.t === 'rew') killed = m; };
  while (!killed && Date.now() - t0 < 60000) {
    const s = lastSnap(pc); if (!s) { await sleep(50); continue; }
    const [x, z, , hp] = s.y;
    if (s.y[9] & 1) { await sleep(200); continue; }   // morto: espera renascer
    let best = null, bd = 1e9;
    for (const e of s.e) { const d = Math.hypot(e[2] - x, e[3] - z); if (d < bd) { bd = d; best = e; } }
    if (!best) { send(pc, { t: 'in', s: ++seq, x: 0.3, z: 1, r: 1, b: 0, d: 0 }); await sleep(50); continue; }
    const dx = best[2] - x, dz = best[3] - z, yaw = Math.atan2(dx, dz);
    if (bd > 1.6) send(pc, { t: 'in', s: ++seq, x: dx / bd, z: dz / bd, r: bd > 8 ? 1 : 0, b: 0, d: 0 });
    else { send(pc, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 }); send(pc, { t: 'atk', y: yaw }); }
    await sleep(50);
    void hp;
  }
  check(!!killed && killed.xp > 0 && killed.gold > 0, 'abate dá XP e ouro decididos pelo servidor' + (killed ? ` (+${killed.xp} XP, +${killed.gold} ouro)` : ''));
  pc.onmsg = null;
  await sleep(400);
  me = pc.inbox.filter(m => m.t === 'me').pop();
  const goldPc = me.save.gold, xpPc = me.save.xp, lvlPc = me.save.level;

  // ---------- celular entra na MESMA conta ----------
  const phone = await connect(URL);
  const lg = await auth(phone, 'login', 'mestre_pc', 'senha-do-mestre');
  check(lg.ok, 'login no celular com a mesma conta');
  const kicked = await waitFor(pc, m => m.t === 'kicked');
  check(kicked.r === 'other_device', 'PC avisado e desconectado (evita duplicar itens)');
  const w2 = await waitFor(phone, m => m.t === 'welcome');
  check(!w2.created && w2.save.race === w.save.race && w2.save.gold === goldPc && w2.save.xp === xpPc && w2.save.level === lvlPc,
    'celular continua exatamente de onde o PC parou (raça, nível, XP, ouro)');
  check(Math.abs(w2.x - lastSnap(pc).y[0]) < 2, 'posição também continua');

  // token salvo no aparelho
  const pc2 = await connect(URL);
  const rs = await auth(pc2, 'resume', reg.token);
  check(rs.ok && rs.name === 'Mestre_PC', 'PC volta com o token salvo (sem digitar senha)');
  await waitFor(phone, m => m.t === 'kicked');
  await waitFor(pc2, m => m.t === 'welcome');

  // outro jogador vê
  const other = await connect(URL);
  await auth(other, 'register', 'Amigo_1', 'senha-do-amigo');
  await waitFor(other, m => m.t === 'welcome');
  const pj = await waitFor(other, m => m.t === 'pj' && m.n === 'Mestre_PC');
  check(!!pj, 'outro jogador recebe quem está online');
  send(other, { t: 'chat', m: 'olá Mestre' });
  check((await waitFor(pc2, m => m.t === 'chat')).m === 'olá Mestre', 'chat chega para os outros');

  // ---------- servidor reinicia: progresso continua ----------
  await srv.stop();
  srv = startServer({ port: PORT, data: srv.data });
  await srv.ready;
  const back = await connect(URL);
  const rb = await auth(back, 'login', 'Mestre_PC', 'senha-do-mestre');
  const w3 = await waitFor(back, m => m.t === 'welcome');
  check(rb.ok && w3.save.gold === goldPc && w3.save.level === lvlPc && w3.save.attrs[0] === 5, 'depois de reiniciar o servidor, o progresso está salvo');
} catch (e) {
  fails++; console.log('ERRO: ' + e.stack);
} finally {
  await srv.stop();
}
console.log(`\nServidor ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
