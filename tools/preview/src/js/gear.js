// Nexoria — armas detalhadas, armaduras/mantos que aparecem no corpo e Bosses próprios de cada masmorra.
export function createGear(THREE, MD) {
  const { toon, glow, geo, mesh, pivot } = MD;
  const metal = c => toon(c, { emissive: '#000000' });

  // ---------- armas (ficam de pé na mão; o golpe gira o grupo) ----------
  function bladeShape(len, w, tip) {
    const s = new THREE.Shape();
    s.moveTo(-w / 2, 0); s.lineTo(-w / 2, len - tip); s.lineTo(0, len); s.lineTo(w / 2, len - tip); s.lineTo(w / 2, 0); s.lineTo(-w / 2, 0);
    return new THREE.ExtrudeGeometry(s, { depth: 0.03, bevelEnabled: true, bevelThickness: 0.012, bevelSize: 0.012, bevelSegments: 1 });
  }
  function hilt(g, gripLen, guardW, gripC = '#3b2418', guardC = '#b8a06a') {
    mesh(geo('cyl', 0.03, 0.034, gripLen, 8), toon(gripC), g, 0, 0, 0);
    for (let i = 0; i < 4; i++) { const r = new THREE.Mesh(new THREE.TorusGeometry(0.034, 0.008, 4, 10), toon('#24150e')); r.rotation.x = Math.PI / 2; r.position.y = -gripLen / 2 + 0.04 + i * gripLen / 4; g.add(r); }
    mesh(geo('sph', 0.045, 8, 6), toon(guardC), g, 0, -gripLen / 2 - 0.03, 0);
    mesh(geo('box', guardW, 0.05, 0.08), toon(guardC), g, 0, gripLen / 2 + 0.02, 0);
  }
  function blade(g, len, w, y0, m, tip = 0.18) {
    const b = new THREE.Mesh(bladeShape(len, w, tip), m); b.position.set(0, y0, -0.015); g.add(b);
    const fuller = mesh(geo('box', w * 0.18, len * 0.7, 0.05), toon('#8d98a2'), g, 0, y0 + len * 0.4, 0); fuller.scale.z = 0.5;
    return b;
  }
  function weaponModel(type, id = '') {
    const g = new THREE.Group();
    const legendary = id.startsWith('lgd_');
    const steel = metal(id.includes('steel') ? '#e3e9ee' : '#c7ced5');
    switch (type) {
      case 'Sword':
        hilt(g, 0.26, 0.32, '#3b2418', legendary ? '#ffcf5a' : '#b8a06a');
        if (id === 'lgd_super_fire_sword') {
          blade(g, 1.05, 0.15, 0.15, glow('#ff7a2a'));
          for (let i = 0; i < 5; i++) { const f = mesh(geo('cone', 0.05, 0.22, 5), glow(i % 2 ? '#ffd24a' : '#ff4a1a'), g, (i % 2 ? 0.08 : -0.08), 0.35 + i * 0.17, 0); f.rotation.z = i % 2 ? -0.5 : 0.5; }
        } else blade(g, 0.95, 0.12, 0.15, steel);
        break;
      case 'Greatsword':
        hilt(g, 0.4, 0.5); blade(g, 1.45, 0.2, 0.22, steel, 0.25); break;
      case 'Katana': {
        mesh(geo('cyl', 0.028, 0.03, 0.34, 8), toon('#1f1f2a'), g);
        const tsuba = mesh(geo('cyl', 0.08, 0.08, 0.02, 10), toon('#b8a06a'), g, 0, 0.18, 0);
        void tsuba;
        const moon = id.includes('moon');
        for (let i = 0; i < 6; i++) {   // lâmina levemente curva, em segmentos
          const seg = mesh(geo('box', 0.055, 0.2, 0.025), moon ? glow('#cfe8ff') : steel, g, 0, 0.29 + i * 0.19, 0);
          seg.position.z = -Math.pow(i / 6, 2) * 0.12; seg.rotation.x = -i * 0.035;
        }
        break;
      }
      case 'Dagger': hilt(g, 0.16, 0.18); blade(g, 0.4, 0.09, 0.1, steel, 0.12); break;
      case 'Axe': {
        const giant = id === 'lgd_giant_axe', k = giant ? 1.5 : 1;
        mesh(geo('cyl', 0.035 * k, 0.04 * k, 1.25 * k, 8), toon('#5a4030'), g, 0, 0.45 * k, 0);
        const s = new THREE.Shape(); s.moveTo(0, -0.18); s.quadraticCurveTo(0.42, -0.32, 0.5, 0); s.quadraticCurveTo(0.42, 0.32, 0, 0.18); s.lineTo(0, -0.18);
        const head = new THREE.Mesh(new THREE.ExtrudeGeometry(s, { depth: 0.04, bevelEnabled: true, bevelThickness: 0.015, bevelSize: 0.015, bevelSegments: 1 }), giant ? toon('#9a2a2a') : steel);
        head.scale.setScalar(k); head.position.set(0.02, 0.95 * k, -0.02 * k); g.add(head);
        if (giant) { const b = head.clone(); b.scale.x = -k; g.add(b); for (let i = 0; i < 3; i++) mesh(geo('box', 0.05, 0.05, 0.06), glow('#ff9a4a'), g, 0.25 + i * 0.12, 1.42, 0.03); }
        break;
      }
      case 'Hammer':
        mesh(geo('cyl', 0.035, 0.04, 1.2, 8), toon('#5a4030'), g, 0, 0.45, 0);
        mesh(geo('box', 0.42, 0.26, 0.26), metal('#9aa3aa'), g, 0, 1.08, 0);
        for (const s of [-1, 1]) mesh(geo('box', 0.04, 0.3, 0.3), toon('#6a7178'), g, s * 0.21, 1.08, 0);
        { const sp = mesh(geo('cone', 0.06, 0.18, 4), metal('#9aa3aa'), g, 0, 1.3, 0); void sp; }
        break;
      case 'Scythe': {
        const shadow = id === 'lgd_shadow_scythe';
        mesh(geo('cyl', 0.035, 0.04, 1.9, 8), toon('#2b2238'), g, 0, 0.75, 0);
        const s = new THREE.Shape(); s.moveTo(0, 0); s.quadraticCurveTo(0.55, 0.22, 0.95, -0.25); s.quadraticCurveTo(0.5, 0.02, 0, -0.12); s.lineTo(0, 0);
        const b = new THREE.Mesh(new THREE.ExtrudeGeometry(s, { depth: 0.025, bevelEnabled: false }), shadow ? glow('#9b5cff') : steel);
        b.position.set(0, 1.62, 0); g.add(b);
        if (shadow) mesh(geo('sph', 0.07, 8, 6), glow('#e0c8ff'), g, 0, 1.7, 0);
        break;
      }
      case 'Bow': {
        const cel = id === 'lgd_celestial_bow';
        const limb = new THREE.Mesh(new THREE.TorusGeometry(0.62, 0.03, 6, 24, Math.PI * 0.85), cel ? glow('#ffe9a8') : toon('#8a5a2b'));
        limb.rotation.z = Math.PI / 2 + Math.PI * 0.075; limb.position.set(0, 0.35, -0.1); g.add(limb);
        const top = new THREE.Vector3(0, 0.35 + 0.62 * Math.cos(Math.PI * 0.075), -0.1 - 0.62 * Math.sin(Math.PI * 0.075));
        const bot = new THREE.Vector3(0, 0.35 - 0.62 * Math.cos(Math.PI * 0.075), top.z);
        const str = new THREE.Line(new THREE.BufferGeometry().setFromPoints([top, bot]), new THREE.LineBasicMaterial({ color: '#f1ecd8' })); g.add(str);
        mesh(geo('cyl', 0.04, 0.04, 0.16, 8), toon('#3b2418'), g, 0, 0.35, -0.72);
        if (cel) for (const y of [0.85, -0.15]) mesh(geo('sph', 0.05, 8, 6), glow('#ffffff'), g, 0, y, -0.25);
        break;
      }
      case 'Staff': {
        const rune = id.includes('rune');
        mesh(geo('cyl', 0.035, 0.045, 1.75, 8), toon(rune ? '#3a3a5a' : '#6b4a2e'), g, 0, 0.6, 0);
        for (let i = 0; i < 3; i++) { const p = mesh(geo('cone', 0.025, 0.25, 4), toon(rune ? '#9aa8c8' : '#5a3a20'), g, Math.cos(i * 2.1) * 0.08, 1.55, Math.sin(i * 2.1) * 0.08); p.rotation.set(Math.sin(i * 2.1) * 0.4, 0, -Math.cos(i * 2.1) * 0.4); }
        const c = mesh(new THREE.OctahedronGeometry(0.13, 0), glow(rune ? '#7fb8ff' : '#8ad3ff'), g, 0, 1.62, 0); c.scale.y = 1.5;
        if (rune) for (let i = 0; i < 4; i++) mesh(geo('box', 0.08, 0.02, 0.09), glow('#7fb8ff'), g, 0, 0.3 + i * 0.25, 0);
        break;
      }
      case 'Grimoire': {
        mesh(geo('box', 0.36, 0.46, 0.1), toon('#5a2f7a'), g, 0, 0.12, 0.06);
        mesh(geo('box', 0.33, 0.43, 0.08), toon('#f1e8d0'), g, 0.012, 0.12, 0.06);
        mesh(geo('box', 0.02, 0.46, 0.1), toon('#c9a34a'), g, -0.18, 0.12, 0.06);
        mesh(geo('sph', 0.05, 8, 6), glow('#d68aff'), g, 0, 0.14, 0.12);
        break;
      }
    }
    // Empunhadura: a mão fica na ponta do antebraço (apontando para baixo). Lâminas apontam para frente,
    // cajado e arco ficam de pé ao lado da mão, grimório fica aberto à frente. Nada atravessa o braço.
    const hold = new THREE.Group(); hold.add(g);
    if (type === 'Staff' || type === 'Bow') { g.position.set(0.05, -0.55, 0.12); }
    else if (type === 'Grimoire') { g.rotation.x = 1.3; g.position.set(0, -0.05, 0.12); }
    else { g.rotation.x = 1.25; g.position.set(0, 0, 0.04); }
    return hold;
  }

  // ---------- armaduras e mantos no corpo ----------
  const ARMOR = {
    arm_leather: { body: '#7a5232', trim: '#4a2f1c', shoulder: '#6a4428', plate: false },
    arm_chain: { body: '#8e959c', trim: '#5a6066', shoulder: '#a7aeb4', plate: false, skirt: true, greaves: true },
    arm_knight: { body: '#cfd6dc', trim: '#d8b45a', shoulder: '#e1e6ea', plate: true, skirt: true, greaves: true, helm: true },
  };
  const CLOAK = {
    clk_traveler: { color: '#7a5a3c', len: 0.95, hood: true },
    clk_mage: { color: '#2f4f9a', len: 1.25, trim: '#d8b45a' },
    clk_mystic: { color: '#5a2a8a', len: 1.3, trim: '#c38bff', runes: true },
  };
  function applyGear(g, armorId, cloakId) {
    const rig = g.userData.rig; if (!rig || rig.kind !== 'biped') return;
    if (g.userData.gear) for (const o of g.userData.gear) o.parent && o.parent.remove(o);
    const added = []; g.userData.gear = added;
    const put = (parent, o) => { parent.add(o); added.push(o); return o; };
    const A = ARMOR[armorId], fem = !!rig.fem;
    if (A) {
      const m = A.plate ? metal(A.body) : toon(A.body), t = toon(A.trim), sh = A.plate ? metal(A.shoulder) : toon(A.shoulder);
      // peitoral SEMPRE por fora da roupa (maior que o tronco de cada corpo)
      const chest = put(rig.chest, new THREE.Mesh(geo('cap', 0.215, 0.27), m)); chest.position.set(0, 0.21, 0.005);
      chest.scale.set(fem ? 1.2 : 1.52, 1.04, fem ? 0.92 : 1.0);
      if (fem) for (const sx of [-1, 1]) { const bb = put(rig.chest, new THREE.Mesh(geo('sph', 0.095, 10, 8), m)); bb.position.set(sx * 0.075, 0.27, 0.12); bb.scale.set(1, 0.9, 0.85); }
      if (!A.plate) {   // couro/malha: alças cruzadas e fivela para dar leitura de armadura
        for (const sx of [-1, 1]) { const st = put(rig.chest, new THREE.Mesh(geo('box', 0.06, 0.5, 0.02), t)); st.position.set(0, 0.22, fem ? 0.21 : 0.205); st.rotation.z = sx * 0.6; }
        put(rig.chest, new THREE.Mesh(geo('box', 0.09, 0.09, 0.03), toon('#d8b45a'))).position.set(0, 0.22, fem ? 0.225 : 0.22);
      } else { const c = put(rig.chest, new THREE.Mesh(geo('box', 0.06, 0.34, 0.04), t)); c.position.set(0, 0.24, 0.22); }
      put(rig.chest, new THREE.Mesh(new THREE.TorusGeometry(0.11, 0.035, 6, 16), t)).position.set(0, 0.46, 0);   // gola
      for (const a of rig.arms) {
        const p = put(a.sh, new THREE.Mesh(geo('sph', A.plate ? 0.13 : 0.11, 10, 8), sh)); p.position.y = 0.02; p.scale.set(1.3, 0.82, 1.25);
        const br = put(a.el, new THREE.Mesh(geo('cyl', 0.075, 0.068, 0.17, 8), A.plate ? sh : t)); br.position.y = -0.17;
      }
      const belt = put(rig.body, new THREE.Mesh(geo('cyl', fem ? 0.23 : 0.25, fem ? 0.23 : 0.25, 0.07, 14), t)); belt.position.y = 1.04;
      if (A.skirt) { const sk = put(rig.body, new THREE.Mesh(new THREE.CylinderGeometry(0.25, 0.32, 0.24, 14, 1, true), toon(A.body, { side: THREE.DoubleSide }))); sk.position.y = 0.88; }
      if (A.greaves || !A.plate) for (const l of rig.legs) { const gr = put(l.knee, new THREE.Mesh(geo('cyl', 0.098, 0.09, 0.26, 8), A.plate ? sh : t)); gr.position.y = -0.2; }
      if (A.helm) { const h = put(rig.head, new THREE.Mesh(new THREE.SphereGeometry(0.235, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.52), metal('#c4ccd2'))); h.position.y = 0.03; h.rotation.x = -0.12;
        const crest = put(rig.head, new THREE.Mesh(geo('box', 0.03, 0.12, 0.28), t)); crest.position.set(0, 0.25, -0.02); }
    }
    const C = CLOAK[cloakId];
    if (C) {
      // capa curva atrás do corpo (meio cilindro aberto), presa nos ombros: não entra no tronco nem nas pernas
      const pivotC = put(rig.chest, new THREE.Group()); pivotC.position.set(0, 0.47, -0.03);
      const cm = toon(C.color, { side: THREE.DoubleSide });
      const cloth = new THREE.Mesh(new THREE.CylinderGeometry(0.27, 0.46, C.len, 16, 4, true, Math.PI / 2 + 0.15, Math.PI - 0.3), cm);
      cloth.position.y = -C.len / 2; pivotC.add(cloth);
      const inner = new THREE.Mesh(new THREE.CylinderGeometry(0.262, 0.452, C.len - 0.02, 16, 1, true, Math.PI / 2 + 0.17, Math.PI - 0.34), toon(C.trim ? C.trim : '#3a2a20', { side: THREE.DoubleSide }));
      inner.position.y = -C.len / 2; inner.scale.setScalar(0.985); if (!C.trim) inner.visible = false; pivotC.add(inner);
      if (C.trim) { const hem = new THREE.Mesh(new THREE.TorusGeometry(0.46, 0.025, 4, 24, Math.PI - 0.3), C.runes ? glow(C.trim) : toon(C.trim)); hem.rotation.set(Math.PI / 2, 0, Math.PI + 0.15); hem.position.y = -C.len; pivotC.add(hem); }
      if (C.runes) for (let i = 0; i < 3; i++) { const rr = new THREE.Mesh(new THREE.OctahedronGeometry(0.035, 0), glow('#e0c8ff')); const ang = Math.PI + (i - 1) * 0.5; rr.position.set(Math.sin(ang) * 0.4, -C.len * 0.62, Math.cos(ang) * 0.4); pivotC.add(rr); }
      for (const sx of [-1, 1]) { const clasp = new THREE.Mesh(geo('sph', 0.04, 8, 6), toon('#d8b45a')); clasp.position.set(sx * 0.2, 0.0, 0.12); pivotC.add(clasp); }
      if (C.hood) { const hd = new THREE.Mesh(new THREE.SphereGeometry(0.2, 12, 8, Math.PI / 2, Math.PI, 0, Math.PI / 2), cm); hd.position.set(0, 0.04, -0.06); hd.rotation.x = Math.PI * 0.55; pivotC.add(hd); }
      pivotC.rotation.x = 0.1; pivotC.userData.base = 0.1;
      rig.cape = pivotC;
    }
  }

  // ---------- Bosses de masmorra (um visual próprio para cada) ----------
  function crown(head, color = '#e0b84a') {
    const c = new THREE.Group(); c.position.y = 0.22; head.add(c);
    mesh(geo('cyl', 0.17, 0.17, 0.06, 12), toon(color), c);
    for (let i = 0; i < 6; i++) { const a = i / 6 * Math.PI * 2; mesh(geo('cone', 0.03, 0.1, 4), toon(color), c, Math.cos(a) * 0.16, 0.07, Math.sin(a) * 0.16); }
  }
  const BOSS = {
    dng_valtena_catacombs: () => { const g = MD.humanoid({ skin: '#ebe4d2', shirt: '#ebe4d2', bones: true, eyeGlow: '#7fd0ff', scale: 2.1 }); crown(g.userData.head);
      g.userData.hand.add(weaponModel('Greatsword')); applyGear(g, null, 'clk_mystic'); return g; },
    dng_valtena_mine: () => { const g = new THREE.Group(), body = new THREE.Group(); g.add(body);   // Golem de cristal
      const rock = toon('#6a6f5e', { flatShading: true }), cr = glow('#8fffb0');
      const t = mesh(new THREE.DodecahedronGeometry(1.3, 0), rock, body, 0, 2.4, 0); t.scale.set(1.2, 1, 0.9);
      mesh(new THREE.DodecahedronGeometry(0.6, 0), rock, body, 0, 3.8, 0.2);
      for (const s of [-1, 1]) { mesh(new THREE.DodecahedronGeometry(0.55, 0), rock, body, s * 1.6, 2.6, 0); mesh(new THREE.DodecahedronGeometry(0.5, 0), rock, body, s * 1.8, 1.6, 0.2); mesh(new THREE.DodecahedronGeometry(0.55, 0), rock, body, s * 0.6, 0.6, 0); }
      for (let i = 0; i < 7; i++) { const c = mesh(new THREE.OctahedronGeometry(0.25, 0), cr, body, (i % 3 - 1) * 0.6, 3 + (i % 2) * 0.5, -0.6 - (i % 2) * 0.2); c.scale.y = 2; c.rotation.z = (i - 3) * 0.2; }
      for (const s of [-1, 1]) mesh(geo('sph', 0.1, 6, 6), cr, body, s * 0.22, 3.85, 0.72);
      g.userData.rig = { body, kind: 'float', arms: [], phase: 0 }; MD.blob(g, 2); return g; },
    dng_valtena_crypt: () => { const g = MD.wraith('#4a5a7a', '#9ff0ff'); g.scale.setScalar(2); const st = weaponModel('Staff', 'wpn_rune_staff'); st.position.set(0.7, 0.4, 0.2); g.add(st); return g; },
    dng_lunaris_roots: () => MD.quadruped({ color: '#3a5a2a', dark: '#1a2a10', eyes: '#ffe04a', spikes: true, horns: true, scale: 2.6 }),
    dng_lunaris_sanctum: () => { const g = MD.humanoid({ skin: '#f0e2d0', shirt: '#d7e6e2', pants: '#8fa7a0', boots: '#6a7a76', scale: 2.2, hair: 'long', hairColor: '#e9e0b0', eyeGlow: '#7fffe0' });
      applyGear(g, 'arm_knight', 'clk_mage'); g.userData.hand.add(weaponModel('Greatsword')); return g; },
    dng_lunaris_abyss: () => { const g = MD.quadruped({ color: '#2a1f4a', dark: '#120a24', eyes: '#c38bff', horns: true, scale: 2.4 });
      const wm = toon('#3a2a6a', { side: THREE.DoubleSide });
      for (const s of [-1, 1]) { const sh = new THREE.Shape(); sh.moveTo(0, 0); sh.lineTo(1.6, 0.9); sh.lineTo(1.3, -0.2); sh.lineTo(0.9, 0.1); sh.lineTo(0.6, -0.3); sh.lineTo(0, 0);
        const w = new THREE.Mesh(new THREE.ShapeGeometry(sh), wm); w.scale.x = s; w.position.set(s * 0.25, 1.15, 0.1); w.rotation.y = s * 0.3; g.userData.rig.body.add(w); }
      return g; },
  };
  const bossModel = dungeonId => BOSS[dungeonId] ? MD.track(BOSS[dungeonId]()) : null;

  return { weaponModel, applyGear, bossModel, ARMOR, CLOAK };
}
