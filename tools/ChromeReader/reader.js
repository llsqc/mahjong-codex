// Executed once per sample in the selected document. No page writes, hooks or game calls.
function sample(cursor,history) {
  if (!location.href.startsWith("https://game.maj-soul.com/1/")) return {error:true};
  const desk=window.view?.DesktopMgr?.Inst;
  // Live tables expose displayed tiles, not necessarily a replay timeline.
  const players=desk?.players;
  if(Array.isArray(players) && players.length===4 && players[0]?.hand?.length && !history){
    function tile(x){
      const v=x?.val ?? x;
      if(typeof v==="string" && /^(?:[0-9][mps]|[1-7]z)$/.test(v)) return v;
      const t=v?.type, k=v?.index;
      if(!Number.isInteger(t)||t<0||t>3||!Number.isInteger(k)||k<1||k>(t===3?7:9)) throw Error();
      return (k===5 && t!==3 && v.dora ? 0 : k)+"pmsz"[t];
    }
    const me=players[0];
    if(me.hand.length<13 || !desk.dora?.length) return {waiting:true};
    const scores=[], rivers=[], reach=[];
    for(const p of players){
      const seat=p.seat, river=p.container_qipai;
      if(!Number.isInteger(seat)||seat<0||seat>3||rivers[seat]||!Number.isInteger(p.score)||
         !Array.isArray(river?.pais)||!Array.isArray(p.container_ming?.mings)) return {incomplete:true};
      if(river.pais.length>30||p.container_ming.mings.length) return {error:true};
      scores[seat]=p.score;
      rivers[seat]=river.pais.map(tile);
      if(river.last_pai && river.pais.at(-1)!==river.last_pai) rivers[seat].push(tile(river.last_pai));
      reach[seat]=!!(river.last_is_liqi || p.liqibang?._activeInHierarchy);
    }
    if(desk.gameEndResult || desk.index_change!==0 || desk.index_ju!==0 ||
       desk.dora.length!==1 || me.hand.length>14) return {error:true};
    const drawn=me.last_tile ?? desk.mainrole?.last_tile;
    if(!rivers.some(r=>r.length) && desk.left_tile_count!=null && desk.left_tile_count!==69) return {waiting:true};
    return {table:{self:me.seat,scores,rivers,reach,dora:tile(desk.dora[0]),
      hand:me.hand.map(tile),draw:me.hand.length===14 && drawn ? tile(drawn) : null}};
  }
  // Only accept a decoded, ordered presentation history. No network or account access.
  const log=[desk?.actions,desk?.actionList,desk?.gameRecord?.actions,desk?.game_record?.actions]
    .find(Array.isArray);
  if (!log || (!history && !log.length && Array.isArray(players))) return {waiting:true};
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

// Only project unambiguous opening and uninterrupted draw/discard turns.
// Keep state in the extension, never in the page.
function project(prev,t){
  const items=[];
  let n=prev?.n??0;
  const emit=(name,data)=>items.push({name,n:++n,...data});
  const check=ok=>{if(!ok)throw Error("inconsistent table");};
  function minus(hand,removed){
    const rest=hand.slice();
    for(const x of removed){
      const index=rest.indexOf(x);
      check(index>=0);
      rest.splice(index,1);
    }
    return rest;
  }
  let actor=prev?.actor??0, hand=prev?.hand??t.hand, draw=prev?.draw??null;
  if(!prev){
    check(t.rivers.every(r=>!r.length) && t.scores.every(x=>x===25000) && !t.reach.some(Boolean));
    if(t.self===0){
      if(hand.length!==14 || !t.draw)return null;
      draw=t.draw;
      hand=[...minus(hand,[draw]),draw];
    } else check(hand.length===13);
    emit("NewRound",{self:t.self,chang:0,ju:0,ben:0,liqibang:0,scores:t.scores,doras:[t.dora],tiles:hand});
  } else {
    check(t.self===prev.self && t.dora===prev.dora);
    let added=0;
    for(let i=0;i<4;i++){
      const old=prev.rivers[i], now=t.rivers[i];
      check(old.every((x,j)=>now[j]===x));
      added+=now.length-old.length;
    }
    check(added<=1);
    if(added){
      const river=t.rivers[actor], tile=river.at(-1);
      check(river.length===prev.rivers[actor].length+1);
      const discard={seat:actor,tile,is_liqi:t.reach[actor]&&!prev.reach[actor]};
      if(actor===t.self){
        check(hand.length===14 && draw);
        hand=minus(hand,[tile]);
        discard.moqie=tile===draw;
        draw=null;
      } else if(n>1)emit("DealTile",{seat:actor});
      emit("DiscardTile",discard);
      actor=(actor+1)%4;
    }
    if(t.hand.length===14 && hand.length===13){
      check(actor===t.self);
      [draw]=minus(t.hand,hand);
      check(draw && (!t.draw || t.draw===draw));
      emit("DealTile",{seat:actor,tile:draw});
      hand=t.hand;
    }
    check(!minus(t.hand,hand).length);
  }
  return {items,state:{...t,n,hand,actor,draw}};
}

let current;
chrome.action.onClicked.addListener(tab=>{
  if(current){ if(current.tabId===tab.id) current.close(); return; }
  if(!tab.url?.startsWith("https://game.maj-soul.com/1/")) return;
  const ws=current=new WebSocket("ws://127.0.0.1:42871/mahjong/");
  ws.tabId=tab.id;
  let table, candidate, attempts=0;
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
      const [frame]=await chrome.scripting.executeScript({target,world:"MAIN",func:sample,args:[waiting ? 0 : cursor,cursor>0 && !table]});
      if(ws.readyState!==1)return;
      if(!frame?.documentId || (doc && doc!==frame.documentId))return fail();
      doc=frame.documentId;
      const value=frame.result;
      if(!value || value.error || (value.waiting && cursor>0) || ws.bufferedAmount>32768)return fail();
      if(value.incomplete){
        if(++attempts>10)return fail();
        timer=setTimeout(read,100);
        return;
      }
      if(table && !value.table)return fail();
      if(value.table){
        const key=JSON.stringify(value.table);
        if(key!==candidate){
          candidate=key;
          timer=setTimeout(read,50);
          return;
        }
        let result;
        try { result=project(table,value.table); }
        catch {
          if(++attempts>5)return fail();
          timer=setTimeout(read,75);
          return;
        }
        if(!result){
          if(++attempts>12)return fail();
          timer=setTimeout(read,75);
          return;
        }
        attempts=0;
        table=result.state;
        value.end=table.n;
        value.items=result.items;
      }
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
      timer=setTimeout(read,value.waiting?200:75);
    } catch { fail(); }
  }
  ws.onopen=read;
  ws.onerror=()=>{bad=true;};
  ws.onclose=()=>{clearTimeout(timer); if(current===ws){current=null;badge(bad?"!":"");}};
});
