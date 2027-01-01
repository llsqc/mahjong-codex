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
