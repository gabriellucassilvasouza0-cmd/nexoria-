// Nexoria — modo online (só quando a página vem do servidor Nexoria: window.NX_SERVER).
// O servidor decide posição, dano, XP, ouro e itens. Aqui: login, envio de intenções e desenho do que chega.
export function createNet(ctx) {
  const { THREE, scene, T, st, P, units } = ctx;
  const $ = id => document.getElementById(id);
  const TOKEN = 'nx.token', PV = 1;
  const S = {
    ws: null, id: 0, name: '', seq: 0, sendT: 0, pingT: 0, ping: 0, hist: new Map(), kinds: [],
    infos: new Map(), others: new Map(), enemies: new Map(), ready: false, dodge: false, pendingRew: [],
    online: 1, typing: false, chat: [], party: null, invite: null, market: [], guild: null, guildInvite: null, rank: null, adm: false,
  };
  let waitAuth = null, welcomed = null;
  const OUT = ['Damaged', 'Killed', 'Evaded', 'Parried', 'Blocked', 'GuardBroken', 'FuryTriggered', 'AlreadyDead'];

  // ---------------- conexão ----------------
  function connect() {
    return new Promise((res, rej) => {
      const ws = new WebSocket((location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws');
      let opened = false;
      ws.onopen = () => { opened = true; S.ws = ws; res(ws); };
      ws.onerror = () => { if (!opened) rej(new Error(T('net.err.unreachable'))); };
      ws.onmessage = ev => { try { onMessage(JSON.parse(ev.data)); } catch (e) { console.error(e); } };
      ws.onclose = ev => onClose(ev.code);
    });
  }
  const send = m => { if (S.ws && S.ws.readyState === 1) S.ws.send(JSON.stringify(m)); };

  async function authenticate(msg) {
    if (!S.ws || S.ws.readyState !== 1) await connect();
    const r = await new Promise(res => { waitAuth = res; send(Object.assign({ pv: PV }, msg)); });
    if (!r.ok) throw new Error(T('net.err.' + r.code));
    if (r.token) try { localStorage.setItem(TOKEN, r.token); } catch (e) { /* sem armazenamento: pede senha da próxima vez */ }
    S.name = r.name;
    return new Promise(res => { welcomed = res; });
  }

  // Progresso offline desta conta? Manda para o servidor validar (ganhos limitados, gastos aceitos).
  function trySync() {
    let off = null, save = null, played = 0;
    try { off = JSON.parse(localStorage.getItem('nx.off') || 'null'); save = JSON.parse(localStorage.getItem('nx.offsave') || 'null'); played = +localStorage.getItem('nx.offplayed') || 0; } catch (e) { return; }
    if (!off || !save || off.name.toLowerCase() !== S.name.toLowerCase() || played <= 0) return;
    send({ t: 'off_sync', issued: off.issued, s: off.s, sig: off.sig, off: save, played });
  }

  // ---------------- tela de login ----------------
  function start() {
    return new Promise(resolve => {
      const box = $('login'); box.classList.add('open');
      let mode = 'login';
      const setMode = m => {
        mode = m;
        $('lgTabLogin').classList.toggle('on', m === 'login'); $('lgTabNew').classList.toggle('on', m === 'register');
        $('lgGo').textContent = T(m === 'login' ? 'net.login' : 'net.create');
        $('lgPass').autocomplete = m === 'login' ? 'current-password' : 'new-password';
        $('lgHint').textContent = m === 'register' ? T('net.rules') : '';
        $('lgErr').textContent = '';
      };
      $('lgTabLogin').onclick = () => setMode('login');
      $('lgTabNew').onclick = () => setMode('register');
      let hasOff = false; try { hasOff = !!localStorage.getItem('nx.off'); } catch (e) { /* ignora */ }
      $('lgOffline').style.display = hasOff ? 'block' : 'none';
      $('lgOffline').onclick = () => { try { sessionStorage.setItem('nx.mode', 'offline'); } catch (e) { /* ignora */ } location.reload(); };
      setMode('login');
      const busy = (b, text) => { $('lgGo').disabled = b; $('lgErr').className = b ? 'mute' : 'err'; $('lgErr').textContent = text || ''; };
      const done = w => { box.classList.remove('open'); resolve(w); };
      const fail = e => busy(false, e.message);
      $('lgForm').onsubmit = ev => {
        ev.preventDefault();
        busy(true, T('net.connecting'));
        authenticate({ t: mode, name: $('lgName').value.trim(), pass: $('lgPass').value }).then(done, fail);
      };
      let token = null;
      try { token = localStorage.getItem(TOKEN); } catch (e) { /* ignora */ }
      if (token) {
        busy(true, T('net.resuming'));
        authenticate({ t: 'resume', token }).then(done, e => {
          try { localStorage.removeItem(TOKEN); } catch (x) { /* ignora */ }
          fail(e);
        });
      }
    });
  }

  function logout() {
    let token = null;
    try { token = localStorage.getItem(TOKEN); localStorage.removeItem(TOKEN); } catch (e) { /* ignora */ }
    send({ t: 'logout', token });
    setTimeout(() => location.reload(), 300);
  }

  function onClose(code) {
    S.ws = null;
    if (waitAuth) { const w = waitAuth; waitAuth = null; w({ ok: false, code: 'Closed' }); }
    if (!S.ready) return;
    S.ready = false; document.body.classList.remove('is-ready');
    const box = $('lost');
    $('lostMsg').textContent = T(S.kicked ? 'net.kicked' : 'net.lost', code);
    box.classList.add('open');
    $('lostGo').onclick = () => location.reload();
  }

  // ---------------- mensagens ----------------
  function onMessage(m) {
    switch (m.t) {
      case 'auth': if (waitAuth) { const w = waitAuth; waitAuth = null; w(m); } break;
      case 'welcome': {
        S.id = m.id; S.kinds = m.kinds; S.ready = true; S.adm = !!m.adm; document.body.classList.add('is-ready');
        trySync();
        st.loadSave(m.save);
        P.pos.set(m.x, 0, m.z);
        ctx.afterState(true);
        if (welcomed) { const w = welcomed; welcomed = null; w({ created: m.created }); }
        break;
      }
      case 'me':
        st.loadSave(m.save); ctx.afterState(false);
        for (const r of S.pendingRew.splice(0)) ctx.handleReward(r);
        break;
      case 'rew': S.pendingRew.push({ levels: m.lv, rubies: m.rub, received: m.items, lost: new Array(m.lost),
        mission: m.mis ? { id: m.mis[0], gold: m.mis[1], xp: m.mis[2] } : null }); break;
      case 'dng': ctx.onDungeon(m); break;
      case 'mis': {   // missão online: o servidor manda qual está ativa e quantos abates
        const t = st.missions, def = m.id ? ctx.D.missions.find(x => x.id === m.id) : null;
        if (def && t.active !== def) t.runId++;
        t.active = def; t.kills = def ? m.k : 0; t.alive = 0; t.version++;
        ctx.ui.netChanged();
        break;
      }
      case 'actr': ctx.ui.actResult(m.a, m.r); break;
      case 's': snapshot(m); break;
      case 'ev': for (const e of m.l) event(e); break;
      case 'pj': S.infos.set(m.id, m); { const o = S.others.get(m.id); if (o && (o.race !== m.r || o.weapon !== m.w || o.gear !== m.a + '|' + m.c || o.female !== !!m.f)) dropOther(m.id); } break;
      case 'pl': S.infos.delete(m.id); dropOther(m.id); break;
      case 'chat': addChat(m.n, m.m); break;
      case 'kicked': S.kicked = true; break;
      case 'pong': S.ping = Math.round(performance.now() - m.c); break;
      case 'err': ctx.ui.toast(T('net.err.' + m.code)); break;
      // ---- Fase 6 ----
      case 'powr':
        if (m.k === 'fly') { if (m.r === 'Ok') ctx.ui.toast(T(m.on ? 'pow.fly_on' : 'pow.fly_off')); else ctx.ui.toast(m.r === 'NoMana' ? T('toast.no_stamina') : T('pow.fly_locked')); break; }
        if (m.k === 'arm' && m.r === 'Ok') { ctx.ui.toast(T('sup.' + m.id + '.name')); break; }
        if (m.r !== 'Ok') ctx.ui.toast(m.r === 'Cooldown' ? T('pow.cooldown', m.cd) : m.r === 'NoMana' ? T('toast.no_mana') : m.k === 'arm' && m.r === 'Locked' ? T('pow.locked_arm') : T('pow.' + m.r));
        break;
      case 'guild': S.guild = m.none ? null : m; S.guildInvite = m.inv || null; ctx.ui.netChanged(); break;
      case 'ginv': S.guildInvite = m.g; ctx.ui.toast(T('guild.invited', m.g)); ctx.ui.netChanged(); break;
      case 'guildr': ctx.ui.netMsg(T('guild.' + m.r)); break;
      case 'rank': S.rank = m; ctx.ui.netChanged(); break;
      case 'admr': ctx.ui.netMsg(m.cmd + ': ' + m.r); break;
      // ---- Fase 7: offline ----
      case 'off_base':
        try {
          localStorage.setItem('nx.off', JSON.stringify({ name: S.name, issued: m.issued, s: m.s, sig: m.sig }));
          localStorage.setItem('nx.offsave', m.s); localStorage.setItem('nx.offplayed', '0');
          ctx.ui.netMsg(T('off.downloaded'));
        } catch (e) { ctx.ui.netMsg(T('off.no_storage')); }
        break;
      case 'off_r':
        try { localStorage.removeItem('nx.off'); localStorage.removeItem('nx.offsave'); localStorage.removeItem('nx.offplayed'); } catch (e) { /* ignora */ }
        if (m.err) ctx.ui.toast(T('off.err.' + m.err));
        else {
          ctx.ui.toast(T('off.synced', m.xp, m.gold, m.items));
          if (m.xpCut > 0 || m.goldCut > 0 || m.rejected > 0) ctx.ui.toast(T('off.clipped', m.xpCut, m.goldCut, m.rejected));
          if (m.race) ctx.ui.toast(T('off.race_ignored'));
        }
        break;
      // ---- Fase 5: grupo, PvP, mercado, evento ----
      case 'party': S.party = m.none ? null : m; ctx.ui.netChanged(); break;
      case 'pinv': S.invite = m.n; ctx.ui.toast(T('net.party.invited', m.n)); ctx.ui.netChanged(); break;
      case 'partyr': if (m.op === 'accept' || m.op === 'decline') S.invite = null; ctx.ui.netMsg(T('net.party.' + m.r)); break;
      case 'pvp': ctx.ui.toast(m.k === 'win' ? T('net.pvp.win', m.n, m.g) : T('net.pvp.lost', m.n, Math.round(m.s / 60))); break;
      case 'mkt': S.market = m.l; ctx.ui.netChanged(); break;
      case 'mktr': ctx.ui.netMsg(m.r === 'Ok' && m.op === 'list' ? T('net.mkt.listed', m.fee) : T('net.mkt.' + m.r)); break;
      case 'mkt_sold': ctx.ui.toast(T('net.mkt.sold', T('item.' + m.i + '.name'), m.g)); break;
      case 'mkt_paid': ctx.ui.toast(T('net.mkt.paid', m.g)); break;
      case 'evt':
        if (m.k === 'spawn' || m.k === 'alive') ctx.ui.toast(T('net.evt.' + m.k));
        else if (m.k === 'fury') ctx.ui.toast(T('net.evt.fury', m.f));
        else if (m.k === 'down') ctx.ui.toast(T('net.evt.down'));
        break;
    }
  }

  function snapshot(m) {
    const y = m.y, b = P.body;
    b.maxHealth = y[4]; b.health = y[3]; b.maxStamina = y[6]; b.stamina = y[5]; b.maxMana = y[8]; b.mana = y[7];
    const dead = (y[9] & 1) !== 0;
    const form = (y[9] & 4096) !== 0;
    const flying = (y[9] & 16384) !== 0;
    if (flying !== P.flyOnline) { P.flyOnline = flying; ctx.refreshStats(false); }
    if (form !== P.formOnline) { P.formOnline = form; ctx.refreshStats(false); }
    if (dead && !S.wasDead) ctx.ui.toast(T('toast.player_down'));
    S.wasDead = dead;
    // reconciliação: compara a posição prevista na entrada confirmada com a do servidor
    const h = S.hist.get(m.a);
    if (h) {
      const ex = y[0] - h.x, ez = y[1] - h.z, err = Math.hypot(ex, ez);
      const k = err > 4 ? 1 : 0.3;
      P.pos.x += ex * k; P.pos.z += ez * k;
      for (const [s, v] of S.hist) if (s <= m.a) S.hist.delete(s); else { v.x += ex * k; v.z += ez * k; }
    } else if (Math.hypot(y[0] - P.pos.x, y[1] - P.pos.z) > 4) P.pos.set(y[0], 0, y[1]);
    const now = performance.now();
    for (const r of m.p) other(r, now);
    for (const r of m.e) enemy(r, now);
    S.online = 1 + m.p.length;
  }

  // ---------------- outros jogadores ----------------
  function nameTag(text, color) {
    const c = document.createElement('canvas'); c.width = 256; c.height = 48;
    const g = c.getContext('2d');
    g.font = '600 26px Figtree, system-ui, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
    g.lineWidth = 5; g.strokeStyle = 'rgba(0,0,0,.7)'; g.strokeText(text, 128, 24);
    g.fillStyle = color; g.fillText(text, 128, 24);
    const sp = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), depthTest: false, transparent: true }));
    sp.scale.set(2.6, 0.5, 1); sp.position.y = 2.75; sp.renderOrder = 11;
    return sp;
  }
  function other(r, now) {
    const [id, x, z, f, hp, flags] = r;
    const info = S.infos.get(id); if (!info) return;
    let o = S.others.get(id);
    if (!o) {
      const mesh = ctx.playerModel(info.r, !!info.f);
      if (info.w && ctx.R.items[info.w]) mesh.userData.hand.add(ctx.weaponModel(ctx.R.items[info.w].weapon, info.w));
      ctx.GR.applyGear(mesh, info.a, info.c);
      mesh.add(nameTag(info.n + ' · ' + T('ui.level_short', info.l), '#e8f3ee'));
      const bar = ctx.hpBar(2.45); mesh.add(bar);
      mesh.position.set(x, 0, z); scene.add(mesh);
      o = { mesh, bar, race: info.r, female: !!info.f, weapon: info.w, gear: info.a + '|' + info.c, tx: x, tz: z, tf: f, hp, seen: now };
      S.others.set(id, o);
    }
    o.tx = x; o.tz = z; o.tf = f; o.hp = hp; o.flags = flags; o.seen = now;
  }
  function dropOther(id) { const o = S.others.get(id); if (o) { scene.remove(o.mesh); S.others.delete(id); } }

  // ---------------- inimigos ----------------
  function enemy(r, now) {
    const [id, ki, x, z, f, hp, lvl, flags] = r;
    const demonic = (flags & 8) !== 0;
    let u = S.enemies.get(id);
    if (u && u.demonic !== demonic) { removeEnemy(id); u = null; }
    if (!u) {
      u = ctx.makeNetEnemy(S.kinds[ki], lvl, demonic, x, z, flags);
      u.netId = id; S.enemies.set(id, u);
    }
    u.tx = x; u.tz = z; u.tf = f; u.body.health = hp; u.level = lvl; u.flags = flags; u.seen = now;
    if (u.kind === 'giant_orc') { u.type = 'boss'; u.nameKey = 'event.giant_orc'; u.furyUsed = (flags >> 9) & 3; }
    u.alive = true; u.mesh.visible = true;
  }
  function removeEnemy(id) {
    const u = S.enemies.get(id); if (!u) return;
    scene.remove(u.mesh); const i = units.indexOf(u); if (i >= 0) units.splice(i, 1);
    S.enemies.delete(id);
  }

  function event(e) {
    if (e[0] === 'd') {
      const [, kind, id, dmg, oc] = e, out = OUT[oc];
      if (kind === 0) { const u = S.enemies.get(id); if (u && dmg > 0) ctx.ui.damage(u.mesh.position, dmg, false); return; }
      if (id === S.id) {
        if (out === 'Parried') ctx.ui.toast(T('toast.parry'));
        if (out === 'GuardBroken') ctx.ui.toast(T('toast.guard_broken'));
        if (dmg > 0) { P.flash = 0.12; ctx.ui.damage(P.pos, dmg, true, out === 'Blocked'); }
      } else { const o = S.others.get(id); if (o && dmg > 0) ctx.ui.damage(o.mesh.position, dmg, true); }
    } else if (e[0] === 'tr') {
      ctx.tracer(new THREE.Vector3(e[1], 0, e[2]), new THREE.Vector3(e[3], 0, e[4]), e[5] ? '#8ad3ff' : '#f6e3a1');
    } else if (e[0] === 'miss') ctx.ui.toast(T('toast.miss'));
    else if (e[0] === 'fx' && e[1] === 'arm') {   // ["fx","arm",id,x,z,supId,shape,reach,offset,yaw,color]
      ctx.armFx(e[3], e[4], { shape: e[6], reach: e[7], offset: e[8], color: e[10] }, e[9]);
    }
    else if (e[0] === 'fx') { const race = e[2] === S.id ? ctx.st.race : (S.infos.get(e[2]) || {}).r; ctx.fx(e[1], e[3], e[4], e[5] || 2.5, race); }
  }

  // ---------------- chat ----------------
  function addChat(name, text) {
    S.chat.push({ name, text, t: 12 });
    if (S.chat.length > 6) S.chat.shift();
    const log = $('chatLog'); log.textContent = '';
    for (const c of S.chat) {
      const line = document.createElement('div');
      const b = document.createElement('b'); b.textContent = c.name + ': ';
      line.append(b, document.createTextNode(c.text));   // texto puro: nada de HTML vindo de outros jogadores
      log.appendChild(line);
    }
    log.classList.add('show'); S.chatT = 10;
  }
  function openChat() {
    const box = $('chatBox'); if (S.typing) return;
    S.typing = true; box.classList.add('open'); $('chatIn').value = ''; $('chatIn').focus();
  }
  function closeChat(sendIt) {
    const v = $('chatIn').value.trim();
    if (sendIt && v) send({ t: 'chat', m: v.slice(0, 120) });
    S.typing = false; $('chatBox').classList.remove('open'); $('chatIn').blur();
  }
  $('chatIn').addEventListener('keydown', e => {
    e.stopPropagation();
    if (e.key === 'Enter') closeChat(true); else if (e.key === 'Escape') closeChat(false);
  });
  $('chatIn').addEventListener('keyup', e => e.stopPropagation());
  $('tChat').addEventListener('click', () => (S.typing ? closeChat(true) : openChat()));
  $('menuLogout').addEventListener('click', logout);

  // ---------------- a cada quadro ----------------
  function update(dt, dir, run, block) {
    if (!S.ready) return;
    S.sendT -= dt;
    if (S.sendT <= 0) {
      S.sendT = 0.05;
      S.seq++;
      S.hist.set(S.seq, { x: P.pos.x, z: P.pos.z });
      if (S.hist.size > 80) S.hist.delete(S.hist.keys().next().value);
      send({ t: 'in', s: S.seq, x: +dir.x.toFixed(3), z: +dir.z.toFixed(3), r: run ? 1 : 0, b: block ? 1 : 0, d: S.dodge ? 1 : 0 });
      S.dodge = false;
    }
    S.pingT -= dt;
    if (S.pingT <= 0) { S.pingT = 2; send({ t: 'ping', c: performance.now() }); }
    const now = performance.now(), k = Math.min(1, dt * 12);
    for (const [id, o] of S.others) {
      if (now - o.seen > 1000) { dropOther(id); continue; }
      o.mesh.position.x += (o.tx - o.mesh.position.x) * k; o.mesh.position.z += (o.tz - o.mesh.position.z) * k;
      let d = o.tf - o.mesh.rotation.y; d = Math.atan2(Math.sin(d), Math.cos(d)); o.mesh.rotation.y += d * k;
      o.mesh.visible = !(o.flags & 1); o.mesh.scale.setScalar(o.flags & 4096 ? 1.15 : 1);
      o.alt = (o.alt || 0) + (((o.flags & 16384) ? 4 : 0) - (o.alt || 0)) * Math.min(1, dt * 3); o.mesh.position.y = o.alt;   // outro jogador voando
      const w = o.mesh.userData.hand && o.mesh.userData.hand.children[0];
      if (w) w.rotation.x = o.flags & 64 ? -1.2 : 0;
      const swingNow = !!(o.flags & 64);
      if (swingNow && !o.wasSwing && !o.weapon) ctx.strike(o.mesh, (S.infos.get(id) || {}).s || 'boxe');   // sem arma: golpe do estilo dele
      o.wasSwing = swingNow;
      o.mesh.userData.swing = o.flags & 64 ? 0.15 : 0; o.mesh.userData.blocking = !!(o.flags & 2);
      o.bar.visible = o.hp < 100;
      if (o.bar.visible) { o.bar.quaternion.copy(ctx.camera.quaternion).premultiply(o.mesh.quaternion.clone().invert()); const fg = o.bar.userData.fg; fg.scale.x = Math.max(0.001, o.hp / 100); fg.position.x = -0.58 * (1 - fg.scale.x); }
    }
    for (const [id, u] of S.enemies) {
      if (now - u.seen > 600) { removeEnemy(id); continue; }
      u.mesh.position.x += (u.tx - u.mesh.position.x) * k; u.mesh.position.z += (u.tz - u.mesh.position.z) * k;
      let d = u.tf - u.mesh.rotation.y; d = Math.atan2(Math.sin(d), Math.cos(d)); u.mesh.rotation.y += d * k;
      ctx.netEnemyLook(u);
    }
    if (S.chatT > 0) { S.chatT -= dt; if (S.chatT <= 0) $('chatLog').classList.remove('show'); }
    const status = T('net.status', S.online, S.ping);
    if ($('netStatus').textContent !== status) $('netStatus').textContent = status;
  }

  return {
    start, update, logout, openChat,
    act: (a, p = {}) => send(Object.assign({ t: 'act', a }, p)),
    party: (op, p = {}) => send(Object.assign({ t: 'party', op }, p)),
    offGet: () => send({ t: 'off_get' }),
    power: (k, y) => send(y === undefined ? { t: 'pow', k } : { t: 'pow', k, y }),
    guild: (op, p = {}) => send(Object.assign({ t: 'guild', op }, p)),
    rank: c => send({ t: 'rank', c }),
    admin: (cmd, p = {}) => send(Object.assign({ t: 'adm', cmd }, p)),
    market: (op, p = {}) => send(Object.assign({ t: 'mkt', op }, p)),
    dungeon: (op, id) => send({ t: 'dng', op, id }),
    mission: (op, id) => send({ t: 'mis', op, id }),
    attack: yaw => send({ t: 'atk', y: +yaw.toFixed(4) }),
    dodge: () => { S.dodge = true; },
    typing: () => S.typing,
    get ready() { return S.ready; },
    get name() { return S.name; },
    state: S,
  };
}
