const $ = selector => document.querySelector(selector);
const $$ = selector => document.querySelectorAll(selector);
const paths = {
  skip:'M4 5Q4 3 6 4l11 7q1 1 0 2L6 20Q4 21 4 19ZM19 4h2v16h-2Z',
  forward:'M4 5l7 7-7 7M13 5l7 7-7 7',
  pen:'M4 16 17 3q1-1 2 0l2 2q1 1 0 2L8 20l-5 1Zm10-10 4 4',
  all:'M12 12C9 8 8 7 6 7a5 5 0 0 0 0 10c5 0 7-10 12-10a5 5 0 0 1 0 10c-2 0-3-1-6-5Z',
  expand:'M3 9V4h5m8 0h5v5M3 15v5h5m8 0h5v-5',
  shrink:'M8 4v5H3m13-5v5h5M3 15h5v5m8 0v-5h5',
  library:'M3 6v12m4.5-15v18M12 7v10m4.5-13v16M21 8v8',
  heart:'M20.7 5.4a5.5 5.5 0 0 0-7.8 0l-.9.9-.9-.9a5.5 5.5 0 0 0-7.8 7.8L12 21.5l8.7-8.3a5.5 5.5 0 0 0 0-7.8Z',
  history:'M3 4v5h5M3.4 9A9 9 0 1 1 3 15m9-8v5l3.5 2',
  volume:'M3 9v6h4l5 4V5L7 9Zm13 0q3 3 0 6m3-9q5 6 0 12',
  mute:'M3 9v6h4l5 4V5L7 9Zm13 1 5 5m0-5-5 5',
  gear:'M9.5 2h5l.6 2.5 2 1.1 2.4-.6 2.4 4.2-1.8 1.7v2.2l1.8 1.7-2.4 4.2-2.4-.6-2 1.1-.6 2.5h-5l-.6-2.5-2-1.1-2.4.6-2.4-4.2 1.8-1.7v-2.2L2.1 9.2 4.5 5l2.4.6 2-1.1ZM15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
  play:'M6 4Q6 2 8 3l13 8q1.5 1 0 2L8 21q-2 1-2-1Z',
  pause:'M6 4h4v16H6zm8 0h4v16h-4z',
  clock:'M21.5 12a9.5 9.5 0 1 1-19 0 9.5 9.5 0 1 1 19 0M12 6v6l4 2',
  pulse:'M1 12h5l3-9 5 18 3-9h6',
  note:'M9 17V5l12-2v12M9 17.5a3.5 2.8 0 1 1-7 0 3.5 2.8 0 1 1 7 0M21 15.5a3.5 2.8 0 1 1-7 0 3.5 2.8 0 1 1 7 0M9 9l12-2',
  hold:'M3 8a3 3 0 0 1 3-3h12a3 3 0 1 1 0 6H6a3 3 0 0 1-3-3ZM3 17h6m6 0h6',
  trophy:'M6 3h12v6a6 6 0 0 1-12 0ZM6 5H2q0 7 5 7m11-7h4q0 7-5 7m-5 3v5m-5 1h10',
  chart:'M4 20v-6m5 6V8m6 12V4m5 16v-9',
  search:'M17.5 10.3a7.3 7.3 0 1 1-14.6 0 7.3 7.3 0 1 1 14.6 0ZM16 16l5 5',
  sort:'M9 4h12M9 9h9M9 14h6M4 4v16m-3-3 3 3 3-3',
  down:'M6 9l6 6 6-6',
  back:'M21 12H3m8-8-8 8 8 8',
  sliders:'M3 7h3m5 0h10M3 17h10m5 0h3M11 7a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0m7 10a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0',
  shuffle:'M3 6h3c5 0 7 12 12 12h3m-3-3 3 3-3 3M3 18h3q2 0 4-3m4-6q2-3 4-3h3m-3-3 3 3-3 3',
  speed:'M3 18a10 10 0 1 1 18 0M12 14l5-6m-3 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
  piano:'M3 5h18v14H3zM9 5v14m6-14v14M8 5v7h2V5m4 0v7h2V5',
  star:'M12 2l3.1 6.5 7.1 1-5.1 5 1.2 7L12 18l-6.3 3.5 1.2-7-5.1-5 7.1-1Z'
};
function icon(name) {
  const solid = ['play','pause','star','skip'].includes(name);
  return `<i aria-hidden="true"><svg viewBox="0 0 24 24" fill="${solid?'currentColor':'none'}" stroke="currentColor"
    stroke-width="${solid ? .8 : 2}" stroke-linecap="round" stroke-linejoin="round"><path d="${paths[name]}"/></svg></i>`;
}
$$('[data-icon]').forEach(node => node.outerHTML = icon(node.dataset.icon));
$('#fullscreen').onclick = async () => {
  try {
    if (document.fullscreenElement) await document.exitFullscreen();
    else if (matchMedia('(display-mode: fullscreen)').matches) message('Already in fullscreen','Press F11 to exit fullscreen.');
    else await document.documentElement.requestFullscreen();
  } catch { message('Fullscreen','Press F11 to toggle fullscreen.'); }
};
function updateScreen() {
  const full = !!document.fullscreenElement || (matchMedia('(display-mode: fullscreen)').matches);
  const button = $('#fullscreen');
  button.innerHTML = icon(full ? 'shrink' : 'expand');
  button.title = document.fullscreenElement ? 'Exit fullscreen (Esc)' : full ? 'Exit fullscreen (F11)' : 'Fullscreen (F11)';
  button.setAttribute('aria-label',button.title);
}
document.onfullscreenchange = updateScreen;
updateScreen();
const pad = value => String(value).padStart(2, '0');
const duration = seconds => Math.floor(seconds/60) + ':' + pad(Math.floor(seconds%60));
function clock() {
  const now = new Date();
  $('time').textContent = pad(now.getHours()) + ':' + pad(now.getMinutes());
}
clock();
setInterval(clock, 15000);

const rail = $('#rail'), audio = $('audio'), query = $('#query'), pop = $('#pop'), dialog = $('dialog');
let preferred = songs[3];
let current = preferred, chart = current.charts[1], results = songs;
let tab = 'library', keys = 0, sort = 'Default order', byTime = false;
let rate = 1, dim = 22, previewOn = false, lastSong, switchTimer;
const mods = new Set(), randomHistory = [], visited = new Set();
const charts = song => song.charts.filter(([k]) => !keys || k === keys);
const colour = stars => stars < 2.6 ? '#67e3bc' : stars < 4 ? '#75caff' : stars < 5.3 ? '#ff84af' : stars < 6.5 ? '#c59aff' : '#ff996d';
const rank = grade => grade ? `<em class="rank ${grade}">${grade}</em>` : '';
const pressed = (selector, test) => $$(selector).forEach(btn => btn.setAttribute('aria-pressed',test(btn)));

const rows = new Map(songs.map(song => {
  const row = document.createElement('div');
  row.className = 'set';
  row.innerHTML = `<button class="song">${cover(song.art)}
    <span class="equalizer" hidden><b></b><b></b><b></b></span>
    <span class="song-text"><strong>${song.title}</strong><small>${song.artist}</small></span>
    <span class="spread"></span></button><div class="diffs"></div>`;
  row.querySelector('.song').onclick = () => select(song);
  rail.append(row);
  return [song,row];
}));

function motion(node,frames,duration=450,delay=0) {
  if (document.body.classList.contains('still') || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  node.getAnimations().forEach(a=>a.cancel());
  node.animate(frames,{duration,delay,fill:'backwards',easing:'cubic-bezier(.19,1,.22,1)'});
}
for (let i=0;i<42;i++) {
  const star=document.createElement('span');
  star.style.cssText=`--x:${(i*23.35)%52}%;--y:${(i*17.29)%90}%;--size:${.18+(i%7)*.095}rem;--life:${2+i%5}s;--delay:-${i*.73}s`;
  $('#sky').append(star);
}

function updateCharts(diffs,list) {
  const signature=list.map(c=>c[2]).join();
  if (diffs.dataset.signature!==signature) {
    diffs.dataset.signature=signature;
    diffs.replaceChildren();
    for (const [index,item] of list.entries()) {
      const [k,name,stars,,,grade] = item;
      const btn = document.createElement('button');
      btn.className = 'chart';
      btn.style.cssText=`--color:${colour(stars)};--index:${index}`;
      const meter = Array.from({length:10},(_,bar)=>`<b class="${bar<Math.round(stars)?'on':''}" style="--bar:${bar}"></b>`).join('');
      btn.innerHTML = `<span class="rating">${icon('star')}${stars.toFixed(2)}</span>
        <span class="keytype">${icon('piano')}${k}K</span><strong>${name}</strong>
        <span class="meter" aria-hidden="true">${meter}</span>${rank(grade)}`;
      btn.onclick = () => select(current,item);
      diffs.append(btn);
    }
    diffs.insertAdjacentHTML('beforeend','<span class="pointer"></span>');
  }
  diffs.querySelectorAll('button').forEach((btn,i)=>btn.setAttribute('aria-pressed',list[i]===chart));
  const pointer=diffs.querySelector('.pointer');
  pointer.style.setProperty('--index',list.indexOf(chart));
  pointer.style.color=colour(chart[2]);
}

function showRows() {
  const centre = results.indexOf(current);
  rail.style.setProperty('--count',current ? charts(current).length : 0);
  for (const [song,row] of rows) {
    let offset = results.indexOf(song);
    row.hidden = offset === -1;
    if (row.hidden) continue;
    offset -= centre;
    if (results.length >= 6) {
      if (offset > results.length/2) offset -= results.length;
      if (offset < -results.length/2) offset += results.length;
    }
    if (row.dataset.offset===undefined && Math.abs(offset)<4) {
      motion(row.querySelector('.song'),[{opacity:0,translate:'9rem 0'},{opacity:1,translate:'0 0'}],640,80+Math.abs(offset)*65);
    }
    row.classList.toggle('wrap',Math.abs(Number(row.dataset.offset)-offset) > 3);
    row.dataset.offset = offset;
    row.style.setProperty('--offset',offset);
    row.style.setProperty('--below',Number(offset > 0));
    row.style.setProperty('--distance',Math.abs(offset));
    const active = current === song;
    row.classList.toggle('selected',active);
    row.querySelector('.song').setAttribute('aria-expanded',active);
    row.querySelector('.equalizer').hidden = !active;
    const list = charts(song);
    row.querySelector('.spread').innerHTML = list.map(c => `<span style="--color:${colour(c[2])}"></span>`).join('');
    const diffs = row.querySelector('.diffs');
    diffs.hidden=!active;
    if (active) updateCharts(diffs,list);
  }
}

function showScores() {
  const [,,,notes,,grade] = chart;
  $('#scoreOrder').innerHTML = icon(byTime?'history':'sort') + (byTime?'Recent':'Score');
  $('#scoreOrder').disabled = !grade;
  $('#scores').scrollTop=0;
  $('#scoreCount').textContent='';
  if (!grade) {
    $('#scores').innerHTML='<li class="notice">No scores yet</li>';
    return;
  }

  // Sample plays are relative to the selected chart, in chronological order.
  const base = (grade==='A' ? 912000 : 980000) + (notes*31 % 11831);
  const plays = [
    {day:'2w ago', score:base-124402, combo:.438},
    {day:'12d ago',score:base-92628,combo:.548},
    {day:'9d ago',score:base-108152,combo:.507},
    {day:'6d ago',score:base-65732,combo:.638},
    {day:'5d ago',score:base-59428,combo:.673},
    {day:'3d ago',score:base-33704,combo:.739},
    {day:'2d ago',score:base-42795,combo:.738},
    {day:'1d ago',score:base,combo:.962},
    {day:'5h ago',score:base-10943,combo:.891},
    {day:'2h ago',score:base-21530,combo:.854}
  ];
  $('#scoreCount').textContent=plays.length;
  if (byTime) plays.reverse();
  else plays.sort((a,b)=>b.score-a.score);
  $('#scores').innerHTML=plays.map(({day,score,combo})=>
    `<li class="score ${score===base?'record':''}">
      ${rank(score>950000?'S':score>=900000?'A':'B')}
      <b>${score.toLocaleString('en-US')}</b>
      <span>${(score/10000).toFixed(2)}%</span>
      <span>${Math.floor(notes*combo)}×</span>
      <small>${day}</small>
    </li>`).join('');
}
$('#scoreOrder').onclick=()=>{byTime=!byTime;showScores()};

function select(song, item) {
  const previousChart=chart;
  if (song) preferred = song;
  current = song;
  const list = song ? charts(song) : [];
  chart = item ?? (list.includes(chart) ? chart : list.find(c=>c[1]==='Insane') ?? list[Math.floor((list.length-1)/2)]);
  $('#empty').hidden = !!song;
  $('#info').hidden = $('#peek').hidden = !song;
  $('#start').disabled = !song;
  $('#random').disabled = $('#prevSong').disabled = $('#nextSong').disabled = results.length < 2;
  showRows();
  if (song !== lastSong) {
    motion($('#songInfo'),[{opacity:0,translate:'-4rem 0'},{opacity:1,translate:'0 0'}],550);
    lastSong = song;
    audio.pause();
    clearTimeout(switchTimer);
    switchTimer = setTimeout(() => {
      const backdrop = $('#backdrop');
      if (!song) { backdrop.replaceChildren(); return; }
      const art = document.createElement('div');
      art.className = 'wall';
      art.dataset.cover = song.art;
      art.innerHTML = cover(song.art);
      backdrop.append(art);
      while (backdrop.childElementCount > 2) backdrop.firstChild.remove();
      if (previewOn && song.clip) play();
    },75);
    if (song?.clip) audio.src = '../../../game/assets/audio/'+song.clip+'.ogg';
    else { audio.removeAttribute('src'); audio.load(); }
    $('#sample').hidden = !song;
    $('#listen').disabled = $('#seek').disabled = !song?.clip;
    drawWave(song?.clip);
    progress();
  } else if(previousChart!==chart) {
    motion($('#difficulty'),[{opacity:.25,translate:'0 .72rem'},{opacity:1,translate:'0 0'}],370);
  }
  if (!song) return;
  $('h2').textContent = song.title;
  $('h2').classList.toggle('long',song.title.length>11);
  $('#artist').textContent = song.artist;
  $('#mapper').innerHTML = icon('pen')+song.mapper;
  const [k,name,stars,notes,holds] = chart;
  $('#difficulty').innerHTML = `<span class="rating" style="--color:${colour(stars)}">${icon('star')}${stars.toFixed(2)}</span>${k}K · ${name}`;
  $('#like').setAttribute('aria-pressed',!!song.liked);
  const stats = [['clock',duration(Math.round(song.length/rate)),'','Length'],['pulse',+(song.bpm*rate).toFixed(1),'BPM','Tempo'],
    ['note',notes-holds,'TAP','TAP'],['hold',holds,'HOLD','HOLD']];
  $('#stats').innerHTML = stats.map(([name,value,unit,label]) =>
    `<span class="stat" title="${label}" aria-label="${label} ${value} ${unit}">${icon(name)}${value}<small>${unit}</small></span>`).join('');
  if(previousChart!==chart || !$('#scores').childElementCount) showScores();
}

function filter() {
  const words = query.value.trim().toLowerCase().split(/\s+/);
  results = (tab==='recent' ? recent : songs).filter(song => {
    if (tab==='liked' && !song.liked) return false;
    const list = charts(song);
    const text = [song.title,song.artist,song.mapper,...list.map(c=>c[1])].join(' ').toLowerCase();
    return list.length && words.every(word=>text.includes(word));
  });
  const best = song => charts(song).at(-1)[2];
  if (sort==='Title') results.sort((a,b)=>a.title.localeCompare(b.title,'en'));
  if (sort==='Difficulty') results.sort((a,b)=>best(a)-best(b));
  if (sort==='BPM') results.sort((a,b)=>a.bpm-b.bpm);
  if (sort==='Length') results.sort((a,b)=>a.length-b.length);
  visited.clear();
  pressed('[data-tab]',b=>b.dataset.tab===tab);
  pressed('[data-keys]',b=>Number(b.dataset.keys)===keys);
  $('#matches').textContent = query.value ? results.length : '';
  $('#matches').title=results.length+' songs';
  select(results.includes(preferred) ? preferred : results[0]);
}
query.oninput = filter;
$$('[data-tab]').forEach(btn=>btn.onclick=()=>{tab=btn.dataset.tab;filter()});
$$('[data-keys]').forEach(btn=>btn.onclick=()=>{keys=Number(btn.dataset.keys);filter()});
$('#reset').onclick=()=>{query.value='';tab='library';keys=0;filter()};
$('#like').onclick=()=>{current.liked=!current.liked;filter()};
function step(delta,difficulty=false) {
  if (!current) return;
  const list = difficulty ? charts(current) : results;
  const pos = list.indexOf(difficulty ? chart : current);
  const next = list[(pos+delta+list.length)%list.length];
  if (difficulty) select(current,next);
  else select(next);
}
function randomSong(back) {
  if (back) {
    while(randomHistory.length) {
      const song = randomHistory.pop();
      if (results.includes(song) && song!==current) return select(song);
    }
    return;
  }
  if (results.length < 2) return;
  visited.add(current);
  if (visited.size===results.length) { visited.clear();visited.add(current); }
  const choices = results.filter(song=>!visited.has(song));
  randomHistory.push(current);
  if (randomHistory.length>50) randomHistory.shift();
  select(choices[Math.floor(Math.random()*choices.length)]);
}
$('#random').onclick=e=>randomSong(e.shiftKey);

const carousel = $('#carousel');
let wheel = 0, wheelTime = 0, drag, swiped;
carousel.onwheel = e=>{
  e.preventDefault();
  if (e.timeStamp-wheelTime>160) wheel=0;
  wheelTime=e.timeStamp;
  wheel+=e.deltaMode ? e.deltaY*40 : e.deltaY;
  if (Math.abs(wheel)>=60) {step(Math.sign(wheel));wheel=0}
};
carousel.onpointerdown = e=>{drag=e.clientY;swiped=false};
carousel.onpointermove = e=>{
  if (drag===undefined || !e.buttons) return;
  const dist=drag-e.clientY;
  if (Math.abs(dist)>10) {swiped=true;carousel.setPointerCapture(e.pointerId)}
  if (Math.abs(dist)>Math.max(36,carousel.clientHeight*.11)) {
    step(Math.sign(dist));drag=e.clientY;
  }
};
carousel.onpointerup = carousel.onpointercancel = ()=>{drag=undefined};
carousel.addEventListener('click',e=>{if(swiped && e.detail)e.stopPropagation()},true);

$('#prevSong').onclick=()=>step(-1);
$('#nextSong').onclick=()=>step(1);
const wave = $('#wave svg');
function drawWave(clip) {
  const levels=envelopes[clip] || [];
  $('#wave').hidden=!levels.length;
  const bars=levels.map((h,i)=>
    `<rect x="${i*250/levels.length}" y="${18-h/2}" width="1.85" height="${h}" rx=".92"/>`
  ).join('');
  wave.innerHTML=bars+'<g class="progress">'+bars+'</g>';
}
audio.volume=.38;
function progress() {
  const fraction=audio.currentTime/(audio.duration||1);
  $('#seek').value=fraction*1000;
  wave.style.setProperty('--played',fraction*100+'%');
  $('#elapsed').textContent=current?.clip ? duration(audio.currentTime)+' / '+duration(audio.duration||0) : 'No preview';
}
$('#seek').oninput=e=>{if(audio.duration)audio.currentTime=e.target.value*audio.duration/1000};
audio.ontimeupdate=audio.onloadedmetadata=progress;
audio.onplay=audio.onpause=()=>{
  $('#listen').innerHTML=icon(audio.paused?'play':'pause');
  $('#listen').dataset.tip=audio.paused?'Preview  P':'Pause  P';
  $('#listen').setAttribute('aria-label',audio.paused?'Preview (P)':'Pause (P)');
  document.body.classList.toggle('playing',!audio.paused);
};
function play() {
  audio.playbackRate=rate;
  audio.play().catch(err=>{if(err.name!=='AbortError')$('#elapsed').textContent='Preview unavailable'});
}
$('#listen').onclick=()=>{
  if (!current?.clip) return;
  previewOn=audio.paused;
  if (previewOn) play(); else audio.pause();
};
function updateVolume() {
  $('[data-popup=volume]').innerHTML=icon(audio.muted||!audio.volume?'mute':'volume');
}

const popupOptions = {
  sort:['Default order','Title','Difficulty','BPM','Length'],
  speed:[.75,1,1.25,1.5],
  mods:['Mirror','Shuffle','No fail']
};
function openPopup(anchor) {
  const type=anchor.dataset.popup;
  if(pop.matches(':popover-open')) {pop.hidePopover();if(pop.dataset.type===type)return}
  pop.dataset.type=type;
  pop.replaceChildren();
  if (type==='volume') {
    pop.innerHTML=`<label>Preview volume<input type="range" aria-label="Preview volume" value="${audio.muted?0:audio.volume*100}"></label>`;
    pop.oninput=e=>{audio.muted=false;audio.volume=e.target.value/100;updateVolume()};
  } else if(type==='settings') {
    pop.innerHTML=`<label>Background dim<input type="range" value="${dim}" max="85"></label>
      <label>Reduce motion<input type="checkbox" ${document.body.classList.contains('still')?'checked':''}></label>`;
    pop.oninput=e=>{
      if(e.target.type==='range'){dim=e.target.value;document.body.style.setProperty('--dim',dim/100)}
      else document.body.classList.toggle('still',e.target.checked);
    };
  } else {
    for(const value of popupOptions[type]) {
      const button=document.createElement('button');
      button.textContent=type==='speed'?value.toFixed(2)+'×':value;
      button.setAttribute('aria-pressed',type==='mods'?mods.has(value):type==='sort'?value===sort:value===rate);
      button.onclick=()=>{
        if(type==='mods') {
          if(mods.has(value)) mods.delete(value);
          else {
            if(value==='Mirror')mods.delete('Shuffle');
            if(value==='Shuffle')mods.delete('Mirror');
            mods.add(value);
          }
          pressed('#pop button',b=>mods.has(b.textContent));
          anchor.innerHTML=icon('sliders')+(mods.size?'<b>'+mods.size+'</b>':'');
          return;
        }
        if(type==='sort')anchor.dataset.tip=button.textContent;
        else anchor.querySelector('span').textContent=button.textContent;
        if(type==='sort'){sort=value;filter()}
        else {rate=value;audio.playbackRate=rate;select(current)}
        pop.hidePopover();
      };
      pop.append(button);
    }
  }
  pop.showPopover();
  const box=anchor.getBoundingClientRect();
  pop.style.left=Math.max(8,Math.min(innerWidth-pop.offsetWidth-8,box.left+box.width/2-pop.offsetWidth/2))+'px';
  pop.style.top=(box.top>innerHeight/2?box.top-pop.offsetHeight-8:box.bottom+8)+'px';
}
$$('[data-popup]').forEach(btn=>btn.onclick=()=>openPopup(btn));
window.onresize=()=>{pop.hidePopover();updateScreen()};
function message(title,detail) {
  $('dialog h3').textContent=title;
  $('dialog p').textContent=detail;
  dialog.showModal();
}
$('dialog button').onclick=()=>dialog.close();
$('#start').onclick=()=>message(current.title,
  `${chart[0]}K · ${chart[1]}  ★ ${chart[2].toFixed(2)} · ${rate.toFixed(2)}×\n${[...mods].join(' · ')}\nGameplay is unavailable in this preview.`);
$('#back').onclick=()=>{
  if(tab!=='library'||keys||query.value) return $('#reset').click();
  previewOn=false;audio.pause();
  message('YOKKO Neko','Close this tab to exit the preview.');
};

function toggleArtwork() {
  if (!current) return;
  const viewing = document.body.classList.toggle('viewing');
  if (!viewing) $('#peek').blur();
  $('#peek').setAttribute('aria-pressed',viewing);
  $('#peek').setAttribute('aria-label',viewing?'Back to song select (Esc)':'View artwork (V)');
  for (const area of document.querySelectorAll('header,main,footer')) area.inert = viewing;
}
$('#peek').onclick=toggleArtwork;

let keyboardFocus = false;
document.addEventListener('pointerdown',()=>{keyboardFocus=false});
document.addEventListener('keydown',e=>{
  if (dialog.open || pop.matches(':popover-open') || e.isComposing || e.ctrlKey || e.altKey || e.metaKey) return;
  if (document.body.classList.contains('viewing')) {
    if (['Escape','Enter',' ','v','V'].includes(e.key)) {
      e.preventDefault();
      if(!e.repeat) toggleArtwork();
    }
    return;
  }
  if (e.target===query) {
    if (e.key==='Escape') {e.preventDefault();query.value='';filter();query.blur()}
    if (e.key==='Enter') query.blur();
    return;
  }
  if(e.target.type==='range'&&e.key.startsWith('Arrow'))return;
  if(e.target.id==='scores' && ['ArrowDown','ArrowUp'].includes(e.key))return;
  if(e.key==='Enter' && e.target.id==='peek') return;
  if(e.key==='Enter' && keyboardFocus && e.target.matches('button')) return;
  keyboardFocus = e.key==='Tab';
  const actions={
    ArrowDown:()=>step(1),ArrowUp:()=>step(-1),ArrowRight:()=>step(1,true),ArrowLeft:()=>step(-1,true),
    Enter:()=>$('#start').click(),Escape:()=>$('#back').click(),'/':()=>query.focus(),
    F1:()=>$('[data-popup=mods]').click(),F2:()=>randomSong(e.shiftKey),
    v:toggleArtwork,p:()=>$('#listen').click(),f:()=>{if(current)$('#like').click()},m:()=>{audio.muted=!audio.muted;updateVolume()}
  };
  const action=actions[e.key.length===1?e.key.toLowerCase():e.key];
  if (!action) return;
  e.preventDefault();
  if(e.key.startsWith('Arrow'))document.activeElement.blur();
  if(!e.repeat||e.key.startsWith('Arrow'))action();
});
filter();
