// Confere as regras da prévia (rules.js) contra valores gerados pelo Core em C# (preview-data.json).
// Uso: node tools/preview/check-rules.mjs build/preview-data.json
import { readFileSync } from 'node:fs';
import { createRules } from './src/rules.js';

const D = JSON.parse(readFileSync(process.argv[2] || 'build/preview-data.json', 'utf8'));
const R = createRules(D);
const G = D.golden;
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } };
const near = (a, b, rel = 1e-4) => Math.abs(a - b) <= Math.max(1e-3, Math.abs(b) * rel);

check(G.xpToNext.every((v, i) => R.xpToNext(i + 1) === v), 'curva de XP igual à do Core (500 níveis)');
for (const g of G.byLevel) {
  const e = R.enemyStats(g.level), b = R.bossStats(g.level);
  check(R.enemyXp(g.level) === g.enemyXp && R.enemyGold(g.level) === g.enemyGold && R.bossXp(g.level) === g.bossXp && R.bossGold(g.level) === g.bossGold,
    'recompensas no nível ' + g.level);
  check(near(e.health, g.enemyHealth) && near(e.attack, g.enemyAttack) && near(e.defense, g.enemyDefense), 'inimigo nível ' + g.level);
  check(near(b.health, g.bossHealth) && near(b.attack, g.bossAttack) && near(b.defense, g.bossDefense), 'Boss nível ' + g.level);
  check(R.demonicBossRubies(g.level) === g.demonicBossRubies, 'rubis de Boss demoníaco nível ' + g.level);
}
for (const u of G.upgrade)
  check(R.upgradeGold(u.rarity, u.level) === u.gold && R.upgradeMaterial(u.level) === u.material && R.upgradeCount(u.rarity, u.level) === u.count
    && near(R.upgradeMult(u.level), u.mult), 'aprimoramento ' + u.rarity + ' +' + u.level);

for (const s of G.stats) {
  const p = { race: s.race, level: s.level, stage: s.stage, attrs: s.attrs };
  const eq = [s.weapon ? { id: s.weapon, upgrade: s.upgrade } : null, { id: 'arm_chain', upgrade: s.armorUpgrade }, { id: 'clk_mage', upgrade: 1 }];
  const b = new R.BuffSet();
  if (s.buffs) {
    const sz = R.SIZES.indexOf(s.strengthPotion);
    b.apply('Strength', D.potions.magnitude[sz], 60); b.apply('Speed', D.potions.magnitude[0], 60); b.apply('Resistance', D.potions.magnitude[2], 60);
  }
  const r = R.computeStats(p, eq, b);
  const bad = Object.keys(s.result).filter(k => !near(r[k], s.result[k]));
  check(bad.length === 0, 'atributos derivados ' + s.race + ' nv ' + s.level + (bad.length ? ' (' + bad.join(', ') + ': ' + bad.map(k => r[k] + ' vs ' + s.result[k]).join('; ') + ')' : ''));
}

for (const [i, g] of G.saves.entries()) {
  const p = new R.Player('Human'); p.loadSave(g.save);
  const again = new R.Player('Human'); again.loadSave(p.captureSave());
  check(JSON.stringify(again.captureSave()) === JSON.stringify(p.captureSave()) && again.stats().attack === p.stats().attack, 'save local ' + (i + 1) + ': gravar e carregar dá o mesmo personagem');
  const r = p.stats();
  const bad = Object.keys(g.result).filter(k => !near(r[k], g.result[k]));
  check(bad.length === 0 && p.race === g.save.race && p.level === g.save.level, 'save do servidor ' + (i + 1) + ' (' + g.save.race + ' nv ' + g.save.level + ') dá os mesmos atributos' + (bad.length ? ': ' + bad.join(',') : ''));
}

for (const rc of D.recipes) check(!!R.items[rc.out] && rc.in.every(([id]) => !!R.items[id]), 'receita ' + rc.id + ' na prévia');
check(Math.abs(D.powers.Human.atk - 1.7) < 1e-6, 'super evolução humana +70% exportada');
// Fase 6B: estilos e supremes
{
  const all = Object.fromEntries(D.styles.map(x => [x.sup.id, x.sup]).concat(Object.values(D.weaponSupremes).map(x => [x.id, x])));
  let same = 0; for (const [id, yaw, ex, ez, r, hit] of G.supHits) if (R.supremeHits(all[id], 0, 0, yaw, ex, ez, r) === hit) same++;
  check(same === G.supHits.length, 'supremes: geometria igual ao Core (' + same + '/' + G.supHits.length + ', ' + G.supHits.filter(x => x[5]).length + ' acertos)');
  const p = new R.Player('Human');
  check(p.style === 'boxe' && p.weaponProfile === R.STYLE.boxe.profile, 'estilo inicial Boxe decide o golpe sem arma');
  check(p.learnFromMaster('karate') === 'LevelTooLow', 'mestre exige nível (JS)');
  p.level = 20; p.gold = 900;
  check(p.learnFromMaster('karate') === 'Ok' && p.gold === 100 && p.learnFromMaster('demonic') === 'NeedScroll', 'compra de estilo igual ao Core');
  p.inventory.add('scroll_style_angelic', 1);
  const si = p.inventory.slots.findIndex(x => x && x.id === 'scroll_style_angelic');
  check(p.useItem(si) === 'style_learned' && p.knowsStyle('angelic') && p.setStyle('angelic') === 'Ok', 'pergaminho ensina estilo (JS)');
  const sv = p.captureSave(), q = new R.Player('Human'); q.loadSave(sv);
  check(q.style === 'angelic' && q.styles.length === 3, 'save de estilos ida e volta (JS)');
}

const c = new R.Combatant(100, 100, 50, 10, 5);
G.combat.forEach((g, i) => {
  let ok = true, mult = 0, out = null, dmg = 0;
  if (g.op === 'attack') { mult = c.tryAttack(null); ok = mult > 0; }
  else if (g.op === 'weapon') { mult = c.tryAttack(D.weapons[g.arg]); ok = mult > 0; }
  else if (g.op === 'tick') c.tick(parseFloat(g.arg));
  else if (g.op === 'dodge') ok = c.tryDodge();
  else if (g.op === 'sprint') ok = c.tickSprint(parseFloat(g.arg), true, true);
  else if (g.op === 'block') c.setBlocking(g.arg === '1');
  else if (g.op === 'hit') { const h = c.receiveHit(parseFloat(g.arg)); out = h.outcome; dmg = h.damage; }
  const same = ok === g.ok && near(mult, g.mult) && out === g.outcome && near(dmg, g.damage) && near(c.health, g.health) && near(c.stamina, g.stamina) && near(c.mana, g.mana);
  check(same, 'combate passo ' + i + ' (' + g.op + ' ' + (g.arg || '') + ')' + (same ? '' : ` -> js ok=${ok} mult=${mult} ${out} dmg=${dmg} hp=${c.health} st=${c.stamina} mp=${c.mana}; core ${JSON.stringify(g)}`));
});

const wrong = G.regionAt.filter(g => (R.regionAt(g.x, g.z)?.id ?? null) !== g.region || (R.kingdomAt(g.x, g.z)?.id ?? null) !== g.kingdom);
check(wrong.length === 0, 'região/reino iguais ao Core em ' + G.regionAt.length + ' pontos' + (wrong.length ? ' (ex.: ' + JSON.stringify(wrong[0]) + ')' : ''));

// Regras que não dependem de números
const run = new R.DungeonRun(D.world.dungeons[0], 1);
for (let i = 0; i < D.world.dungeons[0].areas[0]; i++) run.killed();
check(run.area === 1, 'masmorra: limpar a área abre a próxima');
while (!run.cleared) run.killed();
check(run.bossKilled() && !run.tick(179) && run.tick(2) && run.area === 0 && run.bossAlive, 'masmorra: Boss volta em 3 min e todos recomeçam');
const mt = new R.MissionTracker();
mt.accept(D.missions[0]);
check(mt.spawnsNeeded() === D.missions[0].active, 'missão: primeira leva');
mt.spawned(mt.spawnsNeeded()); mt.killed();
check(mt.spawnsNeeded() === 0, 'missão: próxima leva só depois da atual');

// Fluxo de aceite no JS também
const p = R.Player.createNew();
let guard = 0;
while (p.level < 3 && guard++ < 1000) p.killEnemy(1, false, false);
check(p.level === 3 && p.unspent === 15 && p.allocate(0, 15) && p.unspent === 0, 'prévia: subir de nível e distribuir pontos');
p.inventory.remove(p.raceDef.gem, p.ownGems);
p.inventory.add(p.raceDef.gem, 5);
check(p.evolve() === 'ok' && p.stage === 1 && p.ownGems === 0, 'prévia: evoluir com joias');

console.log(`Prévia x Core: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
