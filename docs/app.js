// MonoWheel web. Copyright (C) 2026 b1tcrush. License: GPL-3.0
const $=id=>document.getElementById(id), audio=new Audio();
const isIOS=/iP(hone|ad|od)/.test(navigator.userAgent)||(navigator.platform==='MacIntel'&&navigator.maxTouchPoints>1);
const pref={get:(k,d)=>{try{return localStorage.getItem(k)??d}catch{return d}},set:(k,v)=>{try{localStorage.setItem(k,v)}catch{}}};
const VERSION='1.1.0';
let songs=[],playlists=[],updateReady=false,updateStatus='',swReg=null,pages=[],playing=false,queue=[],current=null,soundsOn=pref.get('sounds','on')==='on',db=null,paperUrl=null;

// ---------- Storage (stays on this device) ----------
const done=r=>new Promise((ok,no)=>{r.onsuccess=()=>ok(r.result);r.onerror=()=>no(r.error)});
async function openDb(){const r=indexedDB.open('monowheel',1);r.onupgradeneeded=()=>{r.result.createObjectStore('songs',{keyPath:'id',autoIncrement:true});r.result.createObjectStore('extra')};return done(r)}
const store=(name,mode='readonly')=>db.transaction(name,mode).objectStore(name);

// ---------- Song tags ----------
async function readTags(file){
  const t={title:file.name.replace(/\.[^.]+$/,''),artist:'Unknown Artist',album:'',cover:null};
  try{
    const head=new Uint8Array(await file.slice(0,10).arrayBuffer());
    if(String.fromCharCode(...head.slice(0,3))==='ID3')await id3(file,head,t);
    else if(String.fromCharCode(...head.slice(4,8))==='ftyp')await mp4(file,t);
  }catch(e){console.warn('Tags unreadable',e)}
  return t;
}
const safe=(n,a,i)=>(a[i]&127)<<21|(a[i+1]&127)<<14|(a[i+2]&127)<<7|(a[i+3]&127);
const be=(a,i)=>(a[i]<<24|a[i+1]<<16|a[i+2]<<8|a[i+3])>>>0;
function decode(b,enc){const l=['windows-1252','utf-16','utf-16be','utf-8'][enc]||'utf-8';return new TextDecoder(l).decode(b).replace(/\0+$/,'').split('\0')[0].trim()}
async function id3(file,head,t){
  const ver=head[3];if(ver<3||ver>4)return;
  const d=new Uint8Array(await file.slice(10,10+safe(0,head,6)).arrayBuffer());
  let i=(head[5]&64)?(ver===4?safe(0,d,0):be(d,0)+4):0;
  while(i+10<=d.length){
    const id=String.fromCharCode(...d.slice(i,i+4)),n=ver===4?safe(0,d,i+4):be(d,i+4);
    if(!/^[A-Z0-9]{4}$/.test(id)||n<=0||i+10+n>d.length)break;
    const f=d.subarray(i+10,i+10+n),key={TIT2:'title',TPE1:'artist',TALB:'album'}[id];
    if(key){const v=decode(f.subarray(1),f[0]);if(v)t[key]=v}
    if(id==='APIC'){
      let p=f.indexOf(0,1);const mime=decode(f.subarray(1,p),0)||'image/jpeg';p+=2;
      if(f[0]===1||f[0]===2){while(p+1<f.length&&(f[p]||f[p+1]))p+=2;p+=2}else{p=f.indexOf(0,p)+1}
      t.cover=new Blob([f.slice(p)],{type:mime});
    }
    i+=10+n;
  }
}
async function mp4(file,t){
  async function walk(start,end){
    for(let i=start;i+8<=end;){
      const h=new Uint8Array(await file.slice(i,i+16).arrayBuffer());
      let n=be(h,0),skip=8;const id=String.fromCharCode(...h.slice(4,8));
      if(n===1){n=be(h,8)*4294967296+be(h,12);skip=16}else if(n===0)n=end-i;
      if(n<8)break;
      if(['moov','udta','ilst'].includes(id))await walk(i+skip,i+n);
      else if(id==='meta')await walk(i+skip+4,i+n);
      else{
        const key={'©nam':'title','©ART':'artist','©alb':'album',covr:'cover'}[id];
        if(key){
          const b=new Uint8Array(await file.slice(i+8,i+n).arrayBuffer()),v=b.slice(16,be(b,0));
          if(key==='cover')t.cover=new Blob([v],{type:be(b,8)===14?'image/png':'image/jpeg'});else t[key]=decode(v,3)||t[key];
        }
      }
      i+=n;
    }
  }
  await walk(0,file.size);
}

// ---------- Sounds ----------
let ctx;
function beep(freq,len,vol){
  if(!soundsOn)return;
  try{ctx??=new(window.AudioContext||window.webkitAudioContext)();ctx.resume();
    const o=ctx.createOscillator(),g=ctx.createGain(),now=ctx.currentTime;o.frequency.value=freq;
    g.gain.setValueAtTime(vol,now);g.gain.exponentialRampToValueAtTime(.001,now+len);
    o.connect(g).connect(ctx.destination);o.start(now);o.stop(now+len)}catch{}
}
const tick=()=>beep(1900,.015,.06),click=()=>beep(950,.03,.1);

// ---------- Themes ----------
const svg=s=>`url("data:image/svg+xml,${encodeURIComponent(`<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 300 220' preserveAspectRatio='xMidYMid slice'>${s}</svg>`)}")`;
function pattern(kind){
  let s='',seed=7;const rnd=n=>(seed=(seed*16807)%2147483647)%n;
  if(kind==='cross')s="<path fill='#c8c8d2' fill-opacity='.25' stroke='#ebebf0' stroke-opacity='.4' stroke-width='2' d='M90 10l22 28-9 42 62-8 40 23-40 23-62-8 7 75-20 30-20-30 7-75-47 8-25-23 25-23 47 8-9-42z'/>";
  if(kind==='hex')for(let c=0;c<14;c++)for(let r=0;r<12;r++)s+=`<path fill='none' stroke='#ff3c3c' stroke-opacity='.3' d='M${c*24+8} ${r*21+c%2*10.5}h16l8 10.5-8 10.5h-16l-8-10.5z'/>`;
  if(kind==='haze'){s="<defs><radialGradient id='g'><stop stop-color='#ffe1e8' stop-opacity='.3'/><stop offset='1' stop-color='#ffe1e8' stop-opacity='0'/></radialGradient></defs>";for(let i=0;i<14;i++)s+=`<ellipse cx='${rnd(300)}' cy='${rnd(220)}' rx='80' ry='55' fill='url(#g)'/>`}
  if(kind==='waves')for(let y=20;y<230;y+=18)s+=`<path fill='none' stroke='#50b4cd' stroke-opacity='.35' stroke-width='1.5' d='M0 ${y}C50 ${y-18} 100 ${y+18} 150 ${y}S250 ${y+18} 300 ${y}'/>`;
  if(kind==='static')for(let i=0;i<450;i++)s+=`<rect x='${rnd(300)}' y='${rnd(220)}' width='${2+rnd(14)}' height='1' fill='#be8ceb' opacity='${(20+rnd(70))/255}'/>`;
  return s?svg(s):'none';
}
const T=(name,body,ring,icons,center,screen,text,sel,selt,font,pat)=>({name,body,ring,icons,center,screen,text,sel,selt,font,pat});
const themes=[
 T('Retro White','#F5F5F7','#E5E5EA','#6E6E73','#FFFFFF','#FFFFFF','#1D1D1F','#0066CC','#FFFFFF','Inter,-apple-system,sans-serif'),
 T('Silver Cross','#111113','#2A2A2E','#D8D8DC','#8E8E93','#08080A','#F2F2F7','#8E8E93','#FFFFFF','"Palatino",serif','cross'),
 T('Red Grid','#140506','#8F0F14','#FFFFFF','#1A1A1A','#2A070A','#FFFFFF','#000000','#FF4B4B','Verdana,sans-serif','hex'),
 T('Hazy Blush','#E9DADD','#C9AEB5','#3B2A30','#F6ECEE','#7D626B','#FFFFFF','#F6ECEE','#3B2A30','Georgia,serif','haze'),
 T('Deep Tide','#0B1A24','#16384A','#BFE6EF','#2C6276','#06121B','#E5F7FA','#2C6276','#FFFFFF','"Trebuchet MS",sans-serif','waves'),
 T('Static Violet','#17101F','#35234A','#E4D6F5','#6B4A91','#120B1B','#F1E9FA','#6B4A91','#FFFFFF','Menlo,Consolas,monospace','static')];
function applyTheme(name){
  const t=themes.find(x=>x.name===name)||themes[0];
  for(const k of ['body','ring','icons','center','screen','text','sel','selt','font'])document.documentElement.style.setProperty('--'+k,t[k]);
  document.querySelector('meta[name=theme-color]').content=t.body;
  $('screen').style.backgroundImage=paperUrl?`url("${paperUrl}")`:pattern(t.pat);
  pref.set('theme',t.name);
}

// ---------- Menus ----------
const item=(label,go,song,hold)=>({label,go,song,hold});
const open=(title,build)=>{pages.push({title,build,sel:0});playing=false;render()};
const orEmpty=a=>a.length?a:[item('No songs yet')];
const unique=a=>[...new Set(a)].sort((x,y)=>x.localeCompare(y));
const songItems=(get,from)=>()=>{const list=get();return orEmpty(list.map((s,i)=>item(`${s.title} - ${s.artist}`,()=>play(list,i),s,()=>songOptions(s,false,from))))};
const refreshItem=()=>updateReady?[item('Update ready - tap to refresh',()=>location.reload())]:[];
const home=()=>[...refreshItem(),
 item('Songs',()=>open('Songs',()=>[
   item('Artists',()=>open('Artists',()=>orEmpty(unique(songs.map(s=>s.artist)).map(a=>item(a,()=>open(a,()=>orEmpty(unique(songs.filter(s=>s.artist===a).map(s=>s.album||'Singles')).map(al=>item(al,()=>open(al,songItems(()=>songs.filter(s=>s.artist===a&&(s.album||'Singles')===al)))))))))))),
   item('All',()=>open('All',songItems(()=>[...songs])))])),
 item('Playlists',()=>open('Playlists',playlistItems)),
 item('Add Songs',()=>$('files').click()),item('Now Playing',showPlayer),
 item('Settings',()=>open('Settings',settingsItems))];
const settingsItems=()=>[...refreshItem(),
   item('Click Sounds: '+(soundsOn?'On':'Off'),()=>{soundsOn=!soundsOn;pref.set('sounds',soundsOn?'on':'off');render()}),
   item('Themes',()=>open('Themes',()=>[...themes.map(t=>item(t.name,()=>applyTheme(t.name))),item('Use My Wallpaper',()=>$('paper').click()),item('Remove My Wallpaper',()=>setPaper(null))])),
   item('Check for Updates',checkUpdates),...(updateStatus?[item(updateStatus)]:[]),
   item('MonoWheel Web v'+VERSION)];
const page=()=>pages[pages.length-1];
function showPlayer(){playing=true;render()}
function back(){if(playing)playing=false;else if(pages.length>1)pages.pop();render()}
function render(){
  const p=page(),entry=!playing&&!!p.entry;$('title').textContent=playing?'Now Playing':p.title;
  $('menu').style.display=playing||entry?'none':'block';$('now').style.display=playing?'flex':'none';$('entry').style.display=entry?'flex':'none';
  if(playing)return update();
  if(entry){$('name').focus();$('name').select();return}
  const items=p.build();p.sel=Math.max(0,Math.min(p.sel,items.length-1));
  $('menu').replaceChildren(...items.map((it,i)=>{const li=document.createElement('li');li.textContent=it.label;if(i===p.sel)li.className='on';li.onclick=()=>{p.sel=i;render();select()};return li}));
  $('menu').children[p.sel]?.scrollIntoView({block:'nearest'});
}
function select(){click();if(playing){if(current)songOptions(current,true);return}if(page().entry)return commitName();page().build()[page().sel]?.go?.()}

// Options for a song (hold center on it, or click center while it plays)
const songOptions=(song,fromPlayer,from)=>open('Song Options',()=>[
  item('Add to Playlist',()=>addToPlaylistPage(song,fromPlayer)),
  ...(from?[item('Remove from Playlist',()=>{removeFrom(from,song);back()})]:[]),
  item('Delete from Library',()=>confirmDelete(song,fromPlayer))]);
function confirmDelete(song,fromPlayer){open('Delete this song?',()=>[item('No, keep it',()=>{back();back();if(fromPlayer)showPlayer()}),item('Yes, delete',()=>remove(song))])}
async function remove(song){
  try{await done(store('songs','readwrite').delete(song.id))}catch{alert("Couldn't delete that song.");return}
  songs=songs.filter(s=>s!==song);
  for(const p of playlists)p.ids=p.ids.filter(id=>id!==song.id);
  savePlaylists();
  if(current===song){audio.pause();audio.removeAttribute('src');current=null;showSong()}
  queue=queue.filter(s=>s!==song);back();back();
}

// ---------- Playlists ----------
const MAX_NAME=30;
async function savePlaylists(){try{await done(store('extra','readwrite').put(playlists,'playlists'))}catch{alert("Couldn't save your playlists.")}}
const listOf=p=>p.ids.map(id=>songs.find(s=>s.id===id)).filter(Boolean);
function defaultName(){let n=playlists.length+1;while(playlists.some(p=>p.name.toLowerCase()===`playlist ${n}`))n++;return`Playlist ${n}`}
function newPlaylist(name){const p={name,ids:[]};playlists.push(p);savePlaylists();return p}
function addTo(p,song){if(!p.ids.includes(song.id)){p.ids.push(song.id);savePlaylists()}}
function removeFrom(p,song){p.ids=p.ids.filter(id=>id!==song.id);savePlaylists()}
const playlistItems=()=>[
  item('New Playlist',()=>enterName('New Playlist',defaultName(),name=>{newPlaylist(name);render()})),
  ...playlists.map(p=>item(p.name,()=>open(p.name,()=>playlistSongs(p)),null,()=>playlistOptions(p)))];
const playlistSongs=p=>{const list=listOf(p);return list.length?list.map((s,i)=>item(`${s.title} - ${s.artist}`,()=>play(list,i),s,()=>songOptions(s,false,p))):[item('Empty - add from Songs')]};
function addToPlaylistPage(song,fromPlayer){
  const finish=()=>{back();back();if(fromPlayer)showPlayer()};
  open('Add to Playlist',()=>[
    item('New Playlist...',()=>enterName('New Playlist',defaultName(),name=>{addTo(newPlaylist(name),song);finish()})),
    ...playlists.map(p=>item(p.name,()=>{addTo(p,song);finish()}))]);
}
const playlistOptions=p=>open(p.name,()=>[
  item('Rename',()=>enterName('Rename Playlist',p.name,name=>{p.name=name;savePlaylists();back()})),
  item('Delete Playlist',()=>confirmDeletePlaylist(p))]);
const confirmDeletePlaylist=p=>open('Delete this playlist?',()=>[
  item('No, keep it',()=>{back();back()}),
  item('Yes, delete',()=>{playlists=playlists.filter(x=>x!==p);savePlaylists();back();back()})]);

// A text box on the screen: type, then Enter or the center button saves; Back cancels
function enterName(title,initial,onName){
  pages.push({title,build:()=>[],sel:0,entry:onName});playing=false;
  $('name').value=initial.slice(0,MAX_NAME);render();
}
function commitName(){
  const p=page(),name=$('name').value.trim();
  if(!p.entry||!name)return;
  pages.pop();render();p.entry(name);
}
$('name').onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();commitName()}else if(e.key==='Escape')back()};

// ---------- Updates ----------
// The browser fetches new versions by itself; this just says when one is ready
async function checkUpdates(){
  updateStatus='Checking...';render();
  try{if(!swReg)throw 0;await swReg.update();updateStatus=updateReady?'':"You're up to date"}
  catch{updateStatus="Couldn't check right now"}
  render();
}

// ---------- Playback ----------
let songUrl,artUrl;
function showSong(){
  if(artUrl)URL.revokeObjectURL(artUrl);artUrl=current?.cover?URL.createObjectURL(current.cover):null;
  $('song').textContent=current?current.title:'Nothing playing';$('artist').textContent=current?.artist||'';$('album').textContent=current?.album||'';
  $('art').style.backgroundImage=artUrl?`url("${artUrl}")`:'none';
}
function start(song){
  current=song;if(songUrl)URL.revokeObjectURL(songUrl);songUrl=URL.createObjectURL(song.file);
  audio.src=songUrl;audio.play().catch(()=>{});showSong();
  if('mediaSession' in navigator)navigator.mediaSession.metadata=new MediaMetadata({title:song.title,artist:song.artist,album:song.album,artwork:artUrl?[{src:artUrl}]:[]});
}
function play(list,i){queue=[...list];start(queue[i]);showPlayer()}
function skip(n){if(!queue.length)return;const i=queue.indexOf(current);start(queue[((i<0?0:i+n)+queue.length)%queue.length])}
function toggle(){if(!current){if(songs.length)play(songs,0);return}audio.paused?audio.play().catch(()=>{}):audio.pause()}
function previous(){if(!current)return;audio.currentTime<=5?skip(-1):audio.currentTime=0}
const clock=s=>isFinite(s)?`${Math.floor(s/60)}:${String(Math.floor(s%60)).padStart(2,'0')}`:'0:00';
function update(){$('bar').value=audio.duration?audio.currentTime/audio.duration:0;$('time').textContent=`${clock(audio.currentTime)} / ${clock(audio.duration)}`;$('hint').textContent=(isIOS?'Wheel: seek':`Volume ${Math.round(audio.volume*100)}%`)+' | Center: options'}
audio.ontimeupdate=()=>{if(playing)update()};audio.onended=()=>skip(1);
audio.onerror=()=>{if(current)$('song').textContent="Couldn't play this song"};
if('mediaSession' in navigator){const m=navigator.mediaSession;m.setActionHandler('play',toggle);m.setActionHandler('pause',toggle);m.setActionHandler('nexttrack',()=>skip(1));m.setActionHandler('previoustrack',previous)}

// ---------- Wheel ----------
function scroll(n){
  if(playing){
    if(!current)return;
    if(isIOS){if(audio.duration)audio.currentTime=Math.max(0,Math.min(audio.duration,audio.currentTime+n*5))}else audio.volume=Math.max(0,Math.min(1,audio.volume+n*.05));
    tick();return update();
  }
  const p=page();if(p.entry)return;
  const next=Math.max(0,Math.min(p.build().length-1,p.sel+n));
  if(next!==p.sel){p.sel=next;tick();render()}
}
let g=null;const wheel=$('wheel');
const angle=e=>{const r=wheel.getBoundingClientRect();return Math.atan2(e.clientY-r.top-r.height/2,e.clientX-r.left-r.width/2)*180/Math.PI};
function end(){if(g){clearTimeout(g.timer);clearInterval(g.repeat);g=null}}
wheel.onpointerdown=e=>{
  if(e.target.id==='center'||g)return;wheel.setPointerCapture(e.pointerId);
  const a=angle(e),zone=a>=-45&&a<45?'next':a>=45&&a<135?'play':a>=-135&&a<-45?'back':'prev';
  g={a,zone,x:e.clientX,y:e.clientY,turn:0,moved:false,held:false};
  g.timer=setTimeout(()=>{if(zone==='back')return;g.held=true;
    if(zone==='play'){audio.pause();audio.currentTime=0;return}
    const seek=()=>{if(current)audio.currentTime=Math.max(0,audio.currentTime+(zone==='next'?3:-3))};seek();g.repeat=setInterval(seek,200)},600);
};
wheel.onpointermove=e=>{
  if(!g||g.held)return;
  if(!g.moved){if(Math.hypot(e.clientX-g.x,e.clientY-g.y)<8)return;g.moved=true;clearTimeout(g.timer)}
  const a=angle(e);let d=a-g.a;if(d>180)d-=360;if(d<-180)d+=360;g.a=a;g.turn+=d;
  while(Math.abs(g.turn)>=20){const s=Math.sign(g.turn);g.turn-=s*20;scroll(s)}
};
wheel.onpointerup=()=>{if(!g)return;const {zone,moved,held}=g;end();if(moved||held)return;click();({back,next:()=>skip(1),play:toggle,prev:previous})[zone]()};
wheel.onpointercancel=end;
let centerTimer,centerHeld=false;const center=$('center');
center.onpointerdown=()=>{centerHeld=false;centerTimer=setTimeout(()=>{const h=!playing&&page().build()[page().sel]?.hold;if(h){centerHeld=true;click();h()}},600)};
center.onpointerup=center.onpointerleave=center.onpointercancel=()=>clearTimeout(centerTimer);
center.onclick=()=>{if(centerHeld){centerHeld=false;return}select()};
document.oncontextmenu=e=>e.preventDefault();

// ---------- Files ----------
$('files').onchange=async e=>{
  const list=[...e.target.files];e.target.value='';let failed=0;$('title').textContent='Adding...';
  for(const file of list){
    if(songs.some(s=>s.file.name===file.name&&s.file.size===file.size))continue;
    try{const s={file,...await readTags(file)};s.id=await done(store('songs','readwrite').add(s));songs.push(s)}catch(err){console.warn(err);failed++}
  }
  open('All',songItems(()=>[...songs]));
  if(failed)alert(`${failed} song(s) couldn't be saved. Your device may be low on space.`);
};
function usePaper(blob){if(paperUrl)URL.revokeObjectURL(paperUrl);paperUrl=blob?URL.createObjectURL(blob):null;applyTheme(pref.get('theme','Retro White'))}
async function setPaper(blob){usePaper(blob);try{await done(blob?store('extra','readwrite').put(blob,'paper'):store('extra','readwrite').delete('paper'))}catch{}}
$('paper').onchange=e=>{const f=e.target.files[0];e.target.value='';if(f)setPaper(f)};

(async()=>{
  applyTheme(pref.get('theme','Retro White'));pages=[{title:'MonoWheel',build:home,sel:0}];render();
  try{db=await openDb();songs=await done(store('songs').getAll());playlists=(await done(store('extra').get('playlists')))||[];usePaper(await done(store('extra').get('paper')));navigator.storage?.persist?.()}
  catch{alert("This browser won't let MonoWheel save songs. Try turning off private browsing.")}
  render();
  if('serviceWorker' in navigator){
    const had=!!navigator.serviceWorker.controller;
    navigator.serviceWorker.addEventListener('controllerchange',()=>{if(had&&!updateReady){updateReady=true;updateStatus='';render()}});
    navigator.serviceWorker.register('sw.js').then(r=>{swReg=r;document.addEventListener('visibilitychange',()=>{if(!document.hidden)r.update().catch(()=>{})})}).catch(()=>{});
  }
})();
