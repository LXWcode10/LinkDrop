const fs=require('fs'),vm=require('vm'),assert=require('assert/strict');
const script=fs.readFileSync('src/app.js','utf8');
const persistent=new Map();
const store=m=>({getItem:k=>m.get(k),setItem:(k,v)=>m.set(k,v),removeItem:k=>m.delete(k)});
const requests=[];
let valid='',calls=0,firstHistory;
async function open(hash){
 const nodes={},events={};
 function get(id){return nodes[id]??={append(){},replaceChildren(){},setAttribute(){},addEventListener(){},classList:{toggle(){},add(){},remove(){}},value:''};}
 const context={URL,URLSearchParams,AbortController,crypto:require('crypto').webcrypto,document:{hidden:false,getElementById:get,createElement:()=>get('tmp'),createTextNode:s=>s,querySelectorAll:()=>[],addEventListener:(n,f)=>events[n]=f},location:{hash,pathname:'/'},history:{replaceState(){}},localStorage:store(persistent),sessionStorage:store(new Map()),setTimeout,clearTimeout,setInterval:f=>events.tick=f,addEventListener:(n,f)=>events[n]=f,navigator:{userAgent:'Android'},fetch:async(path,o)=>{
  requests.push(path);let data=[],ok=true;
  if(path==='/api/pair'){const b=JSON.parse(o.body);if(firstHistory)assert.equal(b.historyKey,firstHistory);firstHistory=b.historyKey;valid='mobile'+(++calls);data={token:valid};}
  else if(o.headers['X-LinkDrop-Key']!==valid){ok=false;data={error:'expired'};}
  else if(path==='/api/status')data={role:'phone',paired:true,connected:true};
  return {ok,status:ok?200:401,json:async()=>data};
 }};
 context.window=context;vm.runInNewContext(script,context);await new Promise(setImmediate);
 assert.equal(nodes.dashboard.hidden,false);return {context,events};
}
(async()=>{
 await open('#pair=one');assert.equal(calls,1);
 const {context,events}=await open('');assert.equal(calls,1);
 await open('#pair=one');assert.equal(calls,1);
 const before=requests.length;context.document.hidden=true;events.tick();assert.equal(requests.length,before);
 context.document.hidden=false;events.visibilitychange();await new Promise(setImmediate);assert.equal(requests.length,before+2);
 valid='revoked';await open('#pair=two');assert.equal(calls,2);
 console.log('PASS: new tab, rescan, background pause, foreground refresh, revoked credential fallback, stable history key');
})().catch(e=>{console.error(e);process.exitCode=1;});

