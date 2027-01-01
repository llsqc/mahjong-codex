// Dedicated, explicitly selected practice page only. Observe presentation calls;
// preserve receiver, arguments, return values and exceptions. Never operate the game.
(() => {
  const names = ['NewRound','DealTile','DiscardTile','ChiPengGang','AnGangAddGang',
                 'Hule','NoTile','LiuJu','GameEndResult'];
  const roots = [window.view,window.mjcore,window.game,window.action,window];
  const handlers = names.map(n => roots.map(r=>r?.['Action'+n]).find(x=>typeof x?.play==='function'));
  if (!handlers.slice(0,8).every(Boolean)) return null;
  let player=-1, seq=0, fault=false, active=true, ended=false;
  const queue=[], undo=[];
  const observe=(name,a) => {
    if (!active || ended || fault) return;
    if (queue.length>=256) throw Error();
    const item={name,n:++seq,at:performance.now()};
    if(name==='NewRound') {
      const desk=window.view?.DesktopMgr?.Inst;
      const self=desk?.seat ?? (typeof desk?.local_to_seat==='function'?desk.local_to_seat(0):desk?.local_to_seat?.[0]);
      if (!Number.isInteger(self) || self<0 || self>3 || a.scores?.length!==4) throw Error();
      player=self;
      Object.assign(item,{self,chang:a.chang??0,ju:a.ju??0,ben:a.ben??0,liqibang:a.liqibang??0,
        scores:[...a.scores],tiles:[...a.tiles],doras:a.doras?.length?[...a.doras]:[a.dora]});
    } else if (name==='GameEndResult') { item.name='GameEnd'; ended=true; }
    else if(name==='Hule') item.hules=a.hules.map(h=>({seat:h.seat??0,zimo:!!h.zimo}));
    else if(name!=='NoTile' && name!=='LiuJu') {
      item.seat=a.seat??0;
      if(name==='DiscardTile') Object.assign(item,{tile:a.tile,moqie:!!a.moqie,is_liqi:!!a.is_liqi,is_wliqi:!!a.is_wliqi});
      if(name==='DealTile' && item.seat===player) item.tile=a.tile;
      if(name==='ChiPengGang') Object.assign(item,{type:a.type??0,tiles:[...a.tiles],froms:[...a.froms]});
      if(name==='AnGangAddGang') Object.assign(item,{type:a.type,tiles:a.tiles});
      if(a.doras?.length) item.doras=[...a.doras];
    }
    queue.push(item);
  };
  const stop=()=>{active=false;for(const restore of undo)restore();queue.length=0;};
  try {
    handlers.forEach((h,i)=>{
      if(!h)return;
      const original=h.play;
      function visible(...args) {
        try { observe(names[i],args[0]); } catch { fault=true; }
        return Reflect.apply(original,this,args);
      }
      h.play=visible;
      if(h.play!==visible)throw Error();
      undo.push(()=>{if(h.play===visible)h.play=original;});
    });
  } catch { stop();throw Error('presentation unavailable'); }
  return {stop,read(){
    if(fault || !active)throw Error('stopped');
    return {now:performance.now(),items:queue.splice(0)};
  }};
})()
