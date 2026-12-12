// Emulador JS de la estuchadora delta. Replica uno a uno los FB del PLC (PLC/04_FB_*.scl).
// Unidades: mm, s, grados. Mundo: X = sentido de la cinta de entrada, Y = hacia el operario, Z = arriba.
(function (G) {
'use strict';
const GEO = { R: 210, r: 60, La: 400, Lb: 950, ZB: 1050, TOOL: 140,
  BeltY: -250, BeltW: 360, XSpawn: -1450, XEnd: 850,
  CaseY: 280, CaseZ: -150, CaseL: 390, CaseW: 190, CaseH: 140, ProdL: 150, ProdW: 100, ProdT: 22,
  ZPick: 22, ZHome: 250 };

function defaults() {
  return { BeltSpeed: 200, PitchMin: 200, PitchMax: 340, YJitter: 45, RotJitter: 12,
    CamX: -1000, CamFovX: 480, CamFovY: 360, TrigPitch: 240, CamLatencyMs: 80, CamNoise: 0.8,
    MissRatePct: 0, VacFailPct: 0, DupTol: 25, PickXMin: -420, PickXMax: 360,
    VAvg: 2800, TMin: 0.18, DwellMs: 60, ReleaseMs: 50, CaseCols: 3, CaseLayers: 5,
    CompPitch: 125, CasePitch: 520, CaseIndexSpeed: 1000, CaseMagazine: 40, Override: 100,
    SimSpeed: 100, VisionSource: 0, VisionTimeoutMs: 1500 };
}

function Twin(seed) {
  const P = defaults();
  const s = {
    P, rng: (seed >>> 0) || 12345, t: 0,
    // mandos (DB_HMI)
    Cmd: { Start: false, Stop: false, Reset: false, EStop: false, Door: false, Refill: false },
    MState: 0,                // 0 parada, 1 marcha, 2 parando, 3 fallo, 4 emergencia
    Alarm: new Array(9).fill(false),
    // cinta + encoder
    EncMm: 0, BeltRun: false, NextSpawnMm: 0,
    Prod: Array.from({ length: 24 }, () => ({ St: 0, Id: 0, X: 0, Y: 0, Z: 0, Rot: 0 })), NextId: 1,
    // cámara
    TrigId: 0, LastTrigMm: 0, TrigRing: new Array(16).fill(0), CamFlash: 0,
    Pend: [], // capturas pendientes (latencia)
    VIF: { ResTrigId: 0, ResSeq: 0, Count: 0, Obj: Array.from({ length: 8 }, () => ({ X: 0, Y: 0, Rot: 0 })) },
    LastSeq: 0, WaitResult: false, TrigWaitT: 0,
    // tracking
    Q: Array.from({ length: 16 }, () => ({ St: 0, X0: 0, Y: 0, Rot: 0, Enc0: 0 })),
    // robot
    RS: 0, Tcp: { x: 0, y: 0, z: GEO.ZHome, r: 0 }, Ax: [0, 0, 0], Vac: false, Hold: -1, Target: -1,
    Mv: null, Tmr: 0, VacFailRow: 0, CycleStart: 0, LastCycleMs: 0, TargetSlot: 0,
    // cajas
    Cases: Array.from({ length: 6 }, () => ({ On: false, X: 0, N: 0, Id: 0 })), CaseBeltMm: 0,
    Indexing: false, IdxRemain: 0, Magazine: 40, NextCaseId: 1,
    // KPIs
    K: { Picked: 0, Lost: 0, VacFail: 0, Empty: 0, CasesDone: 0, Ppm: 0, Eff: 100, Missed: 0, Dup: 0 },
    PpmRing: new Array(60).fill(0), PpmIdx: 0, SecT: 0
  };
  s.Magazine = P.CaseMagazine;
  return s;
}

function rnd(s) { s.rng = Number((BigInt(s.rng) * 1664525n + 1013904223n) % 4294967296n); return s.rng / 4294967296; }
function rndPM(s) { return rnd(s) * 2 - 1; }

// ------------------------------------------------------------------ FC_DeltaIK
function deltaIK(x, y, z, out) {
  const ze = z + GEO.TOOL - GEO.ZB;
  for (let i = 0; i < 3; i++) {
    const ph = i * 2 * Math.PI / 3, c = Math.cos(ph), sn = Math.sin(ph);
    const xp = x * c + y * sn, yp = -x * sn + y * c;
    const a = xp + GEO.r - GEO.R, A = -2 * a * GEO.La, B = 2 * ze * GEO.La;
    const K = GEO.Lb * GEO.Lb - yp * yp - GEO.La * GEO.La - a * a - ze * ze;
    const rr = Math.sqrt(A * A + B * B);
    if (Math.abs(K) > rr) return false;
    const base = Math.atan2(B, A), d = Math.acos(K / rr);
    const t1 = base + d, t2 = base - d;
    out[i] = (Math.cos(t1) >= Math.cos(t2) ? t1 : t2) * 180 / Math.PI;
  }
  return true;
}

// ------------------------------------------------------------------ FC_SegEval (trayectoria "gate")
function segEval(m, tau, o) {
  if (tau > 1) tau = 1;
  const sv = tau - Math.sin(2 * Math.PI * tau) / (2 * Math.PI);
  const h = tau - 2 * tau * tau + tau * tau * tau, g = tau * tau * tau - tau * tau;
  o.x = m.x0 + (m.x1 - m.x0) * sv + m.v0 * m.T * h + m.v1 * m.T * g;
  o.y = m.y0 + (m.y1 - m.y0) * sv;
  const sb = Math.sin(Math.PI * tau);
  o.z = m.z0 + (m.z1 - m.z0) * sv + m.H * sb * sb;
  o.r = m.r0 + (m.r1 - m.r0) * sv;
}
function moveTime(s, d) { return (s.P.TMin + d / s.P.VAvg) * 100 / Math.max(10, s.P.Override); }
function newMove(s, x1, y1, z1, r1, v0, v1, T) {
  const t = s.Tcp, d = Math.hypot(x1 - t.x, y1 - t.y, z1 - t.z);
  return { x0: t.x, y0: t.y, z0: t.z, r0: t.r, x1, y1, z1, r1, v0, v1, T,
    H: Math.min(150, Math.max(50, 40 + 0.12 * d)), el: 0 };
}

// ------------------------------------------------------------------ FB_Conveyor + generador de producto
function fbConveyor(s, dt) {
  const P = s.P, run = s.BeltRun;
  const dx = run ? P.BeltSpeed * dt : 0;
  s.EncMm += dx;
  for (const p of s.Prod) if (p.St === 1) { p.X += dx; if (p.X > GEO.XEnd) { p.St = 0; s.K.Lost++; } }
  if (run && s.EncMm >= s.NextSpawnMm) {
    const p = s.Prod.find(q => q.St === 0);
    if (p) {
      p.St = 1; p.Id = s.NextId++; p.X = GEO.XSpawn + (s.EncMm - s.NextSpawnMm);
      p.Y = GEO.BeltY + rndPM(s) * P.YJitter; p.Z = 0; p.Rot = rndPM(s) * P.RotJitter;
    }
    s.NextSpawnMm = s.EncMm + P.PitchMin + rnd(s) * (P.PitchMax - P.PitchMin);
  }
}

// ------------------------------------------------------------------ FB_Camera (cámara emulada)
function fbCamera(s, dt) {
  const P = s.P;
  if (s.CamFlash > 0) s.CamFlash -= dt;
  if (s.BeltRun && s.EncMm - s.LastTrigMm >= P.TrigPitch) {
    s.LastTrigMm += P.TrigPitch;
    s.TrigId++;
    s.TrigRing[s.TrigId % 16] = s.EncMm;          // encoder latcheado en el disparo
    s.CamFlash = 0.06; s.WaitResult = true; s.TrigWaitT = 0;
    if (P.VisionSource === 0) {                     // captura de la "verdad" en el instante del disparo
      const objs = [];
      for (const p of s.Prod) {
        if (p.St !== 1) continue;
        if (Math.abs(p.X - P.CamX) > P.CamFovX / 2 - GEO.ProdL / 2) continue;
        if (Math.abs(p.Y - GEO.BeltY) > P.CamFovY / 2) continue;
        if (rnd(s) * 100 < P.MissRatePct) continue;
        if (objs.length < 8) objs.push({ X: p.X - P.CamX + rndPM(s) * P.CamNoise,
          Y: p.Y - GEO.BeltY + rndPM(s) * P.CamNoise, Rot: p.Rot + rndPM(s) * 0.5 });
      }
      s.Pend.push({ trig: s.TrigId, due: P.CamLatencyMs / 1000, objs });
    }
  }
  if (s.WaitResult) {
    s.TrigWaitT += dt;
    if (s.TrigWaitT * 1000 > P.VisionTimeoutMs) s.Alarm[6] = true;
  }
  for (const c of s.Pend) c.due -= dt;
  if (s.Pend.length && s.Pend[0].due <= 0) {        // "la cámara" escribe el DB300 (uno por ciclo)
    const c = s.Pend.shift(), V = s.VIF;
    V.ResTrigId = c.trig; V.Count = c.objs.length;
    for (let i = 0; i < 8; i++) V.Obj[i] = c.objs[i] || { X: 0, Y: 0, Rot: 0 };
    V.ResSeq++;
  }
}

// ------------------------------------------------------------------ FB_Tracking
function qPosX(s, q) { return q.X0 + (s.EncMm - q.Enc0); }
function fbTracking(s) {
  const P = s.P, V = s.VIF;
  if (V.ResSeq !== s.LastSeq) {
    s.LastSeq = V.ResSeq;
    if (V.ResTrigId === s.TrigId) s.WaitResult = false;
    const enc0 = s.TrigRing[V.ResTrigId % 16];
    for (let i = 0; i < Math.min(8, V.Count); i++) {
      const o = V.Obj[i], x0 = P.CamX + o.X, y = GEO.BeltY + o.Y, xNow = x0 + (s.EncMm - enc0);
      let dup = false;
      for (const q of s.Q) if (q.St >= 1 && q.St <= 2 && Math.abs(qPosX(s, q) - xNow) < P.DupTol && Math.abs(q.Y - y) < P.DupTol) dup = true;
      if (dup) { s.K.Dup++; continue; }
      const q = s.Q.find(e => e.St === 0);
      if (q) { q.St = 1; q.X0 = x0; q.Y = y; q.Rot = o.Rot; q.Enc0 = enc0; }
    }
  }
  for (const q of s.Q) if (q.St === 1 && qPosX(s, q) > P.PickXMax) { q.St = 0; s.K.Missed++; }
}

// ------------------------------------------------------------------ FB_Cases (cinta de cajas a impulsos)
function caseAtFill(s) { return s.Cases.find(c => c.On && Math.abs(c.X) < 1); }
function fbCases(s, dt, run) {
  const P = s.P, full = P.CaseCols * P.CaseLayers;
  if (!s.Indexing) {
    const c = caseAtFill(s);
    const needIdx = (!c || c.N >= full) && s.RS !== 30 && s.RS !== 40;
    if (run && needIdx && (s.Magazine > 0 || s.Cases.some(k => k.On && k.X < -1))) { s.Indexing = true; s.IdxRemain = P.CasePitch; }
    s.Alarm[5] = s.Magazine <= 0 && !s.Cases.some(k => k.On && k.X <= 1 && k.N < full);
  }
  if (s.Indexing && run) {
    const dx = Math.min(s.IdxRemain, P.CaseIndexSpeed * dt);
    s.IdxRemain -= dx; s.CaseBeltMm += dx;
    for (const c of s.Cases) if (c.On) c.X += dx;
    if (s.IdxRemain <= 0.001) {
      s.Indexing = false;
      for (const c of s.Cases) if (c.On) {
        c.X = Math.round(c.X / P.CasePitch) * P.CasePitch;
        if (c.X > 1.5 * P.CasePitch) { c.On = false; s.K.CasesDone++; }
      }
      // alimentación de caja vacía 2 pasos aguas arriba
      if (s.Magazine > 0 && !s.Cases.some(k => k.On && Math.abs(k.X + 2 * P.CasePitch) < 1)) {
        const n = s.Cases.find(k => !k.On);
        if (n) { n.On = true; n.X = -2 * P.CasePitch; n.N = 0; n.Id = s.NextCaseId++; s.Magazine--; }
      }
    }
  }
}
function slotPos(s, n) {      // hueco n (0..full-1) de la caja de llenado -> TCP de dejada
  const P = s.P, col = n % P.CaseCols, layer = Math.floor(n / P.CaseCols);
  return { x: (col - (P.CaseCols - 1) / 2) * P.CompPitch, y: GEO.CaseY,
    z: GEO.CaseZ + 5 + (layer + 1) * GEO.ProdT, r: 90 };
}

// ------------------------------------------------------------------ FB_Delta
function chooseTarget(s) {
  const P = s.P, v = s.BeltRun ? P.BeltSpeed : 0;
  let best = -1, bx = -1e9, bm = null;
  for (let i = 0; i < 16; i++) {
    const q = s.Q[i]; if (q.St !== 1) continue;
    const xNow = qPosX(s, q);
    let T = 0, x1 = xNow;
    for (let k = 0; k < 4; k++) {
      T = moveTime(s, Math.hypot(x1 - s.Tcp.x, q.Y - s.Tcp.y, GEO.ZPick - s.Tcp.z));
      x1 = xNow + v * T;
      if (x1 < P.PickXMin) { if (v <= 0) { x1 = 1e9; break; } T = Math.max(T, (P.PickXMin - xNow) / v); x1 = xNow + v * T; break; }
    }
    if (x1 > P.PickXMax - v * P.DwellMs / 1000) continue;
    if (x1 > bx) { bx = x1; best = i; bm = { x1, y: q.Y, r: q.Rot, T }; }
  }
  if (best < 0) return false;
  s.Target = best; s.Q[best].St = 2;
  s.Mv = newMove(s, bm.x1, bm.y, GEO.ZPick, bm.r, 0, v, bm.T);
  s.CycleStart = s.t;
  return true;
}
function startPlace(s, v0) {
  const c = caseAtFill(s), full = s.P.CaseCols * s.P.CaseLayers;
  if (!c || s.Indexing || c.N >= full) {
    const t = s.Tcp;
    s.Mv = newMove(s, 0, GEO.CaseY - 40, 140, 90, v0, 0, moveTime(s, Math.hypot(t.x, t.y - GEO.CaseY, t.z - 140)));
    s.RS = 50; return;
  }
  const sp = slotPos(s, c.N); s.TargetSlot = c.N;
  s.Mv = newMove(s, sp.x, sp.y, sp.z, sp.r, v0, 0, moveTime(s, Math.hypot(sp.x - s.Tcp.x, sp.y - s.Tcp.y, sp.z - s.Tcp.z)));
  s.RS = 30;
}
function stepMove(s, dt) {
  const m = s.Mv; m.el += dt;
  segEval(m, m.el / m.T, s.Tcp);
  return m.el >= m.T;
}
function fbDelta(s, dt, run, halt) {
  const P = s.P, v = s.BeltRun ? P.BeltSpeed : 0;
  if (halt) return;                                  // emergencia / fallo: ejes parados
  switch (s.RS) {
    case 0:                                          // libre: busca estuche
      if (run) { if (chooseTarget(s)) s.RS = 10; }
      else if (s.Tcp.z < GEO.ZHome - 1 || Math.hypot(s.Tcp.x, s.Tcp.y) > 1) {
        s.Mv = newMove(s, 0, 0, GEO.ZHome, 0, 0, 0, moveTime(s, Math.hypot(s.Tcp.x, s.Tcp.y, s.Tcp.z - GEO.ZHome)) * 1.5);
        s.RS = 60;
      }
      break;
    case 10: if (stepMove(s, dt)) { s.RS = 20; s.Tmr = 0; s.Vac = true; } break;
    case 20:                                         // acompaña a la cinta mientras hace vacío
      s.Tcp.x += v * dt; s.Tmr += dt;
      if (s.Tmr * 1000 >= P.DwellMs) {
        let hit = -1, dmin = 18;
        s.Prod.forEach((p, i) => { if (p.St === 1) { const d = Math.hypot(p.X - s.Tcp.x, p.Y - s.Tcp.y); if (d < dmin) { dmin = d; hit = i; } } });
        s.Q[s.Target].St = 0; s.Target = -1;
        if (hit >= 0 && rnd(s) * 100 >= P.VacFailPct) {
          s.Hold = hit; s.Prod[hit].St = 2; s.VacFailRow = 0; startPlace(s, v);
        } else {
          s.Vac = false;
          if (hit >= 0) { s.K.VacFail++; s.VacFailRow++; if (s.VacFailRow >= 3) s.Alarm[4] = true; } else s.K.Empty++;
          s.RS = 0;
        }
      }
      break;
    case 50:                                         // espera caja con el estuche cogido
      if (s.Mv && !stepMove(s, dt)) break;
      s.Mv = null;
      { const c = caseAtFill(s); if (c && !s.Indexing && c.N < P.CaseCols * P.CaseLayers) startPlace(s, 0); }
      break;
    case 30: if (stepMove(s, dt)) { s.RS = 40; s.Tmr = 0; s.Vac = false; } break;
    case 40:
      s.Tmr += dt;
      if (s.Tmr * 1000 >= P.ReleaseMs) {
        const c = caseAtFill(s);
        if (c) c.N++;
        s.Prod[s.Hold].St = 0; s.Hold = -1;
        s.K.Picked++; s.PpmRing[s.PpmIdx]++;
        s.LastCycleMs = (s.t - s.CycleStart) * 1000;
        s.RS = 0;
      }
      break;
    case 60: if (stepMove(s, dt)) { s.RS = 0; s.Mv = null; } break;
  }
  if (s.Hold >= 0) { const p = s.Prod[s.Hold]; p.X = s.Tcp.x; p.Y = s.Tcp.y; p.Z = s.Tcp.z - GEO.ProdT; p.Rot = s.Tcp.r; }
  if (!deltaIK(s.Tcp.x, s.Tcp.y, s.Tcp.z, s.Ax)) s.Alarm[3] = true;
}

// ------------------------------------------------------------------ FB_Machine (modos y alarmas)
function step(s, dtReal) {
  const P = s.P, C = s.Cmd, dt = Math.min(0.05, dtReal) * P.SimSpeed / 100;
  s.t += dt;
  s.Alarm[1] = C.EStop; s.Alarm[2] = C.Door;
  if (C.Reset) { C.Reset = false; if (!C.EStop) { s.Alarm[3] = s.Alarm[4] = s.Alarm[6] = false; s.VacFailRow = 0; s.WaitResult = false; if (s.MState >= 3) s.MState = 0; } }
  const fault = s.Alarm[1] || s.Alarm[3] || s.Alarm[4] || s.Alarm[6];
  if (s.Alarm[1]) s.MState = 4; else if (fault) s.MState = 3;
  if (C.Start) { C.Start = false; if (!fault && !C.Door && s.MState === 0) s.MState = 1; }
  if (C.Stop) { C.Stop = false; if (s.MState === 1) s.MState = 2; }
  if (C.Refill) { C.Refill = false; s.Magazine = P.CaseMagazine; }
  if (C.Door && s.MState === 1) s.MState = 2;
  if (s.MState === 2 && (s.RS === 0 || s.RS === 60)) s.MState = 0;
  const run = s.MState === 1, halt = s.MState >= 3;
  // parando: la cinta sigue solo mientras el robot está yendo a coger; sin cajas se para la entrada
  s.BeltRun = (run || (s.MState === 2 && (s.RS === 10 || s.RS === 20))) && !s.Alarm[5];
  fbConveyor(s, dt);
  fbCamera(s, dt);
  fbTracking(s);
  fbCases(s, dt, run || s.MState === 2);
  fbDelta(s, dt, run, halt);
  // KPIs: picks del último minuto (anillo de 60 s)
  s.SecT += dt;
  if (s.SecT >= 1) {
    s.SecT -= 1; s.PpmIdx = (s.PpmIdx + 1) % 60; s.PpmRing[s.PpmIdx] = 0;
  }
  s.K.Ppm = s.PpmRing.reduce((a, b) => a + b, 0);
  const tot = s.K.Picked + s.K.Lost;
  s.K.Eff = tot > 0 ? 100 * s.K.Picked / tot : 100;
}

// ------------------------------------------------------------------ FB_TwinPack (mismo formato que el PLC)
function pack(s) {
  const i = Math.round, t = s.Tcp;
  let o = `E1|${i(t.x)},${i(t.y)},${i(t.z)},${i(t.r * 10)},${i(s.Ax[0] * 10)},${i(s.Ax[1] * 10)},${i(s.Ax[2] * 10)},${s.Vac ? 1 : 0},${s.RS},${s.MState}|${i(s.EncMm)},${i(s.CaseBeltMm)},${s.CamFlash > 0 ? 1 : 0},${s.P.CaseCols},${s.P.CaseLayers}|P`;
  for (const p of s.Prod) if (p.St === 1 || p.St === 2) o += `;${p.Id},${p.St},${i(p.X)},${i(p.Y)},${i(p.Z)},${i(p.Rot * 10)}`;
  o += '|C';
  for (const c of s.Cases) if (c.On) o += `;${c.Id},${i(c.X)},${c.N}`;
  return o + '|';
}

G.EstTwin = { GEO, defaults, Twin, step, pack, deltaIK, segEval };
if (typeof module !== 'undefined') module.exports = G.EstTwin;
})(typeof window !== 'undefined' ? window : globalThis);
