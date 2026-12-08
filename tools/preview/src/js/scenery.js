// Nexoria — cenário da prévia: grama, flores, arbustos, árvores com copa em camadas, montanhas, nuvens e detalhes das vilas.
// Tudo instanciado (poucas chamadas de desenho) para continuar leve no celular.
export function decorate({ THREE, scene, W, R, srand, mat, blocked, toScene }) {
  const dummy = new THREE.Object3D();
  const inst = (geom, material, pts, place) => {
    if (!pts.length) return null;
    const im = new THREE.InstancedMesh(geom, material, pts.length);
    pts.forEach((p, i) => { place(dummy, p, i); dummy.updateMatrix(); im.setMatrixAt(i, dummy.matrix); });
    scene.add(im);
    return im;
  };
  const scatter = (regionIds, count, extraOk = () => true) => {
    const rs = W.regions.filter(r => regionIds.includes(r.id)), pts = [];
    let guard = 0;
    while (pts.length < count && guard++ < count * 15) {
      const r = rs[Math.floor(srand() * rs.length)], b = r.bounds;
      const x = b.minX + srand() * (b.maxX - b.minX), z = b.minZ + srand() * (b.maxZ - b.minZ);
      if (R.regionAt(x, z) !== r || Math.abs(x) < 4 || !extraOk(x, z)) continue;
      pts.push([x, z, srand()]);
    }
    return pts;
  };

  // ---------- chão com manchas de cor (vértices) ----------
  const tint = (hex, k) => new THREE.Color(hex).multiplyScalar(k);
  const regionColor = {
    village_valtena: '#cdb791', fields_valtena: '#93b15c', ashen_woods: '#5f7560', old_quarry: '#a0968a',
    hidden_grotto: '#55516a', lunaris_border: '#4f9187', village_lunaris: '#bcd9d2', lunaris_woods: '#3f717a',
  };
  for (const r of W.regions) {
    const b = r.bounds, w = b.maxX - b.minX, d = b.maxZ - b.minZ;
    const g = new THREE.PlaneGeometry(w, d, Math.max(2, Math.round(w / 6)), Math.max(2, Math.round(d / 6)));
    const base = regionColor[r.id] || '#7a8a70', cols = [];
    for (let i = 0; i < g.attributes.position.count; i++) {
      const x = g.attributes.position.getX(i), y = g.attributes.position.getY(i);
      const n = Math.sin(x * 0.11 + b.minX) * Math.cos(y * 0.09 + b.minZ) * 0.5 + Math.sin(x * 0.37 + y * 0.29) * 0.25;
      const c = tint(base, 0.9 + n * 0.14 + (srand() - 0.5) * 0.05); cols.push(c.r, c.g, c.b);
    }
    g.setAttribute('color', new THREE.Float32BufferAttribute(cols, 3));
    const m = new THREE.Mesh(g, new THREE.MeshLambertMaterial({ vertexColors: true }));
    m.rotation.x = -Math.PI / 2;
    m.position.set((b.minX + b.maxX) / 2, r.kind === 'Wild' ? 0.005 : 0.025, -(b.minZ + b.maxZ) / 2);
    scene.add(m);
  }

  // ---------- grama, flores, arbustos ----------
  const free = (x, z) => !blocked(x, z);
  const tuft = new THREE.ConeGeometry(0.12, 0.5, 3);
  const grass = (ids, n, color) => inst(tuft, mat(color), scatter(ids, n, (x, z) => !blocked(x, z) || Math.abs(x) > 6), (o, [x, z, k]) => {
    o.position.set(x, 0.22, -z); o.rotation.set(0, k * 6, (k - 0.5) * 0.4); o.scale.set(1, 0.7 + k * 0.8, 1);
  });
  grass(['fields_valtena'], 2600, '#7fa04a');
  grass(['ashen_woods'], 1400, '#4d6b45');
  grass(['lunaris_border', 'lunaris_woods'], 1800, '#4aa39a');
  const petal = new THREE.SphereGeometry(0.09, 5, 4);
  for (const [ids, n, c] of [[['fields_valtena'], 420, '#f3e27a'], [['fields_valtena'], 300, '#f2a0b8'], [['lunaris_border', 'lunaris_woods'], 380, '#bff5ea'], [['ashen_woods'], 160, '#e8d8ff']])
    inst(petal, ids[0].startsWith('lunaris') ? new THREE.MeshBasicMaterial({ color: c }) : mat(c), scatter(ids, n, free), (o, [x, z, k]) => { o.position.set(x, 0.18 + k * 0.08, -z); o.scale.setScalar(0.8 + k * 0.6); });
  const bushG = new THREE.IcosahedronGeometry(0.8, 0);
  inst(bushG, mat('#5f8a3e', { flatShading: true }), scatter(['fields_valtena'], 140, free), (o, [x, z, k]) => { o.position.set(x, 0.4, -z); o.scale.set(1 + k, 0.7 + k * 0.4, 1 + k * 0.6); o.rotation.y = k * 5; });
  inst(bushG, mat('#3f5a3a', { flatShading: true }), scatter(['ashen_woods'], 160, free), (o, [x, z, k]) => { o.position.set(x, 0.35, -z); o.scale.set(0.9 + k, 0.6 + k * 0.4, 0.9 + k); o.rotation.y = k * 5; });
  inst(bushG, mat('#2f7a72', { flatShading: true }), scatter(['lunaris_woods'], 160, free), (o, [x, z, k]) => { o.position.set(x, 0.35, -z); o.scale.set(0.9 + k, 0.6 + k * 0.4, 0.9 + k); o.rotation.y = k * 5; });
  // pedrinhas pelo caminho
  inst(new THREE.DodecahedronGeometry(0.35, 0), mat('#8f8a80', { flatShading: true }), scatter(['fields_valtena', 'ashen_woods', 'lunaris_border'], 260, free), (o, [x, z, k]) => { o.position.set(x, 0.1, -z); o.scale.set(0.6 + k, 0.4 + k * 0.4, 0.6 + k); o.rotation.set(k * 3, k * 7, 0); });

  // ---------- copas extras (camadas) sobre as árvores existentes ficam por conta do forest(); aqui, árvores grandes de destaque ----------
  const bigTrunk = new THREE.CylinderGeometry(0.45, 0.7, 5, 7), bigCrown = new THREE.IcosahedronGeometry(2.6, 1);
  const bigPts = scatter(['fields_valtena'], 18, free);
  inst(bigTrunk, mat('#5a4030'), bigPts, (o, [x, z, k]) => { o.position.set(x, 2.5, -z); o.scale.setScalar(1 + k * 0.4); o.rotation.set(0, 0, 0); });
  inst(bigCrown, mat('#5f9a45', { flatShading: true }), bigPts, (o, [x, z, k]) => { o.position.set(x, 6.2 + k * 1.6, -z); o.scale.set(1 + k * 0.4, 0.85 + k * 0.3, 1 + k * 0.4); o.rotation.set(0, k * 4, 0); });
  inst(bigCrown, mat('#73ad52', { flatShading: true }), bigPts, (o, [x, z, k]) => { o.position.set(x + 1.1, 7.4 + k * 1.6, -z - 0.6); o.scale.setScalar(0.6 + k * 0.2); o.rotation.set(0, 0, 0); });

  // ---------- montanhas no horizonte e nuvens ----------
  const mts = [];
  for (let i = 0; i < 70; i++) {
    const a = i / 70 * Math.PI * 2, rad = 520 + srand() * 140;
    mts.push([Math.cos(a) * rad, Math.sin(a) * rad * 1.15 - 120, srand()]);
  }
  inst(new THREE.ConeGeometry(70, 90, 6), mat('#9db4bd', { flatShading: true, fog: false }), mts, (o, [x, z, k]) => { o.position.set(x * 1.4, 20 + k * 18, z * 1.4); o.scale.set(1 + k, 0.6 + k * 0.6, 1 + k * 0.6); o.rotation.y = k * 3; });
  const clouds = new THREE.Group(); scene.add(clouds);
  const puff = new THREE.SphereGeometry(1, 8, 6), cloudMat = new THREE.MeshLambertMaterial({ color: '#ffffff', transparent: true, opacity: 0.9, fog: false });
  for (let i = 0; i < 26; i++) {
    const c = new THREE.Group(); c.position.set((srand() - 0.5) * 900, 90 + srand() * 40, (srand() - 0.5) * 1100 - 100);
    for (let j = 0; j < 5; j++) { const p = new THREE.Mesh(puff, cloudMat); p.position.set((j - 2) * 9 + srand() * 4, srand() * 4, srand() * 6); p.scale.set(10 + srand() * 6, 5 + srand() * 3, 8 + srand() * 4); c.add(p); }
    clouds.add(c);
  }

  // ---------- vilas: praça, cercas, postes de luz, barracas, poço ----------
  const vh = W.regions.find(r => r.id === 'village_valtena').bounds, vc = toScene((vh.minX + vh.maxX) / 2, (vh.minZ + vh.maxZ) / 2);
  const plaza = new THREE.Mesh(new THREE.CircleGeometry(9, 32), mat('#bfae8c')); plaza.rotation.x = -Math.PI / 2; plaza.position.set(vc.x, 0.05, vc.z); scene.add(plaza);
  const stones = [];
  for (let i = 0; i < 90; i++) { const a = srand() * Math.PI * 2, r = 2.5 + srand() * 6.4; stones.push([vc.x + Math.cos(a) * r, vc.z + Math.sin(a) * r, srand()]); }
  inst(new THREE.CylinderGeometry(0.45, 0.45, 0.04, 6), mat('#a8987a'), stones, (o, [x, z, k]) => { o.position.set(x, 0.07, z); o.rotation.y = k * 3; o.scale.setScalar(0.7 + k * 0.6); });
  // casas: chaminé, janelas e vigas (mesmas posições das casas do village())
  for (let i = 0; i < 8; i++) {
    const a = i / 8 * Math.PI * 2 + Math.PI / 8, h = new THREE.Group();
    h.position.set(vc.x + Math.cos(a) * 15, 0, vc.z + Math.sin(a) * 15); h.rotation.y = -a + Math.PI / 2; scene.add(h);
    const add = (geo, m, x, y, z) => { const o = new THREE.Mesh(geo, m); o.position.set(x, y, z); h.add(o); return o; };
    add(new THREE.BoxGeometry(0.6, 1.6, 0.6), mat('#8a7a6a'), 1.2, 5.0, -0.6);
    for (const x of [-1.6, 1.6]) { add(new THREE.BoxGeometry(0.8, 0.8, 0.06), mat('#f6d98a', { emissive: '#5a4210' }), x, 1.9, 2.02); add(new THREE.BoxGeometry(0.95, 0.1, 0.1), mat('#5a3a28'), x, 2.35, 2.04); }
    for (const x of [-2.45, 2.45]) add(new THREE.BoxGeometry(0.14, 3.2, 0.14), mat('#6b4a32'), x, 1.6, 2.02);
    add(new THREE.BoxGeometry(5, 0.14, 0.14), mat('#6b4a32'), 0, 3.15, 2.02);
  }
  // postes de luz ao redor da praça
  const lamps = [];
  for (let i = 0; i < 8; i++) { const a = i / 8 * Math.PI * 2 + Math.PI / 8; lamps.push([vc.x + Math.cos(a) * 9.5, vc.z + Math.sin(a) * 9.5]); }
  inst(new THREE.CylinderGeometry(0.08, 0.1, 3, 6), mat('#3a3330'), lamps, (o, [x, z]) => { o.position.set(x, 1.5, z); });
  inst(new THREE.SphereGeometry(0.25, 8, 6), new THREE.MeshBasicMaterial({ color: '#ffe8a8' }), lamps, (o, [x, z]) => { o.position.set(x, 3.1, z); });
  // barracas de mercado
  for (let i = 0; i < 4; i++) {
    const a = i / 4 * Math.PI * 2 + Math.PI / 4, g = new THREE.Group();
    g.position.set(vc.x + Math.cos(a) * 7.2, 0, vc.z + Math.sin(a) * 7.2); g.rotation.y = -a - Math.PI / 2; scene.add(g);
    const tbl = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.9, 1), mat('#7a5a3a')); tbl.position.y = 0.45; g.add(tbl);
    for (const x of [-1, 1]) { const p = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 2.4, 5), mat('#5a3a28')); p.position.set(x, 1.2, 0.4); g.add(p); }
    const roof = new THREE.Mesh(new THREE.BoxGeometry(2.6, 0.08, 1.5), mat(['#c2553e', '#3f7fb5', '#d9a83a', '#4f9a5a'][i])); roof.position.set(0, 2.4, 0.15); roof.rotation.x = 0.2; g.add(roof);
    for (let j = 0; j < 4; j++) { const f = new THREE.Mesh(new THREE.SphereGeometry(0.14, 6, 5), mat(['#e04b3a', '#f2c94c', '#7fbf4a', '#b05ad6'][(i + j) % 4])); f.position.set(-0.7 + j * 0.45, 0.98, 0); g.add(f); }
  }
  // cerca baixa ao redor da vila humana (com aberturas nas estradas)
  const posts = [];
  for (let x = vh.minX; x <= vh.maxX; x += 3) for (const z of [vh.minZ, vh.maxZ]) if (Math.abs(x - (vh.minX + vh.maxX) / 2) > 5) posts.push([x, -z]);
  for (let z = vh.minZ; z <= vh.maxZ; z += 3) for (const x of [vh.minX, vh.maxX]) if (Math.abs(z - (vh.minZ + vh.maxZ) / 2) > 5) posts.push([x, -z]);
  inst(new THREE.BoxGeometry(0.2, 1.1, 0.2), mat('#7a5a3a'), posts, (o, [x, z]) => { o.position.set(x, 0.55, z); });

  // vila élfica: cristais luminosos e lanternas flutuantes
  const ve = W.regions.find(r => r.id === 'village_lunaris').bounds, ec = toScene((ve.minX + ve.maxX) / 2, (ve.minZ + ve.maxZ) / 2);
  const crystals = [];
  for (let i = 0; i < 24; i++) { const a = srand() * Math.PI * 2, r = 5 + srand() * 14; crystals.push([ec.x + Math.cos(a) * r, ec.z + Math.sin(a) * r, srand()]); }
  inst(new THREE.OctahedronGeometry(0.5, 0), new THREE.MeshBasicMaterial({ color: '#9ff0e0' }), crystals, (o, [x, z, k]) => { o.position.set(x, 0.6 + k * 2.2, z); o.scale.set(0.6, 1.4 + k, 0.6); o.rotation.y = k * 4; });
  const elfPlaza = new THREE.Mesh(new THREE.RingGeometry(3, 8, 40), mat('#d9ece6')); elfPlaza.rotation.x = -Math.PI / 2; elfPlaza.position.set(ec.x, 0.05, ec.z); scene.add(elfPlaza);

  return { update(dt) { clouds.position.x += dt * 1.2; if (clouds.position.x > 300) clouds.position.x = -300; } };
}
