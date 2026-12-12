// Enlace con WinCC Unified (WebCC). Sin WebCC arranca en DEMO con el emulador interno (twin.js).
(function () {
  'use strict';
  const sc = EstScene.create(document.getElementById('c'));
  const btns = Array.from(document.querySelectorAll('#bar button'));
  function vista(n) { sc.setView(n); btns.forEach(b => b.classList.toggle('on', +b.dataset.v === n)); }
  btns.forEach(b => b.addEventListener('click', () => vista(+b.dataset.v)));
  vista(1);

  let demoTimer = null;
  function demo() {
    if (demoTimer) return;
    document.getElementById('demo').style.display = 'block';
    const s = EstTwin.Twin(1234); s.Cmd.Start = true;
    let last = performance.now(), acc = 0;
    demoTimer = setInterval(() => {
      const now = performance.now(); let dt = (now - last) / 1000; last = now; if (dt > 0.25) dt = 0.25;
      for (let t = 0; t < dt; t += 0.004) EstTwin.step(s, 0.004);
      acc += dt; if (acc >= 0.1) { acc = 0; sc.push(EstTwin.pack(s)); }
    }, 20);
  }
  function live() {
    if (demoTimer) { clearInterval(demoTimer); demoTimer = null; document.getElementById('demo').style.display = 'none'; }
  }

  if (typeof WebCC === 'undefined') { demo(); return; }
  WebCC.start(function (ok) {
    if (!ok) { demo(); return; }
    const p = WebCC.Properties;
    if (p.TwinState) { live(); sc.push(p.TwinState); } else demo();
    vista(+p.CameraView || 0);
    WebCC.onPropertyChanged.subscribe(function (d) {
      if (d.key === 'TwinState' && d.value) { live(); sc.push(d.value); }
      if (d.key === 'CameraView') vista(+d.value || 0);
    });
  }, { methods: {}, events: [], properties: { TwinState: '', CameraView: 1 } }, [], 10000);
})();
