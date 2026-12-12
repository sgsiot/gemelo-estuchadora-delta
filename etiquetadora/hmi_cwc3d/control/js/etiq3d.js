// =====================================================================
//  Etiquetadora 3D - escena Three.js para un Custom Web Control de WinCC Unified
//  Unidades: 1 u = 100 mm. Entrada de datos en unidades del PLC:
//    Enc      S_Enc   (DInt, 0.1 mm)   posicion de la cinta
//    Vel      E_VelMedida (m/min)
//    Estado   E_Estado (0 parada, 1 marcha, 3 manual, 4 fallo, 5 salida llena)
//    Fallo    E_HayFallo
//    DiamA/B  S_A_Diam, S_B_Diam (mm)          diametro bobina de desenrollado
//    DiamRebA/B  S_A_DiamReb, S_B_DiamReb (mm) diametro del soporte
//    AngA/B   S_A_Ang, S_B_Ang (grados)        angulo de animacion
//    AngRebA/B S_A_AngReb, S_B_AngReb (grados)
//  Sin WebCC (por ejemplo abriendo el html en un navegador) funciona en modo DEMO.
// =====================================================================

(function () {
  'use strict';

  // ---------------------------------------------------------------- constantes
  var L = 36;                  // longitud de la cinta (3600 mm)
  var Y0 = 1.0;                // altura de la superficie de la cinta
  var HEAD_A = 18.0;           // PosCab[1] = 1800 mm (lado operario)
  var HEAD_B = 12.5;           // PosCab[2] = 1250 mm (lado opuesto)
  var PITCH = 3.1;             // garrafa 190 mm + hueco 120 mm
  var NB = 12;                 // garrafas en pantalla
  var DEG = Math.PI / 180;

  // ---------------------------------------------------------------- estado
  var state = {
    enc: 0, vel: 0, estado: 0, fallo: false,
    diamA: 300, diamB: 300, diamRebA: 76, diamRebB: 76,
    angA: 0, angB: 0, angRebA: 0, angRebB: 0
  };
  var demo = false;
  var tDemo = 0;

  // ---------------------------------------------------------------- escena
  var wrap = document.getElementById('wrap');
  var renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  wrap.appendChild(renderer.domElement);

  var scene = new THREE.Scene();
  scene.background = new THREE.Color(0x0d1b26);
  scene.fog = new THREE.Fog(0x0d1b26, 70, 140);

  var cam = new THREE.PerspectiveCamera(32, 1, 0.1, 400);

  scene.add(new THREE.HemisphereLight(0xdfe9f5, 0x223344, 0.85));
  var sol = new THREE.DirectionalLight(0xffffff, 1.0);
  sol.position.set(14, 32, 22);
  sol.castShadow = true;
  sol.shadow.mapSize.set(2048, 2048);
  sol.shadow.camera.left = -24; sol.shadow.camera.right = 24;
  sol.shadow.camera.top = 16;   sol.shadow.camera.bottom = -16;
  sol.shadow.camera.far = 120;
  scene.add(sol);

  var suelo = new THREE.GridHelper(120, 60, 0x1f3a4d, 0x142a3b);
  suelo.position.set(L / 2, 0, 0);
  scene.add(suelo);

  // ---------------------------------------------------------------- materiales
  function mat(color, rough, metal, extra) {
    return new THREE.MeshStandardMaterial(Object.assign({ color: color, roughness: rough, metalness: metal || 0 }, extra || {}));
  }
  var M = {
    inox: mat(0xb8c1c8, 0.35, 0.7),
    inoxOsc: mat(0x6e7a83, 0.5, 0.6),
    guia: mat(0x2fa866, 0.4, 0.1),
    negro: mat(0x1b1f23, 0.6),
    azul: mat(0x2443c4, 0.4),
    garrafa: mat(0xf4f7fa, 0.25),
    papel: mat(0xf3ead2, 0.8),
    nucleo: mat(0x9aa6ae, 0.5, 0.4),
    marca: mat(0x7d5a3c, 0.8),
    panel: mat(0x455a64, 0.5, 0.3),
    pala: mat(0xd7dde2, 0.2, 0.9),
    sensor: mat(0x1565c0, 0.4, 0.2, { emissive: 0x0d2a55, emissiveIntensity: 0.4 }),
    pantalla: mat(0x2b6cb0, 0.3, 0, { emissive: 0x1e5aa0, emissiveIntensity: 0.6 })
  };

  // textura de la cinta: listones de 60 mm
  function texBanda() {
    var c = document.createElement('canvas');
    c.width = 128; c.height = 128;
    var g = c.getContext('2d');
    g.fillStyle = '#6f7d86'; g.fillRect(0, 0, 128, 128);
    g.fillStyle = '#8c99a2'; g.fillRect(0, 0, 128, 58);
    g.fillStyle = '#4f5b63'; g.fillRect(0, 58, 128, 6);
    var t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(L / 0.6, 1);
    return t;
  }
  var texCinta = texBanda();
  M.cinta = mat(0xffffff, 0.8, 0, { map: texCinta });

  // etiqueta: "C&C WINTER SCREENWASH -10 °C"
  function texEtiqueta() {
    var c = document.createElement('canvas');
    c.width = 512; c.height = 410;
    var g = c.getContext('2d');
    g.fillStyle = '#f7f3e4'; g.fillRect(0, 0, 512, 410);
    g.fillStyle = '#1565c0'; g.fillRect(0, 0, 512, 120);
    g.fillStyle = '#ffffff'; g.font = 'bold 60px Arial'; g.textAlign = 'center';
    g.fillText('C&C', 256, 84);
    g.fillStyle = '#1b1f23'; g.font = 'bold 42px Arial';
    g.fillText('WINTER SCREENWASH', 256, 230);
    g.fillStyle = '#c62828'; g.font = 'bold 112px Arial';
    g.fillText('-10 °C', 256, 372);
    var t = new THREE.CanvasTexture(c);
    t.anisotropy = 4;
    return t;
  }
  M.etiqueta = new THREE.MeshStandardMaterial({ map: texEtiqueta(), roughness: 0.5, polygonOffset: true, polygonOffsetFactor: -2 });

  // ---------------------------------------------------------------- bancada y cinta
  function caja(w, h, d, x, y, z, m, sombra) {
    var o = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), m);
    o.position.set(x, y, z);
    o.castShadow = !!sombra; o.receiveShadow = true;
    scene.add(o);
    return o;
  }

  caja(L, 0.25, 2.3, L / 2, Y0 - 0.125, 0, M.inox, true);          // cuerpo de la cinta
  caja(L + 1.2, 0.5, 2.7, L / 2, Y0 - 0.5, 0, M.inoxOsc, true);     // bancada
  for (var lx = 1; lx < L; lx += 6) {                              // patas
    [-1.05, 1.05].forEach(function (z) {
      var p = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.12, Y0 - 0.8, 12), M.negro);
      p.position.set(lx, (Y0 - 0.8) / 2, z);
      p.castShadow = true;
      scene.add(p);
    });
  }
  var banda = new THREE.Mesh(new THREE.PlaneGeometry(L, 2.2), M.cinta);
  banda.rotation.x = -Math.PI / 2;
  banda.position.set(L / 2, Y0 + 0.005, 0);
  banda.receiveShadow = true;
  scene.add(banda);
  caja(L, 0.28, 0.08, L / 2, Y0 + 0.12, 1.2, M.guia, true);         // guias verdes
  caja(L, 0.28, 0.08, L / 2, Y0 + 0.12, -1.2, M.guia, true);

  // sensores de la cinta (FC entrada / salida)
  caja(0.3, 0.3, 0.3, -0.2, Y0 + 0.2, 1.35, M.sensor);
  caja(0.3, 0.3, 0.3, L + 0.2, Y0 + 0.2, 1.35, M.sensor);

  // ---------------------------------------------------------------- garrafas
  var perfil = [[0, 0], [0.6, 0], [0.64, 0.08], [0.66, 0.3], [0.66, 2.05], [0.6, 2.3],
                [0.42, 2.55], [0.22, 2.7], [0.19, 2.78], [0.19, 2.95], [0, 2.95]]
    .map(function (p) { return new THREE.Vector2(p[0], p[1]); });
  var geoBotella = new THREE.LatheGeometry(perfil, 36);
  var geoTapon = new THREE.CylinderGeometry(0.2, 0.2, 0.22, 28);
  var geoEtq = new THREE.PlaneGeometry(1.5, 1.2);

  var botellas = [];
  for (var k = 0; k < NB; k++) {
    var g = new THREE.Group();
    var cuerpo = new THREE.Mesh(geoBotella, M.garrafa);
    cuerpo.castShadow = true;
    g.add(cuerpo);
    var tapon = new THREE.Mesh(geoTapon, M.azul);
    tapon.position.y = 2.86;
    g.add(tapon);
    var etqA = new THREE.Mesh(geoEtq, M.etiqueta);
    etqA.position.set(0, 1.5, 0.675);
    etqA.visible = false;
    g.add(etqA);
    var etqB = new THREE.Mesh(geoEtq, M.etiqueta);
    etqB.position.set(0, 1.5, -0.675);
    etqB.rotation.y = Math.PI;
    etqB.visible = false;
    g.add(etqB);
    scene.add(g);
    botellas.push({ g: g, etqA: etqA, etqB: etqB });
  }

  // ---------------------------------------------------------------- cabezales
  // cada cabezal: dos columnas, viga, bobina de desenrollado (grande) y soporte
  // (pequeno), pala de despegue y cepillo. z = +2.2 cabezal A, -2.2 cabezal B.
  function bobina(x, y, z, face) {
    var grupo = new THREE.Group();
    grupo.position.set(x, y, z);
    scene.add(grupo);
    var girador = new THREE.Group();          // gira alrededor de z (eje de la bobina)
    grupo.add(girador);
    var disco = new THREE.Mesh(new THREE.CylinderGeometry(1, 1, 0.36, 40), M.papel);
    disco.rotation.x = Math.PI / 2;
    disco.castShadow = true;
    girador.add(disco);
    var nucleo = new THREE.Mesh(new THREE.CylinderGeometry(0.28, 0.28, 0.42, 24), M.nucleo);
    nucleo.rotation.x = Math.PI / 2;
    girador.add(nucleo);
    var marca = new THREE.Mesh(new THREE.BoxGeometry(0.14, 0.14, 0.05), M.marca);
    marca.position.set(0.55, 0, face * 0.2);
    girador.add(marca);
    return { grupo: grupo, girador: girador, disco: disco, marca: marca, radio: 1 };
  }

  function cabezal(x, z, face) {
    var y0 = Y0;
    var zc = z;
    // columnas y viga
    [-1.3, 1.3].forEach(function (dx) {
      caja(0.22, 4.0, 0.22, x + dx, y0 + 2.0, zc, M.inox, true);
      var col = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.2, 0.5, 16), M.negro);
      col.position.set(x + dx, y0 + 2.0, zc);
      scene.add(col);
    });
    caja(3.0, 0.22, 0.22, x, y0 + 4.2, zc, M.inox, true);
    // placa del cabezal
    caja(3.0, 3.4, 0.08, x, y0 + 2.6, zc - face * 0.14, M.panel, true);

    var A = bobina(x - 0.25, y0 + 2.9, zc + face * 0.25);
    var R = bobina(x - 1.55, y0 + 3.3, zc + face * 0.25);
    // pala de despegue y cepillo
    caja(0.2, 0.7, 0.9, x + 0.0, y0 + 1.6, zc + face * 0.8, M.pala, true);
    caja(0.3, 0.3, 0.12, x + 0.0, y0 + 1.1, zc + face * 0.1, M.negro, true);
    return { unw: A, reb: R, x: x, z: zc, face: face };
  }

  var cabA = cabezal(HEAD_A, 2.0, 1);
  var cabB = cabezal(HEAD_B, -2.0, -1);

  // ---------------------------------------------------------------- panel y baliza
  var px = 34.6;
  caja(2.0, 3.0, 1.2, px, Y0 + 1.5, 1.4, M.panel, true);
  var pantalla = new THREE.Mesh(new THREE.PlaneGeometry(1.6, 1.1), M.pantalla);
  pantalla.position.set(px, Y0 + 2.0, 2.02);
  scene.add(pantalla);

  caja(0.12, 5.2, 0.12, px + 0.2, Y0 + 2.6, -1.4, M.inox, true);   // poste
  function lampara(y, color) {
    var m = new THREE.MeshStandardMaterial({ color: color, emissive: color, emissiveIntensity: 0.15, roughness: 0.3 });
    var l = new THREE.Mesh(new THREE.CylinderGeometry(0.26, 0.26, 0.4, 20), m);
    l.position.set(px + 0.2, y, -1.4);
    scene.add(l);
    return m;
  }
  var lamR = lampara(Y0 + 5.6, 0xc62828);
  var lamA = lampara(Y0 + 5.0, 0xef6c00);
  var lamV = lampara(Y0 + 4.4, 0x2e7d32);

  // ---------------------------------------------------------------- camara orbital manual
  var objetivo = new THREE.Vector3(20, 2.6, 0);
  var orbitaTheta = 0.45, orbitaPhi = 1.12, radio = 29;
  function colocarCamara() {
    var aspecto = cam.aspect || 1.6;
    var r = radio * Math.max(1, 1.6 / aspecto);
    var sp = Math.sin(orbitaPhi), cp = Math.cos(orbitaPhi);
    cam.position.set(
      objetivo.x + r * sp * Math.sin(orbitaTheta),
      objetivo.y + r * cp,
      objetivo.z + r * sp * Math.cos(orbitaTheta));
    cam.lookAt(objetivo);
  }

  var arrastrando = false, px0 = 0, py0 = 0;
  renderer.domElement.addEventListener('pointerdown', function (e) {
    arrastrando = true; px0 = e.clientX; py0 = e.clientY;
    renderer.domElement.setPointerCapture(e.pointerId);
  });
  renderer.domElement.addEventListener('pointerup', function () { arrastrando = false; });
  renderer.domElement.addEventListener('pointermove', function (e) {
    if (!arrastrando) return;
    orbitaTheta -= (e.clientX - px0) * 0.008;
    orbitaPhi = Math.min(1.5, Math.max(0.25, orbitaPhi - (e.clientY - py0) * 0.006));
    px0 = e.clientX; py0 = e.clientY;
  });
  renderer.domElement.addEventListener('wheel', function (e) {
    e.preventDefault();
    radio = Math.min(70, Math.max(18, radio * (1 + e.deltaY * 0.001)));
  }, { passive: false });

  function redimensionar() {
    var w = wrap.clientWidth || window.innerWidth, h = wrap.clientHeight || window.innerHeight;
    renderer.setSize(w, h, false);
    cam.aspect = w / h;
    cam.updateProjectionMatrix();
  }
  window.addEventListener('resize', redimensionar);
  redimensionar();

  // ---------------------------------------------------------------- estado visual
  var ESTADOS = { 0: ['PARADA', ''], 1: ['ETIQUETANDO', 'verde'], 3: ['MANUAL', 'ambar'], 4: ['FALLO', 'rojo'], 5: ['EN ESPERA (salida llena)', 'ambar'] };
  var ultimoTexto = '';
  var pillEl = document.getElementById('estado');
  var velEl = document.getElementById('vel');

  function pintarHud() {
    var e = state.fallo ? 4 : state.estado;
    var d = ESTADOS[e] || ESTADOS[0];
    var clave = d[0] + '|' + d[1] + '|' + (state.vel).toFixed(1);
    if (clave === ultimoTexto) return;
    ultimoTexto = clave;
    pillEl.textContent = d[0];
    pillEl.className = 'pill' + (d[1] ? ' ' + d[1] : '');
    velEl.textContent = state.vel.toFixed(1) + ' m/min';
  }

  function pintarLamparas() {
    var e = state.fallo ? 4 : state.estado;
    lamR.emissiveIntensity = e === 4 ? 1.2 : 0.05;
    lamA.emissiveIntensity = (e === 3 || e === 5) ? 1.2 : 0.05;
    lamV.emissiveIntensity = e === 1 ? 1.2 : 0.05;
  }

  // ---------------------------------------------------------------- modo demo
  function pasoDemo(dt) {
    tDemo += dt;
    state.enc += dt * 2000;                       // 200 mm/s = 12 m/min
    state.vel = 12.0;
    state.estado = 1;
    state.fallo = false;
    state.diamA = 300 - ((tDemo * 3) % 230);
    state.diamB = 300 - ((tDemo * 2) % 230);
    state.diamRebA = 76 + ((tDemo * 3) % 150);
    state.diamRebB = 76 + ((tDemo * 2) % 150);
    state.angA += dt * 120; state.angB += dt * 120;
    state.angRebA += dt * 90; state.angRebB += dt * 90;
  }

  // ---------------------------------------------------------------- bucle
  function aplicarBobinas() {
    var f = function (cab, dk, rk, ak, rak) {
      var a = cab.unw, r = cab.reb;
      var rad = Math.max(0.3, state[dk] / 200);
      a.disco.scale.set(rad, rad, 1);
      a.girador.rotation.z = -state[ak] * DEG;
      a.marca.position.set(0.55 * rad, 0, cab.face * 0.2);
      var radR = Math.max(0.2, state[rk] / 200);
      r.disco.scale.set(radR, radR, 1);
      r.girador.rotation.z = -state[rak] * DEG;
      r.marca.position.set(0.55 * radR, 0, cab.face * 0.2);
    };
    f(cabA, 'diamA', 'diamRebA', 'angA', 'angRebA');
    f(cabB, 'diamB', 'diamRebB', 'angB', 'angRebB');
  }

  function aplicarCinta() {
    var u = state.enc / 1000;                     // unidades (100 mm)
    texCinta.offset.x = (((-u / 0.6) % 1) + 1) % 1;
    for (var k = 0; k < NB; k++) {
      var x = ((k * PITCH + u) % L + L) % L;      // posicion de la garrafa
      var b = botellas[k];
      b.g.position.set(x, Y0 + 0.02, 0);
      b.g.visible = x > -1 && x < L + 0.5;
      b.etqA.visible = x >= HEAD_A + 0.6 && x < L - 0.5;
      b.etqB.visible = x >= HEAD_B + 0.6 && x < L - 0.5;
    }
  }

  var ultimo = performance.now();
  function bucle(t) {
    var dt = Math.min(0.1, (t - ultimo) / 1000);
    ultimo = t;
    if (demo) pasoDemo(dt);
    aplicarCinta();
    aplicarBobinas();
    pintarLamparas();
    pintarHud();
    colocarCamara();
    renderer.render(scene, cam);
    requestAnimationFrame(bucle);
  }

  // ---------------------------------------------------------------- entrada de datos
  // Claves de las propiedades del CWC (manifest.json) -> campo de state
  function fijarPropiedad(clave, valor) {
    var campo = clave.charAt(0).toLowerCase() + clave.slice(1);
    if (campo in state) state[campo] = (campo === 'fallo') ? !!valor : Number(valor) || 0;
  }
  window.Etiq3D = { set: fijarPropiedad, state: state };

  function arrancarDemo(motivo) {
    demo = true;
    var m = document.getElementById('modo');
    m.style.display = 'block';
    m.textContent = 'DEMO · ' + motivo;
  }

  var conWebCC = typeof WebCC !== 'undefined' && WebCC && WebCC.Start;
  if (conWebCC && !WebCC.isDesignMode) {
    WebCC.Start(function (ok) {
      if (ok === false) { arrancarDemo('sin conexion a los tags'); return; }
      WebCC.onPropertyChanged.subscribe(function (d) { fijarPropiedad(d.key, d.value); });
    }, { properties: {
      Enc: 0, Vel: 0, Estado: 0, Fallo: false,
      DiamA: 300, DiamB: 300, DiamRebA: 76, DiamRebB: 76,
      AngA: 0, AngB: 0, AngRebA: 0, AngRebB: 0
    } }, [], 10000);
  } else {
    arrancarDemo(conWebCC ? 'vista de diseño' : 'sin WebCC');
  }

  requestAnimationFrame(bucle);
})();
