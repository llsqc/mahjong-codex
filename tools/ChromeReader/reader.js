// Executed once per sample in the selected document. No page writes, hooks or game calls.
function sample(cursor) {
  if (!location.href.startsWith("https://game.maj-soul.com/1/")) return {error:true};
  const desk=window.view?.DesktopMgr?.Inst;
  // Only accept a decoded, ordered presentation history. No network or account access.
  const log=[desk?.actions,desk?.actionList,desk?.gameRecord?.actions,desk?.game_record?.actions]
    .find(Array.isArray);
  if (!log) return {waiting:true};
  const end=log.length;
  if (end>20000 || end<cursor) return {error:true};
  if (cursor===null) return end ? {error:true} : {end,items:[]};
  if (end-cursor>64) return {error:true};
  const items=[];
  const tiles=(xs,n)=>Array.isArray(xs) && xs.length<=n ? xs.map(x=>{
    if(typeof x!=="string" || !/^[0-9][mpsz]$/.test(x)) throw Error();
    return x;
  }) : [];
  for(let i=cursor;i<end;i++){
    const entry=log[i];
    const a=entry.data ?? entry;
    const name=String(entry.name ?? entry.action ?? "").replace(/^Action/,"");
    const item={name,n:i+1};
    if(i===0 && name!=="NewRound") return {error:true};
    if(name==="NewRound"){
      const self=desk.seat ?? desk.local_to_seat?.[0];
      if(!Number.isInteger(self)||self<0||self>3||a.scores?.length!==4) return {error:true};
      Object.assign(item,{self,chang:a.chang??0,ju:a.ju??0,ben:a.ben??0,liqibang:a.liqibang??0,
        scores:a.scores.map(Number),tiles:tiles(a.tiles,14)});
    } else if(name==="GameEndResult" || name==="GameEnd") item.name="GameEnd";
    else if(name==="Hule") item.hules=a.hules.slice(0,3).map(h=>({seat:h.seat??0,zimo:!!h.zimo}));
    else if(name!=="NoTile" && name!=="LiuJu"){
      item.seat=a.seat??0;
      if(name==="DiscardTile") Object.assign(item,{tile:a.tile,moqie:!!a.moqie,is_liqi:!!a.is_liqi,is_wliqi:!!a.is_wliqi});
      else if(name==="DealTile"){
        const self=desk.seat ?? desk.local_to_seat?.[0];
        if(!Number.isInteger(self)) return {error:true};
        if(item.seat===self)item.tile=a.tile;
      } else if(name==="ChiPengGang") Object.assign(item,{type:a.type??0,tiles:tiles(a.tiles,4),froms:a.froms.slice(0,4).map(Number)});
      else if(name==="AnGangAddGang") Object.assign(item,{type:a.type,tiles:a.tiles});
      else return {error:true};
    }
    if(a.doras?.length) item.doras=tiles(a.doras,5);
    else if(a.dora) item.doras=tiles([a.dora],1);
    if (Object.values(item).some(x=>x!==undefined && typeof x==="object" && !Array.isArray(x)))
      return {error:true};
    items.push(item);
  }
  return {end,items};
}

let current;
chrome.action.onClicked.addListener(tab=>{
  if(current){ if(current.tabId===tab.id) current.close(); return; }
  if(!tab.url?.startsWith("https://game.maj-soul.com/1/")) return;
  const ws=current=new WebSocket("ws://127.0.0.1:42871/mahjong/");
  ws.tabId=tab.id;
  let doc, cursor=null, timer, bad=false, waiting=false, lastBadge;
  function badge(text){ if(lastBadge===text)return; lastBadge=text; chrome.action.setBadgeText({tabId:tab.id,text}).catch(()=>{}); }
  function fail(){
    bad=true;
    if(ws.readyState===1) ws.send('{"error":true}');
    ws.close();
  }
  async function read(){
    if(ws.readyState!==1)return;
    const at=Date.now();
    try {
      const target=doc ? {tabId:tab.id,documentIds:[doc]} : {tabId:tab.id,frameIds:[0]};
      const [frame]=await chrome.scripting.executeScript({target,world:"MAIN",func:sample,args:[waiting ? 0 : cursor]});
      if(ws.readyState!==1)return;
      if(!frame?.documentId || (doc && doc!==frame.documentId))return fail();
      doc=frame.documentId;
      const value=frame.result;
      if(!value || value.error || (value.waiting && cursor!==null) || ws.bufferedAmount>32768)return fail();
      if(value.waiting) {
        waiting=true;
        badge("等");
        ws.send(JSON.stringify({at,waiting:true,items:[]}));
      } else {
        waiting=false;
        cursor=value.end;
        badge("读");
        ws.send(JSON.stringify({at,items:value.items}));
      }
      timer=setTimeout(read,value.waiting?400:100);
    } catch { fail(); }
  }
  ws.onopen=read;
  ws.onerror=()=>{bad=true;};
  ws.onclose=()=>{clearTimeout(timer); if(current===ws){current=null;badge(bad?"!":"");}};
});
