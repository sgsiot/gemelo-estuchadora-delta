const T=require('./twin.js');
function runScl(sec, cfg, ev){
  delete require.cache[require.resolve('./scl.js')];
  const S=require('./scl.js'); const G=S.G; Object.assign(G.DB_Par,cfg||{}); S.setDt(0.004);
  G.DB_Hmi.Marcha=true; let maxStep=0, prev=null, ax=[1e9,-1e9];
  for(let k=0;k<sec/0.004;k++){ if(ev) ev(G.DB_Hmi,k*0.004); S.F.Main();
    const t=G.DB_Est.Tcp; if(prev) maxStep=Math.max(maxStep,Math.hypot(t[0]-prev[0],t[1]-prev[1],t[2]-prev[2])); prev=[...t];
    for(const a of G.DB_Est.Eje){ax[0]=Math.min(ax[0],a);ax[1]=Math.max(ax[1],a);} }
  const K=G.DB_Est.Kpi; return {pick:K.Cogidos,lost:K.Perdidos,vac:K.FalloVacio,empty:K.CogidaVacia,cases:K.CajasHechas,ppm:K.Ppm,dup:K.Duplicados,out:K.FueraVentana,st:G.DB_Est.MState,al:G.DB_Est.Alarma.map((a,i)=>a?i:0).filter(x=>x).join(),step:maxStep.toFixed(1),ax:ax.map(a=>a.toFixed(1)).join('..'),pack:G.DB_Hmi.TwinState.length, sample:G.DB_Hmi.TwinState.slice(0,90)};
}
function runEmu(sec,cfg,ev){
  const s=T.Twin(12345); Object.assign(s.P,{CamFovX:480,CaseIndexSpeed:1000},cfg?mapCfg(cfg):{}); s.Magazine=s.P.CaseMagazine; s.Cmd.Start=true;
  for(let k=0;k<sec/0.004;k++){ if(ev){const h={}; ev(h,k*0.004); if(h.Seta!==undefined)s.Cmd.EStop=h.Seta; if(h.Rearme)s.Cmd.Reset=true; if(h.Marcha)s.Cmd.Start=true;} T.step(s,0.004);}
  const K=s.K; return {pick:K.Picked,lost:K.Lost,vac:K.VacFail,empty:K.Empty,cases:K.CasesDone,ppm:K.Ppm,dup:K.Dup,out:K.Missed,st:s.MState,al:s.Alarm.map((a,i)=>a?i:0).filter(x=>x).join()};
}
function mapCfg(c){const m={VelCinta:'BeltSpeed',PctNoDetecta:'MissRatePct',PctFalloVacio:'VacFailPct',LatenciaMs:'CamLatencyMs',CajasAlmacen:'CaseMagazine'};const o={};for(const k in c)o[m[k]]=c[k];return o;}
const sc=[['base',180,null],['vel 260',180,{VelCinta:260}],['fallos 5%/3%',180,{PctNoDetecta:5,PctFalloVacio:3}],['latencia 300',180,{LatenciaMs:300}],['almacen 3',120,{CajasAlmacen:3}],
 ['seta 30s',60,null,(h,t)=>{if(Math.abs(t-30)<0.002)h.Seta=true;if(Math.abs(t-35)<0.002)h.Seta=false;if(Math.abs(t-36)<0.002)h.Rearme=true;if(Math.abs(t-37)<0.002)h.Marcha=true;}],
 ['vacio 100%',30,{PctFalloVacio:100}]];
for(const [n,sec,cfg,ev] of sc){ console.log(n.padEnd(14),'SCL',JSON.stringify(runScl(sec,cfg,ev))); console.log(''.padEnd(14),'EMU',JSON.stringify(runEmu(sec,cfg,ev))); }
