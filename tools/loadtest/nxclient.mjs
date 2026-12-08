// Cliente mínimo do protocolo Nexoria (Node 22, WebSocket nativo). Usado nos testes e no teste de carga.
export const PV = 1;

export function connect(url) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(url);
    const c = { ws, inbox: [], waiters: [], closed: null, bytesIn: 0, msgs: 0 };
    ws.onmessage = ev => {
      c.bytesIn += ev.data.length; c.msgs++;
      if (c.fast) { if (ev.data.startsWith('{"t":"s"')) c.snaps = (c.snaps || 0) + 1; return; }   // teste de carga: não gasta CPU decodificando
      const m = JSON.parse(ev.data);
      const i = c.waiters.findIndex(w => w.pred(m));
      if (i >= 0) { const [w] = c.waiters.splice(i, 1); clearTimeout(w.timer); w.resolve(m); return; }
      c.inbox.push(m); if (c.inbox.length > 200) c.inbox.shift();
      if (c.onmsg) c.onmsg(m);
    };
    ws.onclose = ev => { c.closed = ev.code; for (const w of c.waiters) { clearTimeout(w.timer); w.reject(new Error('fechou ' + ev.code)); } c.waiters = []; };
    ws.onerror = () => {};
    ws.onopen = () => resolve(c);
    setTimeout(() => reject(new Error('timeout ao conectar')), 10000);
  });
}

export function send(c, m) { if (c.ws.readyState === 1) c.ws.send(JSON.stringify(m)); }

export function waitFor(c, pred, ms = 10000) {
  const i = c.inbox.findIndex(pred);
  if (i >= 0) return Promise.resolve(c.inbox.splice(i, 1)[0]);
  return new Promise((resolve, reject) => {
    const w = { pred, resolve, reject, timer: setTimeout(() => { c.waiters.splice(c.waiters.indexOf(w), 1); reject(new Error('timeout esperando mensagem')); }, ms) };
    c.waiters.push(w);
  });
}

export async function auth(c, kind, name, pass) {
  send(c, kind === 'resume' ? { t: 'resume', token: name, pv: PV } : { t: kind, name, pass, pv: PV });
  return waitFor(c, m => m.t === 'auth', 30000);
}

export const sleep = ms => new Promise(r => setTimeout(r, ms));

// Anda até o inimigo comum mais próximo e luta até ganhar uma recompensa (usado nos testes).
export async function huntOnce(c, timeoutMs = 60000, skipKinds = [], filter = null) {
  let got = null, seq = 100000, lastAtk = 0;
  const prev = c.onmsg; c.onmsg = m => { if (m.t === 'rew') got = m; if (prev) prev(m); };
  const t0 = Date.now();
  while (!got && Date.now() - t0 < timeoutMs) {
    const s = c.inbox.filter(m => m.t === 's').pop() || c.lastS; if (s) c.lastS = s;
    c.inbox = c.inbox.filter(m => m.t !== 's');
    if (!s) { await sleep(50); continue; }
    const [x, z] = s.y;
    let best = null, bd = 1e9;
    for (const e of s.e) { if (skipKinds.includes(e[1]) || (filter && !filter(e))) continue; const d = Math.hypot(e[2] - x, e[3] - z); if (d < bd) { bd = d; best = e; } }
    if (!best) { send(c, { t: 'in', s: ++seq, x: 0.3, z: 1, r: 1, b: 0, d: 0 }); await sleep(50); continue; }
    const dx = best[2] - x, dz = best[3] - z;
    if (bd > 1.6) send(c, { t: 'in', s: ++seq, x: dx / bd, z: dz / bd, r: bd > 8 ? 1 : 0, b: 0, d: 0 });
    else {
      send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
      // ritmo humano: golpe a cada 350 ms (mais rápido vira rejeição e o anti-macro do servidor desconecta com razão)
      if (Date.now() - lastAtk >= 350) { send(c, { t: 'atk', y: Math.atan2(dx, dz) }); lastAtk = Date.now(); }
    }
    await sleep(50);
  }
  send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
  c.onmsg = prev;
  return got;
}
