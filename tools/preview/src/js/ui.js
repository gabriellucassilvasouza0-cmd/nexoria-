// Nexoria — HUD, menus, mapa e avisos da prévia (HTML por cima do 3D).
export function createUI(G) {
  const { T, R, D, W, st, P } = G;
  const $ = id => document.getElementById(id);
  const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const LOCALE = (G.LANG && G.LANG.code) || 'pt-BR';   // números no formato do idioma escolhido
  const num = n => Math.round(n).toLocaleString(LOCALE);
  const pct = f => (Math.round(f * 1000) / 10).toLocaleString(LOCALE) + '%';
  const rc = r => 'var(--r' + R.RARITIES.indexOf(r) + ')';
  const raceRc = r => ({ Common: 'var(--r0)', Rare: 'var(--r2)', Epic: 'var(--r3)', Legendary: 'var(--r4)' })[r];
  const itemName = id => T('item.' + id + '.name');
  const isTouch = () => document.body.classList.contains('is-touch');

  // ---------- Avisos ----------
  function toast(msg) {
    const box = $('toasts'), d = document.createElement('div');
    d.textContent = msg; box.appendChild(d);
    while (box.children.length > 5) box.firstChild.remove();
    setTimeout(() => d.remove(), 3600);
  }
  let bannerT = 0;
  function banner(k, title, sub) {
    $('bannerK').textContent = k || ''; $('bannerT').textContent = title; $('bannerS').textContent = sub || '';
    $('banner').classList.add('show'); bannerT = 3.2;
  }
  function regionChanged(c) {
    const r = c.region;
    const sub = T('world.recommended', r.minLevel, r.maxLevel) + '  ·  ' + (r.kind === 'Village' ? T('world.safe_zone') : T('world.pvp_zone'));
    banner(c.kingdomChanged ? T('kingdom.' + c.kingdom.id + '.name') : '', T('region.' + r.id + '.name'), sub);
    if (r.kind === 'Secret' && c.firstVisit) toast(T('world.secret_found'));
  }

  // números de dano flutuando
  const dmgEls = [];
  function damage(pos, amount, onPlayer, blocked) {
    const el = document.createElement('div');
    el.className = 'hud'; el.textContent = blocked ? T('hud.blocked', amount) : amount;
    el.style.cssText = `font-weight:800;font-size:${onPlayer ? 15 : 17}px;color:${blocked ? '#8fd6ff' : onPlayer ? '#ff8f86' : '#fff3c4'};transform:translate(-50%,-50%);white-space:nowrap`;
    document.body.appendChild(el);
    dmgEls.push({ el, pos: pos.clone().setY(2.4), t: 0.8, dx: (Math.random() - 0.5) * 30 });
    if (dmgEls.length > 14) dmgEls.shift().el.remove();
  }

  // ---------- Prompt (entrar/sair de masmorra) ----------
  let promptAction = null;
  $('prompt').addEventListener('click', () => { if (promptAction) promptAction(); });
  function setPrompt(text, action) {
    promptAction = action;
    const el = $('prompt');
    if (!text) { el.style.display = 'none'; return; }
    el.style.display = 'block';
    const label = (isTouch() ? '' : '[F] ') + text;
    if (el.textContent !== label) el.textContent = label;
  }

  // ---------- Apresentação da raça ----------
  let introOpen = false;
  function showIntro() {
    const r = st.raceDef, chance = r.weight / D.races.reduce((n, x) => n + x.weight, 0);
    $('introSheet').innerHTML = `
      <p class="mute">${esc(T('intro.born_as'))}</p>
      <h2 style="color:${raceRc(r.rarity)}">${esc(T('race.' + r.id + '.name'))}</h2>
      <p class="mute">${esc(T('intro.rarity', T('racerarity.' + r.rarity), pct(chance)))}</p>
      <p>${esc(T('race.' + r.id + '.desc'))}</p>
      <p class="ok">${esc(passives(r.id, 0))}</p>
      <p class="mute small">${esc(T('intro.skin_note'))}</p>
      <p class="mute small pvc">${esc(T('pv.controls'))}</p>
      <button class="primary" id="introGo" style="width:100%;min-height:52px">${esc(T('intro.start'))}</button>`;
    $('intro').classList.add('open'); introOpen = true;
    $('introGo').onclick = () => { $('intro').classList.remove('open'); introOpen = false; };
  }

  function passives(raceId, stage) {
    const t = R.races[raceId].traits, k = R.evolutionScale(stage);
    return [['stat.health', t.health], ['stat.attack', t.attack], ['stat.defense', t.defense], ['stat.magic', t.magic], ['stat.speed', t.speed], ['stat.mana', t.mana]]
      .filter(([, v]) => v > 0).map(([key, v]) => T(key) + ' +' + pct(v * k)).join('  ·  ');
  }

  // ---------- Menus ----------
  const TABS = [['character', 'menu.tab.character'], ['inventory', 'menu.tab.inventory'], ['evolution', 'menu.tab.evolution'],
    ['styles', 'tab.styles'], ['missions', 'menu.tab.missions'], ['map', 'pv.tab.map'], ['test', 'pv.tab.test']]
    // Online: atalhos de teste não existem (seriam trapaça); missões passam pelo servidor.
    .concat([['craft', 'tab.craft'], ['party', 'net.tab.party'], ['guild', 'tab.guild'], ['market', 'net.tab.market'], ['rank', 'tab.rank'], ['admin', 'tab.admin']])
    .filter(([id]) => G.online ? id !== 'test' : !['party', 'market', 'guild', 'rank', 'admin'].includes(id));
  let tab = 'inventory', open = false, lastHash = '', sel = { inv: -1, eq: -1 }, msg = '', armed = null, armedUntil = 0;
  $('tabs').innerHTML = TABS.map(([id, key]) => `<button data-tab="${id}">${esc(T(key))}</button>`).join('')
    + `<span class="wallet" id="wallet"></span><button data-act="close">${esc(T('menu.close'))}</button>`;
  $('tabs').addEventListener('click', e => {
    const b = e.target.closest('button'); if (!b) return;
    if (b.dataset.tab) openMenu(b.dataset.tab); else if (b.dataset.act === 'close') closeMenu();
  });
  $('menu').addEventListener('pointerdown', e => { if (e.target === $('menu')) closeMenu(); });

  function openMenu(t) {
    tab = t || tab;
    if (G.online && tab === 'market') G.online.market('browse'); open = true; msg = ''; armed = null; lastHash = '';
    $('menu').classList.add('open');
    for (const b of $('tabs').querySelectorAll('[data-tab]')) { b.classList.toggle('on', b.dataset.tab === tab); if (b.dataset.tab === 'admin') b.style.display = G.online && G.online.state.adm ? '' : 'none'; }
    if (G.online && tab === 'rank' && !G.online.state.rank) G.online.rank('level');
    render();
  }
  function closeMenu() { open = false; npcCtx = null; $('menu').classList.remove('open'); }
  // NPC da vila: missões do reino dele, ou a loja de teste
  let npcCtx = null;
  function openNpc(kind, kingdom) { openMenu(kind === 'shop' ? 'shop' : kind === 'styles' ? 'styles' : 'missions'); npcCtx = { kind, kingdom }; render(); }
  function toggleMenu() { open ? closeMenu() : openMenu(); }
  function key(k) {
    if (introOpen) { if (k === 'enter') $('introGo').click(); return; }
    const map = { c: 'character', i: 'inventory', v: 'evolution', j: 'missions', m: 'map' };
    if (k === 'escape') { if (open) closeMenu(); return; }
    if (k === 'tab') { toggleMenu(); return; }
    if (map[k]) { if (open && tab === map[k]) closeMenu(); else openMenu(map[k]); }
  }
  const isBlocking = () => open || introOpen;

  function hash() {
    return [tab, st.statsVersion, st.inventory.version, st.missions.version, st.exploration.version, st.level, st.xp, st.gold, st.rubies, st.stage,
      st.race, sel.inv, sel.eq, msg, armed, P.autoAim, !!P.dungeon].join('|');
  }

  function confirmBtn(act, label, cls, disabled) {
    const isArmed = armed === act && performance.now() < armedUntil;
    return `<button class="${cls}" data-act="${act}" ${disabled ? 'disabled' : ''}>${esc(isArmed ? T('ui.confirm') : label)}</button>`;
  }
  function needsConfirm(act) {
    if (armed === act && performance.now() < armedUntil) { armed = null; return false; }
    armed = act; armedUntil = performance.now() + 3000; return true;
  }

  // ----- Personagem -----
  function renderCharacter() {
    const s = P.stats, r = st.raceDef;
    const xp = st.xpLocked ? T('char.xp_locked') : T('char.xp', num(st.xp), num(R.xpToNext(st.level)));
    const rows = R.ATTRS.map((a, i) => `<div class="attr"><div><b>${esc(T('attr.' + a + '.name'))}</b><span>${esc(T('attr.' + a + '.desc'))}</span></div>
      <div class="v">${st.attrs[i]}</div><button data-act="add" data-i="${i}" data-n="1" ${st.unspent ? '' : 'disabled'}>+1</button>
      <button data-act="add" data-i="${i}" data-n="5" ${st.unspent ? '' : 'disabled'}>+5</button></div>`).join('');
    const statRows = [['stat.health', num(s.maxHealth)], ['stat.attack', num(s.attack)], ['stat.defense', num(s.defense)], ['stat.magic', num(s.magicPower)],
      ['stat.mana', num(s.maxMana)], ['stat.stamina', num(s.maxStamina)], ['stat.speed', pct(s.moveSpeed)], ['stat.ranged_hit', pct(s.rangedHit)]]
      .map(([k, v]) => `<div class="row" style="justify-content:space-between"><span class="mute">${esc(T(k))}</span><b>${v}</b></div>`).join('');
    return `<div class="cols"><div class="card">
      <h3 style="color:${raceRc(r.rarity)}">${esc(T('race.' + r.id + '.name'))} <small class="mute">${esc(T('racerarity.' + r.rarity))}</small></h3>
      <p class="mute small" style="margin:0 0 8px">${esc(T('char.level', st.level, D.rules.maxLevel))} · ${esc(xp)}<br>${esc(T('char.evolution', st.stage, D.rules.maxStage))}</p>
      ${statRows}
      <p class="ok small">${esc(passives(r.id, st.stage))}</p>
      <div style="display:grid;gap:8px">
        ${confirmBtn('reset', T('char.reset', D.rules.resetCost), 'danger', !(st.attrs.some(v => v) && st.rubies >= D.rules.resetCost))}
        ${confirmBtn('race', T('char.change_race', D.rules.raceChangeCost, D.rules.raceChangeLevel), '', !(st.level >= D.rules.raceChangeLevel && st.rubies >= D.rules.raceChangeCost))}
        <button data-act="aim">${esc(T(P.autoAim ? 'pv.aim_auto' : 'pv.aim_manual'))}</button>
        <button data-act="body">${esc(T(st.female ? 'pv.body_f' : 'pv.body_m'))}</button>
        <div style="flex-basis:100%;margin-top:8px"><b>${esc(T('ach.title'))}</b> <span class="mute small">${esc(T('ach.counts', st.counters.enemies, st.counters.bosses, st.counters.pvp, st.counters.crafted))}</span><br>
        ${ACH.map(([id, ok]) => `<span class="${ok() ? 'ok' : 'mute'} small" style="display:inline-block;margin:2px 10px 2px 0">${ok() ? '✓' : '○'} ${esc(T('ach.' + id))}</span>`).join('')}<br>
        <span class="small">${esc(T('pow.sup_info', T('pow.' + D.powers[st.race].sup), st.stage >= 5 ? T('pow.ready') : T('pow.at', 5)))} · ${esc(T('pow.form_info', st.stage >= D.rules.maxStage ? T('pow.ready') : T('pow.at', D.rules.maxStage)))}</span></div>
        ${G.online ? `<button data-act="off_get">${esc(T('off.get'))}</button>` : `<button class="danger" data-act="off_reset">${esc(T('off.reset'))}</button>`}
        <label class="row small" style="gap:8px;align-items:center">${esc(T('lang.title'))} <select class="langSel"></select></label>
        <span class="mute small">${esc(T('lang.note'))}</span>
      </div>
      <p class="warn small">${esc(msg)}</p></div>
      <div><h3 class="warn" style="margin-bottom:6px">${esc(T('char.points', st.unspent))}</h3>${rows}</div></div>`;
  }

  // ----- Inventário -----
  function renderInventory() {
    const inv = st.inventory;
    const cells = inv.slots.map((s, i) => {
      if (!s) return `<button class="slot${i === sel.inv ? ' sel' : ''}" data-act="sel" data-i="${i}"></button>`;
      const d = R.items[s.id];
      return `<button class="slot${i === sel.inv ? ' sel' : ''}" style="--rc:${rc(d.rarity)}" data-act="sel" data-i="${i}">${esc(itemName(s.id))}${s.upgrade ? ` <span class="u">+${s.upgrade}</span>` : ''}${s.qty > 1 ? `<span class="q">x${s.qty}</span>` : ''}</button>`;
    }).join('');
    const eq = ['Weapon', 'Armor', 'Cloak'].map((slot, i) => {
      const s = st.equipment[i];
      const label = s ? `<b style="color:${rc(R.items[s.id].rarity)}">${esc(itemName(s.id))}${s.upgrade ? ' +' + s.upgrade : ''}</b>` : `<span class="mute">${esc(T('inv.empty'))}</span>`;
      return `<button data-act="seleq" data-i="${i}" class="${sel.eq === i ? 'sel' : ''}" style="${sel.eq === i ? 'border-color:var(--coral)' : ''}">${esc(T('slot.' + slot))}: ${label}</button>`;
    }).join('');
    const stack = sel.eq >= 0 ? st.equipment[sel.eq] : sel.inv >= 0 ? inv.slots[sel.inv] : null;
    let detail = `<p class="mute">${esc(T('inv.select_hint'))}</p>`;
    if (stack) {
      const d = R.items[stack.id], equipped = sel.eq >= 0, eqItem = R.isEquip(d);
      const lines = [];
      const k = R.upgradeMult(stack.upgrade);
      if (d.attack) lines.push(T('stat.attack') + ' +' + num(d.attack * k));
      if (d.magic) lines.push(T('stat.magic') + ' +' + num(d.magic * k));
      if (d.defense) lines.push(T('stat.defense') + ' +' + num(d.defense * k));
      if (d.health) lines.push(T('stat.health') + ' +' + num(d.health * k));
      if (d.kind === 'Weapon') {
        const w = D.weapons[d.weapon];
        lines.push(w.magic ? T('item.uses_mana', w.mana) : T('item.uses_stamina', w.stamina));
        if (w.ranged) lines.push(T('item.range', w.range));
        if (R.racialWeaponBonus(st.race, st.stage, d.id)) lines.push(T('item.racial_bonus', pct(D.racialWeaponBonus - 1)));
      }
      if (d.kind === 'Potion') { const sz = R.SIZES.indexOf(d.potionSize); lines.push(T('item.potion_effect', T('effect.' + d.potionEffect), pct(D.potions.magnitude[sz]), D.potions.duration[sz] / 60)); }
      if (d.kind === 'RaceGem') lines.push(T('item.gem_for', T('race.' + d.gemRace + '.name')));
      if (eqItem) {
        if (stack.upgrade >= D.rules.upgradeMax) lines.push(T('item.upgrade_max'));
        else { const n = stack.upgrade + 1, mid = R.upgradeMaterial(n); lines.push(T('item.upgrade_cost', n, num(R.upgradeGold(d.rarity, n)), R.upgradeCount(d.rarity, n), itemName(mid), inv.count(mid))); }
      }
      lines.push(T('item.sell_price', d.sell));
      const typeName = d.kind === 'Weapon' ? T('weapon.' + d.weapon) : d.kind === 'Armor' || d.kind === 'Cloak' ? T('slot.' + d.kind) : T('kind.' + d.kind);
      detail = `<h3 style="color:${rc(d.rarity)}">${esc(itemName(d.id))}${stack.upgrade ? ' +' + stack.upgrade : ''}</h3>
        <p class="mute small" style="margin:0 0 8px">${esc(T('rarity.' + d.rarity))} · ${esc(typeName)}${stack.qty > 1 ? ' · x' + stack.qty : ''}</p>
        <p class="small" style="white-space:pre-line">${esc(lines.join('\n'))}</p>
        <div class="row">
          <button class="primary" data-act="use" ${equipped || eqItem || d.kind === 'Potion' ? '' : 'disabled'}>${esc(T(equipped ? 'inv.unequip' : eqItem ? 'inv.equip' : 'inv.use'))}</button>
          <button data-act="up" ${eqItem && stack.upgrade < D.rules.upgradeMax ? '' : 'disabled'}>${esc(T('inv.upgrade'))}</button>
          <button data-act="drop1" ${equipped ? 'disabled' : ''}>${esc(T('inv.discard_one'))}</button>
          ${confirmBtn('dropall', T('inv.discard_all'), 'danger', equipped)}
        </div>`;
    }
    return `<div class="cols cols-rev">
      <div><div class="row" style="justify-content:space-between;margin-bottom:8px"><h3>${esc(T('inv.title', inv.capacity - inv.free, inv.capacity))}</h3>
        <button data-act="sort">${esc(T('inv.sort'))}</button></div><div class="grid">${cells}</div></div>
      <div><div class="card equip"><p class="mute small" style="margin:0 0 6px">${esc(T('inv.equipped'))}</p>${eq}</div>
        <div class="card" style="margin-top:10px">${detail}<p class="warn small">${esc(msg)}</p></div></div></div>`;
  }

  // ----- Evolução -----
  function renderEvolution() {
    const r = st.raceDef, cost = st.stage < D.rules.maxStage ? D.rules.evolutionCosts[st.stage] : -1;
    const segs = Array.from({ length: D.rules.maxStage }, (_, i) => `<i class="${i < st.stage ? 'on' : ''}"></i>`).join('');
    const gems = cost < 0 ? T('evo.gems_max', itemName(r.gem), st.ownGems) : T('evo.gems', itemName(r.gem), st.ownGems, cost);
    const flag = ok => T(ok ? 'evo.unlocked' : 'evo.locked');
    return `<div class="card" style="max-width:760px">
      <h3 style="font-size:26px">${esc(T('evo.title', ''))}<span style="color:${raceRc(r.rarity)}">${esc(T('race.' + r.id + '.name'))}</span></h3>
      <p class="mute">${esc(T('evo.stage', st.stage, D.rules.maxStage))}</p><div class="segs">${segs}</div>
      <p>${esc(gems)}</p>
      <button class="primary" data-act="evolve" style="min-width:240px" ${cost >= 0 && st.ownGems >= cost ? '' : 'disabled'}>${esc(T('evo.evolve'))}</button>
      <p><b>${esc(T('evo.now'))}</b><br>${esc(passives(r.id, st.stage))}</p>
      ${cost >= 0 ? `<p class="ok"><b>${esc(T('evo.next'))}</b><br>${esc(passives(r.id, st.stage + 1))}</p>` : ''}
      <p class="mute small">${esc(T('evo.unlock_supreme', D.rules.supremeStage, flag(st.stage >= D.rules.supremeStage)))}<br>${esc(T('evo.unlock_super', D.rules.maxStage, flag(st.stage >= D.rules.maxStage)))}</p>
      <p class="warn">${esc(msg)}</p></div>`;
  }

  // ----- Missões -----
  function renderMissions() {
    const t = st.missions;
    const atNpc = npcCtx && npcCtx.kind === 'missions';
    const list = atNpc ? D.missions.filter(m => m.kingdom === npcCtx.kingdom || t.active === m) : D.missions;
    const cards = list.map(m => {
      const active = t.active === m, canAccept = atNpc && m.kingdom === npcCtx.kingdom && !t.active;
      const region = W.regions.find(r => r.id === m.region);
      return `<div class="card" style="margin-bottom:10px"><div class="row" style="justify-content:space-between;align-items:flex-start">
        <div style="flex:1 1 320px"><h3>${esc(T('mission.' + m.id + '.title'))} ${active ? `<span class="warn small">${esc(T('missions.progress', t.kills, m.kills))}</span>` : ''}</h3>
        <p class="mute small" style="margin:0">${esc(T('mission.' + m.id + '.desc'))}</p>
        <p class="small" style="margin:6px 0 0">${esc(T('missions.goal', m.kills, T('enemy.' + m.enemyKind + '.plural'), m.active, m.enemyLevel))}<br>
        ${esc(T('missions.reward', m.gold, m.xp))} · ${esc(T('missions.completed', t.done[m.id] || 0))}<br>
        <span class="mute">${esc(T('missions.region', region ? T('region.' + region.id + '.name') : m.region, T('kingdom.' + m.kingdom + '.name')))}</span></p></div>
        <button class="${active ? '' : 'primary'}" data-act="mission" data-id="${m.id}" ${active || canAccept ? '' : 'disabled'}>${esc(T(active ? 'missions.abandon' : 'missions.accept'))}</button></div></div>`;
    }).join('');
    const quests = W.quests.map(q => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)">
      <span>${esc(T(q.id + '.name'))}</span><span class="${st.level >= q.level ? 'ok' : 'mute'} small">${esc(T(st.level >= q.level ? 'pv.quest_ready' : 'pv.quest_locked', q.level))}</span></div>`).join('');
    return `<p class="mute">${esc(T('missions.hint'))}</p>${atNpc ? '' : `<p class="warn">${esc(T('missions.go_npc'))}</p>`}${cards}
      <div class="card"><h3>${esc(T('pv.elf_quests'))}</h3><p class="mute small" style="margin:0 0 6px">${esc(T('pv.elf_quests_note'))}</p>${quests}</div>`;
  }

  // ----- Mapa -----
  function renderMap() {
    const found = st.exploration.found;
    const ds = W.dungeons.filter(d => found.has(d.id)).map(d => `<li>${esc(T('dungeon.' + d.id + '.name'))} · <b class="warn">${esc(T('rank.' + d.rank))}</b> · ${esc(T('ui.level_short', d.enemyLevel))}</li>`).join('');
    const r = st.exploration.region;
    return `<div class="mapwrap"><canvas id="mapCanvas"></canvas><div class="card small">
      <h3>${esc(r ? T('region.' + r.id + '.name') : '—')}</h3>
      <p class="mute" style="margin:0">${esc(st.exploration.kingdom ? T('kingdom.' + st.exploration.kingdom.id + '.name') : '')}${r ? ' · ' + esc(T('world.recommended', r.minLevel, r.maxLevel)) : ''}</p>
      ${P.dungeon ? `<p class="warn">${esc(T('pv.map_in_dungeon', T('dungeon.' + P.dungeon.def.id + '.name')))}</p>` : ''}
      <p style="margin:10px 0 4px"><b>${esc(T('pv.map_dungeons'))}</b></p><ul style="margin:0;padding-left:18px">${ds || `<li class="mute">${esc(T('pv.map_none'))}</li>`}</ul>
      <p class="mute" style="margin-top:10px">${esc(T('pv.map_legend'))}</p></div></div>`;
  }
  function drawMap() {
    const c = $('mapCanvas'); if (!c) return;
    const dpr = Math.min(2, window.devicePixelRatio || 1), w = c.clientWidth, h = c.clientHeight;
    if (!w || !h) return;
    c.width = w * dpr; c.height = h * dpr;
    const x = c.getContext('2d'); x.scale(dpr, dpr);
    const minZ = -160, maxZ = 400, s = Math.min((w - 20) / 320, (h - 20) / (maxZ - minZ));
    const px = (wx, wz) => [w / 2 + wx * s, h / 2 - (wz - (minZ + maxZ) / 2) * s];
    const found = st.exploration.found;
    for (const r of W.regions) {
      if (r.kind === 'Secret' && !found.has(r.id)) continue;
      const [x0, y0] = px(r.bounds.minX, r.bounds.maxZ), [x1, y1] = px(r.bounds.maxX, r.bounds.minZ);
      x.fillStyle = G.regionColor[r.id] || '#557'; x.globalAlpha = r.kind === 'Wild' ? 0.85 : 1;
      x.fillRect(x0, y0, x1 - x0, y1 - y0); x.globalAlpha = 1;
    }
    x.strokeStyle = 'rgba(255,255,255,.55)'; x.lineWidth = 1.5;
    for (const k of W.kingdoms) { const [x0, y0] = px(k.bounds.minX, k.bounds.maxZ), [x1, y1] = px(k.bounds.maxX, k.bounds.minZ); x.strokeRect(x0, y0, x1 - x0, y1 - y0); }
    x.strokeStyle = '#d9c08f'; x.lineWidth = 2; x.beginPath(); let [a, b] = px(0, -150); x.moveTo(a, b); [a, b] = px(0, 390); x.lineTo(a, b); x.stroke();
    const text = (t, wx, wz, size, color = '#fff', bold = true) => {
      const [tx, ty] = px(wx, wz); x.font = `${bold ? 700 : 500} ${size}px Figtree, sans-serif`; x.textAlign = 'center'; x.textBaseline = 'middle';
      x.lineWidth = 3; x.strokeStyle = 'rgba(0,0,0,.65)'; x.strokeText(t, tx, ty); x.fillStyle = color; x.fillText(t, tx, ty);
    };
    const fs = Math.max(10, Math.min(14, s * 26));
    for (const r of W.regions) {
      if (r.kind === 'Secret' && !found.has(r.id)) continue;
      let cx = (r.bounds.minX + r.bounds.maxX) / 2, cz = (r.bounds.minZ + r.bounds.maxZ) / 2;
      if (r.id === 'fields_valtena') cz = -70; if (r.id === 'lunaris_woods') cz = 380;
      text(T('region.' + r.id + '.name'), cx, cz + 5 / s * 0.5, fs);
      text(T('world.recommended', r.minLevel, r.maxLevel).replace(/^\D+/, 'Nv '), cx, cz - 12 / s, fs - 2, '#e8f3ee', false);
    }
    for (const k of W.kingdoms) {   // nomes dos reinos encostados na fronteira, longe dos nomes das regiões
      const north = k.bounds.minZ >= W.kingdoms[0].bounds.maxZ;
      const [kx, ky] = px(k.bounds.minX, north ? k.bounds.minZ : k.bounds.maxZ);
      const label = T('kingdom.' + k.id + '.name');
      x.font = `700 ${fs + 2}px Figtree, sans-serif`; x.textAlign = 'left'; x.textBaseline = north ? 'bottom' : 'top';
      x.lineWidth = 3; x.strokeStyle = 'rgba(0,0,0,.65)'; x.strokeText(label, kx + 6, north ? ky - 4 : ky + 4);
      x.fillStyle = '#ffe3b0'; x.fillText(label, kx + 6, north ? ky - 4 : ky + 4);
    }
    for (const d of W.dungeons) {
      if (!found.has(d.id)) continue;
      const [dx, dy] = px(d.x, d.z); x.fillStyle = '#ff8a5b'; x.beginPath(); x.arc(dx, dy, 8, 0, 7); x.fill();
      x.fillStyle = '#1b0d06'; x.font = '800 10px Figtree'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText(d.rank, dx, dy + 0.5);
    }
    for (const fb of G.fieldBosses) if (fb.alive) {
      const w0 = G.toWorld(fb.home), [bx, by] = px(w0.x, w0.z);
      x.fillStyle = '#e5534b'; x.beginPath(); x.moveTo(bx, by - 8); x.lineTo(bx + 7, by); x.lineTo(bx, by + 8); x.lineTo(bx - 7, by); x.closePath(); x.fill();
      text(T(fb.nameKey), w0.x, w0.z - 14 / s, fs - 2, '#ffd0cc');
    }
    { const [mx, my] = px(W.missionX, W.missionZ); x.strokeStyle = '#f0c75e'; x.lineWidth = 2; x.beginPath(); x.arc(mx, my, Math.max(5, W.missionRadius * s), 0, 7); x.stroke(); }
    const pw = P.dungeon ? { x: P.dungeon.def.x, z: P.dungeon.def.z } : G.toWorld(P.pos), [ppx, ppy] = px(pw.x, pw.z);
    x.save(); x.translate(ppx, ppy); x.rotate(Math.atan2(Math.cos(P.facing), Math.sin(P.facing)) - Math.PI / 2 + Math.PI);
    x.fillStyle = '#ffffff'; x.strokeStyle = '#0b1f1a'; x.lineWidth = 2; x.beginPath(); x.moveTo(0, -10); x.lineTo(7, 8); x.lineTo(0, 4); x.lineTo(-7, 8); x.closePath(); x.stroke(); x.fill(); x.restore();
  }

  // ----- Teste -----
  function renderTest() {
    const b = (act, key) => `<button data-act="${act}">${esc(T(key))}</button>`;
    return `<div class="card" style="max-width:720px"><h3>${esc(T('pv.tab.test'))}</h3><p class="mute small">${esc(T('pv.test_note'))}</p>
      <div class="row">${b('t_lvl', 'pv.t_level')}${b('t_lvl10', 'pv.t_level10')}${b('t_lvl50', 'pv.t_level50')}${b('t_gems', 'pv.t_gems')}${b('t_ruby', 'pv.t_rubies')}
      ${b('t_gold', 'pv.t_gold')}${b('t_lgd', 'pv.t_legendary')}${b('t_heal', 'pv.t_heal')}${b('t_elf', 'pv.t_elficardia')}</div><p class="warn">${esc(msg)}</p></div>`;
  }

  function render() {
    lastHash = hash();
    $('wallet').textContent = T('menu.wallet', num(st.gold), num(st.rubies));
    const body = $('menuBody');
    const html = { styles: renderStyles, character: renderCharacter, inventory: renderInventory, evolution: renderEvolution, missions: renderMissions, map: renderMap, test: renderTest, shop: renderShop, party: renderParty, market: renderMarket, craft: renderCraft, guild: renderGuild, rank: renderRank, admin: renderAdmin }[tab]();
    const keepScroll = body.scrollTop;
    const typed = {}; for (const el of body.querySelectorAll('input[id]')) typed[el.id] = el.value;   // não apaga o que você está digitando
    body.innerHTML = html;
    for (const sel of body.querySelectorAll('select.langSel')) window.__nxFillLang(sel, G.LANG, G.D.languages);
    for (const id in typed) { const el = document.getElementById(id); if (el) el.value = typed[id]; }
    body.scrollTop = keepScroll;
    if (tab === 'map') drawMap();
  }

  // ----- Online: o servidor executa a ação; a resposta chega em actResult -----
  let pending = null;
  function onlineAct(act, i, b) {
    const N = G.online;
    switch (act) {
      case 'add': N.act('add', { i, n: +b.dataset.n }); return true;
      case 'reset': if (!needsConfirm('reset')) N.act('reset'); return true;
      case 'race': if (!needsConfirm('race')) { pending = { before: st.race }; N.act('race'); } return true;
      case 'sort': N.act('sort'); sel = { inv: -1, eq: -1 }; return true;
      case 'body': N.act('body', { n: st.female ? 0 : 1 }); return true;
      case 'off_get': G.offlineGet(); return true;
      case 'use': N.act('use', sel.eq >= 0 ? { e: sel.eq } : { i: sel.inv }); return true;
      case 'up': N.act('up', sel.eq >= 0 ? { e: sel.eq } : { i: sel.inv }); return true;
      case 'drop1': case 'dropall': {
        const sl = st.inventory.slots[sel.inv]; if (!sl) return true;
        if (act === 'dropall' && needsConfirm('dropall')) return true;
        N.act('drop', { i: sel.inv, n: act === 'dropall' ? sl.qty : 1 }); return true;
      }
      case 'evolve': N.act('evolve'); return true;
      case 'style_learn': pending = { style: b.dataset.id }; N.act('style', { op: 'learn', s: b.dataset.id }); return true;
      case 'style_set': pending = { style: b.dataset.id }; N.act('style', { op: 'set', s: b.dataset.id }); return true;
      case 'mission': {   // o servidor confere a vila do reino e cria os inimigos só para você
        const m = D.missions.find(x => x.id === b.dataset.id); if (!m) return true;
        if (st.missions.active === m) N.mission('abandon');
        else if (npcCtx && npcCtx.kind === 'missions' && m.kingdom === npcCtx.kingdom) N.mission('accept', m.id);
        return true;
      }
    }
    return act.startsWith('t_');   // sem atalhos de teste online
  }
  function actResult(a, r) {
    const M = {
      reset: () => r === 'ok' ? T('char.reset_ok') : T('msg.not_enough_rubies'),
      race: () => r === 'same' ? T('char.change_same', T('race.' + (pending ? pending.before : st.race) + '.name'))
        : r === 'ok' ? T('char.change_ok', T('race.' + st.race + '.name'), T('racerarity.' + st.raceDef.rarity)) : T('msg.not_enough_rubies'),
      use: () => sel.eq >= 0 ? T(r === 'full' ? 'msg.inventory_full' : 'msg.unequipped')
        : T({ equipped: 'msg.equipped', potion: 'msg.potion_used', weaker: 'msg.potion_weaker', style_learned: 'style.scroll_ok', style_known: 'style.AlreadyKnown' }[r] || 'msg.not_usable', ''),
      up: () => T({ ok: 'msg.upgrade_ok', max: 'item.upgrade_max', gold: 'msg.not_enough_gold', materials: 'msg.not_enough_materials' }[r] || 'msg.not_equipment'),
      drop: () => T('msg.discarded'),
      evolve: () => r === 'ok' ? T('evo.ok', st.stage) : r === 'max' ? T('evo.max') : T('evo.not_enough'),
      craft: () => T('craft.' + r),
      style: () => { const nm = pending && pending.style ? T('style.' + pending.style + '.name') : ''; return r === 'Ok' && st.style === (pending && pending.style) ? T('style.Set', nm) : T('style.' + r, nm); },
    };
    msg = M[a] ? M[a]() : '';
    if (a === 'use' && sel.eq >= 0 && r === 'ok') sel.eq = -1;
    if (sel.inv >= 0 && !st.inventory.slots[sel.inv]) sel.inv = -1;
    pending = null; lastHash = '';
    if (open) render();
  }

  // ----- Online: grupo e mercado (o servidor decide tudo) -----
  $('menuBody').addEventListener('keydown', e => e.stopPropagation());   // digitar aqui não mexe o personagem
  function renderParty() {
    const S = G.online.state, P1 = S.party, me = st && G.online.state;
    const invite = S.invite ? `<div class="card" style="margin-bottom:10px"><b>${esc(T('net.party.invited', S.invite))}</b>
      <div class="row" style="margin-top:8px"><button class="primary" data-act="p_accept">${esc(T('net.party.accept'))}</button><button data-act="p_decline">${esc(T('net.party.decline'))}</button></div></div>` : '';
    const leader = P1 && P1.leader === G.online.name;
    const members = P1 ? P1.m.map(([n, , l]) => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)">
      <span>${esc(n)} <span class="mute small">· ${esc(T('ui.level_short', l))}${n === P1.leader ? ' · ' + esc(T('net.party.leader')) : ''}</span></span>
      ${leader && n !== P1.leader ? `<button class="danger" data-act="p_kick" data-n="${esc(n)}">${esc(T('net.party.kick'))}</button>` : ''}</div>`).join('') : `<p class="mute">${esc(T('net.party.none'))}</p>`;
    void me;
    return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}${invite}<div class="cols"><div class="card"><h3>${esc(T('net.tab.party'))} ${P1 ? `<span class="mute small">${P1.m.length}/8</span>` : ''}</h3>${members}
      ${P1 ? `<div class="row" style="margin-top:10px">${leader ? `<button data-act="p_loot">${esc(T('net.party.loot_' + P1.loot))}</button><button data-act="p_pvp">${esc(T(P1.pvp ? 'net.party.pvp_on' : 'net.party.pvp_off'))}</button>` : ''}
      <button class="danger" data-act="p_leave">${esc(T('net.party.leave'))}</button></div>` : ''}</div>
      <div class="card"><h3>${esc(T('net.party.invite'))}</h3><p class="mute small">${esc(T('net.party.invite_note'))}</p>
      <div class="field"><label for="pName">${esc(T('net.party.name'))}</label><input id="pName" maxlength="16" autocomplete="off"></div>
      <button class="primary" data-act="p_invite" style="margin-top:8px;width:100%">${esc(T('net.party.send'))}</button></div></div>`;
  }
  function renderMarket() {
    const S = G.online.state;
    const sell = st.inventory.slots.map((s, i) => [s, i]).filter(([s]) => s && !R.items[s.id].bound).map(([s, i]) =>
      `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)"><span><b style="color:${rc(R.items[s.id].rarity)}">${esc(itemName(s.id))}${s.upgrade ? ' +' + s.upgrade : ''}</b> <span class="mute small">x${s.qty}</span></span>
       <span class="row"><input id="mq${i}" type="number" min="1" max="${s.qty}" value="1" aria-label="${esc(T('net.mkt.qty'))}" style="width:64px;min-height:40px;background:#0f2823;border:1px solid var(--line);border-radius:8px;color:var(--ink);padding:0 8px">
       <input id="mp${i}" type="number" min="1" placeholder="${esc(T('net.mkt.price'))}" aria-label="${esc(T('net.mkt.price'))}" style="width:110px;min-height:40px;background:#0f2823;border:1px solid var(--line);border-radius:8px;color:var(--ink);padding:0 8px">
       <button data-act="m_list" data-i="${i}">${esc(T('net.mkt.list'))}</button></span></div>`).join('');
    const rows = S.market.map(([id, seller, item, q, up, price, mine]) => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)">
      <span><b style="color:${rc(R.items[item] ? R.items[item].rarity : 'Common')}">${esc(itemName(item))}${up ? ' +' + up : ''}</b> <span class="mute small">x${q} · ${esc(seller)}</span></span>
      <span class="row"><b>${num(price)}</b>${mine ? `<button data-act="m_cancel" data-i="${id}">${esc(T('net.mkt.cancel'))}</button>` : `<button class="primary" data-act="m_buy" data-i="${id}" ${st.gold >= price ? '' : 'disabled'}>${esc(T('net.mkt.buy'))}</button>`}</span></div>`).join('');
    return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}<p class="mute">${esc(T('net.mkt.note'))}</p><div class="cols cols-rev"><div class="card"><div class="row" style="justify-content:space-between"><h3>${esc(T('net.mkt.for_sale'))}</h3><button data-act="m_refresh">${esc(T('net.mkt.refresh'))}</button></div>
      ${rows || `<p class="mute">${esc(T('net.mkt.empty'))}</p>`}</div><div class="card"><h3>${esc(T('net.mkt.sell'))}</h3>${sell || `<p class="mute">${esc(T('net.mkt.nothing'))}</p>`}</div></div>`;
  }
  function netAct(act, b) {
    const N = G.online, val = id => { const el = document.getElementById(id); return el ? el.value : ''; };
    switch (act) {
      case 'p_invite': N.party('invite', { n: val('pName').trim() }); return true;
      case 'p_accept': N.party('accept'); return true;
      case 'p_decline': N.party('decline'); N.state.invite = null; return true;
      case 'p_leave': N.party('leave'); return true;
      case 'p_kick': N.party('kick', { n: b.dataset.n }); return true;
      case 'p_loot': N.party('config', { loot: N.state.party.loot === 'Shared' ? 'Compete' : 'Shared', pvp: N.state.party.pvp }); return true;
      case 'p_pvp': N.party('config', { loot: N.state.party.loot, pvp: !N.state.party.pvp }); return true;
      case 'm_list': { const i = +b.dataset.i; N.market('list', { i, q: Math.max(1, Math.floor(+val('mq' + i) || 1)), p: Math.floor(+val('mp' + i) || 0) }); return true; }
      case 'm_buy': N.market('buy', { id: +b.dataset.i }); return true;
      case 'm_cancel': N.market('cancel', { id: +b.dataset.i }); return true;
      case 'm_refresh': N.market('browse'); return true;
    }
    return false;
  }
  function netChanged() { lastHash = ''; if (open && ['party', 'market', 'guild', 'rank', 'admin'].includes(tab)) render(); }
  function netMsg(text) { msg = text; lastHash = ''; if (open) render(); else toast(text); }

  // ----- Fase 6: conquistas, crafting, guilda, rankings, painel -----
  const C = () => st.counters;
  const ACH = [['first_blood', () => C().enemies >= 1], ['hunter', () => C().enemies >= 500], ['boss_slayer', () => C().bosses >= 10], ['duelist', () => C().pvp >= 10],
    ['crafter', () => C().crafted >= 10], ['evolved', () => st.stage >= 5], ['super', () => st.stage >= D.rules.maxStage], ['rich', () => st.gold >= 100000], ['lv50', () => st.level >= 50]];
  function renderCraft() {
    const rows = D.recipes.map(rp => {
      const can = st.level >= rp.lvl && st.gold >= rp.gold && rp.in.every(([id, q]) => st.inventory.count(id) >= q);
      return `<div class="row" style="justify-content:space-between;padding:8px 0;border-bottom:1px solid var(--line)"><span><b style="color:${rc(R.items[rp.out].rarity)}">${esc(itemName(rp.out))}${rp.qty > 1 ? ' x' + rp.qty : ''}</b><br>
        <span class="small ${st.level >= rp.lvl ? 'mute' : 'warn'}">${esc(T('ui.level_short', rp.lvl))}</span> · <span class="small ${st.gold >= rp.gold ? 'mute' : 'warn'}">${num(rp.gold)} ${esc(T('craft.gold'))}</span>
        ${rp.in.map(([id, q]) => ` · <span class="small ${st.inventory.count(id) >= q ? 'mute' : 'warn'}">${esc(itemName(id))} ${st.inventory.count(id)}/${q}</span>`).join('')}</span>
        <button class="${can ? 'primary' : ''}" data-act="craft" data-id="${rp.id}" ${can ? '' : 'disabled'}>${esc(T('craft.make'))}</button></div>`;
    }).join('');
    return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}<div class="card"><h3>${esc(T('tab.craft'))}</h3><p class="mute small">${esc(T('craft.note'))}</p>${rows}</div>`;
  }
  function renderGuild() {
    const S = G.online.state, g = S.guild;
    if (!g) return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}${S.guildInvite ? `<div class="card" style="margin-bottom:10px"><b>${esc(T('guild.invited', S.guildInvite))}</b> <button class="primary" data-act="g_accept">${esc(T('net.party.accept'))}</button></div>` : ''}
      <div class="card"><h3>${esc(T('guild.create'))}</h3><p class="mute small">${esc(T('guild.note'))}</p>
      <div class="field"><label for="gName">${esc(T('guild.name'))}</label><input id="gName" maxlength="20" autocomplete="off"></div>
      <div class="field"><label for="gSym">${esc(T('guild.symbol'))}</label><select id="gSym" style="min-height:44px;background:#0f2823;color:var(--ink);border:1px solid var(--line);border-radius:10px">${['sword', 'shield', 'dragon', 'moon', 'sun', 'wolf', 'crown', 'flame'].map(x => `<option value="${x}">${esc(T('guild.sym.' + x))}</option>`).join('')}</select></div>
      <div class="field"><label for="gCol">${esc(T('guild.color'))}</label><input id="gCol" type="color" value="#d8b45a" style="min-height:44px"></div>
      <button class="primary" data-act="g_create" style="margin-top:8px;width:100%">${esc(T('guild.create'))}</button></div>`;
    const leader = g.leader === G.online.name;
    return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}<div class="cols"><div class="card"><h3><span style="color:${esc(g.col)}">■</span> ${esc(g.name)} <span class="mute small">${esc(T('guild.sym.' + g.sym))} · ${g.m.length}/30</span></h3>
      ${g.m.map(n => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)"><span>${esc(n)}${n === g.leader ? ' <span class="mute small">· ' + esc(T('net.party.leader')) + '</span>' : ''}</span>${leader && n !== g.leader ? `<button class="danger" data-act="g_kick" data-n="${esc(n)}">${esc(T('net.party.kick'))}</button>` : ''}</div>`).join('')}
      <button class="danger" data-act="g_leave" style="margin-top:10px">${esc(T('guild.leave'))}</button></div>
      ${leader ? `<div class="card"><h3>${esc(T('net.party.invite'))}</h3><div class="field"><label for="gInv">${esc(T('net.party.name'))}</label><input id="gInv" maxlength="16" autocomplete="off"></div><button class="primary" data-act="g_invite" style="margin-top:8px;width:100%">${esc(T('net.party.send'))}</button></div>` : ''}</div>`;
  }
  function renderRank() {
    const S = G.online.state, r = S.rank, cats = ['level', 'pvp', 'bosses', 'wealth', 'evolution'];
    return `<div class="row" style="margin-bottom:10px">${cats.map(c => `<button data-act="rk" data-c="${c}" class="${r && r.c === c ? 'primary' : ''}">${esc(T('rank.' + c))}</button>`).join('')}</div>
      <div class="card">${r ? r.l.map(([n, v], i) => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)"><span><b>${i + 1}.</b> ${esc(n)}</span><b>${num(v)}</b></div>`).join('') || `<p class="mute">${esc(T('rank.empty'))}</p>` : `<p class="mute">${esc(T('net.connecting'))}</p>`}</div>`;
  }
  function renderAdmin() {
    if (!G.online.state.adm) return `<p class="warn">${esc(T('adm.denied'))}</p>`;
    const inp = (id, label, extra = '') => `<div class="field"><label for="${id}">${esc(T(label))}</label><input id="${id}" autocomplete="off" ${extra}></div>`;
    return `${msg ? `<p class="ok">${esc(msg)}</p>` : ''}<div class="cols"><div class="card"><h3>${esc(T('adm.players'))}</h3>${inp('aName', 'adm.target', 'maxlength="16"')}${inp('aItem', 'adm.item', 'list="aItems"')}<datalist id="aItems">${Object.keys(R.items).map(i => `<option value="${i}">`).join('')}</datalist>${inp('aQty', 'adm.qty', 'type="number" value="1"')}
      <div class="row" style="margin-top:8px"><button data-act="a_give">${esc(T('adm.give'))}</button><button data-act="a_gold">${esc(T('adm.gold'))}</button><button data-act="a_tp">${esc(T('adm.tp'))}</button><button class="danger" data-act="a_kick">${esc(T('adm.kick'))}</button><button class="danger" data-act="a_ban">${esc(T('adm.ban'))}</button><button data-act="a_unban">${esc(T('adm.unban'))}</button></div></div>
      <div class="card"><h3>${esc(T('adm.world'))}</h3>${inp('aMsg', 'adm.msg', 'maxlength="160"')}<button data-act="a_say" style="margin-top:8px">${esc(T('adm.say'))}</button>
      ${inp('aMin', 'adm.respawn', 'type="number" min="10" max="60" value="60"')}<div class="row" style="margin-top:8px"><button data-act="a_respawn">${esc(T('adm.set_respawn'))}</button><button class="primary" data-act="a_event">${esc(T('adm.event_now'))}</button></div>
      <p class="mute small">${esc(T('adm.note'))}</p></div></div>`;
  }
  function phase6Act(act, b) {
    const N = G.online, val = id => { const el = document.getElementById(id); return el ? el.value.trim() : ''; };
    if (act === 'craft') {
      const rcp = D.recipes.find(x => x.id === b.dataset.id);
      if (N) N.act('craft', { r: rcp.id }); else { const r = st.craft(rcp); msg = T('craft.' + r); }
      return true;
    }
    if (!N) return false;
    switch (act) {
      case 'g_create': N.guild('create', { n: val('gName'), sym: val('gSym'), col: val('gCol') }); return true;
      case 'g_accept': N.guild('accept'); return true;
      case 'g_leave': N.guild('leave'); return true;
      case 'g_invite': N.guild('invite', { n: val('gInv') }); return true;
      case 'g_kick': N.guild('kick', { n: b.dataset.n }); return true;
      case 'rk': N.rank(b.dataset.c); return true;
      case 'a_give': N.admin('give', { n: val('aName'), item: val('aItem'), q: +val('aQty') || 1 }); return true;
      case 'a_gold': N.admin('gold', { n: val('aName'), q: +val('aQty') || 0 }); return true;
      case 'a_tp': N.admin('teleport', { n: val('aName') }); return true;
      case 'a_kick': N.admin('kick', { n: val('aName') }); return true;
      case 'a_ban': if (!needsConfirm('a_ban')) N.admin('ban', { n: val('aName') }); return true;
      case 'a_unban': N.admin('unban', { n: val('aName') }); return true;
      case 'a_say': N.admin('say', { m: val('aMsg') }); return true;
      case 'a_respawn': N.admin('event_respawn', { q: +val('aMin') || 60 }); return true;
      case 'a_event': N.admin('event_now'); return true;
    }
    return false;
  }

  // ----- Loja de teste (grátis por enquanto; só offline) -----
  // Estilos de luta: sem arma, o estilo ativo decide o golpe; aprender só com o mestre (vila do reino dele) ou pergaminho
  function renderStyles() {
    const atMaster = npcCtx && npcCtx.kind === 'styles';
    const w = st.weapon, wsup = st.armSupreme;
    const fmt = v => (Math.round(v * 100) / 100).toString().replace('.', ',');
    const cards = D.styles.map(sd => {
      const known = st.knowsStyle(sd.id), active = st.style === sd.id, pr = sd.profile;
      const how = sd.learn === 'Start' ? T('style.how_start') : sd.learn === 'Scroll' ? T('style.how_scroll', itemName(sd.scroll))
        : T('style.how_master', T('kingdom.' + sd.kingdom + '.name'), sd.lvl, sd.gold);
      const canLearn = !known && sd.learn === 'Master' && atMaster && npcCtx.kingdom === sd.kingdom;
      return `<div class="card" style="margin-bottom:10px"><div class="row" style="justify-content:space-between;align-items:flex-start;gap:10px">
        <div style="flex:1 1 300px"><h3>${esc(T('style.' + sd.id + '.name'))} ${active ? `<span class="good small">${esc(T('style.active'))}</span>` : known ? `<span class="mute small">${esc(T('style.known'))}</span>` : ''}</h3>
        <p class="mute small" style="margin:0">${esc(T('style.' + sd.id + '.desc'))}</p>
        <p class="small" style="margin:6px 0 0">${esc(T('style.stats', fmt(pr.damage), fmt(1 / pr.cooldown), fmt(pr.range), pr.stamina, pr.mana))}<br>
        <b>${esc(T('sup.' + sd.sup.id + '.name'))}</b> — ${esc(T('sup.' + sd.sup.id + '.desc'))} <span class="mute">${esc(T('style.sup_cost', sd.sup.mana, sd.sup.cd))}</span><br>
        <span class="mute">${esc(how)}</span></p></div>
        <div class="row">${known ? `<button ${active ? 'disabled' : 'class="primary"'} data-act="style_set" data-id="${sd.id}">${esc(T('style.use'))}</button>` : ''}
        ${sd.learn === 'Master' && !known ? `<button class="primary" data-act="style_learn" data-id="${sd.id}" ${canLearn ? '' : 'disabled'}>${esc(T('style.learn', sd.gold))}</button>` : ''}</div></div></div>`;
    }).join('');
    const head = `<div class="card" style="margin-bottom:10px"><p class="small" style="margin:0">${esc(T(w ? 'style.with_weapon' : 'style.unarmed', T('style.' + st.style + '.name')))}<br>
      ${esc(T('style.arm_key', T('sup.' + wsup.id + '.name'), st.stage >= 5 ? T('pow.ready') : T('pow.at', 5)))}</p>
      ${atMaster ? '' : `<p class="warn small" style="margin:6px 0 0">${esc(T('style.go_master'))}</p>`}</div>`;
    return (msg ? `<p class="good">${esc(msg)}</p>` : '') + head + cards;
  }
  function renderShop() {
    const all = Object.values(R.items);
    const group = (kind, key) => `<div class="card" style="margin-bottom:10px"><h3>${esc(T(key))}</h3>` + all.filter(d => d.kind === kind).map(d =>
      `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)"><span><b style="color:${rc(d.rarity)}">${esc(itemName(d.id))}</b>
       <span class="mute small"> · ${esc(T('rarity.' + d.rarity))}</span></span><button data-act="shopitem" data-id="${d.id}">${esc(T('shop.take'))}</button></div>`).join('') + '</div>';
    const races = D.races.map(r => `<button data-act="shoprace" data-id="${r.id}" ${r.id === st.race ? 'disabled' : ''} style="margin:0 6px 6px 0">${esc(T('race.' + r.id + '.name'))}</button>`).join('');
    return `<h3>${esc(T('shop.title'))}</h3><p class="mute">${esc(T('shop.note'))}</p>
      <div class="card" style="margin-bottom:10px"><h3>${esc(T('shop.races'))}</h3><div class="row">${races}</div></div>
      ${group('Weapon', 'shop.weapons')}${group('Armor', 'shop.armor')}${group('Cloak', 'shop.cloaks')}`;
  }

  // ----- Ações dos menus -----
  $('menuBody').addEventListener('click', e => {
    const b = e.target.closest('button[data-act]'); if (!b || b.disabled) return;
    const act = b.dataset.act, i = +b.dataset.i;
    msg = '';
    if (phase6Act(act, b)) { render(); return; }
    if (G.online && (netAct(act, b) || onlineAct(act, i, b))) { render(); return; }
    switch (act) {
      case 'add': st.allocate(i, +b.dataset.n); break;
      case 'reset': if (needsConfirm('reset')) break; msg = st.resetAttributes() ? T('char.reset_ok') : T('msg.not_enough_rubies'); break;
      case 'race': {
        if (needsConfirm('race')) break;
        const before = st.race, r = st.changeRace();
        msg = r === 'same' ? T('char.change_same', T('race.' + before + '.name')) : r === 'ok' ? T('char.change_ok', T('race.' + st.race + '.name'), T('racerarity.' + st.raceDef.rarity)) : T('msg.not_enough_rubies');
        break;
      }
      case 'aim': P.autoAim = !P.autoAim; break;
      case 'body': st.female = !st.female; break;
      case 'off_reset': if (!needsConfirm('off_reset')) G.resetLocal(); break;
      case 'sel': sel = { inv: i, eq: -1 }; armed = null; break;
      case 'seleq': sel = { inv: -1, eq: i }; armed = null; break;
      case 'sort': st.inventory.sort(); sel = { inv: -1, eq: -1 }; break;
      case 'use': {
        if (sel.eq >= 0) { const r = st.unequip(sel.eq); msg = T(r === 'full' ? 'msg.inventory_full' : 'msg.unequipped'); if (r === 'ok') sel.eq = -1; break; }
        const r = st.useItem(sel.inv);
        msg = T({ equipped: 'msg.equipped', potion: 'msg.potion_used', weaker: 'msg.potion_weaker', unusable: 'msg.not_usable', style_learned: 'style.scroll_ok', style_known: 'style.AlreadyKnown' }[r] || 'msg.not_usable', '');
        if (!st.inventory.slots[sel.inv]) sel.inv = -1;
        break;
      }
      case 'up': {
        const stack = sel.eq >= 0 ? st.equipment[sel.eq] : st.inventory.slots[sel.inv];
        const r = stack ? st.upgrade(stack, sel.eq >= 0) : 'notEquipment';
        msg = T({ ok: 'msg.upgrade_ok', max: 'item.upgrade_max', gold: 'msg.not_enough_gold', materials: 'msg.not_enough_materials' }[r] || 'msg.not_equipment');
        break;
      }
      case 'drop1': case 'dropall': {
        const s = st.inventory.slots[sel.inv]; if (!s) break;
        if (act === 'dropall' && needsConfirm('dropall')) break;
        st.inventory.removeAt(sel.inv, act === 'dropall' ? s.qty : 1); msg = T('msg.discarded');
        if (!st.inventory.slots[sel.inv]) sel.inv = -1;
        break;
      }
      case 'evolve': { const r = st.evolve(); msg = r === 'ok' ? T('evo.ok', st.stage) : r === 'max' ? T('evo.max') : T('evo.not_enough'); break; }
      case 'style_learn': {
        const sd = D.styles.find(x => x.id === b.dataset.id);
        if (!sd || !npcCtx || npcCtx.kind !== 'styles' || npcCtx.kingdom !== sd.kingdom) { msg = T('style.WrongPlace'); break; }
        msg = T('style.' + st.learnFromMaster(sd.id), T('style.' + sd.id + '.name'));
        break;
      }
      case 'style_set': { const r = st.setStyle(b.dataset.id); msg = r === 'Ok' ? T('style.Set', T('style.' + b.dataset.id + '.name')) : T('style.' + r); break; }
      case 'mission': {
        const m = D.missions.find(x => x.id === b.dataset.id);
        if (st.missions.active === m) st.missions.abandon();
        else if (npcCtx && npcCtx.kind === 'missions' && m.kingdom === npcCtx.kingdom) st.missions.accept(m);   // só aceita com o NPC
        break;
      }
      case 'shopitem': {
        if (!npcCtx || npcCtx.kind !== 'shop') break;
        const id = b.dataset.id;
        msg = st.inventory.add(id, 1) ? T('shop.got', itemName(id)) : T('msg.inventory_full');
        break;
      }
      case 'shoprace': {
        if (!npcCtx || npcCtx.kind !== 'shop' || b.dataset.id === st.race) break;
        st.race = b.dataset.id; st.stage = 0; st.statsVersion++; G.refreshStats(true);
        msg = T('shop.race_ok', T('race.' + st.race + '.name'));
        break;
      }
      case 't_lvl': st.addXpGold({ xp: 0, gold: 0, levels: 0 }, R.xpToNext(st.level) - st.xp, 0); G.refreshStats(true); msg = T('toast.level_up', st.level, st.unspent); break;
      case 't_lvl10': case 't_lvl50': {
        const target = act === 't_lvl10' ? st.level + 10 : Math.max(st.level, 50);
        while (st.level < Math.min(target, D.rules.maxLevel)) st.addXpGold({ xp: 0, gold: 0, levels: 0 }, R.xpToNext(st.level) - st.xp, 0);
        G.refreshStats(true); msg = T('toast.level_up', st.level, st.unspent); break;
      }
      case 't_gems': st.inventory.add(st.raceDef.gem, 25); msg = '+25 ' + itemName(st.raceDef.gem); break;
      case 't_ruby': st.rubies += 100; msg = '+100'; break;
      case 't_gold': st.gold += 5000; st.inventory.add('mat_iron_ore', 50); st.inventory.add('mat_magic_crystal', 50); msg = '+5000'; break;
      case 't_lgd': { const id = D.loot.legendaryWeapons[Math.floor(Math.random() * 4)]; st.inventory.add(id, 1); msg = '+' + itemName(id); break; }
      case 't_heal': P.body.reset(); G.refreshStats(true); break;
      case 't_elf': if (!P.dungeon) { P.pos.set(0, 0, -175); closeMenu(); } break;
    }
    render();
  });

  // ---------- HUD ----------
  const setW = (id, f) => { $(id).style.width = Math.max(0, Math.min(1, f)) * 100 + '%'; };
  const setT = (el, text) => { if (el.textContent !== text) el.textContent = text; };
  const setH = (el, html) => { if (el.innerHTML !== html) el.innerHTML = html; };
  $('help').textContent = T('pv.help_pc');

  function update(dt) {
    const b = P.body;
    setW('mHp', b.health / b.maxHealth); setW('mSt', b.stamina / b.maxStamina); setW('mMp', b.mana / Math.max(1, b.maxMana));
    setW('mXp', st.xpLocked ? 1 : st.xp / R.xpToNext(st.level));
    const r = st.raceDef;
    setH($('idLine'), `<span style="color:${raceRc(r.rarity)}">${esc(T('race.' + r.id + '.name'))}</span> <small>${esc(T('racerarity.' + r.rarity))}</small> · ${esc(T('ui.level_short', st.level))}`);
    setT($('subLine'), T('hud.wallet', num(st.gold), num(st.rubies)) + ' · ' + T('char.evolution', st.stage, D.rules.maxStage));
    const extra = [];
    if (st.unspent > 0) extra.push(`<div class="warn">${esc(isTouch() ? T('hud.points', st.unspent).replace(/\s*\(tecla [A-Z]\)/, '') : T('hud.points', st.unspent))}</div>`);
    for (const e of R.EFFECTS) { const left = st.buffs.remaining(e); if (left > 0) extra.push(`<div>${esc(T('hud.buff', T('effect.' + e), Math.round(st.buffs.magnitude(e) * 100), Math.ceil(left)))}</div>`); }
    if (st.missions.active) extra.push(`<div>${esc(T('hud.mission', T('mission.' + st.missions.active.id + '.title'), st.missions.kills, st.missions.active.kills))}</div>`);
    if (P.dungeon) {
      const run = P.dungeon.run;
      if (!run.bossAlive) extra.push(`<div>${esc(T('dungeon.boss_timer', Math.floor(run.respawnIn / 60) + ':' + String(Math.ceil(run.respawnIn % 60) % 60).padStart(2, '0')))}</div>`);
      else extra.push(`<div>${esc(run.cleared ? T('dungeon.boss_progress') : T('dungeon.progress', run.area + 1, P.dungeon.def.areas.length, run.remaining))}</div>`);
    }
    setH($('extra'), extra.join(''));

    // região e PvP
    const reg = st.exploration.region;
    if (P.dungeon) setH($('region'), `<b>${esc(T('dungeon.' + P.dungeon.def.id + '.name'))}</b>${esc(T('rank.' + P.dungeon.def.rank))}<br>${P.dungeon.online && P.dungeon.online.pvp ? `<span class="pvp on wide">${esc(T('pv.dungeon_pvp_on'))}</span>` : `<span class="pvp safe wide">${esc(T('pv.dungeon_pvp_off'))}</span>`}`);
    else if (reg) {
      const safe = !R.pvpAllowed(reg, false, false);
      setH($('region'), `<b>${esc(T('region.' + reg.id + '.name'))}</b><span class="wide">${esc(T('kingdom.' + st.exploration.kingdom.id + '.name'))} · ${esc(T('world.recommended', reg.minLevel, reg.maxLevel))}<br></span><span class="pvp ${safe ? 'safe' : 'on'}">${esc(T(safe ? 'world.safe_zone' : 'world.pvp_zone'))}</span>`);
    }

    // Boss próximo
    let boss = null, bd = 45;
    for (const u of G.units) if (u.type === 'boss' && u.alive && u.active && (u.dungeon === P.dungeon || (!u.dungeon && !P.dungeon))) { const d = u.mesh.position.distanceTo(P.pos); if (d < bd) { bd = d; boss = u; } }
    $('boss').style.display = boss && !b.dead ? 'block' : 'none';
    if (boss) { setT($('bossName'), T(boss.nameKey) + ' · ' + T('ui.level_short', boss.level) + (boss.furyUsed ? '  ' + T('hud.fury') : '')); setW('mBoss', boss.body.health / boss.body.maxHealth); $('mBoss').style.background = boss.furyUsed ? '#9b4dff' : '#ff9f43'; }

    // alvo mais próximo
    let tgt = null, td = 14;
    for (const u of G.units) if (u.type === 'enemy' && u.alive && u.active && (u.dungeon === P.dungeon || (!u.dungeon && !P.dungeon))) { const d = u.mesh.position.distanceTo(P.pos); if (d < td) { td = d; tgt = u; } }
    $('target').style.display = tgt ? 'block' : 'none';
    if (tgt) setH($('target'), `<b>${esc(T('enemy.' + tgt.kind))}</b> · ${esc(T('ui.level_short', tgt.level))}${tgt.demonic ? ` · <span class="dem">${esc(T('enemy.demonic'))}${R.demonicBehavior(st.race) === 'Ignore' ? ' · ' + esc(T('pv.dem_ignore')) : R.demonicBehavior(st.race) === 'Flee' ? ' · ' + esc(T('pv.dem_flee')) : ''}</span>` : ''}`);

    $('dead').style.display = b.dead ? 'block' : 'none';
    if (bannerT > 0) { bannerT -= dt; if (bannerT <= 0) $('banner').classList.remove('show'); }

    // números de dano
    for (let i = dmgEls.length - 1; i >= 0; i--) {
      const d = dmgEls[i]; d.t -= dt; d.pos.y += dt * 1.4;
      const v = d.pos.clone().project(G.camera);
      if (d.t <= 0 || v.z > 1) { d.el.remove(); dmgEls.splice(i, 1); continue; }
      d.el.style.left = ((v.x + 1) / 2 * innerWidth + d.dx) + 'px'; d.el.style.top = ((1 - v.y) / 2 * innerHeight) + 'px'; d.el.style.opacity = Math.min(1, d.t * 2);
    }

    if (open && (hash() !== lastHash || tab === 'map')) {
      if (tab === 'map') { if (hash() !== lastHash) render(); else drawMap(); } else render();
    }
  }

  return { toast, banner, regionChanged, damage, setPrompt, showIntro, openMenu, closeMenu, toggleMenu, key, isBlocking, update, actResult, openNpc, netChanged, netMsg };
}
