// Nexoria — regras portadas do Core (C#) para a prévia web.
// Os NÚMEROS vêm de data (exportado do Core por ExportPreviewData.cs). As FÓRMULAS são cópias das do C#
// e o check-rules.mjs confere contra valores de referência gerados pelo próprio Core.
// O jogo de verdade continua sendo o da Unity; isto existe só para você ver e testar no navegador.

export function createRules(D) {
  const C = D.combat;
  const ATTRS = ['Strength', 'Vitality', 'Resistance', 'Agility', 'Intelligence', 'Spirit', 'Precision'];
  const RARITIES = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary', 'Mythic'];
  const SIZES = ['Small', 'Medium', 'Large', 'ExtraLarge'];
  const EFFECTS = ['Strength', 'Speed', 'Resistance'];
  const KIND_ORDER = ['Weapon', 'Armor', 'Cloak', 'Potion', 'RaceGem', 'Material'];
  const races = Object.fromEntries(D.races.map(r => [r.id, r]));
  const items = Object.fromEntries(D.items.map(i => [i.id, i]));
  const isEquip = d => d.kind === 'Weapon' || d.kind === 'Armor' || d.kind === 'Cloak';
  const potionId = (e, s) => 'potion_' + e.toLowerCase() + '_' + s.toLowerCase();

  // ---------- Aleatório ----------
  const rng = { int: n => Math.floor(Math.random() * n), roll: bp => Math.floor(Math.random() * 10000) < bp };
  const pick = list => list[rng.int(list.length)];

  // ---------- Progressão ----------
  const xpToNext = l => Math.round(100 * Math.pow(Math.max(1, l), 1.5));
  const enemyXp = l => Math.round(10 + 10 * Math.pow(Math.max(1, l), 1.1));
  const enemyGold = l => 5 + 3 * Math.max(1, l);
  const bossXp = l => enemyXp(l) * 15;
  const bossGold = l => enemyGold(l) * 20;
  function enemyStats(level) {
    const l = Math.max(1, level);
    return { health: 40 + 20 * l, attack: 6 + 2 * l, defense: 2 + l };
  }
  function bossStats(level) {
    const s = enemyStats(level);
    return { health: s.health * 12, attack: s.attack * 1.6, defense: s.defense * 1.5 };
  }
  function demonicStats(s) {
    return { health: s.health * D.demonic.health, attack: s.attack * D.demonic.attack, defense: s.defense * D.demonic.defense };
  }
  const demonicBossRubies = l => Math.max(1, Math.min(5, 1 + Math.floor(l / 100)));
  const demonicBehavior = race => race === 'Demon' ? 'Ignore' : race === 'Angel' ? 'Flee' : 'Attack';

  // ---------- Fórmulas de atributos ----------
  const F = {
    maxHealth: (vit, lvl) => 100 + 10 * vit + 2 * lvl,
    maxStamina: agi => 100 + agi,
    maxMana: spi => 50 + 5 * spi,
    attack: str => 10 + 2 * str,
    defense: res => 5 + 2 * res,
    magicPower: int => 10 + 2.5 * int,
    magicResist: spi => 2 * spi,
    moveSpeed: agi => 1 + Math.min(0.5, 0.004 * agi),
    rangedHit: pre => Math.min(1, 0.7 + 0.005 * pre),
  };
  const evolutionScale = st => 1 + 0.15 * st;
  const gearEvolution = st => 1 + 0.02 * st;
  const upgradeMult = l => 1 + 0.08 * Math.max(0, Math.min(D.rules.upgradeMax, l));
  const rarityFactor = r => [1, 2, 4, 8, 16, 32][RARITIES.indexOf(r)];
  const upgradeGold = (r, next) => 40 * rarityFactor(r) * next * next;
  const upgradeMaterial = next => next <= 5 ? 'mat_iron_ore' : 'mat_magic_crystal';
  const upgradeCount = (r, next) => next + 2 * RARITIES.indexOf(r);

  function racialWeaponBonus(race, stage, weaponId) {
    if (weaponId === 'lgd_giant_axe') return race === 'Orc';
    if (weaponId === 'lgd_shadow_scythe') return race === 'Demon';
    if (weaponId === 'lgd_celestial_bow') return race === 'Angel' || (race === 'Elf' && stage >= D.elfBowStage);
    return false;
  }

  function weaponProfile(stack, style) {
    if (!stack) { const st = style && STYLE[style]; return st ? st.profile : D.weapons.Unarmed; }   // sem arma: o estilo de luta decide
    return D.weapons[items[stack.id].weapon];
  }
  // ---------- Estilos de luta e supremes de arma/estilo (Styles.cs) ----------
  const STYLE = Object.fromEntries(D.styles.map(x => [x.id, x]));
  const styleByScroll = id => D.styles.find(x => x.scroll === id) || null;
  // mesma geometria do SupremeArea (C#); yaw = atan2(x, z) no plano do Core
  function supremeHits(d, px, pz, yaw, ex, ez, r) {
    const fx = Math.sin(yaw), fz = Math.cos(yaw), dx = ex - px, dz = ez - pz;
    if (d.shape === 'Circle') { const cx = px + fx * d.offset, cz = pz + fz * d.offset, rr = d.reach + r; return (ex - cx) ** 2 + (ez - cz) ** 2 <= rr * rr; }
    if (d.shape === 'Cone') {
      const dist = Math.hypot(dx, dz);
      if (dist > d.reach + r) return false;
      if (dist < r + 0.5) return true;
      return (dx * fx + dz * fz) / dist >= Math.cos(D.flight.coneHalf);
    }
    const along = dx * fx + dz * fz, lateral = Math.abs(dx * fz - dz * fx);
    return along >= -r && along <= d.reach + r && lateral <= D.flight.lineHalf + r;
  }

  // ---------- Poções ----------
  class BuffSet {
    constructor() { this.mag = [0, 0, 0]; this.left = [0, 0, 0]; }
    apply(effect, magnitude, duration) {
      const i = EFFECTS.indexOf(effect);
      if (this.left[i] > 0 && magnitude < this.mag[i]) return false;
      this.mag[i] = magnitude; this.left[i] = duration;
      return true;
    }
    tick(dt) {
      let expired = false;
      for (let i = 0; i < 3; i++) {
        if (this.left[i] <= 0) continue;
        this.left[i] -= dt;
        if (this.left[i] <= 0) { this.left[i] = 0; this.mag[i] = 0; expired = true; }
      }
      return expired;
    }
    mult(effect) { const i = EFFECTS.indexOf(effect); return this.left[i] > 0 ? 1 + this.mag[i] : 1; }
    remaining(effect) { return this.left[EFFECTS.indexOf(effect)]; }
    magnitude(effect) { const i = EFFECTS.indexOf(effect); return this.left[i] > 0 ? this.mag[i] : 0; }
  }

  // ---------- Atributos derivados (StatCalculator) ----------
  function computeStats(p, equipment, buffs) {
    const a = p.attrs, stage = p.stage;
    const t0 = races[p.race].traits, k = evolutionScale(stage);
    const t = { health: t0.health * k, attack: t0.attack * k, defense: t0.defense * k, magic: t0.magic * k, speed: t0.speed * k, mana: t0.mana * k };
    const evo = gearEvolution(stage);
    let gAtk = 0, gMag = 0, gDef = 0, gHp = 0;
    for (const s of equipment) {
      if (!s) continue;
      const d = items[s.id];
      let m = upgradeMult(s.upgrade) * evo;
      if (d.kind === 'Weapon' && racialWeaponBonus(p.race, stage, d.id)) m *= D.racialWeaponBonus;
      gAtk += d.attack * m; gMag += d.magic * m; gDef += d.defense * m; gHp += d.health * m;
    }
    const bStr = buffs ? buffs.mult('Strength') : 1, bSpd = buffs ? buffs.mult('Speed') : 1, bRes = buffs ? buffs.mult('Resistance') : 1;
    return {
      maxHealth: (F.maxHealth(a[1], p.level) + gHp) * (1 + t.health),
      maxStamina: F.maxStamina(a[3]),
      maxMana: F.maxMana(a[5]) * (1 + t.mana),
      attack: (F.attack(a[0]) + gAtk) * (1 + t.attack) * bStr,
      defense: (F.defense(a[2]) + gDef) * (1 + t.defense) * bRes,
      magicPower: (F.magicPower(a[4]) + gMag) * (1 + t.magic),
      magicResist: F.magicResist(a[5]),
      moveSpeed: F.moveSpeed(a[3]) * (1 + t.speed) * bSpd,
      rangedHit: F.rangedHit(a[6]),
    };
  }

  // ---------- Combate (Combatant) ----------
  const mitigate = (raw, def) => Math.max(1, raw * C.defenseConstant / (C.defenseConstant + Math.max(0, def)));

  class Combatant {
    constructor(hp, st, mana, atk, def) { this.rebase(hp, st, mana, atk, def, true); this.reset(); }
    rebase(hp, st, mana, atk, def, refill) {
      this.base = { hp, st, mana, atk, def };
      this.maxHealth = hp; this.maxStamina = st; this.maxMana = mana; this.attack = atk; this.defense = def;
      if (refill && !(this.health <= 0)) { this.health = hp; this.stamina = st; this.mana = mana; }
      else { this.health = Math.min(this.health ?? hp, hp); this.stamina = Math.min(this.stamina ?? st, st); this.mana = Math.min(this.mana ?? mana, mana); }
    }
    reset() {
      const b = this.base;
      this.maxHealth = this.health = b.hp; this.maxStamina = this.stamina = b.st; this.maxMana = this.mana = b.mana;
      this.attack = b.atk; this.defense = b.def;
      this.atkCd = this.comboT = this.dodgeCd = this.invuln = this.regenDelay = this.blockHeld = 0;
      this.combo = -1; this.blocking = false; this.running = false;
    }
    get dead() { return this.health <= 0; }
    get isBlocking() { return this.blocking && !this.dead; }
    tick(dt) {
      if (this.dead) return;
      this.atkCd = Math.max(0, this.atkCd - dt); this.dodgeCd = Math.max(0, this.dodgeCd - dt); this.invuln = Math.max(0, this.invuln - dt);
      if (this.comboT > 0) { this.comboT -= dt; if (this.comboT <= 0) this.combo = -1; }
      if (this.blocking) this.blockHeld += dt;
      let regen = dt;
      if (this.regenDelay > 0) { const used = Math.min(this.regenDelay, dt); this.regenDelay -= used; regen = dt - used; }
      if (regen > 0 && !this.blocking) this.stamina = Math.min(this.maxStamina, this.stamina + C.staminaRegen * regen);
      this.mana = Math.min(this.maxMana, this.mana + C.manaRegen * dt);
    }
    tryAttack(w) {
      const st = w ? w.stamina : C.attackStamina, mana = w ? w.mana : 0, cd = w ? w.cooldown : 1, dmg = w ? w.damage : 1;
      if (this.dead || this.blocking || this.atkCd > 0 || this.stamina < st || this.mana < mana) return 0;
      const chain = this.comboT > 0 && this.combo >= 0;
      this.combo = chain ? (this.combo + 1) % C.comboMultipliers.length : 0;
      if (st > 0) { this.stamina -= st; this.regenDelay = C.staminaRegenDelay; }
      this.mana -= mana;
      this.atkCd = C.attackCooldown * cd; this.comboT = C.comboWindow;
      return C.comboMultipliers[this.combo] * dmg;
    }
    tickSprint(dt, wants, moving) {
      if (this.dead || this.blocking || !wants || !moving) { this.running = false; return false; }
      if (!this.running && this.stamina < C.sprintMin) return false;
      const cost = C.sprintStamina * dt;
      this.regenDelay = C.staminaRegenDelay;
      if (this.stamina < cost) { this.stamina = 0; this.running = false; return false; }
      this.stamina -= cost; this.running = true;
      return true;
    }
    tryDodge() {
      if (this.dead || this.dodgeCd > 0 || this.stamina < C.dodgeStamina) return false;
      this.stamina -= C.dodgeStamina; this.regenDelay = C.staminaRegenDelay;
      this.invuln = C.dodgeDuration; this.dodgeCd = C.dodgeCooldown; this.blocking = false;
      return true;
    }
    setBlocking(on) {
      if (this.dead) { this.blocking = false; return; }
      if (on && !this.blocking) this.blockHeld = 0;
      this.blocking = on;
    }
    receiveHit(raw) {
      if (this.dead) return { outcome: 'AlreadyDead', damage: 0 };
      if (this.invuln > 0) return { outcome: 'Evaded', damage: 0 };
      let dmg = mitigate(raw, this.defense), outcome = 'Damaged';
      if (this.blocking) {
        if (this.blockHeld <= C.parryWindow) return { outcome: 'Parried', damage: 0 };
        const cost = raw * C.blockStaminaPerDamage;
        if (this.stamina >= cost) {
          this.stamina -= cost; this.regenDelay = C.staminaRegenDelay;
          dmg = Math.max(1, dmg * (1 - C.blockReduction)); outcome = 'Blocked';
        } else { this.stamina = 0; this.blocking = false; outcome = 'GuardBroken'; }
      }
      this.health = Math.max(0, this.health - dmg);
      return { outcome: this.dead ? 'Killed' : outcome, damage: dmg };
    }
    applyFury(f) { this.maxHealth *= f.maxHealthScale; this.health = this.maxHealth; this.attack *= f.attackScale; this.defense *= f.defenseScale; this.invuln = 0; }
  }

  // ---------- IA ----------
  class MeleeBrain {
    constructor() { Object.assign(this, C.meleeBrain); this.state = 'Idle'; this.t = 0; }
    reset() { this.state = 'Idle'; this.t = 0; }
    update(dt, dist, alive) {
      if (!alive) { this.state = 'Idle'; return 'Idle'; }
      if (this.state === 'Idle') { if (dist > this.aggro) return 'Idle'; this.state = 'Chase'; }
      if (this.state === 'Chase') {
        if (dist > this.aggro * 1.5) { this.state = 'Idle'; return 'Idle'; }
        if (dist <= this.range) { this.state = 'Windup'; this.t = this.windup; return 'Windup'; }
        return 'Chase';
      }
      if (this.state === 'Windup') { this.t -= dt; if (this.t <= 0) { this.state = 'Recover'; this.t = this.recover; return 'Strike'; } return 'Windup'; }
      if (this.state === 'Recover') { this.t -= dt; if (this.t <= 0) this.state = 'Chase'; return 'Recover'; }
      return 'Idle';
    }
  }

  class BossBrain {
    constructor() { Object.assign(this, C.bossBrain); this.reset(); }
    reset() { this.state = 'Idle'; this.t = 0; this.nextSlam = false; this.slam = false; this.windupScale = 1; }
    get mult() { return this.slam ? this.slamMult : this.slashMult; }
    get radius() { return this.slam ? this.slamRadius : this.slashRange + 0.8; }
    update(dt, dist, alive) {
      if (!alive) { this.state = 'Idle'; return 'Idle'; }
      if (this.state === 'Idle') { if (dist > this.aggro) return 'Idle'; this.state = 'Chase'; }
      if (this.state === 'Chase') {
        const need = this.nextSlam ? this.slamRadius : this.slashRange;
        if (dist <= need) {
          this.slam = this.nextSlam; this.state = 'Windup';
          this.t = (this.slam ? this.slamWindup : this.slashWindup) * this.windupScale;
          return this.slam ? 'TelegraphSlam' : 'TelegraphSlash';
        }
        return 'Chase';
      }
      if (this.state === 'Windup') {
        this.t -= dt;
        if (this.t <= 0) { this.state = 'Recover'; this.t = this.recover * this.windupScale; this.nextSlam = !this.slam; return this.slam ? 'StrikeSlam' : 'StrikeSlash'; }
        return this.slam ? 'TelegraphSlam' : 'TelegraphSlash';
      }
      if (this.state === 'Recover') { this.t -= dt; if (this.t <= 0) this.state = 'Chase'; return 'Recover'; }
      return 'Idle';
    }
  }

  // ---------- Inventário e equipamento ----------
  class Inventory {
    constructor(capacity) { this.slots = new Array(capacity).fill(null); this.version = 0; }
    get capacity() { return this.slots.length; }
    get free() { return this.slots.filter(s => !s).length; }
    count(id) { return this.slots.reduce((n, s) => n + (s && s.id === id ? s.qty : 0), 0); }
    add(id, qty, upgrade = 0) {
      const d = items[id]; let left = qty;
      if (d.maxStack > 1) for (const s of this.slots) {
        if (!left) break;
        if (s && s.id === id && s.qty < d.maxStack) { const put = Math.min(left, d.maxStack - s.qty); s.qty += put; left -= put; }
      }
      for (let i = 0; i < this.slots.length && left > 0; i++) {
        if (this.slots[i]) continue;
        const put = Math.min(left, d.maxStack);
        this.slots[i] = { id, qty: put, upgrade: isEquip(d) ? upgrade : 0 }; left -= put;
      }
      if (left < qty) this.version++;
      return qty - left;
    }
    remove(id, qty) {
      if (qty <= 0 || this.count(id) < qty) return false;
      let left = qty;
      for (let i = this.slots.length - 1; i >= 0 && left > 0; i--) {
        const s = this.slots[i];
        if (!s || s.id !== id) continue;
        const take = Math.min(left, s.qty); s.qty -= take; left -= take;
        if (!s.qty) this.slots[i] = null;
      }
      this.version++;
      return true;
    }
    removeAt(i, qty) {
      const s = this.slots[i]; if (!s) return 0;
      const take = Math.min(qty, s.qty); s.qty -= take; if (!s.qty) this.slots[i] = null; this.version++; return take;
    }
    sort() {
      const totals = new Map(), singles = [];
      for (const s of this.slots) {
        if (!s) continue;
        if (items[s.id].maxStack > 1) totals.set(s.id, (totals.get(s.id) || 0) + s.qty); else singles.push(s);
      }
      const all = singles.slice();
      for (const [id, total] of totals) { let left = total; const max = items[id].maxStack; while (left > 0) { const q = Math.min(left, max); all.push({ id, qty: q, upgrade: 0 }); left -= q; } }
      all.sort((x, y) => {
        const dx = items[x.id], dy = items[y.id];
        return KIND_ORDER.indexOf(dx.kind) - KIND_ORDER.indexOf(dy.kind)
          || RARITIES.indexOf(dy.rarity) - RARITIES.indexOf(dx.rarity)
          || (x.id < y.id ? -1 : x.id > y.id ? 1 : 0) || y.upgrade - x.upgrade || y.qty - x.qty;
      });
      this.slots.fill(null);
      all.forEach((s, i) => { this.slots[i] = s; });
      this.version++;
    }
  }

  // ---------- Missões (em levas) ----------
  // Carrega o save do servidor (mesmo formato do SaveCodec em C#). O servidor já validou tudo.
  function loadSaveInto(p, s) {
    p.race = s.race; p.level = s.level; p.xp = s.xp; p.attrs = s.attrs.slice(0, 7); p.stage = s.stage;
    p.gold = s.gold; p.rubies = s.rubies; p.raceChanges = s.raceChanges || 0;
    p.inventory.slots.fill(null);
    for (const [i, id, q, u] of s.inv) if (items[id] && i < p.inventory.slots.length) p.inventory.slots[i] = { id, qty: q, upgrade: u };
    p.inventory.version++;
    p.equipment = [0, 1, 2].map(i => s.eq[i] ? { id: s.eq[i][0], qty: 1, upgrade: s.eq[i][1] } : null);
    for (const id of s.found) p.exploration.found.add(id);
    p.exploration.version++;
    p.missions.done = Object.assign({}, s.done); p.missions.version++;
    p.buffs.mag = [0, 0, 0]; p.buffs.left = [0, 0, 0];
    for (const [e, m, r] of s.buffs) { p.buffs.mag[e] = m; p.buffs.left[e] = r; }
    p.female = !!s.female;
    p.counters = s.cnt ? { enemies: s.cnt[0], bosses: s.cnt[1], pvp: s.cnt[2], crafted: s.cnt[3] } : p.counters;
    p.styles = ['boxe'].concat((s.stys || []).filter(id => STYLE[id] && id !== 'boxe'));
    p.style = p.styles.includes(s.sty) ? s.sty : 'boxe';
    p.styleVersion++;
    p.statsVersion++;
  }

  class MissionTracker {
    constructor() { this.active = null; this.kills = 0; this.alive = 0; this.done = {}; this.runId = 0; this.version = 0; }
    accept(m) { if (this.active) return false; this.active = m; this.kills = 0; this.alive = 0; this.runId++; this.version++; return true; }
    abandon() { if (!this.active) return; this.active = null; this.kills = this.alive = 0; this.version++; }
    spawnsNeeded() { if (!this.active || this.alive > 0) return 0; return Math.max(0, Math.min(this.active.active, this.active.kills - this.kills)); }
    spawned(n) { if (this.active && n > 0) this.alive += n; }
    killed() {
      if (!this.active || this.alive <= 0) return null;
      this.alive--; this.kills++; this.version++;
      if (this.kills < this.active.kills) return null;
      const m = this.active; this.done[m.id] = (this.done[m.id] || 0) + 1;
      this.active = null; this.kills = this.alive = 0;
      return m;
    }
  }

  // ---------- Mundo ----------
  const W = D.world;
  const contains = (b, x, z) => x >= b.minX && x < b.maxX && z >= b.minZ && z < b.maxZ;
  const priority = r => r.kind === 'Wild' ? 0 : 1;
  function regionAt(x, z) {
    let best = null;
    for (const r of W.regions) if (contains(r.bounds, x, z) && (!best || priority(r) > priority(best))) best = r;
    return best;
  }
  const kingdomAt = (x, z) => W.kingdoms.find(k => contains(k.bounds, x, z)) || null;

  class Exploration {
    constructor() { this.found = new Set(); this.region = null; this.kingdom = null; this.version = 0; }
    update(x, z) {
      const newDungeons = [];
      for (const d of W.dungeons) {
        if (this.found.has(d.id)) continue;
        if ((d.x - x) ** 2 + (d.z - z) ** 2 <= W.discoverRadius ** 2) { this.found.add(d.id); newDungeons.push(d); this.version++; }
      }
      const r = regionAt(x, z);
      if (!r || r === this.region) return { change: null, newDungeons };
      const k = kingdomAt(x, z);
      const change = { region: r, kingdom: k, kingdomChanged: !this.kingdom || this.kingdom.id !== k.id, firstVisit: !this.found.has(r.id) };
      this.found.add(r.id); this.region = r; this.kingdom = k; this.version++;
      return { change, newDungeons };
    }
  }

  const pvpAllowed = (region, inDungeon, dungeonPvp) => inDungeon ? dungeonPvp : !!region && region.kind !== 'Village';

  class DungeonRun {
    constructor(def, group) {
      if (group < 1 || group > W.dungeonMaxPlayers) throw new Error('Masmorras aceitam de 1 a 8 jogadores.');
      this.def = def; this.group = group; this.resets = -1; this.resetAll();
    }
    get cleared() { return this.area >= this.def.areas.length; }
    killed() {
      if (this.cleared || this.remaining <= 0) return false;
      this.remaining--;
      if (this.remaining > 0) return false;
      this.area++; this.remaining = this.cleared ? 0 : this.def.areas[this.area];
      return true;
    }
    bossKilled() { if (!this.bossAlive || !this.cleared) return false; this.bossAlive = false; this.respawnIn = W.dungeonRespawn; return true; }
    tick(dt) { if (this.bossAlive) return false; this.respawnIn -= dt; if (this.respawnIn > 0) return false; this.resetAll(); return true; }
    resetAll() { this.area = 0; this.remaining = this.def.areas[0]; this.bossAlive = true; this.respawnIn = 0; this.resets++; }
  }

  // ---------- Loot ----------
  function rollGem(killerRace) {
    if (rng.roll(D.loot.gemOwnRace)) return races[killerRace].gem;
    return pick(D.races).gem;
  }
  function enemyLoot(level, demonic, killerRace) {
    const L = D.loot, r = { xp: enemyXp(level), gold: enemyGold(level), rubies: 0, items: [] };
    if (demonic && rng.roll(D.demonic.rubyChance)) r.rubies = 1;
    if (rng.roll(L.enemyMaterial)) r.items.push([rng.int(2) === 0 ? 'mat_iron_ore' : 'mat_beast_hide', 1 + rng.int(2)]);
    if (rng.roll(L.enemyGem)) r.items.push([rollGem(killerRace), 1]);
    if (rng.roll(L.enemySmallPotion)) r.items.push([potionId(pick(EFFECTS), 'Small'), 1]);
    if (rng.roll(L.enemyEquipment)) {
      const pool = D.items.filter(i => isEquip(i) && i.rarity === 'Common');
      r.items.push([pick(pool).id, 1]);
    }
    return r;
  }
  function bossLoot(level, demonic, killerRace) {
    const L = D.loot, r = { xp: bossXp(level), gold: bossGold(level), rubies: L.bossRubies + (demonic ? demonicBossRubies(level) : 0), items: [] };
    if (rng.roll(L.bossPotion)) {
      const ws = L.bossPotionSizeWeights, total = ws.reduce((a, b) => a + b, 0);
      let p = rng.int(total), size = 0;
      for (let i = 0, acc = 0; i < ws.length; i++) { acc += ws[i]; if (p < acc) { size = i; break; } }
      r.items.push([potionId(pick(EFFECTS), SIZES[size]), 1]);
    }
    if (rng.roll(L.bossLegendary)) r.items.push([pick(L.legendaryWeapons), 1]);
    if (rng.roll(L.bossRareGear)) r.items.push([pick(L.bossRareGear), 1]);
    if (rng.roll(L.bossGem)) r.items.push([rollGem(killerRace), 1 + rng.int(2)]);
    r.items.push(['mat_magic_crystal', 1 + rng.int(3)]);
    if (rng.roll(L.bossStyleScroll)) r.items.push([rng.int(2) === 0 ? 'scroll_style_demonic' : 'scroll_style_angelic', 1]);
    return r;
  }

  function rollRace() {
    const total = D.races.reduce((n, r) => n + r.weight, 0);
    let p = rng.int(total), acc = 0;
    for (const r of D.races) { acc += r.weight; if (p < acc) return r; }
    return D.races[0];
  }

  // ---------- Estado do jogador (PlayerState) ----------
  class Player {
    constructor(raceId) {
      this.race = raceId; this.level = 1; this.xp = 0; this.attrs = [0, 0, 0, 0, 0, 0, 0]; this.stage = 0;
      this.gold = 0; this.rubies = 0; this.raceChanges = 0;
      this.inventory = new Inventory(D.rules.inventoryCapacity);
      this.equipment = [null, null, null];
      this.buffs = new BuffSet(); this.missions = new MissionTracker(); this.exploration = new Exploration();
      this.statsVersion = 0; this.female = false; this.counters = { enemies: 0, bosses: 0, pvp: 0, crafted: 0 };
      this.style = 'boxe'; this.styles = ['boxe']; this.styleVersion = 0;
    }
    knowsStyle(id) { return this.styles.includes(id); }
    // mestre de estilos (quem chama confere o lugar: vila do reino do mestre)
    learnFromMaster(id) {
      const s = STYLE[id]; if (!s) return 'Unknown';
      if (this.knowsStyle(id)) return 'AlreadyKnown';
      if (s.learn === 'Scroll') return 'NeedScroll';
      if (this.level < s.lvl) return 'LevelTooLow';
      if (this.gold < s.gold) return 'NotEnoughGold';
      this.gold -= s.gold; this.styles.push(id); this.styleVersion++;
      return 'Ok';
    }
    setStyle(id) {
      if (!STYLE[id]) return 'Unknown';
      if (!this.knowsStyle(id)) return 'NotLearned';
      this.style = id; this.styleVersion++; this.statsVersion++;
      return 'Ok';
    }
    get armSupreme() { const w = this.weapon; return w ? D.weaponSupremes[items[w.id].weapon] : (STYLE[this.style] || STYLE.boxe).sup; }
    static createNew() {
      const p = new Player(rollRace().id);
      p.equipment[0] = { id: 'wpn_iron_sword', qty: 1, upgrade: 0 };
      for (const id of ['arm_leather', 'clk_traveler', 'wpn_hunting_bow', 'wpn_oak_staff']) p.inventory.add(id, 1);
      p.inventory.add(potionId('Strength', 'Small'), 2);
      return p;
    }
    loadSave(save) { loadSaveInto(this, save); }
    // Crafting (mesmas regras do Core: nível, ouro, materiais, espaço)
    craft(rc) {
      if (!rc || !items[rc.out]) return 'UnknownRecipe';
      if (this.level < rc.lvl) return 'LevelTooLow';
      if (this.gold < rc.gold) return 'NotEnoughGold';
      for (const [id, q] of rc.in) if (this.inventory.count(id) < q) return 'NotEnoughMaterials';
      if (this.inventory.free < 1 && !this.inventory.slots.some(s => s && s.id === rc.out && s.qty + rc.qty <= items[rc.out].maxStack)) return 'InventoryFull';
      for (const [id, q] of rc.in) { let left = q; for (let i = 0; i < this.inventory.slots.length && left > 0; i++) { const s = this.inventory.slots[i]; if (!s || s.id !== id) continue; const t = Math.min(left, s.qty); this.inventory.removeAt(i, t); left -= t; } }
      this.gold -= rc.gold; this.inventory.add(rc.out, rc.qty); this.counters.crafted++;
      return 'Ok';
    }
    // mesmo formato do SaveCodec (C#): serve para o save local e para sincronizar com a conta online
    captureSave() {
      return {
        v: 1, race: this.race, level: this.level, xp: this.xp, attrs: this.attrs.slice(), stage: this.stage, gold: this.gold, rubies: this.rubies,
        raceChanges: this.raceChanges, inv: this.inventory.slots.map((s, i) => s && [i, s.id, s.qty, s.upgrade]).filter(Boolean), chest: [],
        eq: this.equipment.map(e => (e ? [e.id, e.upgrade] : null)), found: [...this.exploration.found], done: Object.assign({}, this.missions.done),
        buffs: [0, 1, 2].filter(i => this.buffs.left[i] > 0).map(i => [i, this.buffs.mag[i], this.buffs.left[i]]), female: !!this.female,
        cnt: [this.counters.enemies, this.counters.bosses, this.counters.pvp, this.counters.crafted],
        sty: this.style, stys: this.styles.slice(),
      };
    }
    get raceDef() { return races[this.race]; }
    get totalPoints() { return D.rules.pointsPerLevel * this.level; }
    get unspent() { return this.totalPoints - this.attrs.reduce((a, b) => a + b, 0); }
    get xpLocked() { return this.level >= D.rules.maxLevel; }
    get ownGems() { return this.inventory.count(this.raceDef.gem); }
    get weapon() { return this.equipment[0]; }
    get weaponProfile() { return weaponProfile(this.weapon, this.style); }
    stats() { return computeStats(this, this.equipment, this.buffs); }
    allocate(i, n) { n = Math.min(n, this.unspent); if (n <= 0) return false; this.attrs[i] += n; this.statsVersion++; return true; }
    resetAttributes() {
      if (!this.attrs.some(v => v > 0) || this.rubies < D.rules.resetCost) return false;
      this.rubies -= D.rules.resetCost; this.attrs.fill(0); this.statsVersion++; return true;
    }
    gainXp(amount) {
      if (amount <= 0 || this.xpLocked) return 0;
      let rem = amount;
      while (rem > 0 && !this.xpLocked) {
        const need = xpToNext(this.level) - this.xp;
        if (rem >= need) { rem -= need; this.xp = 0; this.level++; } else { this.xp += rem; rem = 0; }
      }
      if (this.xpLocked) { this.xp = 0; return amount - rem; }
      return amount;
    }
    evolve() {
      if (this.stage >= D.rules.maxStage) return 'max';
      const cost = D.rules.evolutionCosts[this.stage];
      if (this.ownGems < cost) return 'gems';
      this.inventory.remove(this.raceDef.gem, cost); this.stage++; this.statsVersion++;
      return 'ok';
    }
    changeRace() {
      if (this.level < D.rules.raceChangeLevel) return 'level';
      if (this.rubies < D.rules.raceChangeCost) return 'rubies';
      this.rubies -= D.rules.raceChangeCost;
      const r = rollRace();
      const same = r.id === this.race;
      if (!same) { this.race = r.id; this.stage = 0; }
      this.raceChanges++; this.statsVersion++;
      return same ? 'same' : 'ok';
    }
    useItem(i) {
      const s = this.inventory.slots[i]; if (!s) return 'empty';
      const d = items[s.id];
      if (isEquip(d)) {
        const slot = ['Weapon', 'Armor', 'Cloak'].indexOf(d.kind);
        this.inventory.slots[i] = this.equipment[slot]; this.equipment[slot] = s;
        this.inventory.version++; this.statsVersion++;
        return 'equipped';
      }
      const sc = styleByScroll(d.id);
      if (sc) {   // pergaminho de estilo: ensina e é consumido
        if (this.knowsStyle(sc.id)) return 'style_known';
        this.inventory.removeAt(i, 1); this.styles.push(sc.id); this.styleVersion++;
        return 'style_learned';
      }
      if (d.kind === 'Potion') {
        const ok = this.buffs.apply(d.potionEffect, D.potions.magnitude[SIZES.indexOf(d.potionSize)], D.potions.duration[SIZES.indexOf(d.potionSize)]);
        if (!ok) return 'weaker';
        this.inventory.removeAt(i, 1); this.statsVersion++;
        return 'potion';
      }
      return 'unusable';
    }
    unequip(slot) {
      const s = this.equipment[slot]; if (!s) return 'empty';
      if (this.inventory.free === 0) return 'full';
      this.inventory.add(s.id, 1, s.upgrade); this.equipment[slot] = null; this.statsVersion++;
      return 'ok';
    }
    upgrade(stack, equipped) {
      const d = items[stack.id];
      if (!isEquip(d)) return 'notEquipment';
      if (stack.upgrade >= D.rules.upgradeMax) return 'max';
      const next = stack.upgrade + 1, gold = upgradeGold(d.rarity, next), mat = upgradeMaterial(next), n = upgradeCount(d.rarity, next);
      if (this.gold < gold) return 'gold';
      if (this.inventory.count(mat) < n) return 'materials';
      this.inventory.remove(mat, n); this.gold -= gold; stack.upgrade = next;
      if (equipped) this.statsVersion++;
      this.inventory.version++;
      return 'ok';
    }
    addXpGold(rep, xp, gold) {
      const before = this.level;
      rep.xp += this.gainXp(xp); this.gold += gold; rep.gold += gold;
      if (this.level > before) { rep.levels += this.level - before; this.statsVersion++; }
    }
    applyLoot(l) {
      const rep = { xp: 0, gold: 0, rubies: 0, levels: 0, received: [], lost: [], mission: null };
      this.addXpGold(rep, l.xp, l.gold);
      if (l.rubies) { this.rubies += l.rubies; rep.rubies = l.rubies; }
      for (const [id, q] of l.items) {
        const added = this.inventory.add(id, q);
        if (added) rep.received.push([id, added]);
        if (added < q) rep.lost.push([id, q - added]);
      }
      return rep;
    }
    killEnemy(level, mission, demonic) {
      const rep = this.applyLoot(enemyLoot(level, demonic, this.race));
      if (mission) {
        const done = this.missions.killed();
        if (done) { rep.mission = done; this.addXpGold(rep, done.xp, done.gold); }
      }
      return rep;
    }
    killBoss(level, demonic) { return this.applyLoot(bossLoot(level, demonic, this.race)); }
  }

  return {
    D, ATTRS, RARITIES, SIZES, EFFECTS, races, items, isEquip, potionId,
    xpToNext, enemyXp, enemyGold, bossXp, bossGold, enemyStats, bossStats, demonicStats, demonicBossRubies, demonicBehavior,
    F, computeStats, upgradeMult, upgradeGold, upgradeMaterial, upgradeCount, racialWeaponBonus, weaponProfile,
    evolutionScale, BuffSet, Combatant, MeleeBrain, BossBrain, Inventory, MissionTracker,
    regionAt, kingdomAt, Exploration, pvpAllowed, DungeonRun, enemyLoot, bossLoot, rollRace, Player, rng, STYLE, supremeHits,
  };
}
