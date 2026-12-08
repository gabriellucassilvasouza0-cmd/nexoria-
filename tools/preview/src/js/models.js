// Nexoria — modelos da prévia: personagens articulados (pernas, braços, rosto, cabelo), monstros e animação.
// Tudo procedural (sem assets de terceiros). Sombreamento "toon" em 3 tons para o visual anime.
export function createModels(THREE) {
  // ---------- materiais ----------
  const grad = new THREE.DataTexture(new Uint8Array([90, 90, 90, 255, 175, 175, 175, 255, 255, 255, 255, 255]), 3, 1);
  grad.minFilter = grad.magFilter = THREE.NearestFilter; grad.needsUpdate = true;
  const cache = new Map();
  const toon = (color, o = {}) => {
    const k = color + JSON.stringify(o);
    if (!cache.has(k)) cache.set(k, new THREE.MeshToonMaterial({ color, gradientMap: grad, ...o }));
    return cache.get(k);
  };
  const glow = color => { const k = 'glow' + color; if (!cache.has(k)) cache.set(k, new THREE.MeshBasicMaterial({ color })); return cache.get(k); };

  const G = {
    cap: (r, len) => new THREE.CapsuleGeometry(r, len, 4, 10),
    sph: (r, w = 14, h = 10) => new THREE.SphereGeometry(r, w, h),
    cone: (r, h, s = 8) => new THREE.ConeGeometry(r, h, s),
    box: (w, h, d) => new THREE.BoxGeometry(w, h, d),
    cyl: (a, b, h, s = 10) => new THREE.CylinderGeometry(a, b, h, s),
  };
  const geoCache = new Map();
  const geo = (name, ...a) => { const k = name + a.join(','); if (!geoCache.has(k)) geoCache.set(k, G[name](...a)); return geoCache.get(k); };
  const mesh = (g, m, parent, x = 0, y = 0, z = 0) => { const o = new THREE.Mesh(g, m); o.position.set(x, y, z); if (parent) parent.add(o); return o; };
  const pivot = (parent, x, y, z) => { const p = new THREE.Group(); p.position.set(x, y, z); parent.add(p); return p; };

  // sombra redonda no chão (barata e funciona em qualquer celular)
  const shadowTex = (() => {
    const c = document.createElement('canvas'); c.width = c.height = 64;
    const x = c.getContext('2d'), gr = x.createRadialGradient(32, 32, 2, 32, 32, 32);
    gr.addColorStop(0, 'rgba(0,0,0,.55)'); gr.addColorStop(1, 'rgba(0,0,0,0)');
    x.fillStyle = gr; x.fillRect(0, 0, 64, 64);
    return new THREE.CanvasTexture(c);
  })();
  const shadowMat = new THREE.MeshBasicMaterial({ map: shadowTex, transparent: true, depthWrite: false });
  function blob(parent, r) {
    const s = new THREE.Mesh(new THREE.PlaneGeometry(r * 2, r * 2), shadowMat);
    s.rotation.x = -Math.PI / 2; s.position.y = 0.03; s.renderOrder = -1; s.userData.keep = true;
    parent.add(s);
  }

  // ---------- humanoide articulado ----------
  // opts: skin, shirt, pants, boots, hair, hairColor, eyes, eyeGlow, scale, hunch, bones, noFace
  function humanoid(o) {
    const root = new THREE.Group(), body = new THREE.Group(); root.add(body);
    const skin = toon(o.skin), shirt = toon(o.shirt), pants = toon(o.pants || '#3a3440'), boots = toon(o.boots || '#4a3426');
    const fem = !!o.female, thin = o.bones ? 0.55 : fem ? 0.86 : 1.06;
    // pernas: quadril -> coxa -> joelho -> canela -> bota
    const legs = [-1, 1].map(s => {
      const hip = pivot(body, s * (fem ? 0.115 : 0.13), 0.94, 0);
      mesh(geo('cap', 0.1 * thin, 0.3), o.bones ? skin : pants, hip, 0, -0.22, 0);
      const knee = pivot(hip, 0, -0.44, 0);
      mesh(geo('cap', 0.085 * thin, 0.28), o.bones ? skin : pants, knee, 0, -0.19, 0);
      if (!o.bones) mesh(geo('box', 0.17, 0.13, 0.3), boots, knee, 0, -0.42, 0.04);
      return { hip, knee };
    });
    const pelvis = mesh(geo('sph', 0.2, 12, 8), o.bones ? skin : pants, body, 0, 0.98, 0); pelvis.scale.set(fem ? 1.12 : 1, 0.62, 0.72);
    if (o.skirt) { const sk = mesh(new THREE.CylinderGeometry(0.2, 0.33, 0.36, 14, 1, true), toon(o.skirt, { side: THREE.DoubleSide }), body, 0, 0.82, 0); void sk; }
    // tronco (peito mais largo que a cintura) + cinto
    const chest = pivot(body, 0, 1.08, 0);
    if (o.bones) {
      mesh(geo('cyl', 0.035, 0.035, 0.45, 6), skin, chest, 0, 0.2, -0.02);
      for (let i = 0; i < 4; i++) { const r = new THREE.Mesh(new THREE.TorusGeometry(0.15 - i * 0.012, 0.018, 4, 12, Math.PI * 1.3), skin); r.position.set(0, 0.12 + i * 0.09, 0.02); r.rotation.set(Math.PI / 2, 0, Math.PI * 0.85); chest.add(r); }
    } else {
      const t = mesh(geo('cap', 0.2, 0.28), shirt, chest, 0, 0.2, 0);
      if (fem) {   // ombros e cintura mais estreitos, busto, quadril mais largo
        t.scale.set(1.1, 0.96, 0.8);
        for (const s2 of [-1, 1]) { const b = mesh(geo('sph', 0.085, 10, 8), shirt, chest, s2 * 0.075, 0.27, 0.11); b.scale.set(1, 0.9, 0.85); }
      } else t.scale.set(1.4, 1.02, 0.9);
      { const col = mesh(new THREE.TorusGeometry(0.1, 0.025, 6, 16), toon(o.trim || '#e8dcc0'), chest, 0, 0.47, 0.01); col.rotation.x = Math.PI / 2 + 0.25; }   // gola
      mesh(geo('box', 0.4, 0.06, 0.27), toon(o.belt || '#2b1f18'), chest, 0, -0.04, 0);
      mesh(geo('box', 0.07, 0.05, 0.02), toon('#d8b45a'), chest, 0, -0.04, 0.14);
    }
    // braços: ombro -> braço -> cotovelo -> antebraço -> mão (a arma vai na mão direita)
    const arms = [-1, 1].map(s => {
      const sh = pivot(chest, s * (fem ? 0.245 : 0.3), 0.4, 0);
      sh.rotation.z = s * 0.12;
      mesh(geo('cap', 0.072 * thin, 0.22), o.bones ? skin : shirt, sh, 0, -0.16, 0);
      const el = pivot(sh, 0, -0.33, 0);
      mesh(geo('cap', 0.062 * thin, 0.2), skin, el, 0, -0.13, 0);
      mesh(geo('sph', 0.07, 8, 6), skin, el, 0, -0.29, 0.01);
      const hand = pivot(el, 0, -0.31, 0.06);
      return { sh, el, hand };
    });
    // pescoço e cabeça
    mesh(geo('cyl', 0.06, 0.07, 0.14, 8), skin, chest, 0, 0.5, 0);
    const head = pivot(chest, 0, 0.7, 0.01);
    const skull = mesh(geo('sph', 0.21, 16, 12), skin, head); skull.scale.set(fem ? 0.92 : 0.97, 1.06, 0.98);   // cabeça um pouco maior (proporção anime)
    mesh(geo('box', 0.2, 0.08, 0.14), skin, head, 0, -0.13, 0.04);   // queixo
    if (!o.noFace) {
      const eyeC = o.eyeGlow ? glow(o.eyeGlow) : toon(o.eyes || '#4a3424');
      for (const s of [-1, 1]) {
        if (o.bones) { mesh(geo('sph', 0.05, 8, 6), toon('#1b1512'), head, s * 0.075, 0.02, 0.16); if (o.eyeGlow) mesh(geo('sph', 0.02, 6, 4), eyeC, head, s * 0.075, 0.02, 0.19); continue; }
        const er = fem ? 0.062 : 0.054;
        if (!o.eyeGlow) { const w = mesh(geo('sph', er, 10, 8), toon('#ffffff'), head, s * 0.078, 0.012, 0.165); w.scale.set(1, 1.3, 0.45); }
        if (fem && !o.eyeGlow && !o.bones) { const lash = mesh(geo('box', 0.09, 0.02, 0.02), toon('#1a1210'), head, s * 0.08, 0.075, 0.185); lash.rotation.z = s * -0.25; }
        const iris = mesh(geo('sph', o.eyeGlow ? 0.036 : (fem ? 0.04 : 0.035), 8, 6), eyeC, head, s * 0.078, 0.006, 0.19); iris.scale.set(1, 1.35, 0.45);
        if (!o.eyeGlow) mesh(geo('sph', 0.009, 4, 4), glow('#ffffff'), head, s * 0.068, 0.03, 0.197);   // brilho do olho (anime)
        const brow = mesh(geo('box', 0.075, 0.014, 0.02), toon(o.hairColor || '#2a1d15'), head, s * 0.078, 0.085, 0.172);
        brow.rotation.z = s * (o.angry ? 0.35 : -0.08);
      }
      if (!o.bones) {
        const nose = mesh(geo('cone', 0.022, 0.06, 5), skin, head, 0, -0.035, 0.2); nose.rotation.x = Math.PI / 2;
        mesh(geo('box', fem ? 0.06 : 0.07, fem ? 0.02 : 0.012, 0.012), toon(o.mouth || (fem ? '#c4505e' : '#8a4a40')), head, 0, -0.105, 0.178);
      } else mesh(geo('box', 0.12, 0.03, 0.02), toon('#2a2520'), head, 0, -0.12, 0.16);
    }
    if (o.hair) hair(head, o.hair, toon(o.hairColor || '#2a1d15'));
    const rig = { body, chest, head, legs, arms, hunch: o.hunch || 0, phase: 0, kind: 'biped', fem };
    chest.rotation.x = rig.hunch;
    root.userData.rig = rig;
    root.userData.hand = arms[1].hand;
    root.userData.head = head;
    blob(root, 0.55);
    root.scale.setScalar(o.scale || 1);
    return root;
  }

  // cabelos: curto, longo, espetado, rabo de cavalo, coque
  function hair(head, style, m) {
    const capG = new THREE.SphereGeometry(0.215, 16, 10, 0, Math.PI * 2, 0, Math.PI * 0.55);
    const cap = mesh(capG, m, head, 0, 0.02, -0.01); cap.rotation.x = -0.25;
    for (let i = -2; i <= 2; i++) {   // franja
      const b = mesh(geo('cone', 0.05, 0.14, 4), m, head, i * 0.06, 0.12, 0.17);
      b.rotation.x = Math.PI - 0.5; b.rotation.z = i * 0.15;
    }
    if (style === 'long') {   // volume arredondado atrás da cabeça + mechas até os ombros
      const back = mesh(geo('sph', 0.215, 14, 10), m, head, 0, -0.06, -0.06); back.scale.set(1.02, 1.35, 0.85);
      for (let i = -2; i <= 2; i++) { const l = mesh(geo('cap', 0.055, 0.28), m, head, i * 0.075, -0.24, -0.1 - Math.abs(i) * 0.01); l.rotation.x = 0.15; }
      for (const s of [-1, 1]) { const side = mesh(geo('cap', 0.05, 0.22), m, head, s * 0.19, -0.1, 0.04); side.rotation.z = s * 0.08; }
    }
    if (style === 'pony') { mesh(geo('sph', 0.07, 8, 6), m, head, 0, 0.06, -0.22); const t = mesh(geo('cap', 0.06, 0.32), m, head, 0, -0.16, -0.27); t.rotation.x = 0.25; }
    if (style === 'spiky') for (let i = 0; i < 7; i++) {
      const a = (i / 7) * Math.PI * 2, s = mesh(geo('cone', 0.06, 0.2, 4), m, head, Math.cos(a) * 0.12, 0.17, Math.sin(a) * 0.12 - 0.02);
      s.rotation.set(Math.sin(a) * 0.7, 0, -Math.cos(a) * 0.7);
    }
    if (style === 'bun') mesh(geo('sph', 0.09, 10, 8), m, head, 0, 0.2, -0.12);
  }

  // ---------- raças do jogador (masculino e feminino) ----------
  const RACE = {
    Human: { skin: '#f0c4a0', shirt: '#3f6fb5', pants: '#2f3a55', hair: 'short', fHair: 'pony', hairColor: '#5a3a24', eyes: '#3b5f8a', trim: '#e8dcc0' },
    Elf: { skin: '#f6dcc2', shirt: '#2f8f6f', pants: '#2a4a3a', hair: 'long', fHair: 'long', hairColor: '#ece4b8', eyes: '#2fa36f', trim: '#d8b45a', fSkirt: '#256f58' },
    Orc: { skin: '#7fae5a', shirt: '#6b4a2e', pants: '#3a3026', hair: 'pony', fHair: 'pony', hairColor: '#1d1a16', eyes: '#d9a83a', angry: true, trim: '#9a7a4a', bulk: 1.08 },
    BeastHumanoid: { skin: '#dcae80', shirt: '#8a5a3a', pants: '#4a3426', hair: 'spiky', fHair: 'long', hairColor: '#8a5a32', eyes: '#e08a1f', trim: '#f0e0c8' },
    Vampire: { skin: '#ece4ee', shirt: '#2a1830', pants: '#1a1220', hair: 'long', fHair: 'long', hairColor: '#15121a', eyes: '#d01f3a', mouth: '#7a1a2a', trim: '#b0203a', fSkirt: '#3a1830' },
    Angel: { skin: '#f7dfcc', shirt: '#f4f6ff', pants: '#d8dcef', hair: 'bun', fHair: 'long', hairColor: '#f2d27a', eyes: '#e0a82a', trim: '#e0b84a', fSkirt: '#eef0fb' },
    Demon: { skin: '#c8604f', shirt: '#3a1418', pants: '#1e0c0e', hair: 'spiky', fHair: 'long', hairColor: '#1a0c0e', eyes: '#ff8a1f', eyeGlowF: true, angry: true, trim: '#ff6a2a' },
    Dragon: { skin: '#b4cfa2', shirt: '#2f5a3a', pants: '#203a28', hair: 'short', fHair: 'pony', hairColor: '#2a5a34', eyes: '#f0c02a', trim: '#d8b45a' },
  };
  // cauda em 3 segmentos (balança na animação)
  function tail(rig, color, thick, tip) {
    const t = pivot(rig.body, 0, 0.95, -0.14); let parent = t, r = thick;
    for (let i = 0; i < 3; i++) { const seg = pivot(parent, 0, 0, i ? -0.2 : 0); const c = mesh(geo('cap', r, 0.18), toon(color), seg, 0, -0.04, -0.1); c.rotation.x = -1.2 + i * 0.25; parent = seg; r *= 0.78; }
    if (tip) tip(parent);
    rig.tail = t;
  }
  function featherWings(rig, color, tipColor) {
    rig.wings = [-1, 1].map(s => {
      const p = pivot(rig.chest, s * 0.1, 0.32, -0.17);
      for (let i = 0; i < 7; i++) {
        const len = 0.45 + i * 0.09, f = mesh(geo('box', 0.09, len, 0.02), toon(i > 4 ? tipColor : color), p, 0, 0, 0);
        f.geometry = f.geometry; f.position.set(s * (0.12 + i * 0.09), 0.1 + i * 0.03 - len * 0.15, -0.02 * i); f.rotation.z = -s * (0.55 + i * 0.16);
      }
      p.rotation.y = s * 0.45; return p;
    });
  }
  function membraneWings(rig, color, bone) {
    rig.wings = [-1, 1].map(s => {
      const p = pivot(rig.chest, s * 0.1, 0.32, -0.17);
      const sh = new THREE.Shape(); sh.moveTo(0, 0); sh.lineTo(0.55, 0.5); sh.lineTo(1.05, 0.38); sh.quadraticCurveTo(0.85, 0.05, 0.95, -0.25); sh.quadraticCurveTo(0.7, -0.1, 0.62, -0.38); sh.quadraticCurveTo(0.4, -0.15, 0, 0);
      const w = new THREE.Mesh(new THREE.ShapeGeometry(sh), toon(color, { side: THREE.DoubleSide })); w.scale.x = s; p.add(w);
      for (const [x, y] of [[1.05, 0.38], [0.95, -0.25], [0.62, -0.38]]) { const len = Math.hypot(x - 0.55, y - 0.5), bn = mesh(geo('cyl', 0.018, 0.012, len, 5), toon(bone), p, s * (0.55 + x) / 2, (0.5 + y) / 2, 0.005); bn.rotation.z = Math.atan2(s * (x - 0.55), -(y - 0.5)) + Math.PI; }
      const arm = mesh(geo('cyl', 0.025, 0.02, 0.74, 5), toon(bone), p, s * 0.27, 0.25, 0.005); arm.rotation.z = -s * 0.83;
      p.rotation.y = s * 0.5; return p;
    });
  }
  function curvedHorns(head, color, size = 1) {
    for (const s of [-1, 1]) { const h = new THREE.Mesh(new THREE.TorusGeometry(0.09 * size, 0.026 * size, 6, 10, Math.PI * 0.85), toon(color)); h.position.set(s * 0.12, 0.17, -0.02); h.rotation.set(0, s * Math.PI / 2, s > 0 ? 0.4 : Math.PI - 0.4); head.add(h); }
  }

  function playerModel(race, female = false) {
    const L = RACE[race] || RACE.Human;
    const look = Object.assign({}, L, { female, hair: female ? (L.fHair === 'pony' || L.fHair === 'spiky' ? 'long' : L.fHair) : L.hair, skirt: female ? (L.fSkirt || L.pants) : null });
    if (female && race === 'Human') look.hair = 'pony';
    const g = humanoid(look), rig = g.userData.rig, head = rig.head, chest = rig.chest;
    if (L.bulk) { rig.chest.scale.set(L.bulk + 0.06, L.bulk, L.bulk); }
    const skin = toon(L.skin), trim = toon(L.trim);
    switch (race) {
      case 'Human': {   // aventureiro: lenço no pescoço e bolsa
        const sc = mesh(new THREE.TorusGeometry(0.1, 0.04, 6, 14), toon('#b8402e'), chest, 0, 0.5, 0.01); sc.rotation.x = Math.PI / 2;
        mesh(geo('box', 0.14, 0.12, 0.08), toon('#6a4426'), rig.body, 0.2, 0.96, 0.1);
        break;
      }
      case 'Elf': {
        for (const s of [-1, 1]) { const e = mesh(geo('cone', 0.035, 0.28, 4), skin, head, s * 0.205, 0.04, -0.02); e.rotation.z = -s * 1.2; e.rotation.x = -0.35; }
        const circ = mesh(new THREE.TorusGeometry(0.205, 0.012, 6, 24), trim, head, 0, 0.1, 0); circ.rotation.x = Math.PI / 2 - 0.25;
        mesh(new THREE.OctahedronGeometry(0.025, 0), glow('#7fffd0'), head, 0, 0.13, 0.205);
        for (const s of [-1, 1]) { const leaf = mesh(geo('cone', 0.09, 0.2, 3), toon('#3fa37a'), rig.arms[s > 0 ? 1 : 0].sh, 0, 0.06, 0); leaf.rotation.z = -s * 1.3; leaf.scale.z = 0.3; }
        break;
      }
      case 'Orc': {
        for (const s of [-1, 1]) { const t = mesh(geo('cone', 0.03, 0.12, 5), toon('#f4ead2'), head, s * 0.065, -0.12, 0.165); t.rotation.x = Math.PI - 0.3; }
        const brow = mesh(geo('box', 0.26, 0.04, 0.06), skin, head, 0, 0.1, 0.17); brow.rotation.x = 0.2;
        for (const s of [-1, 1]) mesh(geo('box', 0.012, 0.08, 0.01), toon('#a8322a'), head, s * 0.11, -0.03, 0.188);   // pintura de guerra
        const fur = mesh(geo('sph', 0.15, 10, 8), toon('#7a6a52'), rig.arms[0].sh, 0, 0.03, 0); fur.scale.set(1.3, 0.8, 1.2);
        mesh(geo('cone', 0.05, 0.16, 5), toon('#e8dcc0'), rig.arms[0].sh, 0, 0.15, 0);
        break;
      }
      case 'BeastHumanoid': {
        for (const s of [-1, 1]) { const e = mesh(geo('cone', 0.075, 0.2, 4), toon(L.hairColor), head, s * 0.13, 0.24, -0.02); e.rotation.z = -s * 0.3;
          const inner = mesh(geo('cone', 0.04, 0.12, 4), toon('#f2a8a8'), head, s * 0.13, 0.235, 0.012); inner.rotation.z = -s * 0.3; }
        const collar = mesh(new THREE.TorusGeometry(0.13, 0.06, 6, 14), toon(L.trim), chest, 0, 0.47, 0); collar.rotation.x = Math.PI / 2;
        tail(rig, L.hairColor, 0.08, p => mesh(geo('sph', 0.08, 8, 6), toon('#f0e0c8'), p, 0, -0.1, -0.28));
        break;
      }
      case 'Vampire': {
        const cw = toon('#140c18', { side: THREE.DoubleSide }), cr = toon('#8a1430', { side: THREE.DoubleSide });
        const cp = pivot(chest, 0, 0.47, -0.03); cp.rotation.x = 0.1; cp.userData.base = 0.1; rig.cape = cp;
        const c = mesh(new THREE.CylinderGeometry(0.27, 0.45, 1.15, 16, 3, true, Math.PI / 2 + 0.15, Math.PI - 0.3), cw, cp, 0, -0.575, 0); void c;
        const lining = mesh(new THREE.CylinderGeometry(0.262, 0.44, 1.13, 16, 1, true, Math.PI / 2 + 0.17, Math.PI - 0.34), cr, cp, 0, -0.575, 0); void lining;
        for (const s of [-1, 1]) { const col = mesh(new THREE.PlaneGeometry(0.22, 0.3), cr, chest, s * 0.17, 0.58, -0.05); col.rotation.set(-0.3, s * 0.5, 0); }
        for (const s of [-1, 1]) { const f = mesh(geo('cone', 0.008, 0.035, 3), toon('#ffffff'), head, s * 0.022, -0.125, 0.18); f.rotation.x = Math.PI; }
        mesh(new THREE.OctahedronGeometry(0.035, 0), glow('#ff2a4a'), chest, 0, 0.42, 0.15);
        break;
      }
      case 'Angel': {
        featherWings(rig, '#ffffff', '#f2e2b0');
        const halo = new THREE.Mesh(new THREE.TorusGeometry(0.17, 0.02, 8, 28), glow('#ffe38a')); halo.position.y = 0.34; halo.rotation.x = Math.PI / 2; head.add(halo);
        mesh(geo('box', 0.08, 0.08, 0.02), glow('#ffe38a'), chest, 0, 0.3, 0.17);
        break;
      }
      case 'Demon': {
        curvedHorns(head, '#2a0f10', 1.1);
        membraneWings(rig, '#5a1218', '#2a0f10');
        tail(rig, L.skin, 0.035, p => { const sp = mesh(geo('cone', 0.07, 0.14, 3), toon('#2a0f10'), p, 0, -0.08, -0.32); sp.rotation.x = -1.6; });
        for (const s of [-1, 1]) mesh(geo('box', 0.012, 0.06, 0.01), glow('#ff7a2a'), head, s * 0.1, -0.06, 0.19);
        break;
      }
      case 'Dragon': {
        for (const s of [-1, 1]) { const h = mesh(geo('cone', 0.035, 0.26, 5), toon('#e8dcc0'), head, s * 0.1, 0.18, -0.08); h.rotation.set(-1.0, 0, -s * 0.25); }
        for (const s of [-1, 1]) for (let i = 0; i < 3; i++) mesh(geo('box', 0.03, 0.03, 0.01), toon('#5f8f55'), head, s * (0.15 + i * 0.012), -0.02 - i * 0.04, 0.12);
        for (let i = 0; i < 5; i++) mesh(geo('cone', 0.04, 0.12, 4), toon('#3f7a4a'), chest, 0, 0.45 - i * 0.12, -0.2 - (i === 0 ? 0.02 : 0));
        membraneWings(rig, '#3f7a4a', '#d8d0b0');
        tail(rig, L.shirt, 0.09, null);
        break;
      }
    }
    g.userData.race = race;
    return g;
  }

  // ---------- monstros ----------
  function quadruped(o) {
    const root = new THREE.Group(), body = new THREE.Group(); root.add(body);
    const fur = toon(o.color), dark = toon(o.dark || '#2b2622');
    const torso = mesh(geo('cap', 0.32, 0.9), fur, body, 0, 0.82, 0); torso.rotation.x = Math.PI / 2; torso.scale.set(1, 1, 0.9);
    mesh(geo('sph', 0.36, 12, 10), fur, body, 0, 0.88, 0.42);   // peito
    const neck = pivot(body, 0, 1.0, 0.62);
    const head = pivot(neck, 0, 0.12, 0.2);
    mesh(geo('sph', 0.24, 12, 10), fur, head);
    const snout = mesh(geo('cone', 0.13, 0.36, 8), fur, head, 0, -0.05, 0.27); snout.rotation.x = Math.PI / 2;
    mesh(geo('sph', 0.05, 6, 6), dark, head, 0, -0.04, 0.45);
    for (const s of [-1, 1]) {
      const e = mesh(geo('cone', 0.07, 0.2, 4), fur, head, s * 0.13, 0.22, -0.04); e.rotation.z = -s * 0.25;
      mesh(geo('sph', 0.035, 6, 6), glow(o.eyes || '#ffd24a'), head, s * 0.1, 0.06, 0.18);
    }
    if (o.horns) for (const s of [-1, 1]) { const h = mesh(geo('cone', 0.06, 0.35, 5), toon('#e8dcc0'), head, s * 0.15, 0.2, 0.02); h.rotation.set(-0.6, 0, -s * 0.5); }
    const legs = [[-1, 1], [1, 1], [-1, -1], [1, -1]].map(([sx, sz]) => {
      const hip = pivot(body, sx * 0.2, 0.72, sz * 0.4);
      mesh(geo('cap', 0.085, 0.26), fur, hip, 0, -0.17, 0);
      const knee = pivot(hip, 0, -0.36, 0);
      mesh(geo('cap', 0.065, 0.24), fur, knee, 0, -0.14, sz > 0 ? 0.02 : -0.02);
      mesh(geo('sph', 0.08, 6, 6), dark, knee, 0, -0.3, 0.04);
      return { hip, knee, sz };
    });
    const tail = pivot(body, 0, 0.92, -0.55);
    const t = mesh(geo('cap', 0.07, 0.45), fur, tail, 0, 0.05, -0.25); t.rotation.x = -0.9;
    if (o.spikes) for (let i = 0; i < 7; i++) { const c = mesh(geo('cone', 0.09, 0.42, 5), toon('#c9a46b'), body, (i % 2 ? 0.12 : -0.12), 1.15, -0.5 + i * 0.17); c.rotation.x = -0.4; }
    root.userData.rig = { body, head, legs, tail, kind: 'quad', phase: 0 };
    blob(root, 0.85);
    root.scale.setScalar(o.scale || 1);
    return root;
  }

  function spider(color) {
    const root = new THREE.Group(), body = new THREE.Group(); root.add(body);
    const m = toon(color), mark = toon('#b8322e');
    const abd = mesh(geo('sph', 0.55, 14, 10), m, body, 0, 0.85, -0.45); abd.scale.set(1, 0.85, 1.15);
    const stripe = mesh(geo('box', 0.12, 0.05, 0.6), mark, body, 0, 1.3, -0.45); stripe.rotation.x = 0.15;
    mesh(geo('sph', 0.3, 12, 10), m, body, 0, 0.72, 0.25);
    for (let i = 0; i < 6; i++) mesh(geo('sph', i < 2 ? 0.055 : 0.035, 6, 6), glow('#ff3b3b'), body, (i % 2 ? 1 : -1) * (0.06 + Math.floor(i / 2) * 0.05), 0.86 - Math.floor(i / 2) * 0.04, 0.5 - Math.floor(i / 2) * 0.03);
    for (const s of [-1, 1]) { const f = mesh(geo('cone', 0.035, 0.18, 4), toon('#e8e0d0'), body, s * 0.07, 0.56, 0.5); f.rotation.x = Math.PI - 0.3; }
    const legs = [];
    for (let i = 0; i < 8; i++) {
      const s = i < 4 ? -1 : 1, k = i % 4;
      const hip = pivot(body, s * 0.22, 0.78, 0.4 - k * 0.2);
      hip.rotation.y = s * (-0.6 + k * 0.4);
      const up = mesh(geo('cap', 0.04, 0.5), m, hip, s * 0.3, 0.18, 0); up.rotation.z = -s * 1.0;
      const lo = mesh(geo('cap', 0.035, 0.6), m, hip, s * 0.68, -0.25, 0); lo.rotation.z = s * 0.45;
      legs.push({ hip, s, k });
    }
    root.userData.rig = { body, legs, kind: 'spider', phase: 0 };
    blob(root, 1.0);
    return root;
  }

  function wraith(color, eyes) {
    const root = new THREE.Group(), body = new THREE.Group(); root.add(body);
    const m = toon(color, { transparent: true, opacity: 0.85, side: THREE.DoubleSide });
    const robeG = new THREE.ConeGeometry(0.62, 1.9, 14, 3, true);
    const pos = robeG.attributes.position;   // barra rasgada
    for (let i = 0; i < pos.count; i++) if (pos.getY(i) < -0.9) pos.setY(i, pos.getY(i) + (i % 3) * 0.12);
    robeG.computeVertexNormals();
    const robe = mesh(robeG, m, body, 0, 1.15, 0); robe.rotation.x = Math.PI;
    const hood = mesh(new THREE.SphereGeometry(0.34, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.62), m, body, 0, 2.1, 0); hood.rotation.x = -0.35;
    mesh(geo('sph', 0.24, 10, 8), toon('#07060a'), body, 0, 2.03, 0.08);
    for (const s of [-1, 1]) mesh(geo('sph', 0.045, 6, 6), glow(eyes), body, s * 0.08, 2.06, 0.28);
    const arms = [-1, 1].map(s => { const p = pivot(body, s * 0.38, 1.7, 0.05); const a = mesh(geo('cone', 0.12, 0.75, 6, 1, true), m, p, 0, -0.32, 0.05); a.rotation.x = Math.PI; p.rotation.z = s * 0.4; return p; });
    root.userData.rig = { body, arms, kind: 'float', phase: Math.random() * 6 };
    blob(root, 0.6);
    return root;
  }

  const KINDS = {
    bandit: () => { const g = humanoid({ skin: '#d9a27e', shirt: '#7a4b3a', pants: '#3b2e26', hair: 'short', hairColor: '#2b1d14', angry: true });
      const h = g.userData.head; const hood = mesh(new THREE.SphereGeometry(0.23, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.6), toon('#3d2f2a'), h, 0, 0.02, -0.02); hood.rotation.x = -0.3;
      mesh(geo('box', 0.3, 0.1, 0.05), toon('#2a2220'), h, 0, -0.08, 0.17); return g; },
    raider: () => { const g = humanoid({ skin: '#c98d6b', shirt: '#b86a2b', pants: '#4a2f20', hair: 'spiky', hairColor: '#6a2a1a', angry: true });
      const band = new THREE.Mesh(new THREE.TorusGeometry(0.205, 0.03, 6, 16), toon('#7a1f1f')); band.position.y = 0.08; band.rotation.x = Math.PI / 2; g.userData.head.add(band);
      for (const s of [-1, 1]) mesh(geo('sph', 0.11, 8, 6), toon('#5a5f66'), g.userData.rig.arms[s > 0 ? 1 : 0].sh, 0, 0.02, 0); return g; },
    brute: () => { const g = humanoid({ skin: '#8f6b4f', shirt: '#6b4a2e', pants: '#3a2a1c', scale: 1.4, hunch: 0.2, angry: true, eyes: '#2a1a10' });
      for (const s of [-1, 1]) { const t = mesh(geo('cone', 0.025, 0.09, 4), toon('#f4ead2'), g.userData.head, s * 0.06, -0.12, 0.17); t.rotation.x = Math.PI;
        const sp = mesh(geo('cone', 0.06, 0.22, 5), toon('#c9c2b0'), g.userData.rig.arms[s > 0 ? 1 : 0].sh, 0, 0.1, 0); sp.rotation.z = -s * 0.6; } return g; },
    skeleton: () => humanoid({ skin: '#ebe4d2', shirt: '#ebe4d2', bones: true, eyeGlow: '#7fd0ff', scale: 0.98 }),
    ghoul: () => humanoid({ skin: '#8fa27a', shirt: '#4f6a3e', pants: '#3a4a2e', hunch: 0.45, eyeGlow: '#d4ff5a', hair: 'long', hairColor: '#3a3a2a' }),
    sentinel: () => { const g = humanoid({ skin: '#f0e2d0', shirt: '#d7e6e2', pants: '#8fa7a0', boots: '#6a7a76', scale: 1.1, hair: 'long', hairColor: '#e9e0b0', eyes: '#2f8f7f' });
      const h = g.userData.head; const helm = mesh(new THREE.SphereGeometry(0.225, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.5), toon('#bcd0cc'), h, 0, 0.03, 0); helm.rotation.x = -0.15;
      const c = mesh(new THREE.PlaneGeometry(0.7, 1.1), toon('#2f7f78', { side: THREE.DoubleSide }), g.userData.rig.chest, 0, 0, -0.19); c.rotation.x = 0.1; return g; },
    wolf: () => quadruped({ color: '#6d6a66', dark: '#2b2622', eyes: '#ffd24a' }),
    thorn_beast: () => quadruped({ color: '#3f6b3a', dark: '#1f2f1a', eyes: '#ff6a2a', spikes: true, horns: true, scale: 1.35 }),
    forest_spider: () => spider('#2c2a33'),
    wraith: () => wraith('#9fb4c8', '#e8fbff'),
    shade: () => wraith('#3a2f5c', '#c38bff'),
    // Evento de lançamento: Orc Gigante (~3x a altura de um jogador)
    giant_orc: () => { const g = humanoid({ skin: '#6f9a4a', shirt: '#5a3a22', pants: '#3a2a1c', boots: '#2a1c12', hair: 'pony', hairColor: '#1d1a16', eyes: '#ffcf3a', angry: true, scale: 3, hunch: 0.15, belt: '#7a1f1f' });
      for (const s of [-1, 1]) { const t = mesh(geo('cone', 0.03, 0.11, 4), toon('#f4ead2'), g.userData.head, s * 0.07, -0.12, 0.17); t.rotation.x = Math.PI;
        const sp = mesh(geo('sph', 0.13, 8, 6), toon('#4a4f56'), g.userData.rig.arms[s > 0 ? 1 : 0].sh, 0, 0.03, 0); sp.scale.set(1.3, 0.8, 1.3); }
      return g; },
  };

  // ---------- animação (andar, correr, flutuar, respirar) ----------
  const live = new Set();
  function track(g) { live.add(g); return g; }
  const tmp = new THREE.Vector3();
  // ---------- Golpes dos estilos de luta (sem arma) ----------
  // Pose: a0/a1 = braço [ombro.x, ombro.y, ombro.z, cotovelo.x]; l0/l1 = perna [quadril.x, quadril.z, joelho.x];
  // cy = giro do tronco, by = giro do corpo inteiro, lean = inclinação do tronco. Braço/perna 0 ficam em -x, 1 em +x.
  // Sinais: ombro/quadril.x negativo = para frente; cotovelo negativo = dobra para cima; joelho positivo = dobra para trás.
  const GUARD = { a0: [-0.95, 0.35, -0.12, -1.95], a1: [-0.85, -0.35, 0.12, -1.9], l0: [0.18, -0.06, 0.25], l1: [-0.28, 0.06, 0.3], cy: 0.15, by: 0, lean: 0.1 };
  const sgn = i => (i ? 1 : -1);                // lado do membro (-x ou +x)
  const inward = i => (i ? -1 : 1);             // giro do ombro em direção ao centro
  const arm = (x, y, z, e) => [x, y, z, e];
  const M = {
    jab: i => [[0.3, { ['a' + i]: arm(-1.15, 0.1 * inward(i), sgn(i) * 0.1, -1.6) }], [0.5, { ['a' + i]: arm(-1.58, 0.12 * inward(i), sgn(i) * 0.08, -0.05), cy: -0.25 * sgn(i) }]],
    cross: i => [[0.32, { ['a' + i]: arm(-0.9, 0, sgn(i) * 0.1, -1.9), cy: 0.35 * sgn(i) }], [0.52, { ['a' + i]: arm(-1.62, 0.3 * inward(i), sgn(i) * 0.05, 0), cy: -0.55 * sgn(i), by: -0.15 * sgn(i), ['l' + i]: [0.35, 0, 0.6] }]],
    hook: i => [[0.32, { ['a' + i]: arm(-1.25, -0.7 * inward(i), sgn(i) * 0.5, -1.45), cy: 0.4 * sgn(i) }], [0.52, { ['a' + i]: arm(-1.35, 0.95 * inward(i), sgn(i) * 0.4, -1.5), cy: -0.7 * sgn(i) }]],
    uppercut: i => [[0.32, { ['a' + i]: arm(0.15, 0, sgn(i) * 0.15, -1.7), lean: 0.3, l0: [-0.1, -0.05, 0.7], l1: [-0.4, 0.05, 0.8] }], [0.52, { ['a' + i]: arm(-2.35, 0.25 * inward(i), sgn(i) * 0.1, -1.35), lean: -0.15, cy: -0.3 * sgn(i) }]],
    elbow: i => [[0.3, { ['a' + i]: arm(-1.0, -0.45 * inward(i), sgn(i) * 0.6, -2.4), cy: 0.45 * sgn(i) }], [0.5, { ['a' + i]: arm(-1.45, 0.85 * inward(i), sgn(i) * 0.7, -2.55), cy: -0.75 * sgn(i) }]],
    palm: i => [[0.3, { ['a' + i]: arm(-0.7, 0, sgn(i) * 0.2, -2.0), cy: 0.3 * sgn(i) }], [0.5, { ['a' + i]: arm(-1.5, 0.2 * inward(i), sgn(i) * 0.05, -0.25), cy: -0.45 * sgn(i), lean: 0.15, ['l' + i]: [0.4, 0, 0.5], ['l' + (1 - i)]: [-0.55, 0, 0.6] }]],
    hammer: () => [[0.42, { a0: arm(-2.9, 0.2, -0.1, -0.5), a1: arm(-2.9, -0.2, 0.1, -0.5), lean: -0.25 }], [0.6, { a0: arm(-0.7, 0.35, -0.05, -0.2), a1: arm(-0.7, -0.35, 0.05, -0.2), lean: 0.45, l0: [-0.4, -0.1, 0.9], l1: [0.2, 0.1, 0.9] }]],
    frontKick: i => [[0.32, { ['l' + i]: [-1.45, 0, 1.9], lean: -0.05 }], [0.52, { ['l' + i]: [-1.55, 0, 0.05], lean: -0.2, a0: arm(-0.6, 0.4, -0.3, -1.9), a1: arm(-0.6, -0.4, 0.3, -1.9) }]],
    knee: i => [[0.3, { ['l' + i]: [-0.9, 0, 1.7], a0: arm(-1.4, 0.5, -0.1, -1.6), a1: arm(-1.4, -0.5, 0.1, -1.6) }], [0.5, { ['l' + i]: [-1.75, 0, 2.3], lean: -0.1, a0: arm(-0.5, 0.6, -0.1, -1.9), a1: arm(-0.5, -0.6, 0.1, -1.9) }]],
    roundhouse: i => [[0.32, { ['l' + i]: [-1.0, sgn(i) * 0.9, 1.8], by: 0.7 * inward(i) }], [0.52, { ['l' + i]: [-0.55, sgn(i) * 1.45, 0.1], by: 1.25 * inward(i), lean: -0.1, cy: 0.3 * sgn(i) }]],
    sideKick: i => [[0.32, { ['l' + i]: [-0.4, sgn(i) * 1.0, 2.0], by: 1.35 * inward(i) }], [0.52, { ['l' + i]: [-0.1, sgn(i) * 1.55, 0.0], by: 1.5 * inward(i), lean: -0.05, cy: 0.2 * sgn(i) }]],
    axeKick: i => [[0.4, { ['l' + i]: [-2.5, sgn(i) * 0.15, 0.05], lean: -0.25, a0: arm(-0.4, 0.3, -0.5, -1.2), a1: arm(-0.4, -0.3, 0.5, -1.2) }], [0.6, { ['l' + i]: [-0.35, 0, 0.0], lean: 0.25 }]],
    spinKick: i => [[0.25, { by: 2.4 * inward(i), ['l' + i]: [-0.6, sgn(i) * 0.8, 1.6] }], [0.55, { by: 5.2 * inward(i), ['l' + i]: [-0.45, sgn(i) * 1.5, 0.05], lean: -0.1 }], [0.8, { by: 6.283 * inward(i) }]],
  };
  // Sequência de combo de cada estilo. Boxe: só socos (pedido do criador). Os outros misturam socos e chutes.
  const COMBOS = {
    boxe: [['jab', 1], ['cross', 0], ['hook', 1], ['uppercut', 0]],
    karate: [['cross', 0], ['frontKick', 1], ['palm', 1], ['sideKick', 0]],
    taekwondo: [['roundhouse', 1], ['sideKick', 0], ['axeKick', 1], ['spinKick', 0]],
    muay_thai: [['jab', 1], ['cross', 0], ['elbow', 1], ['knee', 0], ['roundhouse', 0]],
    kung_fu: [['palm', 1], ['palm', 0], ['frontKick', 0], ['hook', 1], ['roundhouse', 1]],
    runic_fist: [['jab', 1], ['palm', 0], ['frontKick', 1], ['uppercut', 0]],
    demonic: [['hammer', 0], ['axeKick', 0], ['uppercut', 1]],
    angelic: [['jab', 1], ['jab', 0], ['jab', 1], ['cross', 0], ['spinKick', 1]],
  };
  const KICKS = new Set(['frontKick', 'knee', 'roundhouse', 'sideKick', 'axeKick', 'spinKick']);
  /** Começa o próximo golpe do combo do estilo. speed = escala de recarga do estilo (golpes mais lentos duram mais). */
  function strike(g, style, speed = 1) {
    const list = COMBOS[style] || COMBOS.boxe, now = performance.now() / 1000;
    const u = g.userData;
    u.comboI = u.lastStrike && now - u.lastStrike < 1.6 ? (u.comboI + 1) % list.length : 0;
    u.lastStrike = now;
    const [name, side] = list[u.comboI];
    u.move = { keys: M[name](side), t: 0, dur: (KICKS.has(name) ? 0.42 : 0.3) * Math.max(0.5, Math.min(1.6, speed)), name };
    u.guardT = 1.8; u.lastMove = name;
    return name;
  }
  const ease = x => x * x * (3 - 2 * x);
  function lerpPose(a, b, k) {
    const out = {};
    for (const key of ['a0', 'a1', 'l0', 'l1']) out[key] = a[key].map((v, j) => v + (b[key][j] - v) * k);
    for (const key of ['cy', 'by', 'lean']) out[key] = a[key] + (b[key] - a[key]) * k;
    return out;
  }
  const full = p => Object.assign({}, GUARD, p);
  function movePose(m) {
    const k = Math.min(1, m.t / m.dur);
    const keys = [[0, GUARD]].concat(m.keys.map(([t, p]) => [t, full(p)]));
    const last = keys[keys.length - 1][1];
    keys.push([Math.min(0.95, keys[keys.length - 1][0] + 0.15), last], [1, GUARD]);   // segura o impacto e volta à guarda
    for (let i = 0; i < keys.length - 1; i++) {
      const [t0, p0] = keys[i], [t1, p1] = keys[i + 1];
      if (k <= t1) return lerpPose(p0, p1, ease((k - t0) / Math.max(1e-4, t1 - t0)));
    }
    return GUARD;
  }
  function applyPose(rig, p, w) {
    const mix = (cur, v) => cur + (v - cur) * w;
    rig.arms.forEach((a, i) => { const v = p['a' + i]; a.sh.rotation.x = mix(a.sh.rotation.x, v[0]); a.sh.rotation.y = mix(a.sh.rotation.y, v[1]); a.sh.rotation.z = mix(a.sh.rotation.z, v[2]); a.el.rotation.x = mix(a.el.rotation.x, v[3]); });
    rig.legs.forEach((l, i) => { const v = p['l' + i]; l.hip.rotation.x = mix(l.hip.rotation.x, v[0]); l.hip.rotation.z = mix(l.hip.rotation.z, v[1]); l.knee.rotation.x = mix(l.knee.rotation.x, v[2]); });
    rig.chest.rotation.y = mix(rig.chest.rotation.y, p.cy); rig.body.rotation.y = mix(rig.body.rotation.y, p.by);
    rig.chest.rotation.x = mix(rig.chest.rotation.x, rig.hunch + p.lean);
  }

  function animate(dt) {
    for (const g of live) {
      if (!g.parent) { live.delete(g); continue; }
      const rig = g.userData.rig; if (!rig || !g.visible) continue;
      const last = g.userData.last || (g.userData.last = g.position.clone());
      const speed = Math.min(14, tmp.subVectors(g.position, last).setY(0).length() / Math.max(dt, 1e-4)) / (g.scale.x || 1);
      last.copy(g.position);
      const sp = g.userData.speedS = (g.userData.speedS || 0) + (speed - (g.userData.speedS || 0)) * Math.min(1, dt * 10);
      const walk = Math.min(1, sp / 4);
      rig.phase += dt * (2 + sp * 1.5);
      const s = Math.sin(rig.phase);
      if (rig.kind === 'biped') {
        rig.legs[0].hip.rotation.x = s * 0.75 * walk; rig.legs[1].hip.rotation.x = -s * 0.75 * walk;
        rig.legs[0].knee.rotation.x = Math.max(0, -s) * 1.0 * walk; rig.legs[1].knee.rotation.x = Math.max(0, s) * 1.0 * walk;
        const swing = g.userData.swing || 0;
        rig.arms[0].sh.rotation.x = -s * 0.6 * walk; rig.arms[0].el.rotation.x = -0.3 * walk - 0.1;
        rig.arms[1].sh.rotation.x = swing > 0 ? -2.4 + (1 - swing / 0.25) * 2.6 : s * 0.6 * walk;
        rig.arms[1].el.rotation.x = swing > 0 ? -0.2 : -0.3 * walk - 0.1;
        if (g.userData.blocking) { rig.arms[0].sh.rotation.x = -1.3; rig.arms[0].sh.rotation.y = 0.6; rig.arms[0].el.rotation.x = -1.2; }
        else rig.arms[0].sh.rotation.y = 0;
        rig.body.position.y = Math.abs(Math.cos(rig.phase)) * 0.05 * walk + Math.sin(rig.phase * 0.35) * 0.008 * (1 - walk);
        rig.chest.rotation.x = rig.hunch + sp * 0.012;
        if (rig.tail) rig.tail.rotation.y = Math.sin(rig.phase * 0.5) * 0.4;
        if (rig.wings) rig.wings.forEach((w, i) => { w.rotation.y = (i ? -1 : 1) * (0.5 + Math.sin(rig.phase * 0.6) * 0.15); });
        if (rig.cape) rig.cape.rotation.x = (rig.cape.userData.base || 0.08) + Math.min(0.5, sp * 0.07);
        // estilos de luta: valores-base (sem golpe) e, por cima, a guarda e o golpe do combo
        rig.arms.forEach((a, i) => { if (!(i === 0 && g.userData.blocking)) a.sh.rotation.y = 0; a.sh.rotation.z = (i ? 1 : -1) * 0.12; });
        rig.legs.forEach(l => { l.hip.rotation.z = 0; });
        rig.chest.rotation.y = 0; rig.body.rotation.y = 0;
        const u = g.userData;
        if (u.guardT > 0) u.guardT -= dt;
        if (u.move) {
          if (!u.move.frozen) u.move.t += dt;   // frozen: só para o teste visual (quadro parado)
          if (u.move.t >= u.move.dur) u.move = null;
          else applyPose(rig, movePose(u.move), 1);
        }
        if (!u.move && u.guardT > 0 && !u.blocking) applyPose(rig, GUARD, Math.min(1, u.guardT) * (1 - walk * 0.75));   // em guarda logo depois de lutar
      } else if (rig.kind === 'quad') {
        rig.legs.forEach((l, i) => { const ph = s * (i === 0 || i === 3 ? 1 : -1); l.hip.rotation.x = ph * 0.6 * walk; l.knee.rotation.x = Math.max(0, -ph) * 0.8 * walk * (l.sz > 0 ? -1 : 1); });
        rig.body.position.y = Math.abs(Math.cos(rig.phase)) * 0.06 * walk;
        rig.tail.rotation.y = Math.sin(rig.phase * 0.8) * 0.5;
        rig.head.rotation.x = Math.sin(rig.phase * 0.5) * 0.05;
      } else if (rig.kind === 'spider') {
        rig.legs.forEach(l => { l.hip.rotation.x = Math.sin(rig.phase * 1.5 + l.k * 1.3 + (l.s > 0 ? Math.PI : 0)) * 0.35 * walk; });
        rig.body.position.y = Math.sin(rig.phase * 3) * 0.03 * walk;
      } else if (rig.kind === 'float') {
        rig.body.position.y = 0.25 + Math.sin(rig.phase * 0.8) * 0.15;
        rig.arms.forEach((a, i) => { a.rotation.x = -0.4 - walk * 0.6 + Math.sin(rig.phase + i) * 0.1; });
      }
    }
  }

  return { toon, glow, geo, mesh, pivot, humanoid, quadruped, wraith, spider, playerModel, KINDS, animate, track, blob, strike, COMBOS };
}
