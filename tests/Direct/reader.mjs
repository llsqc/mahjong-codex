import fs from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
const folder=process.argv[2]??'tools/ChromeReader';
const code=fs.readFileSync(folder+'/reader.js','utf8');
const config=JSON.parse(fs.readFileSync(folder+'/manifest.json'));
assert.deepEqual(config.permissions,['activeTab','scripting']);
assert(!config.host_permissions&&!config.content_scripts);
const id=createHash('sha256').update(Buffer.from(config.key,'base64')).digest('hex').slice(0,32)
  .replace(/./g,x=>String.fromCharCode(97+parseInt(x,16)));
assert.equal(id,'clamifignpfhikndlbjnjgjajobgagfc');
let click,connection,timer,doc='one',count=0;
class Local {
  constructor(){connection=this;this.readyState=1;}
  send(data){this.data=JSON.parse(data);}
  close(){this.readyState=3;this.onclose();}
}
const url='https://game.maj-soul.com/1/';
const actions=[];
const play=()=>42;
const window=Object.freeze({view:Object.freeze({DesktopMgr:{Inst:Object.freeze({seat:0,actions})},ActionNewRound:Object.freeze({play})})});
const chrome={action:{onClicked:{addListener(fn){click=fn;}},async setBadgeText(){}},
  scripting:{async executeScript({target,func,args,world}){
    count++;
    assert.equal(target.tabId,3);
    assert.equal(world,'MAIN');
    if(target.documentIds && target.documentIds[0]!==doc) throw Error('navigation');
    return [{documentId:doc,result:func(...args)}];
  }}};
vm.runInNewContext(code,{chrome,WebSocket:Local,window,location:{href:url},setTimeout(fn){timer=fn;},clearTimeout(){timer=null;}});
click({id:1,url:'https://example.org/'});
assert(!connection && !count);
click({id:3,url});
await connection.onopen();
assert.equal(connection.data.items.length,0);
actions.push(Object.freeze({name:'ActionNewRound',data:{scores:[25000,25000,25000,25000],tiles:['1z'],doras:['2p'],private:'omit'}}));
actions.push({name:'ActionDealTile',seat:1,tile:'7p'});
const before=JSON.stringify(actions);
await timer();
assert.equal(connection.data.items[0].name,'NewRound');
assert(!('private' in connection.data.items[0]));
assert(!('tile' in connection.data.items[1]));
assert.equal(JSON.stringify(actions),before);
await timer();
assert.equal(connection.data.items.length,0);
doc='two';
await timer();
assert.equal(connection.readyState,3);
assert(!timer);
assert.equal(window.view.ActionNewRound.play,play);
assert.equal(play(),42);
console.log('PASS selected document, no duplicate, hidden draw omitted, navigation disconnected, unchanged page');

const desk={index_change:0,index_ju:0,left_tile_count:69,dora:[{type:0,index:4}]};
const live={view:{DesktopMgr:{Inst:desk}}};
vm.runInNewContext(code,{chrome,WebSocket:Local,window:live,location:{href:url},setTimeout(fn){timer=fn;},clearTimeout(){timer=null;}});
function start(self){
  desk.players=Array.from({length:4},(_,i)=>({
    seat:(self+i)%4,score:25000,container_ming:{mings:[]},container_qipai:{pais:[]},
    get hand(){if(i)throw Error("opponent hand");return this.tiles;}
  }));
  const me=desk.players[0];
  me.tiles=['1z','2z','3z','4z','5z','6z','7z','1s','2s','3s','4m',
    {val:{type:1,index:5,dora:true}},{val:{type:0,index:9}}];
  click({id:3,url});
  return me;
}
async function settle(){await timer();await timer();return connection.data.items;}
let me=start(1);
const seats=desk.players;
desk.players=[];
desk.actions=[];
await connection.onopen();
assert.equal(connection.data.waiting,true);
desk.players=seats;
await timer();
await timer();
const open=connection.data.items;
assert.equal(open.length,1);
assert.equal(open[0].tiles.join(' '),'1z 2z 3z 4z 5z 6z 7z 1s 2s 3s 4m 0m 9p');
assert.equal(open[0].self,1);
assert.equal(open[0].doras[0],'4p');
const dealer=desk.players[3].container_qipai;
dealer.last_pai={val:{type:1,index:2}};
assert.equal((await settle())[0].tile,'2m');
dealer.pais.push(dealer.last_pai);
dealer.last_pai=null;
me.tiles.unshift('6s');
assert.deepEqual((await settle())[0],{name:'DealTile',seat:1,tile:'6s',n:3});
me.tiles.splice(1,1);
me.container_qipai.last_pai={val:'1z'};
assert.deepEqual((await settle())[0],{name:'DiscardTile',seat:1,tile:'1z',moqie:false,is_liqi:false,n:4});
assert.equal((await settle()).length,0);
desk.players[2].container_qipai.last_pai={val:'4p'};
for(let i=0;i<8&&timer;i++)await timer();
assert.equal(connection.readyState,3);
me=start(0);
me.last_tile={val:{type:2,index:5,dora:true}};
me.tiles.unshift(me.last_tile);
await connection.onopen();
await timer();
assert.equal((connection.data.items)[0].tiles[13],'0s');
me.tiles.shift();
me.container_qipai.last_pai=me.last_tile;
assert.equal((await settle())[0].moqie,true);
connection.close();
me=start(2);
me.container_qipai.pais.push('2s');
await connection.onopen();
for(let i=0;i<8&&timer;i++)await timer();
assert.equal(connection.readyState,3);
assert.equal(connection.data.error,true);
console.log('PASS live layout, east dealer and nondealer, tile mapping, hand delta, rivers, missed turn and late join');
