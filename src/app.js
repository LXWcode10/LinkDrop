"use strict";
const $=id=>document.getElementById(id);
let key="",role="",connected=false,items=[],filter="all",signature="",ipUrls=[],lastQr="",busy=false,toastTimer,initialPair="";
const fragment=new URLSearchParams(location.hash.slice(1));
// 手机凭证跨标签持久化。浏览器禁用存储时退回当前标签或内存。
function readStore(storage,name){try{return window[storage].getItem(name)||"";}catch{return "";}}
function writeStore(storage,name,value){
 try{if(value)window[storage].setItem(name,value);else window[storage].removeItem(name);return true;}catch{return false;}
}
function remember(token){
 key=token;
 if(!writeStore("localStorage","ldPhone",token))writeStore("sessionStorage","ldKey",token);
}
function forget(){
 if(readStore("localStorage","ldPhone")===key)writeStore("localStorage","ldPhone","");
 if(readStore("sessionStorage","ldKey")===key)writeStore("sessionStorage","ldKey","");
 key="";connected=false;items=[];signature="";$("items").replaceChildren();
 if($("preview").open)$("preview").close();
}
function historyKey(){
 let id=readStore("localStorage","ldHistory")||readStore("sessionStorage","ldHistory");
 if(!id){
  id=Array.from(crypto.getRandomValues(new Uint8Array(32)),v=>v.toString(16).padStart(2,"0")).join("");
  if(!writeStore("localStorage","ldHistory",id))writeStore("sessionStorage","ldHistory",id);
 }
 return id;
}
if(fragment.has("desktop")){key=fragment.get("desktop");writeStore("sessionStorage","ldKey",key);}
else{
 initialPair=fragment.get("pair")||"";
 key=readStore("localStorage","ldPhone")||readStore("sessionStorage","ldKey");
}
if(location.hash)history.replaceState(null,"",location.pathname);
function toast(text){$("toast").textContent=text;$("toast").classList.add("show");clearTimeout(toastTimer);toastTimer=setTimeout(()=>$("toast").classList.remove("show"),3500);}
function show(id,yes){$(id).hidden=!yes;}
function statusPill(label,online){$("status").innerHTML="";const i=document.createElement("i");$("status").append(i,document.createTextNode(label));$("status").classList.toggle("online",online);}
function welcome(title,msg,retry=false){show("dashboard",false);show("welcome",true);$("welcomeTitle").textContent=title;$("welcomeText").textContent=msg;show("retry",retry);}
async function api(path,data){const options={headers:{"X-LinkDrop-Key":key},cache:"no-store"};if(data!==undefined){options.method="POST";options.headers["Content-Type"]="application/json";options.body=JSON.stringify(data);}const controller=new AbortController();
const timer=setTimeout(()=>controller.abort(),10000);
let r,value;
try{r=await fetch(path,{...options,signal:controller.signal});value=await r.json();}
finally{clearTimeout(timer);}if(!r.ok){const e=Error(value.error||"操作失败");e.code=r.status;throw e;}return value;}
async function pair(){welcome("申请连接","正在向电脑发出连接请求…");try{const result=await api("/api/pair",{pair:initialPair,historyKey:historyKey(),device:/iPhone/i.test(navigator.userAgent)?"iPhone":/iPad/i.test(navigator.userAgent)?"iPad":/Android/i.test(navigator.userAgent)?"Android 手机":"手机 / 浏览器"});remember(result.token);initialPair="";await refresh();}catch(e){welcome("连接失败",e.message,true);statusPill("未连接",false);}}
async function refresh(){if(!key||busy)return;busy=true;const current=key;try{const s=await api("/api/status");if(key!==current)return;
 role=s.role;connected=s.connected;initialPair="";
 const away=role==="pc"&&s.paired&&!connected;
 if(role==="pending"){welcome("等待电脑确认","请在电脑端点击「允许」。请求将在两分钟后过期。");statusPill("等待确认",false);return;}
 show("welcome",false);show("dashboard",true);statusPill(connected?"设备已连接":away?"手机暂离":"等待连接",connected);$("roleLabel").textContent=role==="pc"?"电脑端":"手机端";$("selfLabel").textContent=role==="pc"?"Windows 电脑":"我的手机";$("peerLabel").textContent=s.paired?(role==="pc"?s.device:"Windows 电脑"):"等待设备";$("peerDetail").textContent=connected?"已配对 · 可双向传输":away?"返回原网页自动恢复，或扫码重新配对":"同一局域网";show("disconnect",s.paired);show("pairArea",role==="pc"&&!connected);show("approval",role==="pc"&&s.pending);show("saveInfo",role==="pc");$("saveFolder").textContent=s.folder;
 if(s.pending)$("approvalText").textContent=s.requestDevice+(s.paired?" 请求替换已配对的手机":" 请求连接");
 $("choose").disabled=!connected;$("sendText").disabled=!connected;$("drop").setAttribute("aria-disabled",String(!connected));
 if(role==="pc"&&!connected){if(JSON.stringify(ipUrls)!==JSON.stringify(s.urls)){const old=$("addressSelect").value;ipUrls=s.urls;$("addressSelect").replaceChildren();for(const u of ipUrls){const o=document.createElement("option");o.value=u;o.textContent=new URL(u).host;$("addressSelect").append(o);}if(ipUrls.includes(old))$("addressSelect").value=old;updateQr();}}
 const next=await api("/api/items");if(key!==current)return;const sig=JSON.stringify(next);if(sig!==signature){signature=sig;items=next;render();}
 }catch(e){if(key!==current)return;connected=false;statusPill("连接中断",false);$("choose").disabled=true;$("sendText").disabled=true;if(e.code===401){forget();if(initialPair){busy=false;return pair();}welcome("连接已失效","请在电脑重新打开 LinkDrop 或使用手机重新扫码。");}else{toast("连接暂时中断，正在重试");}}finally{busy=false;}}
function selectedUrl(){return $("addressSelect").value;}
function updateQr(){const u=selectedUrl();if(!u||u===lastQr)return;lastQr=u;const ip=new URL(u).hostname;$("qr").src="/api/qr?key="+encodeURIComponent(key)+"&ip="+encodeURIComponent(ip)+"&v="+Date.now();}
$("addressSelect").addEventListener("change",updateQr);
async function copy(t){try{if(navigator.clipboard&&window.isSecureContext){await navigator.clipboard.writeText(t);toast("已复制");return;}const a=document.createElement("textarea");a.value=t;document.body.append(a);a.select();const ok=document.execCommand("copy");a.remove();if(ok){toast("已复制");return;}}catch{}window.prompt("请手动复制以下内容",t);}
$("copyLink").onclick=()=>copy(selectedUrl());
$("approve").onclick=()=>approve(true);$("reject").onclick=()=>approve(false);
async function approve(value){try{await api("/api/approve",{accept:value?"yes":"no"});toast(value?"设备已连接":"已拒绝连接");await refresh();}catch(e){toast(e.message);}}
$("disconnect").onclick=async()=>{if(!confirm("断开当前设备连接？"))return;try{await api("/api/disconnect",{});if(role==="phone"){forget();statusPill("未连接",false);welcome("已断开连接","请扫描电脑上的新二维码。");}else await refresh();}catch(e){toast(e.message);}};
$("retry").onclick=pair;
$("text").addEventListener("input",()=>{$("count").textContent=$("text").value.length+" 字符";});
$("paste").onclick=async()=>{try{$("text").value=await navigator.clipboard.readText();$("text").dispatchEvent(new Event("input"));}catch{toast("请在输入框长按粘贴，或按 Ctrl+V");$("text").focus();}};
$("sendText").onclick=async()=>{const t=$("text").value;if(!t.trim()){toast("请输入文字");return;}$("sendText").disabled=true;try{await api("/api/text",{text:t});$("text").value="";$("text").dispatchEvent(new Event("input"));toast("文字已保存到电脑");await refresh();}catch(e){toast(e.message);}finally{$("sendText").disabled=!connected;}};
const picker=$("files"),drop=$("drop");function pick(){if(connected)picker.click();else toast("请先配对手机");}
$("choose").onclick=e=>{e.stopPropagation();pick();};drop.onclick=pick;drop.onkeydown=e=>{if(e.key==="Enter"||e.key===" "){e.preventDefault();pick();}};
drop.ondragover=e=>{e.preventDefault();drop.classList.add("over");};drop.ondragleave=()=>drop.classList.remove("over");drop.ondrop=e=>{e.preventDefault();drop.classList.remove("over");enqueue(e.dataTransfer.files);};picker.onchange=()=>{enqueue(picker.files);picker.value="";};
let chain=Promise.resolve();function enqueue(files){if(!connected){toast("请先连接手机");return;}for(const file of files){const row=document.createElement("div");row.className="queued";const name=document.createElement("strong");name.textContent=file.name;const progress=document.createElement("div");progress.className="progress";const bar=document.createElement("div");progress.append(bar);const note=document.createElement("small");note.textContent="等待 · "+size(file.size);row.append(name,progress,note);$("queue").prepend(row);chain=chain.then(()=>upload(file,bar,note)).catch(()=>{});}}
function upload(file,bar,note){return new Promise(resolve=>{if(file.size>2147483648){note.textContent="失败：超过 2 GB";resolve();return;}if(!connected){note.textContent="失败：设备已断开";resolve();return;}const xhr=new XMLHttpRequest();xhr.open("POST","/api/upload");xhr.setRequestHeader("X-LinkDrop-Key",key);xhr.setRequestHeader("X-File-Name",encodeURIComponent(file.name));xhr.setRequestHeader("Content-Type","application/octet-stream");xhr.upload.onprogress=e=>{if(e.lengthComputable){const pct=Math.round(e.loaded/e.total*100);bar.style.width=pct+"%";note.textContent="正在传输 "+pct+"%";}};xhr.onload=()=>{if(xhr.status===201){bar.style.width="100%";note.textContent="已保存到电脑 · "+size(file.size);refresh();}else{try{note.textContent="失败："+JSON.parse(xhr.responseText).error;}catch{note.textContent="传输失败";}}resolve();};xhr.onerror=()=>{note.textContent="传输失败：连接中断";resolve();};xhr.onabort=xhr.onerror;xhr.send(file);});}
function size(n){return n<1024?n+" B":n<1048576?(n/1024).toFixed(1)+" KB":n<1073741824?(n/1048576).toFixed(1)+" MB":(n/1073741824).toFixed(2)+" GB";}
function fileUrl(item,preview=false){return "/api/file?key="+encodeURIComponent(key)+"&id="+encodeURIComponent(item.id)+(preview?"&preview=1":"");}
function button(label,fn){const b=document.createElement("button");b.className="secondary";b.textContent=label;b.onclick=fn;return b;}
function preview(item){$("previewImage").src=fileUrl(item,true);$("previewDownload").href=fileUrl(item);$("previewDownload").download=item.name;$("preview").showModal();}
$("closePreview").onclick=()=>$("preview").close();
function render(){const root=$("items");root.replaceChildren();const visible=items.filter(i=>filter==="all"||i.kind===filter);if(!visible.length){const el=document.createElement("div");el.className="empty";el.textContent="暂无传输记录";root.append(el);return;}for(const item of visible){const row=document.createElement("div");row.className="item";let icon;if(item.kind==="file"&&item.mime&&item.mime.startsWith("image/")){icon=document.createElement("img");icon.className="thumb";icon.loading="lazy";icon.src=fileUrl(item,true);icon.alt=item.name;icon.addEventListener("click",()=>preview(item));}else{icon=document.createElement("div");icon.className="item-icon";icon.textContent=item.kind==="text"?"T":"▤";}const body=document.createElement("div");body.className="item-body";const title=document.createElement("strong");title.textContent=item.name;body.append(title);if(item.kind==="text"){const p=document.createElement("p");p.textContent=item.text;body.append(p);}const meta=document.createElement("div");meta.className="meta";meta.textContent=(item.from==="pc"?"电脑 → 手机":"手机 → 电脑")+" · "+size(item.size)+" · "+new Date(item.time).toLocaleString();body.append(meta);const actions=document.createElement("div");actions.className="actions";if(item.kind==="text"){actions.append(button("复制",()=>copy(item.text)));}else{if(item.mime&&item.mime.startsWith("image/"))actions.append(button("预览",()=>preview(item)));const a=document.createElement("a");a.className="button";a.href=fileUrl(item);a.download=item.name;a.textContent="下载";actions.append(a);}row.append(icon,body,actions);root.append(row);}}
for(const b of document.querySelectorAll("[data-filter]"))b.onclick=()=>{filter=b.dataset.filter;for(const el of document.querySelectorAll("[data-filter]"))el.classList.toggle("active",el===b);render();};
if(key)refresh();else if(initialPair)pair();else{welcome("连接电脑","在电脑打开 LinkDrop，用手机扫描二维码。");statusPill("未连接",false);}
function resume(){if(!document.hidden)refresh();}
window.addEventListener("pageshow",resume);
window.addEventListener("online",resume);
document.addEventListener("visibilitychange",resume);
window.addEventListener("storage",e=>{
 if(e.key!=="ldPhone"||role==="pc")return;
 if(e.newValue){key=e.newValue;resume();}
 else if(key===e.oldValue){forget();statusPill("未连接",false);welcome("已断开连接","请重新扫码。");}
});
setInterval(()=>{if(role==="pc"||!document.hidden)refresh();},1500);
