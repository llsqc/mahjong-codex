// Optional offline interaction check. Run only against the reviewed local sample.
const assert = require('node:assert/strict');
const html = require('node:fs').readFileSync(__dirname+'/../../reports/TASK-110/settings.html','utf8');
let focused;
const nodes = Object.fromEntries([...html.matchAll(/\bid="(\w+)"/g)].map(([,id]) =>
  [id, {id, focus(){ focused=id; }, setAttribute(k,v){this[k]=v;}}]));
const events = {};
const document = {
  getElementById: id => nodes[id],
  querySelector: () => ({addEventListener(k,fn){events[k]=fn;}})
};
require('node:vm').runInNewContext(html.split('<script>')[1].split('</script>')[0], {document});
function submit() {
  focused = null;
  let prevented = false;
  events.submit({preventDefault(){prevented=true;}});
  assert.ok(prevented);
}
function edit(id,value) {
  nodes[id].value=value;
  events.input({target:nodes[id]});
}
assert.equal(nodes.timeout.value,'3500');
nodes.reset.onclick();
assert.equal(nodes.timeout.value,'5000');
assert.equal(nodes.mode.value,'deep');
assert.equal(nodes.style.value,'balanced');
submit();
assert.equal(focused,'source');
assert.equal(nodes.format['aria-invalid'],'true');
edit('source','SteamVision');
submit();
assert.equal(focused,'format');
edit('format','east_only');
edit('mode','fast');
edit('style','safe');
for (const path of [' ', 'C:demo', '//host/demo', 'bad?', 'demo/', '..', 'a'.repeat(32768)]) {
  edit('path',path);
  submit();
  assert.equal(focused,'path');
}
edit('path','D:/Demo/Akagi.exe');
for (const value of ['0','5001','1.2','1e3','','-1','NaN']) {
  edit('timeout',value);
  submit();
  assert.equal(focused,'timeout');
}
nodes.cancel.onclick();
assert.equal(nodes.timeout.value,'3500');
assert.equal(nodes.source.value,'AkagiLog');
assert.equal(nodes.timeoutError.textContent,'');
for (const value of ['1','5000']) {
  edit('timeout',value);
  edit('mode','smart');
  edit('style','high_value');
  edit('path','D:/Demo/Akagi.exe');
  submit();
  assert.equal(focused,null);
  assert.match(nodes.notice.textContent,/已模拟保存/);
  nodes.reset.onclick();
  events.keydown({key:'Escape',isComposing:true});
  assert.equal(nodes.source.value,'');
  events.keydown({key:'Escape'});
  assert.equal(nodes.timeout.value,value);
  assert.equal(nodes.style.value,'high_value');
  assert.equal(nodes.mode.value,'smart');
  assert.equal(nodes.path.value,'D:/Demo/Akagi.exe');
}
console.log('OK settings interactions');
