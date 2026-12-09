"use strict";
const $ = id => document.getElementById(id);
const fa = n => new Intl.NumberFormat("fa").format(n);
const escape = s => String(s ?? "").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
const id = () => globalThis.crypto?.randomUUID?.() ?? Date.now().toString(36)+Math.random().toString(36).slice(2);
const furniture = {board:["تخته",300,24,0],door:["ورودی کلاس",70,70,0],teacher:["میز معلم",100,50,0],single:["میز تک‌نفره",100,50,1],double:["میز دونفره",150,50,2]};
const make = (kind,x,y) => ({id:id(),kind,x,y,turn:0,good:Array(furniture[kind][3]).fill(false)});
const initialRoom = () => ({id:id(),name:"کلاس نمونه",items:[make("board",330,32),make("door",38,60),make("teacher",680,80),...Array.from({length:12},(_,i)=>make("double",165+i%4*165,185+Math.floor(i/4)*112))]});
const storage = "classroom-planner-web.v1";
let data;
try{data=JSON.parse(localStorage.getItem(storage));}catch{}
if(!data){const r=initialRoom(),g={id:id(),name:"فهرست دانش‌آموزان",kids:[],rules:[]};data={rooms:[r],groups:[g],plans:[],rid:r.id,gid:g.id,theme:"auto",assign:{}};}
const room = () => data.rooms.find(r=>r.id===data.rid);
const group = () => data.groups.find(g=>g.id===data.gid);
const map = $("map");
let tab="room", teacher=false, mono=false, mode="", first=null, selection=new Set(), before=[], after=[], drag=null, timer;
const HISTORY_LIMIT=1000;
function note(message){$("notice").textContent=message;clearTimeout(timer);timer=setTimeout(()=>$("notice").textContent="",4500);}
function save(){try{localStorage.setItem(storage,JSON.stringify(data));}catch{note("مرورگر اجازهٔ ذخیرهٔ محلی نداد.");}}
function checkpoint(){before.push(JSON.stringify(data));if(before.length>HISTORY_LIMIT)before.shift();after=[];saveHistory();}
function saveHistory(){try{localStorage.setItem(storage+".undo",JSON.stringify({before:before.slice(-HISTORY_LIMIT),after:after.slice(-HISTORY_LIMIT)}));}catch{}}
function restoreHistory(){try{const history=JSON.parse(localStorage.getItem(storage+".undo"));if(history){before=Array.isArray(history.before)?history.before.slice(-HISTORY_LIMIT):[];after=Array.isArray(history.after)?history.after.slice(-HISTORY_LIMIT):[];}}catch{before=[];after=[];}}
function travel(from,to){if(!from.length)return;to.push(JSON.stringify(data));data=JSON.parse(from.pop());resetSelection();save();saveHistory();render();}
function resetSelection(){selection.clear();mode="";first=null;}
const chosen=()=>room().items.filter(i=>selection.has(i.id));
const numeric=s=>Number(String(s).replace(/[۰-۹٠-٩]/g,c=>String(c.charCodeAt(0)%16)));
const span=i=>{const [,w,h]=furniture[i.kind];return i.turn%2?[h,w]:[w,h];};
const clamp=(v,m)=>Math.max(0,Math.min(v,m));
function keep(i){const [w,h]=span(i);i.x=clamp(i.x,960-w);i.y=clamp(i.y,640-h);}
function point(i,x,y){
  const [,w,h]=furniture[i.kind];
  const coords=[[x,y],[h-y,x],[w-x,h-y],[y,w-x]][i.turn];
  return [i.x+coords[0],i.y+coords[1]];
}
function slots(){return room().items.flatMap(i=>i.good.map((good,j)=>{
  const [,w,h,n]=furniture[i.kind], a=point(i,j*w/n,0),b=point(i,(j+1)*w/n,h);
  return {key:i.id+"_"+j,item:i.id,good,x:(a[0]+b[0])/2,y:(a[1]+b[1])/2,w:Math.abs(a[0]-b[0]),h:Math.abs(a[1]-b[1])};
}));}
function neighbors(list){
  const sets=list.map(()=>new Set());
  list.forEach((s,i)=>{
    const best=[[],[],[],[]], distances=[Infinity,Infinity,Infinity,Infinity];
    list.forEach((t,j)=>{
      if(i===j)return;
      if(s.item===t.item){sets[i].add(j);}
      const dx=t.x-s.x,dy=t.y-s.y;
      for(const [d,along,cross,extent,minimum] of [
        [dx<0?0:1,Math.abs(dx),Math.abs(dy),(s.h+t.h)/2,Math.min(s.h,t.h)/2],
        [dy<0?2:3,Math.abs(dy),Math.abs(dx),(s.w+t.w)/2,Math.min(s.w,t.w)/2]]){
        if(along<.01||extent-cross<minimum)continue;
        if(along<distances[d]-.01){best[d]=[];distances[d]=along;}
        if(Math.abs(along-distances[d])<.01)best[d].push(j);
      }
    });
    best.flat().forEach(j=>sets[i].add(j));
  });
  sets.forEach((s,i)=>s.forEach(j=>sets[j].add(i)));
  return sets;
}
function forbidden(){
  const pairs=new Map(group().kids.map(k=>[k.id,new Set()]));
  group().rules.forEach(rule=>rule.forEach(a=>rule.forEach(b=>{if(a!==b)pairs.get(a)?.add(b);})));
  return pairs;
}
function valid(assign){
  const list=slots(),near=neighbors(list),pairs=forbidden(),kids=new Map(group().kids.map(k=>[k.id,k]));
  return list.every((s,i)=>{const k=kids.get(assign[s.key]);return !k||((!k.good||s.good)&&[...near[i]].every(j=>!pairs.get(k.id).has(assign[list[j].key])));});
}
function generate(){
  const list=slots(),near=neighbors(list),pairs=forbidden(),kids=[...group().kids];
  if(!kids.length)return note("ابتدا فهرست دانش‌آموزان را وارد کنید.");
  if(kids.length>list.length)return note("تعداد صندلی‌ها کافی نیست.");
  if(kids.filter(k=>k.good).length>list.filter(s=>s.good).length)return note("صندلی‌های دارای دید مناسب کافی نیستند.");
  const shuffle=a=>{for(let i=a.length-1;i>0;i--){const j=Math.floor(Math.random()*(i+1));[a[i],a[j]]=[a[j],a[i]];}return a;};
  shuffle(kids).sort((a,b)=>Number(b.good)-Number(a.good)||pairs.get(b.id).size-pairs.get(a.id).size);
  const places=shuffle(list.map((_,i)=>i)),filled=[],deadline=performance.now()+850;
  const solve=depth=>{
    if(depth===kids.length)return true;
    if(performance.now()>deadline)return false;
    const k=kids[depth];
    for(const i of places){
      if(filled[i]||(k.good&&!list[i].good)||[...near[i]].some(j=>pairs.get(k.id).has(filled[j])))continue;
      filled[i]=k.id;if(solve(depth+1))return true;filled[i]=null;
    }
    return false;
  };
  if(!solve(0))return note("جانمایی پیدا نشد. دوباره تلاش کنید یا ملاحظات را بازبینی کنید.");
  checkpoint();data.assign=Object.fromEntries(list.flatMap((s,i)=>filled[i]?[[s.key,filled[i]]]:[]));mode="";commit();note("جانمایی آماده است.");
}
function commit(){save();saveHistory();render();}
function openDialog(title,html){
  $("dialogBody").innerHTML='<div class="dialog-head"><h2>'+escape(title)+'</h2><button data-act="close" aria-label="بستن">×</button></div>'+html;
  if(!$("dialog").open)$("dialog").showModal();
}
const close = () => $("dialog").close();
function confirmOverride(title, message, proceed){
  openDialog(title,'<p>'+escape(message)+'</p><div class="row confirm-actions">'+
    button("close","انصراف","cancel-override")+
    '<button type="button" class="continue-override" id="continueOverride">ادامه</button></div>');
  $("dialogBody").querySelector(".cancel-override").focus();
  $("continueOverride").onclick=()=>{close();proceed();};
}
function ask(title,label,value,submit){
  openDialog(title,'<form id="ask" class="group"><label>'+escape(label)+'<input name="name" required maxlength="100" value="'+escape(value)+'"></label><button class="primary">ثبت</button></form>');
  const form=$("ask");form.querySelector("input").focus();
  form.onsubmit=e=>{e.preventDefault();const name=form.elements.name.value.trim();if(name){close();submit(name);}};
}
const button=(act,label,cls="")=>'<button type="button" class="'+cls+'" data-act="'+act+'">'+label+'</button>';
const option=(item,current)=>'<option value="'+item.id+'" '+(item.id===current?"selected":"")+'>'+escape(item.name)+'</option>';
const groupBox=(title,body)=>'<section class="group"><h3>'+title+'</h3>'+body+'</section>';
function render(){
  document.querySelectorAll("[data-tab],[data-view]").forEach(b=>{const on=b.dataset.tab===tab||b.dataset.view===(teacher?"teacher":"student");b.classList.toggle("active",on);b.setAttribute("aria-pressed",on);});
  const g=group(),r=room(),seatCount=slots().length, good=slots().filter(s=>s.good).length;
  $("roomTitle").textContent=r.name;
  $("capacity").textContent=fa(seatCount)+" صندلی";
  $("mode").textContent=mode==="vision"?"روی صندلی بزنید تا علامت دید مناسب عوض شود.":mode==="swap"?(first?"صندلی مقصد را انتخاب کنید.":"صندلی مبدأ را انتخاب کنید."):"";
  $("selection").textContent=selection.size?fa(selection.size)+" وسیله انتخاب شده":"";
  if(tab==="room")$("panel").innerHTML=
    groupBox("کلاس‌ها",'<select id="rooms" aria-label="کلاس">'+data.rooms.map(i=>option(i,r.id)).join("")+'</select><div class="row">'+button("addRoom","کلاس جدید")+button("editRoom","ویرایش نام")+button("deleteRoom","حذف")+'</div>')+
    groupBox("فهرست دانش‌آموزان",'<select id="groups" aria-label="فهرست">'+data.groups.map(i=>option(i,g.id)).join("")+'</select><div class="row">'+button("addGroup","فهرست جدید")+button("editGroup","ویرایش نام")+button("deleteGroup","حذف")+'</div>'+button("roster","مشاهدهٔ اسامی · "+fa(g.kids.length))+button("excel","ورود از اکسل"));
  if(tab==="rules")$("panel").innerHTML=
    groupBox("دید مناسب",button("roster","انتخاب دانش‌آموزان")+button("vision",mode==="vision"?"پایان انتخاب":"انتخاب صندلی‌ها روی نقشه",mode==="vision"?"primary":"")+'<p>'+fa(good)+' صندلی · '+fa(g.kids.filter(k=>k.good).length)+' دانش‌آموز</p>')+
    groupBox("فاصلهٔ دانش‌آموزان",button("rules","مجاور نباشند · "+fa(g.rules.length)));
  if(tab==="plan")$("panel").innerHTML=
    groupBox("جانمایی",button("generate","جانمایی تصادفی","primary")+button("swap",mode==="swap"?"پایان ویرایش دستی":"ویرایش دستی جای دانش‌آموزان")+button("savePlan","ذخیرهٔ جانمایی"))+
    groupBox("جانمایی‌های ذخیره‌شده",button("plans","مدیریت جانمایی‌ها · "+fa(data.plans.length)))+
    groupBox("خروجی",'<div><label style="display:inline"><input id="mono" type="checkbox" '+(mono?"checked":"")+'> سیاه‌وسفید</label></div><div class="row">'+button("png","عکس PNG")+button("pdf","چاپ یا PDF")+'</div>');
  document.querySelector('[data-act="undo"]').disabled=!before.length;
  document.querySelector('[data-act="redo"]').disabled=!after.length;
  document.querySelectorAll(".tools [data-act]").forEach(b=>{const a=b.dataset.act;if(["row","column","centerX","centerY","rotate","duplicate","remove","markGroup"].includes(a))b.disabled=(a==="row"||a==="column")?selection.size<2:!selection.size;});
  draw();
}
const glasses='<g fill="none" stroke="#146d63" stroke-width="1.8"><circle cx="-8" r="5"/><circle cx="8" r="5"/><path d="M-3 0Q0-5 3 0"/></g>';
function mapMarkup(exporting=false){
  const kids=new Map(group().kids.map(k=>[k.id,k.name]));
  const paint=(x,y,w,h,body,angle)=>'<g transform="translate('+x+' '+y+') rotate('+(-angle)+')">'+body+'</g>';
  const label=(title,color,width)=>{
    const words=title.split(/\s+/),lines=[];
    let line="";
    const max=Math.floor(width/7);
    for(const w of words){if(line&&(line+" "+w).length>max){lines.push(line);line="";}line+=(line?" ":"")+w;}
    if(line)lines.push(line);
    return '<text direction="rtl" text-anchor="middle" fill="'+color+'" font-family="Tahoma, Segoe UI, sans-serif" font-size="13">'+lines.slice(0,2).map((s,i)=>'<tspan x="0" y="'+(5+(i-(Math.min(2,lines.length)-1)/2)*15)+'">'+escape(s.length>max+3?s.slice(0,max)+"…":s)+'</tspan>').join("")+'</text>';
  };
  return (exporting?'<rect width="960" height="640" fill="white"/>':'<defs><pattern id="grid" width="24" height="24" patternUnits="userSpaceOnUse"><circle cx="1" cy="1" r="1" fill="#dbe5f1"/></pattern></defs><rect width="960" height="640" fill="url(#grid)"/>')+
  '<g transform="'+(teacher?"translate(960 640) rotate(180)":"")+'">'+room().items.map(i=>{
    const [title,w,h,n]=furniture[i.kind], angle=(i.turn+(teacher?2:0))*90;
    const offset=[[0,0],[h,0],[w,h],[0,w]][i.turn], active=!exporting&&selection.has(i.id);
    const stroke=mono?"#444":active?"#2853cb":"#7896bd";
    let body="";
    if(i.kind==="door")body='<path d="M1 69V1A68 68 0 0 1 69 69Z" fill="'+(mono?"#fff":"#def0fb")+'" stroke="'+stroke+'" stroke-width="'+(active?3:1.6)+'"/>'+paint(25,46,48,48,label(title,"#172a48",43),angle);
    else for(let j=0;j<Math.max(n,1);j++){
      const sw=w/Math.max(n,1),x=j*sw,key=i.id+"_"+j,kid=kids.get(data.assign[key]),marked=i.good[j],board=i.kind==="board";
      const fill=!exporting&&first===key?"#ffdb78":mono?"#fff":marked?"#d3f5e9":board?"#254767":n?"#e2edfb":"#ffead2";
      const icon=n&&marked&&!kid&&!exporting;
      body+='<rect data-seat="'+(n?key:"")+'" x="'+x+'" width="'+sw+'" height="'+h+'" rx="'+(board?3:1)+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="'+(active?3:1.3)+'"/>'+
        '<g pointer-events="none">'+paint(x+sw/2,h/2,sw,h,icon?glasses:label(kid||(n&&Object.keys(data.assign).length?"خالی":title),board&&!mono?"#fff":"#172a48",i.turn%2?h:sw),angle)+'</g>';
    }
    return '<g data-item="'+i.id+'" transform="translate('+(i.x+offset[0])+' '+(i.y+offset[1])+') rotate('+(i.turn*90)+')" style="cursor:move">'+body+'</g>';
  }).join("")+'</g>';
}
function draw(){map.innerHTML=mapMarkup();}
function add(kind,rows=1,cols=1){
  const [,w,h]=furniture[kind],gap=14,W=cols*(w+gap)-gap,H=rows*(h+gap)-gap;
  for(let y=16;y+H<=640;y+=8)for(let x=16;x+W<=960;x+=8){
    if(room().items.some(i=>{const [a,b]=span(i);return x<i.x+a+5&&x+W+5>i.x&&y<i.y+b+5&&y+H+5>i.y;}))continue;
    checkpoint();selection.clear();
    for(let r=0;r<rows;r++)for(let c=0;c<cols;c++){const i=make(kind,x+c*(w+gap),y+r*(h+gap));room().items.push(i);selection.add(i.id);}
    commit();return true;
  }
  note("برای این چیدمان فضای خالی کافی نیست.");return false;
}
function arrange(action){
  const items=chosen();if(!items.length)return;
  const bounds=[Math.min(...items.map(i=>i.x)),Math.min(...items.map(i=>i.y)),Math.max(...items.map(i=>i.x+span(i)[0])),Math.max(...items.map(i=>i.y+span(i)[1]))];
  if(action==="duplicate"){
    const [l,t,r,b]=bounds;
    for(let y=8;y+b-t<=640;y+=8)for(let x=8;x+r-l<=960;x+=8){
      if(room().items.some(i=>{const [w,h]=span(i);return x<i.x+w+4&&x+r-l+4>i.x&&y<i.y+h+4&&y+b-t+4>i.y;}))continue;
      checkpoint();selection.clear();items.forEach(i=>{const copy={...i,id:id(),x:i.x+x-l,y:i.y+y-t,good:[...i.good]};room().items.push(copy);selection.add(copy.id);});commit();return;
    }
    return note("برای تکثیر این گروه فضای کافی نیست.");
  }
  if(action==="row"||action==="column"){
    const horizontal=action==="row",axis=horizontal?"x":"y",cross=horizontal?"y":"x",j=horizontal?0:1,limit=horizontal?960:640;
    const length=items.reduce((sum,i)=>sum+span(i)[j],14*(items.length-1));
    if(length>limit)return note("انتخاب در یک ردیف یا ستون جا نمی‌شود.");
    checkpoint();let cursor=Math.min(bounds[j],limit-length);
    items.sort((a,b)=>a[axis]-b[axis]).forEach(i=>{i[axis]=cursor;i[cross]=(bounds[1-j]+bounds[3-j]-span(i)[1-j])/2;cursor+=span(i)[j]+14;keep(i);});
  }else{
    checkpoint();
    if(action==="remove"){
      room().items=room().items.filter(i=>!selection.has(i.id));
      for(const key of Object.keys(data.assign))if(selection.has(key.split("_")[0]))delete data.assign[key];
      selection.clear();
    }
    if(action==="rotate")items.forEach(i=>{i.turn=(i.turn+1)%4;keep(i);});
    if(action==="centerX")items.forEach(i=>i.x+=(960-bounds[0]-bounds[2])/2);
    if(action==="centerY")items.forEach(i=>i.y+=(640-bounds[1]-bounds[3])/2);
    if(action==="markGroup"){const on=items.some(i=>i.good.includes(false));items.forEach(i=>i.good.fill(on));}
  }
  commit();
}
function roster(){
  const g=group();
  openDialog("فهرست دانش‌آموزان",'<div class="row">'+button("addKid","افزودن نام","primary")+button("excel","ورود از اکسل")+'</div><p>کلید کنار نام، نیاز به دید مناسب را تعیین می‌کند.</p><input class="wide" type="search" id="search" placeholder="جست‌وجوی نام"><div class="list">'+
    (g.kids.map(k=>'<div class="list-item" data-search="'+escape(k.name)+'"><label><input type="checkbox" data-good="'+k.id+'" '+(k.good?"checked":"")+' aria-label="نیاز به دید مناسب"> '+escape(k.name)+'</label><div class="row">'+button("renameKid:"+k.id,"ویرایش")+button("deleteKid:"+k.id,"حذف")+'</div></div>').join("")||'<p class="blank">فهرست خالی است.</p>')+'</div>');
}
function rules(){
  const g=group(), names=new Map(g.kids.map(k=>[k.id,k.name]));
  openDialog("گروه‌های عدم مجاورت",'<p>حداقل دو دانش‌آموز را انتخاب کنید. اعضای گروه نباید هم‌میز یا همسایهٔ مستقیم باشند.</p><input class="wide" type="search" id="search" placeholder="جست‌وجوی نام"><form id="ruleForm" class="group"><div class="list">'+g.kids.map(k=>'<label class="list-item" style="display:flex" data-search="'+escape(k.name)+'"><span>'+escape(k.name)+'</span><input type="checkbox" name="kids" value="'+k.id+'"></label>').join("")+'</div><button class="primary">ثبت گروه</button></form><h3>گروه‌های ثبت‌شده</h3><div class="list">'+g.rules.map((r,j)=>'<div class="list-item">'+escape(r.map(k=>names.get(k)).join("، "))+button("deleteRule:"+j,"حذف")+'</div>').join("")+'</div>');
  $("ruleForm").onsubmit=e=>{e.preventDefault();const ids=new FormData(e.target).getAll("kids").sort();if(ids.length<2)return note("دست‌کم دو نام انتخاب کنید.");if(g.rules.some(r=>[...r].sort().join()===ids.join()))return note("این گروه قبلاً ثبت شده است.");checkpoint();g.rules.push(ids);commit();rules();};
}
function plans(){
  openDialog("جانمایی‌های ذخیره‌شده",'<div class="list">'+(data.plans.map(p=>'<div class="list-item">'+escape(p.name)+'<div class="row">'+button("openPlan:"+p.id,"باز کردن")+button("deletePlan:"+p.id,"حذف")+'</div></div>').join("")||'<p>هنوز جانمایی ذخیره نشده است.</p>')+'</div>');
}
function download(blob,name){const url=URL.createObjectURL(blob),a=document.createElement("a");a.href=url;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(url),2000);}
function excel(){
  openDialog("ورود اسامی از اکسل",'<div class="group"><p>در ستون اول برگهٔ اول، هر نام را در یک ردیف بنویسید. سطر اول می‌تواند عنوان «نام» داشته باشد.</p><input id="excelFile" aria-label="انتخاب فایل اکسل یا CSV" type="file" accept=".xlsx,.csv">'+button("template","دریافت قالب CSV برای اکسل")+'</div>');
}
async function xlsx(file){
  const bytes=new Uint8Array(await file.arrayBuffer()),v=new DataView(bytes.buffer);
  let end=bytes.length-22;
  while(end>=Math.max(0,bytes.length-65557)&&v.getUint32(end,true)!==0x06054b50)end--;
  if(end<0||v.getUint32(end,true)!==0x06054b50)throw Error();
  const dict=new Map(),decode=new TextDecoder();
  let cursor=v.getUint32(end+16,true);
  for(let n=v.getUint16(end+10,true);n;n--){
    const length=v.getUint16(cursor+28,true),entry=decode.decode(bytes.subarray(cursor+46,cursor+46+length));
    dict.set(entry,{method:v.getUint16(cursor+10,true),length:v.getUint32(cursor+20,true),start:v.getUint32(cursor+42,true)});
    cursor+=46+length+v.getUint16(cursor+30,true)+v.getUint16(cursor+32,true);
  }
  async function xml(filename){
    const e=dict.get(filename);if(!e)return null;
    if(e.length>5000000)throw Error();
    const start=e.start+30+v.getUint16(e.start+26,true)+v.getUint16(e.start+28,true),part=bytes.subarray(start,start+e.length);
    const content=e.method===0?decode.decode(part):await new Response(new Blob([part]).stream().pipeThrough(new DecompressionStream("deflate-raw"))).text();
    return new DOMParser().parseFromString(content,"application/xml");
  }
  const nodes=(d,k)=>Array.from(d?.getElementsByTagNameNS("*",k)??[]);
  const book=await xml("xl/workbook.xml"),rels=await xml("xl/_rels/workbook.xml.rels");
  const key=nodes(book,"sheet")[0]?.getAttributeNS("http://schemas.openxmlformats.org/officeDocument/2006/relationships","id");
  const target=nodes(rels,"Relationship").find(e=>e.getAttribute("Id")===key)?.getAttribute("Target");
  const sheet=await xml(target?(target.startsWith("/")?target.slice(1):"xl/"+target):"xl/worksheets/sheet1.xml");
  if(!sheet)throw Error();
  const strings=nodes(await xml("xl/sharedStrings.xml"),"si").map(e=>nodes(e,"t").map(t=>t.textContent).join(""));
  return nodes(sheet,"c").filter(e=>/^A\d+$/.test(e.getAttribute("r"))).map(e=>{
    const val=nodes(e,"v")[0]?.textContent;return e.getAttribute("t")==="s"?strings[Number(val)]:e.getAttribute("t")==="inlineStr"?nodes(e,"t").map(t=>t.textContent).join(""):val;
  });
}
const themeQuery=matchMedia("(prefers-color-scheme: dark)");
function setTheme(){document.documentElement.dataset.theme=data.theme==="auto"?(themeQuery.matches?"dark":"light"):data.theme;}
themeQuery.addEventListener("change",setTheme);
function action(raw){
  const [a,k]=raw.split(":"),g=group(),r=room();
  if(a==="add")return add(k);
  if(["row","column","centerX","centerY","rotate","duplicate","remove","markGroup"].includes(a))return arrange(a);
  if(a==="undo")return travel(before,after);
  if(a==="redo")return travel(after,before);
  if(a==="close")return close();
  if(a==="select"){selection=new Set(r.items.filter(i=>i.good.length).map(i=>i.id));return render();}
  if(a==="generate")return generate();
  if(a==="roster")return roster();
  if(a==="excel")return excel();
  if(a==="rules")return rules();
  if(a==="plans")return plans();
  if(a==="vision"||a==="swap"){
    if(a==="swap"&&!Object.keys(data.assign).length)return note("ابتدا جانمایی تصادفی بگیرید.");
    mode=mode===a?"":a;first=null;selection.clear();return render();
  }
  if(a==="template")return download(new Blob(["\ufeffنام\r\n"],{type:"text/csv;charset=utf-8"}),"classroom-roster.csv");
  if(a==="theme"){
    openDialog("ظاهر برنامه",'<div class="row">'+button("setTheme:auto","طبق سیستم")+button("setTheme:light","روز")+button("setTheme:dark","شب")+'</div>');return;
  }
  if(a==="setTheme"){data.theme=k;setTheme();save();return close();}
  if(a==="help"){
    openDialog("راهنمای سامانه",'<div class="help"><details open><summary>کلاس و فهرست</summary><p>ابتدا کلاس و فهرست را انتخاب کنید. در «مشاهدهٔ اسامی» نام‌ها را تکی وارد کنید یا از فایل XLSX یا CSV استفاده کنید.</p></details><details><summary>ساخت نقشه</summary><p>نمادهای بالای نوار ابزار، تخته، ورودی، میز معلم و میزهای یک‌نفره و دونفره‌اند. نماد شبکه چند ردیف میز می‌سازد. وسیله را بکشید یا با Ctrl چند مورد انتخاب کنید. با Ctrl+D تکثیر کنید.</p></details><details><summary>ملاحظات</summary><p>برای هر دانش‌آموز نیاز به دید مناسب را مشخص کنید. صندلی‌های مناسب را روی نقشه علامت بزنید یا با دکمهٔ عینک میزهای منتخب را یک‌جا علامت بزنید. در گروه عدم مجاورت، اعضا نباید هم‌میز یا همسایهٔ چپ، راست، جلو یا عقب باشند.</p></details><details><summary>جانمایی و خروجی</summary><p>پس از جانمایی تصادفی، در حالت دستی دو صندلی را انتخاب کنید تا جای افراد عوض شود. نتیجه را ذخیره کنید یا PNG بگیرید. برای PDF، گزینهٔ ذخیره به‌صورت PDF را در پنجرهٔ چاپ انتخاب کنید. نمای معلم نقشه را می‌چرخاند و نوشته‌ها صاف می‌مانند.</p></details><details><summary>میان‌برها</summary><p>Ctrl+Z بازگردانی، Ctrl+Y انجام دوباره، Ctrl+D تکثیر، Delete حذف، Esc لغو انتخاب یا حالت ویرایش، F1 راهنما.</p></details></div>');return;
  }
  if(a==="batch"){
    openDialog("افزودن چند میز",'<form id="batchForm" class="group"><label>نوع میز<select name="kind"><option value="single">میز تک‌نفره</option><option value="double">میز دونفره</option></select></label><label>ردیف<input name="rows" inputmode="numeric" value="3" required></label><label>میز در هر ردیف<input name="cols" inputmode="numeric" value="4" required></label><button class="primary">افزودن میزها</button></form>');
    $("batchForm").onsubmit=e=>{e.preventDefault();const f=new FormData(e.target),rows=numeric(f.get("rows")),cols=numeric(f.get("cols"));if(!Number.isInteger(rows)||!Number.isInteger(cols)||rows<1||cols<1||rows>12||cols>9)return note("تعداد ردیف و ستون را بررسی کنید.");if(add(f.get("kind"),rows,cols))close();};return;
  }
  if(a==="addRoom"||a==="addGroup")return ask(a==="addRoom"?"کلاس جدید":"فهرست جدید","نام","",name=>{
    checkpoint();const item={id:id(),name};if(a==="addRoom"){item.items=[];data.rooms.push(item);data.rid=item.id;}else{item.kids=[];item.rules=[];data.groups.push(item);data.gid=item.id;}data.assign={};resetSelection();commit();
  });
  if(a==="editRoom"||a==="editGroup"){const item=a==="editRoom"?r:g;return ask("ویرایش نام","نام",item.name,name=>{checkpoint();item.name=name;commit();});}
  if(a==="deleteRoom"||a==="deleteGroup"){
    const items=a==="deleteRoom"?data.rooms:data.groups,item=a==="deleteRoom"?r:g;
    if(items.length===1)return note("حداقل یک کلاس و یک فهرست لازم است.");
    openDialog("حذف "+item.name,button("confirmDelete:"+a,"حذف","primary")+button("close","انصراف"));return;
  }
  if(a==="confirmDelete"){
    checkpoint();if(k==="deleteRoom"){data.rooms=data.rooms.filter(i=>i.id!==r.id);data.rid=data.rooms[0].id;}
    else{data.groups=data.groups.filter(i=>i.id!==g.id);data.gid=data.groups[0].id;}
    data.assign={};resetSelection();close();return commit();
  }
  if(a==="addKid"||a==="renameKid"){
    const kid=g.kids.find(i=>i.id===k);
    return ask(kid?"ویرایش نام":"افزودن دانش‌آموز","نام و نام خانوادگی",kid?.name??"",name=>{checkpoint();if(kid)kid.name=name;else g.kids.push({id:id(),name,good:false});commit();roster();});
  }
  if(a==="deleteKid"){checkpoint();g.kids=g.kids.filter(i=>i.id!==k);g.rules=g.rules.map(rule=>rule.filter(j=>j!==k)).filter(rule=>rule.length>=2);for(const slot of Object.keys(data.assign))if(data.assign[slot]===k)delete data.assign[slot];commit();return roster();}
  if(a==="deleteRule"){checkpoint();g.rules.splice(Number(k),1);commit();return rules();}
  if(a==="savePlan"){
    if(!Object.keys(data.assign).length)return note("ابتدا جانمایی بگیرید.");
    const savePlan=()=>ask("ذخیرهٔ جانمایی","نام",r.name,name=>{checkpoint();data.plans.push({id:id(),name,room:structuredClone(r),group:structuredClone(g),assign:{...data.assign}});commit();note("جانمایی ذخیره شد.");});
    return valid(data.assign)?savePlan():confirmOverride("ملاحظات رعایت نشده‌اند","جانمایی فعلی با ملاحظات سازگار نیست. همین جانمایی را ذخیره می‌کنید؟",savePlan);
  }
  if(a==="deletePlan"){checkpoint();data.plans=data.plans.filter(p=>p.id!==k);commit();return plans();}
  if(a==="openPlan"){
    const p=data.plans.find(i=>i.id===k);if(!p)return;
    checkpoint();const rr=structuredClone(p.room),gg=structuredClone(p.group);
    rr.id=id();gg.id=id();rr.name+=" · "+p.name;gg.name+=" · "+p.name;data.rooms.push(rr);data.groups.push(gg);data.rid=rr.id;data.gid=gg.id;data.assign={...p.assign};resetSelection();close();return commit();
  }
  if(a==="png"||a==="pdf"){
    const exportPlan=()=>exportMap(a,r.name);
    return valid(data.assign)?exportPlan():confirmOverride("ملاحظات رعایت نشده‌اند","جانمایی فعلی با ملاحظات سازگار نیست. از همین جانمایی خروجی می‌گیرید؟",exportPlan);
  }
}
function exportMap(format,name){
    if(format==="pdf"){map.innerHTML=mapMarkup(true);try{window.print();}finally{draw();}return;}
    const svg='<svg xmlns="http://www.w3.org/2000/svg" width="1920" height="1280" viewBox="0 0 960 640">'+mapMarkup(true)+'</svg>';
    const url=URL.createObjectURL(new Blob([svg],{type:"image/svg+xml;charset=utf-8"})),img=new Image();
    img.onload=()=>{const c=document.createElement("canvas");c.width=1920;c.height=1280;c.getContext("2d").drawImage(img,0,0);URL.revokeObjectURL(url);c.toBlob(blob=>{if(blob)download(blob,name+".png");});};
    img.onerror=()=>{URL.revokeObjectURL(url);note("ساخت تصویر ممکن نشد.");};img.src=url;
}
document.addEventListener("click",e=>{
  const b=e.target.closest("button");if(!b)return;
  if(b.dataset.tab){tab=b.dataset.tab;mode="";first=null;return render();}
  if(b.dataset.view){teacher=b.dataset.view==="teacher";first=null;return render();}
  if(b.dataset.act)action(b.dataset.act);
});
document.addEventListener("input",e=>{
  if(e.target.id!=="search")return;
  document.querySelectorAll("[data-search]").forEach(row=>row.style.display=row.dataset.search.includes(e.target.value.trim())?"":"none");
});
document.addEventListener("change",async e=>{
  const t=e.target;
  if(t.id==="rooms"||t.id==="groups"){checkpoint();data[t.id==="rooms"?"rid":"gid"]=t.value;data.assign={};resetSelection();return commit();}
  if(t.id==="mono"){mono=t.checked;return draw();}
  if(t.dataset.good){checkpoint();group().kids.find(i=>i.id===t.dataset.good).good=t.checked;return commit();}
  if(t.id!=="excelFile"||!t.files.length)return;
  const file=t.files[0],g=group();
  try{
    if(file.size>10000000)throw Error();
    const raw=/\.xlsx$/i.test(file.name)?await xlsx(file):(await file.text()).split(/\r?\n/).map(line=>((line.match(/^"((?:[^"]|"")*)"|^[^,;\t]*/)||[])[1]?.replaceAll('""','"')??line.split(/[,;\t]/)[0]));
    const names=raw.map(x=>String(x??"").trim()).filter(Boolean);
    if(/^(نام( و نام خانوادگی)?|نام دانش‌آموز|name)$/i.test(names[0]??""))names.shift();
    if(!names.length)return note("ستون اول نامی ندارد.");
    openDialog("پیش‌نمایش ورود اسامی",'<p>'+fa(names.length)+' نام به فهرست '+escape(g.name)+' اضافه می‌شود.</p><div class="list">'+names.slice(0,12).map(n=>'<p>'+escape(n)+'</p>').join("")+'</div><button id="confirmImport" class="primary">افزودن به فهرست</button>');
    $("confirmImport").onclick=()=>{checkpoint();g.kids.push(...names.map(name=>({id:id(),name,good:false})));commit();roster();};
  }catch{note("خواندن فایل ممکن نشد. یک فایل XLSX یا CSV معتبر انتخاب کنید.");}
});
function pointer(e){
  const p=new DOMPoint(e.clientX,e.clientY).matrixTransform(map.getScreenCTM().inverse());
  return teacher?[960-p.x,640-p.y]:[p.x,p.y];
}
map.addEventListener("pointerdown",e=>{
  if(e.button!==0)return;
  const item=e.target.closest("[data-item]")?.dataset.item,key=e.target.dataset.seat;
  if(mode&&key){
    if(mode==="vision"){const [itemId,j]=key.split("_"),i=room().items.find(i=>i.id===itemId);checkpoint();i.good[j]=!i.good[j];return commit();}
    if(mode==="swap"){
      if(!first){if(data.assign[key])first=key;return render();}
      const next={...data.assign},a=next[first],b=next[key];delete next[first];if(b)next[first]=b;next[key]=a;
      const applySwap=()=>{checkpoint();data.assign=next;first=null;commit();};
      if(valid(next))return applySwap();
      first=null;render();
      return confirmOverride("نقض ملاحظات","با این جابه‌جایی، یک یا چند ملاحظهٔ جانمایی رعایت نمی‌شود. جابه‌جایی را اعمال می‌کنید؟",applySwap);
    }
  }
  if(mode)return;
  const start=pointer(e),extend=e.ctrlKey||e.metaKey||e.shiftKey;
  if(item){
    if(extend){if(selection.has(item))selection.delete(item);else selection.add(item);}
    else if(!selection.has(item))selection=new Set([item]);
    drag={start,items:chosen().map(i=>[i,i.x,i.y]),moved:false};
  }else{
    if(!extend)selection.clear();drag={start,box:true};
  }
  map.setPointerCapture(e.pointerId);render();
});
map.addEventListener("pointermove",e=>{
  if(!drag)return;
  const [x,y]=pointer(e),[sx,sy]=drag.start;
  if(drag.box){
    draw();const rect='<rect x="'+(teacher?960-Math.max(sx,x):Math.min(x,sx))+'" y="'+(teacher?640-Math.max(sy,y):Math.min(y,sy))+'" width="'+Math.abs(x-sx)+'" height="'+Math.abs(y-sy)+'" fill="#2853cb25" stroke="#2853cb"/>';map.insertAdjacentHTML("beforeend",rect);return;
  }
  if(!drag.items.length)return;
  if(!drag.moved){if(Math.hypot(x-sx,y-sy)<3)return;checkpoint();drag.moved=true;}
  const dx=Math.max(-Math.min(...drag.items.map(a=>a[1])),Math.min(x-sx,960-Math.max(...drag.items.map(([i,l])=>l+span(i)[0]))));
  const dy=Math.max(-Math.min(...drag.items.map(a=>a[2])),Math.min(y-sy,640-Math.max(...drag.items.map(([i,l,t])=>t+span(i)[1]))));
  drag.items.forEach(([i,l,t])=>{i.x=l+dx;i.y=t+dy;});draw();
});
function endDrag(e){
  if(!drag)return;
  if(drag.box&&e.type==="pointerup"){
    const [x,y]=pointer(e),[sx,sy]=drag.start;
    if(Math.hypot(x-sx,y-sy)>3)room().items.forEach(i=>{const [w,h]=span(i),a=i.x+w/2,b=i.y+h/2;if(a>=Math.min(x,sx)&&a<=Math.max(x,sx)&&b>=Math.min(y,sy)&&b<=Math.max(y,sy))selection.add(i.id);});
  }
  drag=null;commit();
}
map.addEventListener("pointerup",endDrag);map.addEventListener("pointercancel",endDrag);
document.addEventListener("keydown",e=>{
  if($("dialog").open)return;
  if(e.key==="F1"){e.preventDefault();return action("help");}
  if(e.target.matches("input,select,textarea"))return;
  const key=e.key.toLowerCase(),ctrl=e.ctrlKey||e.metaKey;
  const shortcut=ctrl?({z:e.shiftKey?"redo":"undo",y:"redo",d:"duplicate",a:"select"}[key]):key==="delete"?"remove":null;
  if(shortcut){e.preventDefault();return action(shortcut);}
  if(key==="escape"){resetSelection();render();}
});
$("furniture").innerHTML=Object.entries(furniture).map(([k,[label]])=>'<button aria-label="'+label+'" title="'+label+'" data-act="add:'+k+'"><span class="preview '+k+'"></span></button>').join("")+'<button data-act="batch" aria-label="افزودن چند میز" title="افزودن چند میز">▦</button>';
restoreHistory();setTheme();render();save();
