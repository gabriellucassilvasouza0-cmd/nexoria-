// Nexoria — prévia jogável no navegador (Three.js). Usa as regras de rules.js e os dados exportados do Core.
import * as THREE from 'three';
import { createRules } from './rules.js';
import { createUI } from './ui.js';
import { createNet } from './net.js';
import { createModels } from './models.js';
import { decorate } from './scenery.js';
import { createGear } from './gear.js';

// Online só quando a página é servida pelo servidor Nexoria (ele injeta essa marca no index.html).
const store = { get: k => { try { return localStorage.getItem(k); } catch (e) { return null; } }, set: (k, v) => { try { localStorage.setItem(k, v); } catch (e) { /* sem espaço */ } },
  del: k => { try { localStorage.removeItem(k); } catch (e) { /* ignora */ } } };
// Fase 7: "jogar offline" na página do servidor usa o personagem baixado (base assinada) e sincroniza depois
let OFFMODE = false; try { OFFMODE = sessionStorage.getItem('nx.mode') === 'offline'; } catch (e) { /* ignora */ }
const ONLINE = !!window.NX_SERVER && !OFFMODE;
const SAVE_KEY = OFFMODE ? 'nx.offsave' : 'nx.local';

const $ = id => document.getElementById(id);
const boot = (pct, msg) => { $('bootBar').style.width = pct + '%'; if (msg) $('bootMsg').textContent = msg; };

main().catch(err => {
  console.error(err);
  boot(100, (window.__nxBootFail || 'Error: {0}').replace('{0}', err && err.message ? err.message : err));
});

// ---------------- Idiomas ----------------
function pickLanguage(list) {
  let saved = null; try { saved = localStorage.getItem('nx.lang'); } catch (e) { /* sem armazenamento */ }
  const byCode = c => list.find(l => l.code === c);
  if (saved && byCode(saved)) return byCode(saved);
  for (const sys of (navigator.languages || [navigator.language || 'en'])) {   // mesma regra do Languages.Match (C#)
    const low = String(sys).toLowerCase().replace('_', '-');
    const exact = list.find(l => l.code.toLowerCase() === low); if (exact) return exact;
    if (low.startsWith('zh')) return byCode(/tw|hk|mo|hant/.test(low) ? 'zh-Hant' : 'zh-Hans');
    if (low.startsWith('fil')) return byCode('tl');
    const prim = low.split('-')[0];
    if (prim === 'pa' && low.includes('arab')) return byCode('pnb');
    const m = list.find(l => l.code.toLowerCase().split('-')[0] === prim); if (m) return m;
  }
  return byCode('en');
}
function applyLanguage(lang, T, list) {
  document.documentElement.lang = lang.code;
  document.documentElement.dir = lang.rtl ? 'rtl' : 'ltr';
  window.__nxBootFail = T('boot.fail');
  if (lang.font) {   // fonte Noto do alfabeto (servida pelo jsDelivr; sem ela o navegador usa a fonte do sistema)
    const link = document.createElement('link'); link.rel = 'stylesheet';
    link.href = 'https://cdn.jsdelivr.net/npm/@fontsource/' + lang.font + '/index.css';
    document.head.appendChild(link);
    const fam = lang.font.split('-').map(w => w[0].toUpperCase() + w.slice(1)).join(' ');
    document.body.style.fontFamily = `Figtree, '${fam}', system-ui, sans-serif`;
    document.documentElement.style.setProperty('--nx-script-font', `'${fam}'`);
  }
  for (const el of document.querySelectorAll('[data-t]')) el.textContent = T(el.dataset.t);
  for (const el of document.querySelectorAll('[data-tp]')) el.placeholder = T(el.dataset.tp);
  for (const el of document.querySelectorAll('[data-ta]')) el.setAttribute('aria-label', T(el.dataset.ta));
  for (const sel of document.querySelectorAll('select.langSel')) fillLangSelect(sel, lang, list);
}
function fillLangSelect(sel, lang, list) {
  sel.innerHTML = list.map(l => `<option value="${l.code}"${l.code === lang.code ? ' selected' : ''}>${l.name}</option>`).join('');
  sel.onchange = () => { try { localStorage.setItem('nx.lang', sel.value); } catch (e) { /* sem armazenamento */ } location.reload(); };
}
window.__nxFillLang = fillLangSelect;

async function main() {
  boot(10, '…');
  const D = await fetch('data/preview-data.json').then(r => { if (!r.ok) throw new Error('data ' + r.status); return r.json(); });
  // Idioma (Fase 8): escolha salva > idioma do sistema > inglês. Texto que faltar cai no inglês e depois no português.
  const LANG = pickLanguage(D.languages);
  const L = await fetch('data/lang/' + LANG.code + '.json').then(r => r.ok ? r.json() : fetch('data/pt-BR.json').then(x => x.json()));
  const T = (key, ...a) => (L[key] ?? key).replace(/\{(\d+)\}/g, (m, i) => (a[i] ?? m));
  applyLanguage(LANG, T, D.languages);
  boot(15, T('boot.loading'));
  const R = createRules(D);
  const W = D.world;
  boot(40, T('boot.building'));

  // ---------------- Cena ----------------
  const canvas = $('view');
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(60, 1, 0.1, 700);
  const skyHuman = new THREE.Color('#b9d3e0'), skyElf = new THREE.Color('#3b5d74'), skyDungeon = new THREE.Color('#120d16');
  scene.background = skyHuman.clone();
  scene.fog = new THREE.Fog(skyHuman.clone(), 70, 300);
  const hemi = new THREE.HemisphereLight(0xfff1d8, 0x324c3e, 2.2);
  scene.add(hemi);
  const sun = new THREE.DirectionalLight(0xffe2b8, 2.4);
  sun.position.set(-80, 140, 60);
  scene.add(sun);

  const mats = new Map();
  const mat = (color, opts = {}) => {
    const key = color + JSON.stringify(opts);
    if (!mats.has(key)) mats.set(key, new THREE.MeshLambertMaterial({ color, ...opts }));
    return mats.get(key);
  };
  const box = (w, h, d, color, x, y, z, parent = scene) => {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat(color)); m.position.set(x, y, z); parent.add(m); return m;
  };
  let seed = 20261204;
  const srand = () => { seed = (seed + 0x6D2B79F5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };

  // Chão: uma placa por região, com a cor do lugar
  const regionColor = {
    village_valtena: '#cdb791', fields_valtena: '#93b15c', ashen_woods: '#617361', old_quarry: '#a0968a',
    hidden_grotto: '#55516a', lunaris_border: '#4f9187', village_lunaris: '#bcd9d2', lunaris_woods: '#3f717a',
  };
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(3000, 3000), mat('#24342c'));
  ground.rotation.x = -Math.PI / 2; ground.position.y = -0.06; scene.add(ground);
  // (o chão de cada região, com manchas de cor, é montado em scenery.js)
  // No Three.js o "norte" (z do Core) vira -z da cena.
  const toScene = (x, z) => new THREE.Vector3(x, 0, -z);

  function road(x1, z1, x2, z2, w = 5, color = '#bba277') {
    const a = toScene(x1, z1), b = toScene(x2, z2), len = a.distanceTo(b);
    const m = new THREE.Mesh(new THREE.PlaneGeometry(w, len), mat(color));
    m.rotation.x = -Math.PI / 2; m.rotation.z = -Math.atan2(b.x - a.x, -(b.z - a.z));
    m.position.set((a.x + b.x) / 2, 0.04, (a.z + b.z) / 2); scene.add(m);
  }
  road(0, -150, 0, 390);
  for (const d of W.dungeons) {
    const v = W.regions.find(r => r.id === d.village).bounds;
    road((v.minX + v.maxX) / 2, (v.minZ + v.maxZ) / 2, d.x, d.z, 3, '#a89068');
  }

  // Fronteira entre os reinos: um arco de pedra sobre a estrada (sem portal)
  const border = W.kingdoms[1].bounds.minZ;
  box(1.6, 9, 1.6, '#8d8a82', -5, 4.5, -border); box(1.6, 9, 1.6, '#8d8a82', 5, 4.5, -border); box(12, 1.4, 2, '#7d7a72', 0, 9.4, -border);
  for (let x = -150; x <= 150; x += 15) if (Math.abs(x) > 10) box(1, 2.2, 1, '#7c8a86', x, 1.1, -border);

  // Árvores e pedras (instanciadas para rodar bem no celular)
  const blocked = (x, z) => {
    if (Math.abs(x) < 7) return true;
    for (const r of W.regions) if (r.kind !== 'Wild') { const b = r.bounds; if (x > b.minX - 6 && x < b.maxX + 6 && z > b.minZ - 6 && z < b.maxZ + 6) return true; }
    for (const d of W.dungeons) if ((d.x - x) ** 2 + (d.z - z) ** 2 < 144) return true;
    for (const s of W.spawns) if ((s.x - x) ** 2 + (s.z - z) ** 2 < (s.radius * 0.7) ** 2) return true;
    if ((W.missionX - x) ** 2 + (W.missionZ - z) ** 2 < 150) return true;
    for (const fb of W.fieldBosses) if ((fb.x - x) ** 2 + (fb.z - z) ** 2 < 300) return true;
    return Math.abs(z - border) < 4;
  };
  function forest(regionIds, count, trunkColor, crownColor, crownGeo, trunkH) {
    const pts = [];
    const rs = W.regions.filter(r => regionIds.includes(r.id));
    let guard = 0;
    while (pts.length < count && guard++ < count * 20) {
      const r = rs[Math.floor(srand() * rs.length)], b = r.bounds;
      const x = b.minX + srand() * (b.maxX - b.minX), z = b.minZ + srand() * (b.maxZ - b.minZ);
      if (R.regionAt(x, z) !== r || blocked(x, z)) continue;
      pts.push([x, z, 0.8 + srand() * 0.6]);
    }
    const trunks = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.25, 0.35, trunkH, 6), mat(trunkColor), pts.length);
    const crowns = new THREE.InstancedMesh(crownGeo, mat(crownColor), pts.length);
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), s = new THREE.Vector3();
    pts.forEach(([x, z, k], i) => {
      s.set(k, k, k);
      m4.compose(new THREE.Vector3(x, trunkH * k / 2, -z), q, s); trunks.setMatrixAt(i, m4);
      m4.compose(new THREE.Vector3(x, trunkH * k + 1.4 * k, -z), q, s); crowns.setMatrixAt(i, m4);
    });
    // segunda camada de copa, menor e mais clara: árvore com volume em vez de um cone só
    const top = new THREE.InstancedMesh(crownGeo, mat(new THREE.Color(crownColor).offsetHSL(0, 0.04, 0.08).getStyle()), pts.length);
    pts.forEach(([x, z, k], i) => { s.set(k * 0.62, k * 0.62, k * 0.62); m4.compose(new THREE.Vector3(x, trunkH * k + 3.1 * k, -z), q, s); top.setMatrixAt(i, m4); });
    scene.add(trunks, crowns, top);
  }
  forest(['ashen_woods'], 260, '#4a3d33', '#4f5f4c', new THREE.ConeGeometry(1.8, 4.2, 7), 2.2);
  forest(['fields_valtena'], 70, '#5a4632', '#6f9a45', new THREE.SphereGeometry(1.9, 8, 6), 2.4);
  forest(['lunaris_border', 'lunaris_woods'], 320, '#e6eeea', '#5fb3a6', new THREE.ConeGeometry(1.6, 5.2, 6), 3.2);
  {
    const rocks = []; let guard = 0; const q = W.regions.find(r => r.id === 'old_quarry').bounds;
    while (rocks.length < 90 && guard++ < 2000) { const x = q.minX + srand() * (q.maxX - q.minX), z = q.minZ + srand() * (q.maxZ - q.minZ); if (!blocked(x, z)) rocks.push([x, z, 0.8 + srand() * 2.2]); }
    const im = new THREE.InstancedMesh(new THREE.DodecahedronGeometry(1, 0), mat('#8a8278', { flatShading: true }), rocks.length);
    const m4 = new THREE.Matrix4(), e = new THREE.Euler();
    rocks.forEach(([x, z, k], i) => { m4.compose(new THREE.Vector3(x, k * 0.5, -z), new THREE.Quaternion().setFromEuler(e.set(srand() * 3, srand() * 3, 0)), new THREE.Vector3(k, k * 0.8, k)); im.setMatrixAt(i, m4); });
    scene.add(im);
  }

  // Vilas
  function village(regionId, style) {
    const b = W.regions.find(r => r.id === regionId).bounds, c = toScene((b.minX + b.maxX) / 2, (b.minZ + b.maxZ) / 2);
    const g = new THREE.Group(); g.position.copy(c); scene.add(g);
    if (style === 'human') {
      const f = new THREE.Mesh(new THREE.CylinderGeometry(2.6, 3, 0.9, 16), mat('#9a948a')); f.position.y = 0.45; g.add(f);
      const w = new THREE.Mesh(new THREE.CylinderGeometry(2.2, 2.2, 0.1, 16), mat('#5aa9d6')); w.position.y = 0.92; g.add(w);
      for (let i = 0; i < 8; i++) {
        const a = i / 8 * Math.PI * 2 + Math.PI / 8, h = new THREE.Group();   // casas fora das estradas
        h.position.set(Math.cos(a) * 15, 0, Math.sin(a) * 15); h.rotation.y = -a + Math.PI / 2;
        const walls = new THREE.Mesh(new THREE.BoxGeometry(5, 3.2, 4), mat('#eadcc0')); walls.position.y = 1.6; h.add(walls);
        const roof = new THREE.Mesh(new THREE.ConeGeometry(4, 2.4, 4), mat('#a9573f')); roof.position.y = 4.4; roof.rotation.y = Math.PI / 4; h.add(roof);
        const door = new THREE.Mesh(new THREE.BoxGeometry(1, 1.8, 0.1), mat('#5a3a28')); door.position.set(0, 0.9, 2.02); h.add(door);
        g.add(h);
      }
    } else {
      const f = new THREE.Mesh(new THREE.CylinderGeometry(1.2, 1.6, 3, 8), mat('#d8ece6')); f.position.y = 1.5; g.add(f);
      const orb = new THREE.Mesh(new THREE.SphereGeometry(0.9, 12, 8), new THREE.MeshBasicMaterial({ color: '#bff5ea' })); orb.position.y = 3.6; g.add(orb);
      for (let i = 0; i < 6; i++) {
        const a = i / 6 * Math.PI * 2, t = new THREE.Group(); t.position.set(Math.cos(a) * 14, 0, Math.sin(a) * 14);
        const body = new THREE.Mesh(new THREE.CylinderGeometry(2, 2.3, 6, 10), mat('#e8f1ee')); body.position.y = 3; t.add(body);
        const roof = new THREE.Mesh(new THREE.ConeGeometry(2.6, 4.5, 10), mat('#3f8f8a')); roof.position.y = 8.2; t.add(roof);
        g.add(t);
      }
    }
    // marcos nos cantos da vila (zona segura)
    for (const [x, z] of [[b.minX, b.minZ], [b.maxX, b.minZ], [b.minX, b.maxZ], [b.maxX, b.maxZ]]) {
      box(0.4, 3.2, 0.4, '#6b5a48', x, 1.6, -z);
      box(1.4, 0.9, 0.08, style === 'human' ? '#3f8f6f' : '#8fd6b8', x, 2.7, -z);
    }
  }
  village('village_valtena', 'human');
  village('village_lunaris', 'elf');
  const sceneryFx = decorate({ THREE, scene, W, R, srand, mat, blocked, toScene });

  // ---------------- NPCs das vilas ----------------
  // Missões: cada vila tem o seu NPC (missões do próprio reino). Loja de teste: grátis por enquanto (só no modo offline).
  const npcs = [];
  function npc(villageId, kingdom, kind, look, angle, nameKey) {
    const b = W.regions.find(r => r.id === villageId).bounds, c = toScene((b.minX + b.maxX) / 2, (b.minZ + b.maxZ) / 2);
    const g = MD.track(MD.humanoid(look));
    g.position.set(c.x + Math.cos(angle) * 4.6, 0, c.z + Math.sin(angle) * 4.6);
    g.rotation.y = Math.atan2(c.x - g.position.x, c.z - g.position.z);
    const tag = label(T(nameKey), '#1b0d06', kind === 'shop' ? '#8fd6b8' : kind === 'styles' ? '#ff9a7a' : '#ffd84a', 0.7); tag.position.y = 2.6; g.add(tag);
    if (kind === 'missions') { const ex = new THREE.Mesh(new THREE.OctahedronGeometry(0.18, 0), new THREE.MeshBasicMaterial({ color: '#ffd84a' })); ex.position.y = 3.25; ex.scale.y = 1.6; g.add(ex); g.userData.spin = ex; }
    scene.add(g);
    npcs.push({ g, kind, kingdom, nameKey });
  }


  // Etiquetas em texto (placas) feitas em canvas
  function label(text, color = '#f1f5f0', bg = 'rgba(11,31,26,.82)', scale = 1) {
    const c = document.createElement('canvas'), ctx = c.getContext('2d');
    ctx.font = '600 44px Figtree, sans-serif';
    const w = Math.ceil(ctx.measureText(text).width) + 40;
    c.width = w; c.height = 72;
    ctx.font = '600 44px Figtree, sans-serif'; ctx.fillStyle = bg; ctx.beginPath();
    if (ctx.roundRect) ctx.roundRect(0, 0, w, 72, 18); else ctx.rect(0, 0, w, 72);
    ctx.fill();
    ctx.fillStyle = color; ctx.textBaseline = 'middle'; ctx.fillText(text, 20, 38);
    const tex = new THREE.CanvasTexture(c); tex.colorSpace = THREE.SRGBColorSpace;
    const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, depthWrite: false }));
    s.scale.set(w / 72 * 1.1 * scale, 1.1 * scale, 1);
    return s;
  }

  // Entradas de masmorra
  const entrances = W.dungeons.map(d => {
    const g = new THREE.Group(); g.position.copy(toScene(d.x, d.z)); scene.add(g);
    { // a entrada olha para a vila dela
      const vb = W.regions.find(r => r.id === d.village).bounds, v = toScene((vb.minX + vb.maxX) / 2, (vb.minZ + vb.maxZ) / 2);
      g.rotation.y = Math.atan2(v.x - g.position.x, v.z - g.position.z);
    }
    const stone = d.village === 'village_lunaris' ? '#9fb7b2' : '#6f6a63';
    box(1.3, 5, 1.3, stone, -2.4, 2.5, 0, g); box(1.3, 5, 1.3, stone, 2.4, 2.5, 0, g); box(6.2, 1.1, 1.6, stone, 0, 5.4, 0, g);
    const portal = new THREE.Mesh(new THREE.PlaneGeometry(3.6, 4.6), new THREE.MeshBasicMaterial({ color: '#2a1638', side: THREE.DoubleSide }));
    portal.position.y = 2.4; g.add(portal);
    const sign = label(T('rank.' + d.rank), '#1b0d06', '#ff8a5b', 1.2); sign.position.y = 7; g.add(sign);
    const name = label(T('dungeon.' + d.id + '.name'), '#f1f5f0', 'rgba(11,31,26,.82)', 0.9); name.position.y = 8.4; name.visible = false; g.add(name);
    return { def: d, group: g, name };
  });

  // Gruta secreta
  {
    const gb = W.regions.find(r => r.kind === 'Secret').bounds, c = toScene((gb.minX + gb.maxX) / 2, (gb.minZ + gb.maxZ) / 2);
    for (let i = 0; i < 10; i++) { const a = i / 10 * Math.PI * 2; const r = new THREE.Mesh(new THREE.DodecahedronGeometry(2.2, 0), mat('#4b475a', { flatShading: true })); r.position.set(c.x + Math.cos(a) * 13, 1.2, c.z + Math.sin(a) * 13); scene.add(r); }
    const crystal = new THREE.Mesh(new THREE.OctahedronGeometry(1.4), new THREE.MeshBasicMaterial({ color: '#7ff0ff' })); crystal.position.set(c.x, 2.4, c.z); scene.add(crystal);
  }

  // Área de missões
  // (as missões não usam mais um círculo fixo: os inimigos nascem espalhados pela região da missão)

  boot(65, 'Chamando inimigos…');

  // ---------------- Modelos ----------------
  const capsule = (r, len, color, o = {}) => new THREE.Mesh(new THREE.CapsuleGeometry(r, len, 4, 10), mat(color, o));
  const sphere = (r, color, o = {}) => new THREE.Mesh(new THREE.SphereGeometry(r, 12, 10), mat(color, o));
  const cone = (r, h, color, seg = 8) => new THREE.Mesh(new THREE.ConeGeometry(r, h, seg), mat(color));
  // Personagens e monstros articulados (pernas, braços, rosto, cabelo) — ver models.js
  const MD = createModels(THREE);
  const KINDS = Object.fromEntries(Object.entries(MD.KINDS).map(([k, f]) => [k, () => MD.track(f())]));
  const playerModel = (race, female) => MD.track(MD.playerModel(race, female));
  const bossHumanoid = (shirt, skin) => MD.track(MD.humanoid({ skin, shirt, pants: '#2a2230', scale: 2.2, hair: 'spiky', hairColor: '#1a1418', angry: true, eyeGlow: '#ffb347' }));

  // Armas detalhadas, armaduras no corpo e Bosses de masmorra — ver gear.js
  const GR = createGear(THREE, MD);
  const weaponModel = (type, id) => GR.weaponModel(type, id);


  // Barra de vida sobre inimigos
  const barBg = new THREE.MeshBasicMaterial({ color: '#000000', transparent: true, opacity: 0.55, depthTest: false });
  function hpBar(height) {
    const g = new THREE.Group();
    const bg = new THREE.Mesh(new THREE.PlaneGeometry(1.2, 0.14), barBg); g.add(bg);
    const fg = new THREE.Mesh(new THREE.PlaneGeometry(1.16, 0.1), new THREE.MeshBasicMaterial({ color: '#e5534b', depthTest: false })); fg.position.z = 0.001; g.add(fg);
    g.position.y = height; g.renderOrder = 10; g.userData.fg = fg; g.visible = false;
    return g;
  }

  // Inimigo controlado pelo servidor (só aparência; vida em %)
  function makeNetEnemy(kind, level, demonic, x, z, flags = 0) {
    const bossOf = kind.startsWith('boss:') ? kind.slice(5) : null;
    const mesh = (bossOf && GR.bossModel(bossOf)) || (KINDS[kind] || KINDS.bandit)();
    if (bossOf) mesh.userData.baseScale = mesh.scale.x;
    if (flags & 8192) {   // inimigo da sua missão
      const mk = new THREE.Mesh(new THREE.OctahedronGeometry(0.22, 0), new THREE.MeshBasicMaterial({ color: '#ffd84a', depthTest: false }));
      mk.position.y = 3.1; mk.renderOrder = 12; mk.userData.keep = true; mesh.add(mk);
    }
    if (demonic) {
      const aura = new THREE.Mesh(new THREE.TorusGeometry(0.8, 0.07, 6, 24), new THREE.MeshBasicMaterial({ color: '#b04dff' }));
      aura.userData.keep = true; aura.rotation.x = Math.PI / 2; aura.position.y = 0.1; mesh.add(aura);
      for (const sx of [-0.18, 0.18]) { const h = cone(0.07, 0.35, '#2a0f10', 5); h.userData.keep = true; h.position.set(sx, 2.15, 0); mesh.add(h); }
    }
    mesh.position.set(x, 0, z);
    if (kind === 'giant_orc') mesh.userData.hand.add(GR.weaponModel('Axe', 'lgd_giant_axe'));
    const bar = hpBar(bossOf ? 5.5 : kind === 'giant_orc' ? 2.6 : kind === 'brute' ? 3 : 2.5); if (bossOf) bar.scale.setScalar(2); mesh.add(bar);
    scene.add(mesh);
    const u = {
      type: bossOf ? 'boss' : 'enemy', nameKey: bossOf ? 'boss.' + bossOf : undefined, net: true, kind, level, demonic, mesh, bar, body: { health: 100, maxHealth: 100, dead: false },
      radius: bossOf ? 1.4 : kind === 'brute' || kind === 'thorn_beast' ? 0.8 : 0.55, alive: true, active: true, dungeon: null, tint: null, flags: 0, mission: !!(flags & 8192),
      furyUsed: 0, furyTotal: 1,
    };
    units.push(u);
    return u;
  }
  function netEnemyLook(u) {
    const d = u.mesh.position.distanceTo(P.pos);
    u.bar.visible = d < 32 && u.body.health < 100;
    if (u.bar.visible) { u.bar.quaternion.copy(camera.quaternion).premultiply(u.mesh.quaternion.clone().invert()); const fg = u.bar.userData.fg; fg.scale.x = Math.max(0.001, u.body.health / 100); fg.position.x = -0.58 * (1 - fg.scale.x); }
    const f = u.flags;
    tint(u, f & 256 ? '#ffffff' : f & 128 ? '#69e3ff' : f & 16 ? '#ffe066' : null);
  }

  // ---------------- Unidades ----------------
  const units = [];   // inimigos e Bosses
  const tmpV = new THREE.Vector3();

  function setColor(group, color) {
    group.traverse(o => { if (o.isMesh && o.material && o.material.color && !o.userData.keep) { if (!o.userData.base) o.userData.base = o.material; o.material = color ? mat(color) : o.userData.base; } });
  }

  function makeEnemy(kind, level, x, z, opts = {}) {
    const demonic = opts.noDemonic ? false : R.rng.roll(D.demonic.spawnChance);
    let s = R.enemyStats(level);
    if (kind === 'brute') s = { health: s.health * 1.6, attack: s.attack * 1.3, defense: s.defense };
    if (demonic) s = R.demonicStats(s);
    const mesh = (KINDS[kind] || KINDS.bandit)();
    if (demonic) {
      const aura = new THREE.Mesh(new THREE.TorusGeometry(0.8, 0.07, 6, 24), new THREE.MeshBasicMaterial({ color: '#b04dff' }));
      aura.userData.keep = true; aura.rotation.x = Math.PI / 2; aura.position.y = 0.1; mesh.add(aura);
      for (const sx of [-0.18, 0.18]) { const h = cone(0.07, 0.35, '#2a0f10', 5); h.userData.keep = true; h.position.set(sx, 2.15, 0); mesh.add(h); }
    }
    const pos = toScene(x, z);
    mesh.position.copy(pos);
    const bar = hpBar(kind === 'brute' ? 3 : 2.5); mesh.add(bar);
    if (opts.mission) {   // ponto amarelo: inimigo da sua missão (visível de longe)
      const mk = new THREE.Mesh(new THREE.OctahedronGeometry(0.22, 0), new THREE.MeshBasicMaterial({ color: '#ffd84a', depthTest: false }));
      mk.position.y = 3.1; mk.renderOrder = 12; mk.userData.keep = true; mesh.add(mk);
    }
    scene.add(mesh);
    const e = {
      type: 'enemy', kind, level, demonic, mesh, bar, home: pos.clone(), body: new R.Combatant(s.health, 100, 0, s.attack, s.defense),
      brain: new R.MeleeBrain(), radius: kind === 'brute' || kind === 'thorn_beast' ? 0.8 : 0.55, speed: kind === 'wolf' ? 4.6 : 3.4,
      stun: 0, flash: 0, respawn: 0, alive: true, active: true, mission: !!opts.mission, dungeon: opts.dungeon || null, area: opts.area ?? -1,
      tint: null,
    };
    units.push(e);
    return e;
  }

  function makeBoss(nameKey, level, x, z, opts = {}) {
    const s = R.bossStats(level);
    let mesh;
    if (nameKey === 'boss.stone_guardian') {
      mesh = new THREE.Group();
      const b = new THREE.Mesh(new THREE.DodecahedronGeometry(1.6, 0), mat('#7d7a72', { flatShading: true })); b.position.y = 2.4; mesh.add(b);
      const h = new THREE.Mesh(new THREE.DodecahedronGeometry(0.8, 0), mat('#8d8a82', { flatShading: true })); h.position.y = 4.3; mesh.add(h);
      for (const sx of [-1.7, 1.7]) { const a = new THREE.Mesh(new THREE.BoxGeometry(0.8, 2.2, 0.8), mat('#6d6a62')); a.position.set(sx, 2.1, 0); mesh.add(a); }
      const eye = new THREE.Mesh(new THREE.BoxGeometry(0.7, 0.14, 0.05), new THREE.MeshBasicMaterial({ color: '#ffb347' })); eye.userData.keep = true; eye.position.set(0, 4.4, 0.75); mesh.add(eye);
    } else if (opts.dungeonId && (mesh = GR.bossModel(opts.dungeonId))) {
      // cada masmorra tem seu próprio Boss (visual em gear.js)
    } else {
      const c = opts.color || '#5a3a6a';
      mesh = bossHumanoid(c, opts.skin || '#c9b8a8');
      const crown = cone(0.17, 0.2, '#e0b84a', 6); crown.userData.keep = true; crown.position.y = 0.27; mesh.userData.head.add(crown);
    }
    const pos = toScene(x, z); mesh.position.copy(pos); mesh.userData.baseScale = mesh.scale.x;
    const bar = hpBar(5.5); bar.scale.setScalar(2); mesh.add(bar);
    scene.add(mesh);
    const b = {
      type: 'boss', nameKey, level, demonic: false, mesh, bar, home: pos.clone(), body: new R.Combatant(s.health, 100, 0, s.attack, s.defense),
      brain: new R.BossBrain(), radius: 1.4, speed: 3, furyUsed: 0, furyTotal: 1, respawn: 0, respawnTime: opts.respawnTime || 180,
      alive: true, active: true, dungeon: opts.dungeon || null, flash: 0, lastAction: 'Idle', base: s, baseScale: mesh.scale.x,
    };
    units.push(b);
    return b;
  }

  function removeUnit(u) {
    scene.remove(u.mesh);
    const i = units.indexOf(u); if (i >= 0) units.splice(i, 1);
  }

  // Inimigos do mundo: offline, criados aqui; online, quem cria e move é o servidor
  if (!ONLINE) for (const sg of W.spawns) {
    for (let i = 0; i < sg.count; i++) {
      const a = srand() * Math.PI * 2, r = Math.sqrt(srand()) * sg.radius;
      const lvl = sg.minLevel + Math.floor(srand() * (sg.maxLevel - sg.minLevel + 1));
      makeEnemy(sg.kind, lvl, sg.x + Math.cos(a) * r, sg.z + Math.sin(a) * r);
    }
  }
  const fieldBosses = ONLINE ? [] : W.fieldBosses.map(fb => makeBoss(fb.id, fb.level, fb.x, fb.z, { respawnTime: fb.respawn }));

  boot(80, T('boot.race'));

  // NPCs só depois dos modelos existirem
  {   // NPC de missões: offline e online (online quem confere a vila é o servidor). Loja de teste só offline.
    npc('village_valtena', 'Human', 'missions', { female: true, skin: '#e8b48f', shirt: '#9a3a2a', pants: '#3a2a20', skirt: '#7a2a20', hair: 'pony', hairColor: '#6a3a1a', eyes: '#3a5a8a', trim: '#d8b45a' }, Math.PI * 0.75, 'npc.missions_human');
    if (!ONLINE) npc('village_valtena', 'Human', 'shop', { female: true, skin: '#f0c4a0', shirt: '#2f6f5a', pants: '#2a3a30', skirt: '#24584a', hair: 'bun', hairColor: '#a0522d', eyes: '#2f5a3a' }, Math.PI * 1.25, 'npc.shop');
    npc('village_lunaris', 'Elficardia', 'missions', { female: true, skin: '#f6dcc2', shirt: '#2f7f78', pants: '#204a40', skirt: '#245f5a', hair: 'long', hairColor: '#e9e0b0', eyes: '#2f8f5f', trim: '#d8b45a' }, Math.PI * 0.75, 'npc.missions_elf');
    // Mestres de estilos de luta (offline e online; online o servidor confere a vila e cobra)
    npc('village_valtena', 'Human', 'styles', { skin: '#d9a27c', shirt: '#f2efe6', pants: '#2a2a2a', hair: 'short', hairColor: '#1a1a1a', eyes: '#3a2a1a', trim: '#c0392b' }, Math.PI * 0.25, 'npc.styles_human');
    npc('village_lunaris', 'Elficardia', 'styles', { skin: '#f6dcc2', shirt: '#2f5f78', pants: '#1a2a3a', hair: 'long', hairColor: '#dfe8f0', eyes: '#2f8f8f', trim: '#7affd6' }, Math.PI * 0.25, 'npc.styles_elf');
    if (!ONLINE) npc('village_lunaris', 'Elficardia', 'shop', { female: true, skin: '#f6dcc2', shirt: '#5a3a7a', pants: '#2a2040', skirt: '#4a2a6a', hair: 'pony', hairColor: '#c9d8f0', eyes: '#5a3a9a' }, Math.PI * 1.25, 'npc.shop');
  }
  // ---------------- Jogador ----------------
  const st = R.Player.createNew();
  let loadedSave = false;
  if (!ONLINE) {   // offline: continua o personagem salvo neste aparelho
    const raw = store.get(SAVE_KEY);
    if (raw) { try { st.loadSave(JSON.parse(raw)); loadedSave = true; } catch (e) { console.warn('save local inválido', e); } }
  }
  const P = {
    st, body: new R.Combatant(1, 1, 1, 1, 0), stats: null, statsVersion: -1, mesh: null, weaponMesh: null, weaponId: null,
    pos: toScene(W.spawnX, W.spawnZ), facing: Math.PI, vy: 0, dodgeLeft: 0, dodgeDir: new THREE.Vector3(), dead: 0, flash: 0, swing: 0,
    dungeon: null, autoAim: true, pw: { supCd: 0, formCd: 0, formLeft: 0, armCd: 0, flying: false }, formOnline: false, alt: 0, flyOnline: false,
  };
  function buildPlayerMesh() {
    if (P.mesh) scene.remove(P.mesh);
    P.mesh = playerModel(st.race, st.female); P.mesh.userData.race = st.race; P.mesh.userData.female = st.female; scene.add(P.mesh); P.weaponId = null; P.gearKey = null;
  }
  function refreshStats(refill) {
    P.stats = st.stats();
    if (P.pw.formLeft > 0 || P.formOnline) {   // super evolução ativa: bônus da raça
      const f = D.powers[st.race]; P.stats = Object.assign({}, P.stats, { attack: P.stats.attack * f.atk, magicPower: P.stats.magicPower * f.atk, defense: P.stats.defense * f.def,
        magicResist: P.stats.magicResist * f.def, maxHealth: P.stats.maxHealth * f.hp, moveSpeed: P.stats.moveSpeed * f.spd });
    }
    if ((P.pw && P.pw.flying) || P.flyOnline) P.stats = Object.assign({}, P.stats, { moveSpeed: P.stats.moveSpeed * D.flight.speed });   // voo: +30% de velocidade
    P.body.rebase(P.stats.maxHealth, P.stats.maxStamina, P.stats.maxMana, P.stats.attack, P.stats.defense, refill);
    P.statsVersion = st.statsVersion;
  }
  buildPlayerMesh();
  refreshStats(true);

  // ---------------- Masmorras ----------------
  const runs = new Map();   // id -> { def, run, x0, built, units, doors }
  const SECTION = { start: 16, area: 34, boss: 40 };
  function dungeonLayout(def) {
    const idx = W.dungeons.indexOf(def), x0 = 1200 + idx * 120;
    const bounds = [0, SECTION.start];
    for (let i = 0; i < def.areas.length; i++) bounds.push(bounds[bounds.length - 1] + SECTION.area);
    bounds.push(bounds[bounds.length - 1] + SECTION.boss);
    return { x0, bounds };   // bounds[k] = z (em metros, "norte" do Core) de cada divisória
  }
  function buildDungeon(def) {
    const info = buildDungeonGeometry(def, dungeonLayout(def).x0);
    info.run = new R.DungeonRun(def, 1);
    spawnDungeonUnits(info);
    runs.set(def.id, info);
    return info;
  }
  // Só o cenário (chão, paredes, tochas, portas, ponto de saída). Online o x0 vem do servidor (instância do grupo).
  const geoCache = new Map();
  function buildDungeonGeometry(def, x0) {
    const key = def.id + '@' + x0;
    if (geoCache.has(key)) return geoCache.get(key);
    const lay = { x0, bounds: dungeonLayout(def).bounds }, total = lay.bounds[lay.bounds.length - 1];
    const elf = def.village === 'village_lunaris';
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(20, total), mat(elf ? '#203a3e' : '#2b2630'));
    floor.rotation.x = -Math.PI / 2; floor.position.set(x0, 0.01, -total / 2); scene.add(floor);
    const wallC = elf ? '#4d6f70' : '#4a4048';
    box(1, 6, total, wallC, x0 - 10.5, 3, -total / 2); box(1, 6, total, wallC, x0 + 10.5, 3, -total / 2);
    box(22, 6, 1, wallC, x0, 3, 0.5); box(22, 6, 1, wallC, x0, 3, -total - 0.5);
    for (let z = 6; z < total; z += 10) for (const s of [-1, 1]) { const t = new THREE.Mesh(new THREE.BoxGeometry(0.3, 0.5, 0.3), new THREE.MeshBasicMaterial({ color: elf ? '#8ff0e0' : '#ffb347' })); t.position.set(x0 + s * 9.9, 3.2, -z); scene.add(t); }
    const doors = [];
    for (let k = 1; k < lay.bounds.length - 1; k++) { const d = box(20, 5, 0.8, '#6a4a2e', x0, 2.5, -lay.bounds[k]); doors.push(d); }
    const pad = new THREE.Mesh(new THREE.RingGeometry(1.4, 2, 32), new THREE.MeshBasicMaterial({ color: '#8fd6b8', side: THREE.DoubleSide }));
    pad.rotation.x = -Math.PI / 2; pad.position.set(x0, 0.05, -4); scene.add(pad);
    const info = { def, lay, x0, doors, units: [], run: null, exit: new THREE.Vector3(x0, 0, -4) };
    geoCache.set(key, info);
    return info;
  }
  // Online: o servidor manda o estado da instância (área atual, restantes, Boss, relógio)
  function onDungeon(m) {
    if (m.k === 'left') { if (P.dungeon) { P.dungeon = null; st.exploration.region = null; ui.toast(T('dungeon.left')); } return; }
    const def = W.dungeons.find(d => d.id === m.id); if (!def) return;
    const info = buildDungeonGeometry(def, m.x0);
    info.run = { area: m.a, remaining: m.r, bossAlive: !!m.b, respawnIn: m.rs, get cleared() { return this.area >= def.areas.length; } };
    info.online = { loot: m.loot, pvp: m.pvp, n: m.n };
    info.doors.forEach((d, k) => { d.visible = !info.run.cleared && k >= info.run.area + 1; });
    if (m.k === 'enter') {
      P.dungeon = info; P.pos.set(info.x0, 0, -8); P.facing = Math.PI;
      ui.toast(T('dungeon.entered', T('dungeon.' + def.id + '.name'), T('rank.' + def.rank)));
      ui.banner(T('rank.' + def.rank), T('dungeon.' + def.id + '.name'), T('dungeon.online_group', m.n, T('net.party.loot_' + m.loot), m.pvp ? T('dungeon.pvp_on') : ''));
    } else if (m.k === 'area') ui.toast(T('dungeon.area_clear'));
    else if (m.k === 'boss_room') ui.toast(T('dungeon.boss_room'));
    else if (m.k === 'boss_down') ui.toast(T('dungeon.boss_down', Math.ceil(m.rs / 60)));
    else if (m.k === 'reset') { P.pos.set(info.x0, 0, -8); ui.toast(T('dungeon.reset')); }
  }
  const dungeonColors = { dng_valtena_catacombs: '#d8d0bc', dng_valtena_mine: '#5f7a4a', dng_valtena_crypt: '#7c8fa8', dng_lunaris_roots: '#3f6b3a', dng_lunaris_sanctum: '#d7e6e2', dng_lunaris_abyss: '#3a2f5c' };
  function spawnDungeonUnits(info) {
    for (const u of info.units) removeUnit(u);
    info.units = [];
    const { def, lay, x0 } = info;
    def.areas.forEach((n, a) => {
      const z0 = lay.bounds[a + 1], z1 = lay.bounds[a + 2];
      for (let i = 0; i < n; i++) {
        const e = makeEnemy(def.enemyKind, def.enemyLevel, x0 - 8 + Math.random() * 16, z0 + 4 + Math.random() * (z1 - z0 - 8), { dungeon: info, area: a });
        e.active = a === 0;
        info.units.push(e);
      }
    });
    const bz = (lay.bounds[lay.bounds.length - 2] + lay.bounds[lay.bounds.length - 1]) / 2;
    const boss = makeBoss('boss.' + def.id, def.bossLevel, x0, bz, { dungeon: info, color: dungeonColors[def.id], dungeonId: def.id });
    boss.active = false;
    info.boss = boss;
    info.units.push(boss);
    info.doors.forEach(d => { d.visible = true; });
  }
  function openedUntil(info) {
    const r = info.run, b = info.lay.bounds;
    if (r.cleared) return b[b.length - 1];   // sala do Boss aberta
    return b[r.area + 2];                     // até o fim da área atual
  }
  function enterDungeon(def) {
    const info = runs.get(def.id) || buildDungeon(def);
    P.dungeon = info;
    P.returnTo = toScene(def.x, def.z - 5);
    P.pos.set(info.x0, 0, -8);
    ui.toast(T('dungeon.entered', T('dungeon.' + def.id + '.name'), T('rank.' + def.rank)));
    ui.banner(T('rank.' + def.rank), T('dungeon.' + def.id + '.name'), T('dungeon.group', W.dungeonMaxPlayers));
  }
  function leaveDungeon() {
    P.dungeon = null;
    P.pos.copy(P.returnTo);
    st.exploration.region = null;   // força a mensagem da região ao voltar
  }

  // ---------------- Missões ----------------
  const missionEnemies = [];
  let missionRun = -1, missionCd = 0;
  function updateMissions(dt) {
    if (ONLINE) return;   // missões online: Fase 5B
    const t = st.missions, current = t.active ? t.runId : -1;
    if (current !== missionRun) {   // aceitou, concluiu ou abandonou
      for (const e of missionEnemies.splice(0)) removeUnit(e);
      missionRun = current; missionCd = 0;
    }
    if (!t.active) return;
    missionCd -= dt;
    if (missionCd > 0) return;
    const need = t.spawnsNeeded();
    if (need <= 0) return;
    const reg = W.regions.find(r => r.id === t.active.region) || W.regions.find(r => r.id === 'fields_valtena');
    for (let i = 0; i < need; i++) {
      let x = 0, z = 0;
      for (let k = 0; k < 40; k++) {   // ponto livre dentro da região (longe da estrada e das vilas)
        x = reg.bounds.minX + 6 + Math.random() * (reg.bounds.maxX - reg.bounds.minX - 12);
        z = reg.bounds.minZ + 6 + Math.random() * (reg.bounds.maxZ - reg.bounds.minZ - 12);
        if (R.regionAt(x, z) === reg && Math.abs(x) > 8) break;
      }
      missionEnemies.push(makeEnemy(t.active.enemyKind, t.active.enemyLevel, x, z, { mission: true, noDemonic: true }));
    }
    t.spawned(need);
    missionCd = 1.5;
  }

  // ---------------- Entrada ----------------
  const keys = new Set(), pressed = new Set();
  let autoWalk = null;
  const input = { mx: 0, my: 0, lookX: 0, lookY: 0, attack: false, block: false, touchBlock: false, runToggle: false, zoom: 9 };
  window.addEventListener('keydown', e => {
    if (e.repeat) return;
    const k = e.key.toLowerCase();
    keys.add(k); pressed.add(k);
    if (['tab', ' ', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright'].includes(k)) e.preventDefault();
  });
  window.addEventListener('keyup', e => keys.delete(e.key.toLowerCase()));
  window.addEventListener('blur', () => keys.clear());
  let dragging = false, lastX = 0, lastY = 0;
  canvas.addEventListener('contextmenu', e => e.preventDefault());
  canvas.addEventListener('mousedown', e => {
    if (e.button === 0) input.attack = true;
    if (e.button === 2 || e.button === 1) { dragging = true; lastX = e.clientX; lastY = e.clientY; }
  });
  window.addEventListener('mouseup', e => { if (e.button !== 0) dragging = false; });
  window.addEventListener('mousemove', e => {
    if (!dragging) return;
    input.lookX += (e.clientX - lastX) * 0.006; input.lookY += (e.clientY - lastY) * 0.004; lastX = e.clientX; lastY = e.clientY;
  });
  canvas.addEventListener('wheel', e => { input.zoom = Math.max(4, Math.min(16, input.zoom + Math.sign(e.deltaY))); e.preventDefault(); }, { passive: false });

  // Toque: metade esquerda = joystick, metade direita = câmera
  const stick = $('stick'), stickKnob = stick.firstElementChild;
  let moveId = null, lookId = null, origin = null;
  const setTouch = () => document.body.classList.add('is-touch');
  canvas.addEventListener('pointerdown', e => {
    if (e.pointerType !== 'touch') return;
    setTouch();
    if (e.clientX < innerWidth * 0.5 && moveId === null) {
      moveId = e.pointerId; origin = [e.clientX, e.clientY];
      stick.style.display = 'block'; stick.style.left = (e.clientX - 60) + 'px'; stick.style.top = (e.clientY - 60) + 'px';
    } else if (lookId === null) { lookId = e.pointerId; lastX = e.clientX; lastY = e.clientY; }
  });
  canvas.addEventListener('pointermove', e => {
    if (e.pointerId === moveId) {
      let dx = (e.clientX - origin[0]) / 60, dy = (e.clientY - origin[1]) / 60; const m = Math.hypot(dx, dy);
      if (m > 1) { dx /= m; dy /= m; }
      input.mx = dx; input.my = -dy;
      stickKnob.style.transform = `translate(${dx * 36}px,${dy * 36}px)`;
    } else if (e.pointerId === lookId) {
      input.lookX += (e.clientX - lastX) * 0.008; input.lookY += (e.clientY - lastY) * 0.005; lastX = e.clientX; lastY = e.clientY;
    }
  });
  const endTouch = e => {
    if (e.pointerId === moveId) { moveId = null; input.mx = input.my = 0; stick.style.display = 'none'; stickKnob.style.transform = ''; }
    if (e.pointerId === lookId) lookId = null;
  };
  canvas.addEventListener('pointerup', endTouch); canvas.addEventListener('pointercancel', endTouch);
  const tap = (id, fn) => $(id).addEventListener('pointerdown', e => { e.preventDefault(); setTouch(); fn(); });
  tap('tAtk', () => { input.attack = true; });
  tap('tDodge', () => pressed.add(' '));
  $('tBlock').addEventListener('pointerdown', e => { e.preventDefault(); input.touchBlock = true; });
  ['pointerup', 'pointerleave', 'pointercancel'].forEach(ev => $('tBlock').addEventListener(ev, () => { input.touchBlock = false; }));
  tap('tRun', () => { input.runToggle = !input.runToggle; $('tRun').classList.toggle('on', input.runToggle); });
  tap('tMenu', () => ui.toggleMenu());
  tap('tMap', () => ui.openMenu('map'));
  window.addEventListener('pointerdown', e => { if (e.pointerType === 'touch') setTouch(); }, { capture: true });

  // ---------------- Combate do jogador ----------------
  const fwd = new THREE.Vector3();
  const targetable = u => u.alive && u.active && (u.net || ((!!u.dungeon) === (!!P.dungeon) && (!u.dungeon || u.dungeon === P.dungeon)));   // online o servidor já só manda o que é do seu espaço
  function nearest(range) {
    let best = null, bd = range;
    for (const u of units) { if (!targetable(u)) continue; const d = u.mesh.position.distanceTo(P.pos) - u.radius; if (d < bd) { bd = d; best = u; } }
    return best;
  }
  function face(u) { if (u) P.facing = Math.atan2(u.mesh.position.x - P.pos.x, u.mesh.position.z - P.pos.z); }
  function forward() { return fwd.set(Math.sin(P.facing), 0, Math.cos(P.facing)); }

  function playerAttack() {
    const w = st.weaponProfile;
    if (!w.ranged && P.alt > D.flight.airborne) { if (!P.airHint) { P.airHint = true; ui.toast(T('pow.fly_melee')); } return; }   // no ar o corpo a corpo não alcança o chão
    const m = P.body.tryAttack(w);
    if (!m) { if (w.magic && P.body.mana < w.mana) ui.toast(T('toast.no_mana')); return; }
    P.swing = 0.25;
    if (!st.weapon) { P.swing = 0; MD.strike(P.mesh, st.style, w.cooldown); }   // sem arma: golpe do combo do estilo (socos e chutes)
    if (net) {   // online: só a intenção; dano e linha do tiro vêm do servidor
      if (P.autoAim) face(nearest(w.ranged ? w.range : 6));
      net.attack(P.facing);
      return;
    }
    if (!w.ranged) {
      if (P.autoAim) face(nearest(6));
      const reach = Math.max(1.2, w.range), f = forward(), c = P.pos.clone().addScaledVector(f, reach * 0.8 + 0.4);
      for (const u of units.slice()) if (targetable(u) && u.mesh.position.distanceTo(c) <= reach + u.radius) hitUnit(u, P.body.attack * m);
      return;
    }
    if (P.autoAim) face(nearest(w.range));
    const f = forward();
    let target = null, best = w.range;
    for (const u of units) {
      if (!targetable(u)) continue;
      tmpV.subVectors(u.mesh.position, P.pos); tmpV.y = 0;
      const along = tmpV.dot(f), lateral = Math.abs(tmpV.x * f.z - tmpV.z * f.x);
      if (along > 0 && along < best + u.radius && lateral < 0.6 + u.radius) { best = along; target = u; }
    }
    const end = target ? target.mesh.position.clone() : P.pos.clone().addScaledVector(f, w.range);
    tracer(P.pos, end, w.magic ? '#8ad3ff' : '#f6e3a1');
    if (!target) return;
    if (!w.magic && Math.random() > P.stats.rangedHit) { ui.toast(T('toast.miss')); return; }
    hitUnit(target, (w.magic ? P.stats.magicPower : P.body.attack) * m);
  }
  // ---------------- Fase 6: Suprema (G) e Super Evolução (H) ----------------
  const fxs = [];
  const RACE_FX = { Human: '#ffd27a', Elf: '#7fffd0', Orc: '#c9a43a', BeastHumanoid: '#ff9a4a', Vampire: '#ff2a4a', Angel: '#fff2b0', Demon: '#ff5a1a', Dragon: '#7fe07a' };
  function fx(kind, x, z, radius, race) {
    const col = RACE_FX[race] || '#ffffff';
    const m = new THREE.Mesh(new THREE.RingGeometry(0.2, 0.6, 40), new THREE.MeshBasicMaterial({ color: col, transparent: true, opacity: 0.9, side: THREE.DoubleSide, depthWrite: false }));
    m.rotation.x = -Math.PI / 2; m.position.set(x, 0.12, z); scene.add(m);
    const pillar = new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.5, 6, 16, 1, true), new THREE.MeshBasicMaterial({ color: col, transparent: true, opacity: 0.35, side: THREE.DoubleSide, depthWrite: false }));
    pillar.position.set(x, 3, z); scene.add(pillar);
    fxs.push({ m, pillar, t: 0, r: kind === 'form' ? 2.5 : radius });
  }
  function tickFx(dt) {
    for (let i = fxs.length - 1; i >= 0; i--) {
      const f = fxs[i]; f.t += dt; const k = Math.min(1, f.t / 0.5);
      f.m.scale.setScalar(0.5 + k * f.r * 1.6); f.m.material.opacity = 0.9 * (1 - k); f.pillar.material.opacity = 0.35 * (1 - k); f.pillar.scale.set(1 + k * 2, 1, 1 + k * 2);
      if (f.t > 0.55) { scene.remove(f.m, f.pillar); fxs.splice(i, 1); }
    }
  }
  const aura = new THREE.Mesh(new THREE.SphereGeometry(1.1, 18, 12), new THREE.MeshBasicMaterial({ color: '#ffe38a', transparent: true, opacity: 0.18, depthWrite: false }));
  aura.visible = false; scene.add(aura);
  function castSupreme() {
    if (P.body.dead) return;
    const pw = D.powers[st.race];
    if (net) { net.power('sup'); return; }
    if (st.stage < 5) { ui.toast(T('pow.locked_sup')); return; }
    if (P.pw.supCd > 0) { ui.toast(T('pow.cooldown', Math.ceil(P.pw.supCd))); return; }
    if (P.body.mana < pw.mana) { ui.toast(T('toast.no_mana')); return; }
    P.body.mana -= pw.mana; P.pw.supCd = pw.cd;
    fx('sup', P.pos.x, P.pos.z, pw.rad, st.race); ui.toast(T('pow.' + pw.sup));
    const raw = Math.max(P.body.attack, P.stats.magicPower) * pw.dmg;
    for (const u of units.slice()) if (targetable(u) && u.mesh.position.distanceTo(P.pos) <= pw.rad + u.radius) hitUnit(u, raw);
  }
  function castForm() {
    if (P.body.dead) return;
    if (net) { net.power('form'); return; }
    if (st.stage < D.rules.maxStage) { ui.toast(T('pow.locked_form')); return; }
    if (P.pw.formLeft > 0) return;
    if (P.pw.formCd > 0) { ui.toast(T('pow.cooldown', Math.ceil(P.pw.formCd))); return; }
    if (P.body.mana < D.powers.formMana) { ui.toast(T('toast.no_mana')); return; }
    P.body.mana -= D.powers.formMana; P.pw.formLeft = D.powers.formDuration; P.pw.formCd = D.powers.formCooldown + D.powers.formDuration;
    refreshStats(false); fx('form', P.pos.x, P.pos.z, 2.5, st.race); ui.toast(T('pow.form_on.' + st.race));
  }
  // Suprema da arma (ou do estilo de luta, sem arma) — tecla T
  function castArm() {
    if (P.body.dead) return;
    if (net) { net.power('arm', +P.facing.toFixed(4)); return; }
    const d = st.armSupreme;
    if (st.stage < 5) { ui.toast(T('pow.locked_arm')); return; }
    if (P.pw.armCd > 0) { ui.toast(T('pow.cooldown', Math.ceil(P.pw.armCd))); return; }
    if (P.body.mana < d.mana) { ui.toast(T('toast.no_mana')); return; }
    if (P.autoAim) face(nearest(Math.max(6, d.reach + d.offset)));
    P.body.mana -= d.mana; P.pw.armCd = d.cd;
    armFx(P.pos.x, P.pos.z, d, P.facing); ui.toast(T('sup.' + d.id + '.name'));
    const raw = (d.magic ? P.stats.magicPower : P.body.attack) * d.dmg;
    for (const u of units.slice()) {
      if (!targetable(u) || !R.supremeHits(d, P.pos.x, P.pos.z, P.facing, u.mesh.position.x, u.mesh.position.z, u.radius)) continue;
      if (d.stun > 0 && u.type !== 'boss') u.stun = Math.max(u.stun || 0, d.stun);
      hitUnit(u, raw);
    }
  }
  // Efeito da suprema de arma/estilo: o desenho mostra a área real (círculo, leque ou linha)
  function armFx(x, z, d, yaw) {
    const matl = new THREE.MeshBasicMaterial({ color: d.color, transparent: true, opacity: 0.75, side: THREE.DoubleSide, depthWrite: false });
    let g;
    if (d.shape === 'Circle') g = new THREE.CircleGeometry(d.reach, 40);
    else if (d.shape === 'Cone') g = new THREE.CircleGeometry(d.reach, 24, Math.PI / 2 - D.flight.coneHalf, D.flight.coneHalf * 2);
    else { g = new THREE.PlaneGeometry(D.flight.lineHalf * 2, d.reach); g.translate(0, d.reach / 2, 0); }
    const m = new THREE.Mesh(g, matl);
    m.rotation.x = Math.PI / 2;   // o "+y" do desenho vira o +z da cena (frente quando yaw = 0)
    const holder = new THREE.Group(); holder.add(m);
    holder.position.set(x + Math.sin(yaw) * d.offset, 0.15, z + Math.cos(yaw) * d.offset);
    holder.rotation.y = d.shape === 'Circle' ? 0 : yaw;
    scene.add(holder);
    armFxs.push({ holder, matl, t: 0 });
  }
  const armFxs = [];
  function tickArmFx(dt) {
    for (let i = armFxs.length - 1; i >= 0; i--) {
      const f = armFxs[i]; f.t += dt; const k = Math.min(1, f.t / 0.45);
      f.matl.opacity = 0.75 * (1 - k); f.holder.scale.setScalar(0.6 + 0.4 * Math.min(1, f.t / 0.12));
      if (f.t > 0.5) { scene.remove(f.holder); armFxs.splice(i, 1); }
    }
  }
  // Voo do Dragão (só com a super evolução ativa) — tecla Y
  function toggleFly() {
    if (P.body.dead) return;
    if (net) { net.power('fly'); return; }
    if (P.pw.flying) { P.pw.flying = false; refreshStats(false); return; }
    if (!D.powers[st.race].fly || P.pw.formLeft <= 0) { ui.toast(T('pow.fly_locked')); return; }
    if (P.body.stamina <= 1) { ui.toast(T('toast.no_stamina')); return; }
    P.pw.flying = true; refreshStats(false); ui.toast(T('pow.fly_on'));
  }
  function tickPowers(dt) {
    const was = P.pw.formLeft > 0;
    P.pw.supCd = Math.max(0, P.pw.supCd - dt); P.pw.formCd = Math.max(0, P.pw.formCd - dt); P.pw.formLeft = Math.max(0, P.pw.formLeft - dt);
    P.pw.armCd = Math.max(0, (P.pw.armCd || 0) - dt);
    tickArmFx(dt);
    if (!net) {   // offline: mesma regra do FlightRules (gasta stamina, sem regenerar; pousa sozinho)
      if (P.pw.flying) {
        P.body.stamina = Math.max(0, P.body.stamina - D.flight.stamina * dt); P.body.regenDelay = Math.max(P.body.regenDelay || 0, 0.8);
        if (P.pw.formLeft <= 0 || P.body.stamina <= 0 || P.body.dead) { P.pw.flying = false; refreshStats(false); ui.toast(T('pow.fly_off')); }
      }
      const target = P.pw.flying ? D.flight.maxAlt : 0;
      P.alt = target > P.alt ? Math.min(target, P.alt + D.flight.climb * dt) : Math.max(target, P.alt - D.flight.climb * 1.5 * dt);
    } else {
      const target = P.flyOnline ? D.flight.maxAlt : 0;
      P.alt += (target - P.alt) * Math.min(1, dt * 3);
    }
    if (was && P.pw.formLeft <= 0) { refreshStats(false); ui.toast(T('pow.form_off')); }
    const active = P.pw.formLeft > 0 || P.formOnline;
    aura.visible = active && !P.body.dead;
    if (aura.visible) { aura.position.copy(P.pos).setY(1.1); aura.material.color.set(RACE_FX[st.race]); aura.material.opacity = 0.14 + Math.sin(performance.now() / 120) * 0.05; }
    P.mesh.scale.setScalar(active ? 1.15 : 1);
    P.mesh.position.y = P.alt > 0.05 ? P.alt + Math.sin(performance.now() / 300) * 0.12 : 0;   // altitude real do voo
    $('tSup').classList.toggle('locked', st.stage < 5); $('tForm').classList.toggle('locked', st.stage < D.rules.maxStage);
    $('tArm').classList.toggle('locked', st.stage < 5);
    $('tFly').style.display = D.powers[st.race].fly && document.body.classList.contains('is-touch') ? '' : 'none';
    $('tFly').classList.toggle('locked', !(active));
    $('tFly').classList.toggle('on', P.pw.flying || P.flyOnline);
  }
  tap('tSup', () => castSupreme());
  tap('tForm', () => castForm());
  tap('tArm', () => castArm());
  tap('tFly', () => toggleFly());

  const tracers = [];
  function tracer(a, b, color) {
    const g = new THREE.BufferGeometry().setFromPoints([a.clone().setY(1.3), b.clone().setY(1.3)]);
    const l = new THREE.Line(g, new THREE.LineBasicMaterial({ color })); scene.add(l); tracers.push([l, 0.12]);
  }

  function hitUnit(u, raw) {
    const r = u.body.receiveHit(raw);
    u.flash = 0.1;
    if (r.damage > 0) ui.damage(u.mesh.position, Math.round(r.damage), false);
    if (u.type === 'boss') {
      if (u.body.dead && u.furyUsed < u.furyTotal) {
        u.furyUsed++; u.body.applyFury(D.combat.furyNormal); u.brain.windupScale *= D.combat.furyNormal.windupScale;
        u.mesh.scale.multiplyScalar(1.15);
        ui.toast(T('toast.fury', T(u.nameKey)));
        return;
      }
      if (u.body.dead) bossKilled(u);
      return;
    }
    if (r.outcome === 'Killed') enemyKilled(u);
  }

  function enemyKilled(e) {
    e.alive = false; e.mesh.visible = false;
    st.counters.enemies++;
    handleReward(st.killEnemy(e.level, e.mission, e.demonic));
    if (e.mission) { const i = missionEnemies.indexOf(e); if (i >= 0) missionEnemies.splice(i, 1); removeUnit(e); return; }
    if (e.dungeon) {
      const info = e.dungeon;
      if (e.area === info.run.area && info.run.killed()) {
        if (info.run.cleared) { info.boss.active = true; ui.toast(T('dungeon.boss_room')); }
        else { for (const u of info.units) if (u.area === info.run.area) u.active = true; ui.toast(T('dungeon.area_clear')); }
      }
      return;
    }
    e.respawn = 30;   // inimigos comuns: 30 s
  }

  function bossKilled(b) {
    b.alive = false; b.mesh.visible = false;
    ui.toast(T('toast.boss_down', T(b.nameKey)));
    st.counters.bosses++;
    handleReward(st.killBoss(b.level, b.demonic));
    if (b.dungeon) { b.dungeon.run.bossKilled(); return; }
    b.respawn = b.respawnTime;
  }

  function handleReward(rep) {
    if (rep.levels > 0) { refreshStats(true); ui.toast(T('toast.level_up', st.level, st.unspent)); }
    if (rep.mission) ui.toast(T('toast.mission_done', T('mission.' + rep.mission.id + '.title'), rep.mission.gold, rep.mission.xp));
    if (rep.rubies) ui.toast(T('toast.got_rubies', rep.rubies));
    for (const [id, q] of rep.received) ui.toast(T('toast.got_item', T('item.' + id + '.name'), q));
    if (rep.lost.length) ui.toast(T('toast.inventory_full'));
  }

  function respawnUnit(u) {
    u.body.reset(); u.alive = true; u.mesh.visible = true; u.mesh.position.copy(u.home); u.stun = 0;
    if (u.type === 'boss') { u.furyUsed = 0; u.brain.reset(); u.mesh.scale.setScalar(u.baseScale || 1); }
    else u.brain.reset();
  }

  function playerHit(raw) {
    if (P.body.dead) return { outcome: 'AlreadyDead' };
    if (P.alt > D.flight.airborne) return { outcome: 'Evaded', damage: 0 };   // voando: fora do alcance corpo a corpo
    const r = P.body.receiveHit(raw);
    if (r.outcome === 'Parried') ui.toast(T('toast.parry'));
    else if (r.outcome === 'GuardBroken') ui.toast(T('toast.guard_broken'));
    else if (r.outcome === 'Killed') { ui.toast(T('toast.player_down')); P.dead = 3; }
    if (r.damage > 0) { P.flash = 0.12; ui.damage(P.pos, Math.round(r.damage), true, r.outcome === 'Blocked'); }
    return r;
  }

  // ---------------- Interface ----------------
  const G = {
    T, R, D, W, st, P, units, fieldBosses, runs, refreshStats, buildPlayerMesh, enterDungeon, LANG,
    regionColor, toWorld: v => ({ x: v.x, z: -v.z }), GR,
    camera, canvas,
  };
  const net = ONLINE ? createNet({
    THREE, scene, T, R, st, P, units, camera, playerModel, weaponModel, GR, fx, armFx, refreshStats, strike: (mesh, style) => MD.strike(mesh, style, (R.STYLE[style] || R.STYLE.boxe).profile.cooldown), hpBar, tracer, makeNetEnemy, netEnemyLook, handleReward, onDungeon, D,
    afterState: first => { if (st.race !== P.mesh.userData.race || st.female !== P.mesh.userData.female) buildPlayerMesh(); refreshStats(first); },
    get ui() { return ui; },
  }) : null;
  G.online = net;
  const ui = createUI(G);

  // Escudo visível enquanto bloqueia (o bloqueio corta 70% do dano e gasta stamina)
  const shield = new THREE.Mesh(new THREE.SphereGeometry(1.0, 20, 12, Math.PI * 0.05, Math.PI * 0.9, Math.PI * 0.15, Math.PI * 0.6),
    new THREE.MeshBasicMaterial({ color: '#8fd6ff', transparent: true, opacity: 0.3, side: THREE.DoubleSide, depthWrite: false }));
  shield.visible = false; scene.add(shield);

  // ---------------- Laço principal ----------------
  let yaw = 0, pitch = 0.35;
  const clock = new THREE.Clock();
  let regionTimer = 0;
  function resize() {
    const w = innerWidth, h = innerHeight;
    renderer.setSize(w, h, false); camera.aspect = w / h; camera.updateProjectionMatrix();
  }
  addEventListener('resize', resize); resize();

  function updatePlayer(dt) {
    st.buffs.tick(dt) && st.statsVersion++;
    if (st.statsVersion !== P.statsVersion) refreshStats(false);
    if (st.race !== P.mesh.userData.race || st.female !== P.mesh.userData.female) buildPlayerMesh();
    const wid = st.weapon ? st.weapon.id : null;
    if (wid !== P.weaponId) {
      if (P.weaponMesh) P.mesh.userData.hand.remove(P.weaponMesh);
      P.weaponMesh = wid ? weaponModel(R.items[wid].weapon, wid) : null;
      if (P.weaponMesh) P.mesh.userData.hand.add(P.weaponMesh);
      P.weaponId = wid;
    }
    // armadura e manto aparecem no corpo
    const gearKey = (st.equipment[1] ? st.equipment[1].id : '') + '|' + (st.equipment[2] ? st.equipment[2].id : '');
    if (gearKey !== P.gearKey) { GR.applyGear(P.mesh, st.equipment[1] && st.equipment[1].id, st.equipment[2] && st.equipment[2].id); P.gearKey = gearKey; }

    if (net && P.body.dead) return;   // online: o servidor faz renascer
    if (P.body.dead) {
      P.dead -= dt;
      if (P.dead <= 0) {
        P.body.reset();
        if (P.dungeon) P.pos.set(P.dungeon.x0, 0, -8); else P.pos.copy(toScene(W.spawnX, W.spawnZ));
      }
      return;
    }
    P.body.tick(dt);
    const blocked = ui.isBlocking() || (net && net.typing());
    P.body.setBlocking(!blocked && (keys.has('shift') || input.touchBlock) && P.dodgeLeft <= 0);

    // Câmera e direção de movimento
    let mx = input.mx, my = input.my;
    if (!blocked) {
      if (keys.has('w') || keys.has('arrowup')) my += 1;
      if (keys.has('s') || keys.has('arrowdown')) my -= 1;
      if (keys.has('a')) mx -= 1;
      if (keys.has('d')) mx += 1;
      if (keys.has('arrowleft') || keys.has('q')) yaw += dt * 2.2;
      if (keys.has('arrowright') || keys.has('e')) yaw -= dt * 2.2;
    } else { mx = my = 0; }
    const m = Math.hypot(mx, my); if (m > 1) { mx /= m; my /= m; }
    const cf = new THREE.Vector3(-Math.sin(yaw), 0, -Math.cos(yaw)), cr = new THREE.Vector3(Math.cos(yaw), 0, -Math.sin(yaw));
    const dir = cf.multiplyScalar(my).addScaledVector(cr, mx);
    if (autoWalk) {   // gancho de teste automatizado: só gera a mesma entrada que o teclado (o servidor decide a posição)
      const dx = autoWalk.x - P.pos.x, dz = autoWalk.z - P.pos.z, d = Math.hypot(dx, dz);
      if (d < 1.2) autoWalk = null; else dir.set(dx / d, 0, dz / d);
    }

    // Correr: R segurado (PC/emulador) ou botão CORRER (celular, liga/desliga). Gasta stamina.
    P.body.tickSprint(dt, !blocked && (keys.has('r') || input.runToggle), dir.lengthSq() > 0.0001 && P.dodgeLeft <= 0);
    if (net) net.update(dt, dir, !blocked && (keys.has('r') || input.runToggle), P.body.isBlocking);
    if (!blocked && pressed.has(' ') && P.body.tryDodge()) { if (net) net.dodge(); P.dodgeLeft = 0.3; P.dodgeDir.copy(dir.lengthSq() > 0.01 ? dir.clone().normalize() : forward().clone()); }
    if (P.dodgeLeft > 0) { P.dodgeLeft -= dt; P.pos.addScaledVector(P.dodgeDir, 11 * dt); }
    else if (dir.lengthSq() > 0.0001) {
      let speed = 6 * P.stats.moveSpeed; if (P.body.isBlocking) speed *= 0.4; if (P.body.running) speed *= D.combat.sprintSpeed;
      P.pos.addScaledVector(dir, speed * dt);
      const want = Math.atan2(dir.x, dir.z);
      let d = want - P.facing; d = Math.atan2(Math.sin(d), Math.cos(d)); P.facing += d * Math.min(1, dt * 14);
    }
    // Limites (sem colisão fina na prévia)
    if (P.dungeon) {
      const x0 = P.dungeon.x0;
      P.pos.x = Math.max(x0 - 9.4, Math.min(x0 + 9.4, P.pos.x));
      P.pos.z = Math.min(-0.6, Math.max(-(openedUntil(P.dungeon) - 0.8), P.pos.z));
    } else {
      P.pos.x = Math.max(-159, Math.min(159, P.pos.x));
      P.pos.z = Math.min(159, Math.max(-399, P.pos.z));
    }
    if (!blocked && input.attack) playerAttack();
  }

  function updateUnit(u, dt) {
    if (u.net) return;   // movido por net.js
    if (!u.alive) {
      if (u.type === 'boss' && u.dungeon) return;
      if (u.dungeon || u.mission) return;
      u.respawn -= dt;
      if (u.respawn > 0) return;
      if (u.type === 'boss') { respawnUnit(u); return; }
      // inimigo comum reaparece no mesmo lugar, com nova chance de ser demoníaco
      const w = G.toWorld(u.home); removeUnit(u); makeEnemy(u.kind, u.level, w.x, w.z);
      return;
    }
    const sameSpace = (!!u.dungeon) === (!!P.dungeon) && (!u.dungeon || u.dungeon === P.dungeon);
    tmpV.subVectors(P.pos, u.mesh.position); tmpV.y = 0;
    const dist = tmpV.length();
    if (!sameSpace || dist > 80) return;
    u.body.tick(dt); u.flash -= dt;
    // barra de vida
    u.bar.visible = u.active && dist < 32 && (u.body.health < u.body.maxHealth || u.type === 'boss');
    if (u.bar.visible) { u.bar.quaternion.copy(camera.quaternion).premultiply(u.mesh.quaternion.clone().invert()); u.bar.userData.fg.scale.x = Math.max(0.001, u.body.health / u.body.maxHealth); u.bar.userData.fg.position.x = -0.58 * (1 - u.bar.userData.fg.scale.x); }
    if (!u.active) { tint(u, null); return; }
    if (u.stun > 0) { u.stun -= dt; tint(u, '#69e3ff'); return; }

    const alive = !P.body.dead;
    if (u.type === 'boss') {
      const a = u.brain.update(dt, dist, alive); u.lastAction = a;
      if (a !== 'Idle' && dist > 0.01) u.mesh.rotation.y = Math.atan2(tmpV.x, tmpV.z);
      if (a === 'Chase') u.mesh.position.addScaledVector(tmpV.normalize(), u.speed * dt);
      if ((a === 'StrikeSlash' || a === 'StrikeSlam') && dist <= u.brain.radius + 0.6) playerHit(u.body.attack * u.brain.mult);
      tint(u, u.flash > 0 ? '#ffffff' : a === 'TelegraphSlash' ? '#ffe066' : a === 'TelegraphSlam' ? '#ff8c1a' : u.furyUsed ? '#8a2be2' : null);
      return;
    }
    const behavior = u.demonic ? R.demonicBehavior(st.race) : 'Attack';
    if (behavior === 'Ignore') { tint(u, u.flash > 0 ? '#ffffff' : null); return; }
    if (behavior === 'Flee' && dist < u.brain.aggro) {
      u.mesh.position.addScaledVector(tmpV.normalize(), -u.speed * 1.1 * dt);
      u.mesh.rotation.y = Math.atan2(-tmpV.x, -tmpV.z);
      tint(u, u.flash > 0 ? '#ffffff' : null);
      return;
    }
    const a = u.brain.update(dt, Math.max(0, dist - (u.radius - 0.5)), alive);
    if (a !== 'Idle' && dist > 0.01) u.mesh.rotation.y = Math.atan2(tmpV.x, tmpV.z);
    if (a === 'Chase') u.mesh.position.addScaledVector(tmpV.normalize(), u.speed * dt);
    if (a === 'Strike' && dist <= u.brain.range + 0.8 + u.radius) { const r = playerHit(u.body.attack); if (r.outcome === 'Parried') u.stun = 1.5; }
    tint(u, u.flash > 0 ? '#ffffff' : a === 'Windup' ? '#ffe066' : null);
  }
  function tint(u, color) { if (u.tint !== color) { setColor(u.mesh, color); u.tint = color; } }

  function separate() {
    const act = units.filter(u => !u.net && u.alive && u.mesh.position.distanceTo(P.pos) < 40);
    for (let i = 0; i < act.length; i++) for (let j = i + 1; j < act.length; j++) {
      const a = act[i].mesh.position, b = act[j].mesh.position, min = act[i].radius + act[j].radius;
      const dx = b.x - a.x, dz = b.z - a.z, d = Math.hypot(dx, dz);
      if (d > 0.001 && d < min) { const push = (min - d) / 2 / d; a.x -= dx * push; a.z -= dz * push; b.x += dx * push; b.z += dz * push; }
    }
    for (const u of act) {
      const dx = P.pos.x - u.mesh.position.x, dz = P.pos.z - u.mesh.position.z, d = Math.hypot(dx, dz), min = u.radius + 0.45;
      if (d > 0.001 && d < min) { u.mesh.position.x -= dx / d * (min - d); u.mesh.position.z -= dz / d * (min - d); }
    }
  }

  function updateWorldState(dt) {
    // regiões e descobertas
    regionTimer -= dt;
    if (!P.dungeon && regionTimer <= 0 && !ui.isBlocking()) {   // espera fechar a apresentação/menus
      regionTimer = 0.2;
      const w = G.toWorld(P.pos), res = st.exploration.update(w.x, w.z);
      if (res.change) ui.regionChanged(res.change);
      for (const d of res.newDungeons) ui.toast(T('world.dungeon_found', T('dungeon.' + d.id + '.name'), T('rank.' + d.rank)));
    }
    for (const e of entrances) e.name.visible = st.exploration.found.has(e.def.id);

    // masmorras: relógio do Boss
    for (const info of runs.values()) {
      if (info.run.tick(dt)) {
        spawnDungeonUnits(info);
        if (P.dungeon === info) { P.pos.set(info.x0, 0, -8); ui.toast(T('dungeon.reset')); }
      }
      if (info.run.cleared && info.doors.length) info.doors.forEach(d => { d.visible = false; });
      else info.doors.forEach((d, k) => { d.visible = k >= info.run.area + 1; });
    }

    // interação (entrar / sair de masmorra)
    let promptText = null, action = null;
    if (P.dungeon) {
      if (P.pos.distanceTo(P.dungeon.exit) < 2.6) { promptText = T('dungeon.exit_prompt'); action = net ? () => net.dungeon('leave') : leaveDungeon; }
    } else {
      for (const n of npcs) {
        if (n.g.userData.spin) n.g.userData.spin.rotation.y += 0.03;
        if (n.g.position.distanceTo(P.pos) < 3.2) { promptText = T('npc.talk', T(n.nameKey)); action = () => ui.openNpc(n.kind, n.kingdom); }
      }
      for (const e of entrances) {
        if (e.group.position.distanceTo(P.pos) < 5) {
          const d = e.def;
          promptText = T('dungeon.enter_prompt', T('dungeon.' + d.id + '.name'), T('rank.' + d.rank), d.enemyLevel);
          action = net ? () => net.dungeon('enter', d.id) : () => enterDungeon(d);   // online: instância do seu grupo
        }
      }
    }
    ui.setPrompt(promptText, action);
    if (action && pressed.has('f') && !ui.isBlocking()) action();
  }

  function updateCamera(dt) {
    yaw -= input.lookX; pitch = Math.max(-0.1, Math.min(1.1, pitch + input.lookY));
    input.lookX = input.lookY = 0;
    const dist = P.dungeon ? Math.min(input.zoom, 8) : input.zoom;
    const target = P.pos.clone().setY(1.6);
    camera.position.set(target.x + Math.sin(yaw) * Math.cos(pitch) * dist, target.y + Math.sin(pitch) * dist + 0.6, target.z + Math.cos(yaw) * Math.cos(pitch) * dist);
    camera.lookAt(target);
    // céu e névoa por lugar
    const want = P.dungeon ? skyDungeon : (G.toWorld(P.pos).z >= border ? skyElf : skyHuman);
    scene.background.lerp(want, Math.min(1, dt * 1.5)); scene.fog.color.copy(scene.background);
    scene.fog.near = P.dungeon ? 10 : 70; scene.fog.far = P.dungeon ? 70 : 300;
    void dt;
  }

  function frame() {
    const dt = Math.min(0.05, clock.getDelta());
    updatePlayer(dt);
    for (const u of units.slice()) updateUnit(u, dt);
    separate();
    updateMissions(dt);
    updateWorldState(dt);
    updateCamera(dt);

    // apresentação do jogador
    P.mesh.position.copy(P.pos);
    P.mesh.rotation.y = P.facing;
    P.flash -= dt; P.swing -= dt;
    if (P.weaponMesh) P.weaponMesh.rotation.x = P.swing > 0 ? -0.5 * (P.swing / 0.25) : 0;   // o golpe vem do braço; a arma só acompanha
    P.mesh.userData.swing = Math.max(0, P.swing); P.mesh.userData.blocking = P.body.isBlocking;
    shield.visible = P.body.isBlocking && !P.body.dead;
    if (shield.visible) { shield.position.copy(P.pos).setY(1.1); shield.rotation.y = P.facing; shield.material.opacity = 0.28 + Math.sin(performance.now() / 90) * 0.06; }
    MD.animate(dt);
    sceneryFx.update(dt);
    P.mesh.visible = !P.body.dead;
    tickPowers(dt); tickFx(dt);
    if (!ui.isBlocking() && !(net && net.typing())) { if (pressed.has('g')) castSupreme(); if (pressed.has('h')) castForm(); if (pressed.has('t')) castArm(); if (pressed.has('y')) toggleFly(); }
    for (let i = tracers.length - 1; i >= 0; i--) { tracers[i][1] -= dt; if (tracers[i][1] <= 0) { scene.remove(tracers[i][0]); tracers.splice(i, 1); } }

    // tecla de atalho dos menus
    if (net && pressed.has('enter') && !ui.isBlocking() && !net.typing()) { pressed.delete('enter'); net.openChat(); }
    for (const k of pressed) ui.key(k);
    pressed.clear(); input.attack = false;
    ui.update(dt);
    renderer.render(scene, camera);
    requestAnimationFrame(frame);
  }

  // gancho para testes automáticos da prévia (não existe no jogo Unity)
  window.__nxUnits = () => units.filter(u => u.net).length;
  window.__nxOtherMoves = () => net ? [...net.state.others.values()].map(o => (o.mesh.userData.move || {}).name || o.mesh.userData.lastMove || null) : [];
  window.__nxPose = (style, idx, k) => { const u = P.mesh.userData; u.lastStrike = 0; u.comboI = -1; let n = ''; for (let i = 0; i <= idx; i++) { u.lastStrike = performance.now() / 1000; n = MD.strike(P.mesh, style, 1); } u.move.t = u.move.dur * k; u.move.frozen = true; return n; };
  window.__nxWalk = (x, z) => { autoWalk = { x, z }; };   // coordenadas da cena
  window.__nxDungeon = () => P.dungeon ? { id: P.dungeon.def.id, x0: P.dungeon.x0, area: P.dungeon.run.area, online: P.dungeon.online || null } : null;
  window.__nxEnemies = () => units.filter(u => u.net && u.alive).map(u => [u.kind, u.type, u.mission ? 1 : 0, +u.mesh.position.x.toFixed(1), +u.mesh.position.z.toFixed(1)]);
  window.__nxEnter = id => { enterDungeon(W.dungeons.find(d => d.id === id)); const b = units.find(u => u.type === 'boss' && u.dungeon && u.dungeon.def.id === id); if (b) { P.pos.copy(b.mesh.position).add(new THREE.Vector3(0, 0, 9)); P.facing = Math.PI; } return b ? b.mesh.children.length : -1; };
  window.__nxNpcs = () => npcs.map(n => [n.kind, n.kingdom, +n.g.position.x.toFixed(1), +n.g.position.z.toFixed(1)]);
  window.__nxMission = () => missionEnemies.map(e => [Math.round(e.mesh.position.x), Math.round(-e.mesh.position.z)]);
  window.__nx = { goto: (x, z) => { if (!P.dungeon) P.pos.copy(toScene(x, z)); }, state: st, player: P };

  boot(100, 'Pronto');
  $('boot').style.display = 'none';
  if (net) {
    document.body.classList.add('is-online');
    const w = await net.start();
    if (w.created) ui.showIntro();
  } else if (!loadedSave) ui.showIntro();
  else ui.toast(T(OFFMODE ? 'off.playing' : 'off.continue'));
  if (OFFMODE) { document.body.classList.add('is-offmode'); $('offBack').onclick = () => { try { sessionStorage.removeItem('nx.mode'); } catch (e) { /* ignora */ } location.reload(); }; }
  // salvamento automático (offline): a cada 15 s e ao sair/minimizar
  const saveNow = () => { if (ONLINE) return; store.set(SAVE_KEY, JSON.stringify(st.captureSave())); };
  if (!ONLINE) {
    setInterval(saveNow, 15000);
    addEventListener('visibilitychange', () => { if (document.hidden) saveNow(); });
    addEventListener('pagehide', saveNow);
    if (OFFMODE) setInterval(() => store.set('nx.offplayed', String((+store.get('nx.offplayed') || 0) + 5)), 5000);
  }
  G.resetLocal = () => { store.del(SAVE_KEY); location.reload(); };
  G.offlineGet = () => net && net.offGet();
  requestAnimationFrame(frame);
}
