// Escena 3D de la estuchadora delta (three.js r147, Z arriba, mm).
// EstScene.create(canvas) -> { push(stateString), setView(n), demo:false }
// El estado llega como cadena (FC_Empaquetar) cada 50..250 ms y se interpola a 60 fps.
(function (G) {
'use strict';
const T = THREE;
const GEO = { R: 210, r: 60, La: 400, Lb: 950, ZB: 1050, TOOL: 140, BeltY: -250, BeltW: 360,
  BeltX0: -1560, BeltX1: 900, CaseY: 280, CaseZ: -150, CaseL: 390, CaseW: 190, CaseH: 140,
  ProdL: 150, ProdW: 100, ProdT: 22, CamX: -1000 };

function parse(s) {
  if (!s || s.indexOf('E1|') !== 0) return null;
  const f = s.split('|');
  const a = f[1].split(',').map(Number), b = f[2].split(',').map(Number);
  const st = { tcp: [a[0], a[1], a[2], a[3] / 10], ax: [a[4] / 10, a[5] / 10, a[6] / 10], vac: a[7] === 1,
    rs: a[8], ms: a[9], enc: b[0], cbelt: b[1], flash: b[2] === 1, cols: b[3] || 3, layers: b[4] || 5,
    prods: new Map(), cases: new Map() };
  (f[3] || '').split(';').slice(1).forEach(p => { const v = p.split(',').map(Number);
    if (v.length >= 6) st.prods.set(v[0], { st: v[1], x: v[2], y: v[3], z: v[4], r: v[5] / 10 }); });
  (f[4] || '').split(';').slice(1).forEach(p => { const v = p.split(',').map(Number);
    if (v.length >= 3) st.cases.set(v[0], { x: v[1], n: v[2] }); });
  return st;
}
const lerp = (a, b, t) => a + (b - a) * t;

function canvasTex(w, h, draw) {
  const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h);
  const t = new T.CanvasTexture(c); t.anisotropy = 4; return t;
}

function create(canvas) {
  const renderer = new T.WebGLRenderer({ canvas, antialias: true });
  renderer.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
  renderer.shadowMap.enabled = true; renderer.shadowMap.type = T.PCFSoftShadowMap;
  renderer.outputEncoding = T.sRGBEncoding;
  const scene = new T.Scene();
  scene.background = new T.Color(0xdfe7ea);
  scene.fog = new T.Fog(0xdfe7ea, 6000, 12000);
  const cam = new T.PerspectiveCamera(38, 1, 20, 20000);
  cam.up.set(0, 0, 1);
  const controls = new T.OrbitControls(cam, canvas);
  controls.target.set(-150, 0, 150); controls.enableDamping = true; controls.maxPolarAngle = Math.PI * 0.49;

  scene.add(new T.HemisphereLight(0xffffff, 0x7f8f88, 0.75));
  const sun = new T.DirectionalLight(0xffffff, 0.75);
  sun.position.set(-1500, 1800, 3500); sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -2200, right: 2200, top: 2200, bottom: -2200, near: 100, far: 9000 });
  scene.add(sun);

  const M = (c, o) => new T.MeshStandardMaterial(Object.assign({ color: c, roughness: 0.55, metalness: 0.1 }, o || {}));
  const mat = { alu: M(0xc9cfd3, { metalness: 0.6, roughness: 0.35 }), steel: M(0xaab3b8, { metalness: 0.7, roughness: 0.3 }),
    dark: M(0x2b2f33, { roughness: 0.45 }), black: M(0x15181a, { roughness: 0.35 }), yellow: M(0xc8d42a),
    floor: M(0x8fb3a3, { roughness: 0.9 }), card: M(0xb8875a, { roughness: 0.85 }), cardIn: M(0xa57850, { roughness: 0.9 }),
    glass: new T.MeshPhysicalMaterial({ color: 0xcfe8f0, transparent: true, opacity: 0.12, roughness: 0.05, metalness: 0, depthWrite: false }),
    cup: M(0xb6c73a, { roughness: 0.6 }), fov: new T.MeshBasicMaterial({ color: 0x4fc3f7, transparent: true, opacity: 0.08, depthWrite: false }),
    roller: M(0x9aa3a8, { metalness: 0.7, roughness: 0.3 }) };
  const box = (w, d, h, m) => { const o = new T.Mesh(new T.BoxGeometry(w, d, h), m); o.castShadow = true; o.receiveShadow = true; return o; };
  const cyl = (r, h, m, seg) => { const o = new T.Mesh(new T.CylinderGeometry(r, r, h, seg || 20), m); o.castShadow = true; return o; };
  const add = (o, x, y, z, p) => { o.position.set(x, y, z); (p || scene).add(o); return o; };

  // suelo
  const floor = new T.Mesh(new T.PlaneGeometry(12000, 12000), mat.floor);
  floor.position.z = -620; floor.receiveShadow = true; scene.add(floor);

  // ---------------------------------------------------------------- bastidor de aluminio y protecciones
  const FX = [-850, 850], FY = [-700, 700], ZT = 1250;
  const techo = add(new T.Group(), 0, 0, 0);                              // se oculta en la vista en planta
  for (const x of FX) for (const y of FY) add(box(60, 60, ZT + 620, mat.alu), x, y, (ZT - 620) / 2);
  for (const y of FY) add(box(1760, 60, 60, mat.alu), 0, y, ZT, techo);
  for (const x of FX) add(box(60, 1460, 60, mat.alu), x, 0, ZT, techo);
  add(box(1760, 120, 80, mat.alu), 0, -330, ZT - 60, techo); add(box(1760, 120, 80, mat.alu), 0, 330, ZT - 60, techo);
  add(box(900, 760, 30, mat.steel), 0, 0, GEO.ZB + 95, techo);        // placa soporte robot
  for (const x of FX) { const g = box(10, 1340, ZT + 500, mat.glass); add(g, x, 0, (ZT - 500) / 2 - 60); g.castShadow = false; }
  { const g = box(1640, 10, ZT + 500, mat.glass); add(g, 0, -700, (ZT - 500) / 2 - 60); g.castShadow = false; }

  // ---------------------------------------------------------------- cinta de entrada
  const beltTex = canvasTex(64, 512, (c, w, h) => { c.fillStyle = '#2a2d30'; c.fillRect(0, 0, w, h);
    for (let i = 0; i < 40; i++) { c.fillStyle = i % 2 ? '#30343a' : '#26292c'; c.fillRect(0, i * h / 40, w, h / 40); } });
  beltTex.wrapS = beltTex.wrapT = T.RepeatWrapping;
  const BL = GEO.BeltX1 - GEO.BeltX0;
  beltTex.repeat.set(1, BL / 400);
  const beltTop = new T.Mesh(new T.PlaneGeometry(GEO.BeltW, BL), M(0xffffff, { map: beltTex, roughness: 0.8 }));
  beltTop.rotation.z = -Math.PI / 2; beltTop.receiveShadow = true;
  add(beltTop, (GEO.BeltX0 + GEO.BeltX1) / 2, GEO.BeltY, 0.5);
  add(box(BL, GEO.BeltW + 10, 50, mat.dark), (GEO.BeltX0 + GEO.BeltX1) / 2, GEO.BeltY, -25);
  for (const s of [-1, 1]) add(box(BL + 40, 8, 110, mat.steel), (GEO.BeltX0 + GEO.BeltX1) / 2, GEO.BeltY + s * (GEO.BeltW / 2 + 12), -20);
  for (const x of [GEO.BeltX0, GEO.BeltX1]) { const r = cyl(26, GEO.BeltW, mat.dark); r.rotation.x = 0; add(r, x, GEO.BeltY, -26); }
  for (let x = GEO.BeltX0 + 200; x < GEO.BeltX1; x += 600) for (const s of [-1, 1]) add(box(40, 40, 560, mat.steel), x, GEO.BeltY + s * 160, -330);
  // contenedor de rechazo al final
  { const g = new T.Group(); add(g, GEO.BeltX1 + 200, GEO.BeltY, -420);
    add(box(300, 360, 10, mat.dark), 0, 0, -195, g);
    for (const [w, d, x, y] of [[300, 10, 0, -175], [300, 10, 0, 175], [10, 360, -150, 0], [10, 360, 150, 0]]) add(box(w, d, 390, M(0x546e7a)), x, y, 0, g); }

  // ---------------------------------------------------------------- cámara y campo de visión
  const camGroup = add(new T.Group(), GEO.CamX, GEO.BeltY, 620);
  add(box(120, 90, 80, mat.black), 0, 0, 0, camGroup);
  const lens = cyl(28, 40, mat.dark); lens.rotation.x = Math.PI / 2; add(lens, 0, 0, -55, camGroup);
  const ring = new T.Mesh(new T.TorusGeometry(48, 9, 10, 32), new T.MeshStandardMaterial({ color: 0xffffff, emissive: 0x000000 }));
  add(ring, 0, 0, -72, camGroup);
  add(box(40, 40, 700, mat.alu), 0, -260, 270, camGroup); add(box(40, 300, 40, mat.alu), 0, -130, 40, camGroup);
  const fovGeo = new T.ConeGeometry(1, 1, 4, 1, true); fovGeo.rotateX(-Math.PI / 2); fovGeo.rotateZ(Math.PI / 4);
  const fov = new T.Mesh(fovGeo, mat.fov); fov.scale.set(480 / Math.SQRT2, 360 / Math.SQRT2, 600);
  add(fov, 0, 0, -300 - 20, camGroup);
  const fovRect = new T.LineSegments(new T.EdgesGeometry(new T.PlaneGeometry(480, 360)), new T.LineBasicMaterial({ color: 0x0288d1 }));
  add(fovRect, GEO.CamX, GEO.BeltY, 1.5);

  // ---------------------------------------------------------------- cinta de cajas (rodillos)
  const CX0 = -1400, CX1 = 1150, CZ = GEO.CaseZ;
  for (const s of [-1, 1]) add(box(CX1 - CX0, 10, 90, mat.steel), (CX0 + CX1) / 2, GEO.CaseY + s * 140, CZ - 25);
  const rollers = [];
  for (let x = CX0 + 40; x < CX1; x += 90) { const r = cyl(22, 270, mat.roller, 14); add(r, x, GEO.CaseY, CZ - 22); rollers.push(r); }
  for (let x = CX0 + 100; x < CX1; x += 700) for (const s of [-1, 1]) add(box(40, 40, 450, mat.steel), x, GEO.CaseY + s * 120, CZ - 270);

  // ---------------------------------------------------------------- robot delta
  const robot = add(new T.Group(), 0, 0, 0);
  const robotTop = [];
  { const hex = new T.Mesh(new T.CylinderGeometry(330, 330, 90, 6), mat.dark); hex.rotation.x = Math.PI / 2; hex.castShadow = true;
    add(hex, 0, 0, GEO.ZB + 40, robot); robotTop.push(hex); }
  const motors = [], upper = [], elbows = [];
  for (let i = 0; i < 3; i++) {
    const ph = i * 2 * Math.PI / 3, c = Math.cos(ph), s = Math.sin(ph);
    const m = cyl(70, 200, mat.alu); m.rotation.z = ph; add(m, (GEO.R - 30) * c, (GEO.R - 30) * s, GEO.ZB, robot); motors.push(m);
    const piv = add(new T.Group(), GEO.R * c, GEO.R * s, GEO.ZB, robot); piv.rotation.order = 'ZYX'; piv.rotation.z = ph;
    const arm = box(GEO.La, 60, 70, mat.dark); arm.position.x = GEO.La / 2; piv.add(arm);
    const tip = cyl(30, 140, mat.steel); tip.position.x = GEO.La; piv.add(tip);
    upper.push(piv);
  }
  const rods = [];
  const rodGeo = new T.CylinderGeometry(11, 11, 1, 10); rodGeo.translate(0, 0.5, 0);
  const ringGeo = new T.CylinderGeometry(15, 15, 30, 10);
  for (let i = 0; i < 6; i++) {
    const g = new T.Group(); scene.add(g);
    const rod = new T.Mesh(rodGeo, mat.black); rod.castShadow = true; g.add(rod);
    const yr = new T.Mesh(ringGeo, mat.yellow), yr2 = new T.Mesh(ringGeo, mat.yellow); scene.add(yr); scene.add(yr2);
    rods.push({ g, rod, yr, yr2 });
  }
  const eff = add(new T.Group(), 0, 0, 0);
  { const p = new T.Mesh(new T.CylinderGeometry(GEO.r + 25, GEO.r + 25, 30, 6), mat.steel); p.rotation.x = Math.PI / 2; p.castShadow = true; eff.add(p); }
  const tool = add(new T.Group(), 0, 0, 0, eff);
  add(cyl(20, GEO.TOOL - 40, mat.steel), 0, 0, -GEO.TOOL / 2 + 10, tool).rotation.x = Math.PI / 2;
  const plate = add(box(170, 110, 14, mat.steel), 0, 0, -GEO.TOOL + 32, tool);
  const cups = [];
  for (const [x, y] of [[-55, -32], [55, -32], [-55, 32], [55, 32]]) {
    const cu = new T.Mesh(new T.CylinderGeometry(17, 12, 22, 16), mat.cup); cu.rotation.x = Math.PI / 2; cu.castShadow = true;
    add(cu, x, y, -GEO.TOOL + 13, tool); cups.push(cu);
  }
  const vacLed = add(new T.Mesh(new T.SphereGeometry(9, 12, 8), new T.MeshStandardMaterial({ color: 0x555555, emissive: 0x000000 })), 0, 60, -GEO.TOOL + 50, tool);
  // eje telescópico central (4.º eje)
  const tele = new T.Mesh(new T.CylinderGeometry(14, 14, 1, 10), mat.steel); tele.geometry.translate(0, 0.5, 0); scene.add(tele);

  // ---------------------------------------------------------------- estuches y cajas
  const prodTex = canvasTex(300, 200, (c, w, h) => { c.fillStyle = '#f5f3ee'; c.fillRect(0, 0, w, h);
    c.fillStyle = '#7b4a2e'; c.fillRect(0, h * 0.62, w, h * 0.22); c.fillStyle = '#c9a227'; c.fillRect(0, h * 0.58, w, 6);
    c.fillStyle = '#7b4a2e'; c.font = 'bold 44px sans-serif'; c.textAlign = 'center'; c.fillText('CHOCO', w / 2, h * 0.42);
    c.strokeStyle = '#d8d4cc'; c.lineWidth = 6; c.strokeRect(3, 3, w - 6, h - 6); });
  prodTex.wrapS = T.RepeatWrapping; prodTex.repeat.x = -1; prodTex.offset.x = 1;
  const prodMats = [M(0xeeece6), M(0xeeece6), M(0xffffff, { map: prodTex, roughness: 0.6 }), M(0xeeece6), M(0xe6e3dc), M(0xe6e3dc)];
  // BoxGeometry: caras +x,-x,+y,-y,+z,-z -> la etiqueta va en +z
  const prodMatsZ = [prodMats[0], prodMats[1], prodMats[3], prodMats[4], prodMats[2], prodMats[5]];
  const prodGeo = new T.BoxGeometry(GEO.ProdL, GEO.ProdW, GEO.ProdT);
  const prodMeshes = new Map();
  function prodMesh(id) {
    let m = prodMeshes.get(id);
    if (!m) { m = new T.Mesh(prodGeo, prodMatsZ); m.castShadow = true; m.receiveShadow = true; scene.add(m); prodMeshes.set(id, m); }
    return m;
  }
  const caseMeshes = new Map();
  function caseMesh(id, cols, layers) {
    let g = caseMeshes.get(id);
    if (g && g.userData.key === cols + 'x' + layers) return g;
    if (g) { scene.remove(g); }
    g = new T.Group(); g.userData.key = cols + 'x' + layers;
    const L = GEO.CaseL, W = GEO.CaseW, H = GEO.CaseH, th = 4;
    add(box(L, W, th, mat.cardIn), 0, 0, th / 2, g);
    add(box(L, th, H, mat.card), 0, -W / 2, H / 2, g); add(box(L, th, H, mat.card), 0, W / 2, H / 2, g);
    add(box(th, W, H, mat.card), -L / 2, 0, H / 2, g); add(box(th, W, H, mat.card), L / 2, 0, H / 2, g);
    for (let k = 1; k < cols; k++) add(box(3, W - 8, H - 10, M(0xf2f2ee)), -L / 2 + k * L / cols, 0, (H - 10) / 2, g);
    // solapas abiertas
    { const f1 = new T.Group(); add(f1, 0, -W / 2, H, g); f1.rotation.x = -2.1; add(box(L, W / 2, th, mat.card), 0, W / 4, 0, f1); }
    { const f2 = new T.Group(); add(f2, 0, W / 2, H, g); f2.rotation.x = 2.1; add(box(L, W / 2, th, mat.card), 0, -W / 4, 0, f2); }
    { const f3 = new T.Group(); add(f3, -L / 2, 0, H, g); f3.rotation.y = 2.0; add(box(W * 0.45, W - 10, th, mat.card), W * 0.225, 0, 0, f3); }
    { const f4 = new T.Group(); add(f4, L / 2, 0, H, g); f4.rotation.y = -2.0; add(box(W * 0.45, W - 10, th, mat.card), -W * 0.225, 0, 0, f4); }
    const content = [];
    for (let k = 0; k < cols * layers; k++) {
      const col = k % cols, lay = Math.floor(k / cols);
      const m = new T.Mesh(prodGeo, prodMatsZ); m.rotation.z = Math.PI / 2; m.castShadow = true;
      add(m, (col - (cols - 1) / 2) * (L / cols), 0, 5 + lay * GEO.ProdT + GEO.ProdT / 2, g); m.visible = false; content.push(m);
    }
    g.userData.content = content;
    scene.add(g); caseMeshes.set(id, g); return g;
  }

  // ---------------------------------------------------------------- cinemática para dibujar
  function placeRod(r, a, b) {
    const d = new T.Vector3().subVectors(b, a), len = d.length();
    r.g.position.copy(a);
    r.g.quaternion.setFromUnitVectors(new T.Vector3(0, 1, 0), d.normalize());
    r.g.scale.set(1, len, 1);
    r.yr.quaternion.copy(r.g.quaternion); r.yr2.quaternion.copy(r.g.quaternion);
    r.yr.position.copy(a).addScaledVector(d, 0.1 * len); r.yr2.position.copy(a).addScaledVector(d, 0.9 * len);
  }
  const vA = new T.Vector3(), vB = new T.Vector3();
  function drawRobot(tcp, ax, vac) {
    const ex = tcp[0], ey = tcp[1], ez = tcp[2] + GEO.TOOL;
    eff.position.set(ex, ey, ez);
    tool.rotation.z = tcp[3] * Math.PI / 180;
    for (let i = 0; i < 3; i++) {
      const ph = i * 2 * Math.PI / 3, c = Math.cos(ph), s = Math.sin(ph), th = ax[i] * Math.PI / 180;
      upper[i].rotation.set(0, th, ph);       // gira hacia abajo alrededor del eje tangente
      const er = GEO.R + GEO.La * Math.cos(th), ez2 = GEO.ZB - GEO.La * Math.sin(th);
      for (const sgn of [-1, 1]) {
        const off = 45 * sgn, tx = -s * off, ty = c * off;
        vA.set(er * c + tx, er * s + ty, ez2);
        vB.set(ex + GEO.r * c + tx, ey + GEO.r * s + ty, ez);
        placeRod(rods[i * 2 + (sgn > 0 ? 1 : 0)], vA, vB);
      }
    }
    tele.position.set(0, 0, GEO.ZB);
    const dv = new T.Vector3(ex, ey, ez).sub(tele.position); const len = dv.length();
    tele.quaternion.setFromUnitVectors(new T.Vector3(0, 1, 0), dv.normalize()); tele.scale.set(1, len, 1);
    vacLed.material.emissive.setHex(vac ? 0x00e676 : 0x000000);
    vacLed.material.color.setHex(vac ? 0x00e676 : 0x555555);
  }

  // ---------------------------------------------------------------- vistas
  const VIEWS = [
    { p: [2300, 2600, 1900], t: [-200, 0, 100] },       // 0 general
    { p: [-150, 1250, 330], t: [-150, 0, 110] },        // 1 como el vídeo (desde el operario)
    { p: [-250, -350, 3900], t: [-250, 0, 0] },         // 2 planta
    { p: [-1000, 1300, 900], t: [-1000, -250, 0] },     // 3 cámara de visión
  ];
  let view = -1;
  function setView(n) {
    n = Math.max(0, Math.min(VIEWS.length - 1, n | 0)); if (n === view) return; view = n;
    cam.position.set(...VIEWS[n].p); controls.target.set(...VIEWS[n].t); controls.update();
    techo.visible = n !== 2; robotTop.forEach(o => { o.visible = n !== 2; });
  }
  setView(1);

  // ---------------------------------------------------------------- interpolación
  const buf = [];       // {t, st}
  let lagMs = 120;
  function push(str) {
    const st = parse(str); if (!st) return false;
    const now = performance.now();
    if (buf.length) { const dtp = now - buf[buf.length - 1].t; lagMs = Math.min(600, Math.max(60, lagMs * 0.9 + 1.2 * dtp * 0.1)); }
    buf.push({ t: now, st }); while (buf.length > 8) buf.shift();
    return true;
  }
  let flashT = 0;
  function frame() {
    requestAnimationFrame(frame);
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (canvas.width !== Math.floor(w * renderer.getPixelRatio()) || canvas.height !== Math.floor(h * renderer.getPixelRatio())) {
      renderer.setSize(w, h, false); cam.aspect = w / Math.max(1, h); cam.updateProjectionMatrix();
    }
    controls.update();
    if (buf.length) {
      const tr = performance.now() - lagMs;
      let i = buf.length - 1; while (i > 0 && buf[i - 1].t > tr) i--;
      const B = buf[i], A = i > 0 ? buf[i - 1] : B;
      const k = B === A ? 1 : Math.max(0, Math.min(1, (tr - A.t) / (B.t - A.t)));
      const a = A.st, b = B.st;
      const tcp = [0, 1, 2].map(j => lerp(a.tcp[j], b.tcp[j], k)).concat([lerp(a.tcp[3], b.tcp[3], k)]);
      const ax = [0, 1, 2].map(j => lerp(a.ax[j], b.ax[j], k));
      drawRobot(tcp, ax, k < 0.5 ? a.vac : b.vac);
      const enc = lerp(a.enc, b.enc, k);
      beltTex.offset.y = -(enc % 400) / 400;
      const cb = lerp(a.cbelt, b.cbelt, k);
      rollers.forEach(r => { r.rotation.y = cb / 22; });
      // estuches
      const seen = new Set();
      for (const [id, p1] of b.prods) {
        const p0 = a.prods.get(id) || p1, m = prodMesh(id); seen.add(id);
        if (p1.st === 2 || p0.st === 2) {   // pegado a las ventosas: del TCP interpolado
          m.position.set(tcp[0], tcp[1], tcp[2] - GEO.ProdT / 2); m.rotation.z = tcp[3] * Math.PI / 180;
        } else {
          m.position.set(lerp(p0.x, p1.x, k), lerp(p0.y, p1.y, k), lerp(p0.z, p1.z, k) + GEO.ProdT / 2);
          m.rotation.z = lerp(p0.r, p1.r, k) * Math.PI / 180;
        }
        m.visible = true;
      }
      for (const [id, m] of prodMeshes) if (!seen.has(id)) {
        // desaparece: si estaba cogido ya está en la caja; si estaba en la cinta, cae al contenedor
        scene.remove(m); prodMeshes.delete(id);
      }
      // cajas
      const cseen = new Set();
      for (const [id, c1] of b.cases) {
        const c0 = a.cases.get(id) || c1, g = caseMesh(id, b.cols, b.layers); cseen.add(id);
        g.position.set(lerp(c0.x, c1.x, k), GEO.CaseY, GEO.CaseZ);
        const n = k < 0.999 ? c0.n : c1.n;
        g.userData.content.forEach((m, j) => { m.visible = j < n; });
      }
      for (const [id, g] of caseMeshes) if (!cseen.has(id)) { scene.remove(g); caseMeshes.delete(id); }
      if (b.flash && !a.flash) flashT = 1;
    }
    flashT = Math.max(0, flashT - 0.06);
    ring.material.emissive.setRGB(flashT, flashT, flashT);
    mat.fov.opacity = 0.06 + 0.25 * flashT;
    renderer.render(scene, cam);
  }
  requestAnimationFrame(frame);
  return { push, setView, parse };
}

G.EstScene = { create, parse, GEO };
})(window);
