const $ = id => document.getElementById(id);
let token = sessionStorage.getItem('e_token');
let socket, themes = [], active = '', backgroundStyle = 'Galaxy', editing = false;
const backgrounds = [
  ['Solid','لون سادة','linear-gradient(135deg,#272237,#11101d)'],
  ['Midnight','ليل داكن','linear-gradient(135deg,#242438,#080a13)'],
  ['Galaxy','مجرة','linear-gradient(135deg,#472569,#0c0a1b)'],
  ['Aurora','أورورا','linear-gradient(135deg,#0d4e59,#2f194f)'],
  ['Blue Glass','زجاج أزرق','linear-gradient(135deg,#245482,#0a1830)'],
  ['Sunset','غروب','linear-gradient(135deg,#7b3254,#25102c)'],
  ['Neon','نيون','linear-gradient(135deg,#0d303b,#100a1f)'],
  ['Halloween','هالوين','linear-gradient(135deg,#3b1a38,#0f0a14)'],
  ['Winter','شتوي','linear-gradient(135deg,#15374b,#081221)'],
  ['Liquid Glass','زجاج سائل','linear-gradient(135deg,rgba(116,191,226,.75),rgba(20,43,73,.85))']
];

async function api(path, method='GET', body) {
  const response = await fetch('/api/'+path, {method, headers:{'Content-Type':'application/json',Authorization:'Bearer '+token}, body:body?JSON.stringify(body):undefined});
  if (!response.ok) {
    let detail = '';
    try { detail = (await response.json()).error || ''; } catch {}
    const error = new Error(detail || `تعذر تنفيذ الطلب (${response.status})`);
    error.status = response.status;
    throw error;
  }
  return response.status === 204 ? null : response.json();
}

function showDashboard() {
  $('pairing').hidden = !!token; $('dashboard').hidden = !token;
  $('connection').textContent = token ? 'متصل' : 'غير متصل';
  $('connection').classList.toggle('online', !!token);
  if (token) { refresh(); loadThemes(); connect(); }
}

function forgetToken() {
  token = null; sessionStorage.removeItem('e_token');
  if (socket) { socket.onclose = null; socket.close(); }
  showDashboard();
}

async function refresh() {
  try { update(await api('state')); }
  catch (error) { if (error.status === 401) forgetToken(); else { $('connection').textContent='إعادة الاتصال'; setTimeout(refresh,3000); } }
}

function update(state) {
  $('cpu').textContent = Math.round(state.cpu||0)+'%';
  $('ram').textContent = Math.round(state.ram||0)+'%';
  $('battery').textContent = state.batteryLabel || 'لا توجد بطارية';
  $('now-playing').textContent = state.mediaTitle ? (state.mediaTitle + (state.mediaArtist ? ' — '+state.mediaArtist : '')) : 'لا توجد أغنية نشطة';
  $('timer-label').textContent = state.timerLabel || '00:00';
  $('call-app').value = state.callApp || 'Teams';
  $('preview-time').textContent = state.clock||'';
  const gamingButton = document.querySelector('[data-command="game.toggle"]');
  gamingButton?.setAttribute('aria-pressed', String(!!state.gamingMode));
  gamingButton?.classList.toggle('enabled', !!state.gamingMode);
  $('gaming-indicator').textContent = state.gamingMode ? 'وضع اللعب مفعّل' : 'وضع اللعب متوقف';
  $('sync-time').textContent = 'آخر مزامنة: '+new Date().toLocaleTimeString('ar-EG');
  renderDeviceMessages(state.messages || []);
  if (!editing) {
    $('background').value = '#'+state.background.slice(-6);
    $('accent').value = '#'+state.accent.slice(-6);
    $('width').value = state.islandWidth;
    $('opacity').value = state.islandOpacity;
    backgroundStyle = state.backgroundStyle || 'Solid';
  }
  active = state.preset;
  renderThemes(); renderBackgrounds(); preview();
}

function renderDeviceMessages(messages) {
  const list = $('device-messages');
  if (!list) return;
  list.replaceChildren();
  for (const item of messages) {
    const row = document.createElement('div');
    row.className = 'message' + (item.source === 'PHONE' ? ' me' : '');
    const source = document.createElement('strong');
    source.textContent = item.source + ' · ' + item.time;
    const body = document.createElement('span');
    body.textContent = item.text;
    row.append(source, body);
    list.append(row);
  }
  list.scrollTop = list.scrollHeight;
}

function connect() {
  if (socket) { socket.onclose = null; socket.close(); }
  socket = new WebSocket('ws://'+location.host+'/ws?token='+encodeURIComponent(token));
  socket.onmessage = event => update(JSON.parse(event.data));
  socket.onclose = () => { if (token) setTimeout(connect,3000); };
}

async function loadThemes() {
  try { const result = await api('themes'); themes = result.themes; active = result.active; renderThemes(); }
  catch (error) { $('design-result').textContent = error.message; }
}

function renderThemes() {
  for (const [id, items] of [['theme-grid',themes.filter(t=>t.builtIn)],['saved-grid',themes.filter(t=>!t.builtIn)]]) {
    const grid = $(id); grid.replaceChildren();
    if (id==='saved-grid') $('theme-count').textContent = `${items.length} / 32`;
    if (!items.length) { const empty=document.createElement('div'); empty.className='empty'; empty.textContent='لسه ما حفظتش تصاميم خاصة.'; grid.append(empty); }
    for (const theme of items) {
      const card=document.createElement('div'); card.className='theme-card'+(active===theme.name?' active':'');
      const main=document.createElement('button'); main.className='theme-main'; main.type='button'; main.title='تطبيق '+theme.name;
      const swatch=document.createElement('span'); swatch.className='swatch'; swatch.style.background=backgrounds.find(x=>x[0]===theme.backgroundStyle)?.[2] || theme.background;
      swatch.style.setProperty('--accent',theme.accent);
      const name=document.createElement('span'); name.className='theme-name'; name.textContent=theme.name;
      main.append(swatch,name); main.onclick=()=>applyTheme(theme); card.append(main);
      if (!theme.builtIn) { const del=document.createElement('button'); del.type='button'; del.className='delete'; del.textContent='×'; del.title='حذف التصميم'; del.onclick=()=>deleteTheme(theme); card.append(del); }
      grid.append(card);
    }
  }
}

async function applyTheme(theme) {
  try { editing=false; update(await api('themes/'+encodeURIComponent(theme.id)+'/apply','POST')); $('design-result').textContent='تم تطبيق '+theme.name; }
  catch (error) { $('design-result').textContent=error.message; }
}

async function deleteTheme(theme) {
  if (!confirm('حذف التصميم «'+theme.name+'»؟')) return;
  try { await api('themes/'+encodeURIComponent(theme.id),'DELETE'); await loadThemes(); $('design-result').textContent='تم حذف التصميم'; }
  catch (error) { $('design-result').textContent=error.message; }
}

function renderBackgrounds() {
  const grid=$('background-grid'); grid.replaceChildren();
  for (const [id,label,css] of backgrounds) {
    const button=document.createElement('button'); button.type='button';
    button.className='background-choice'+(backgroundStyle===id?' active':'');
    button.style.setProperty('--bg',css); button.textContent=label;
    button.onclick=()=>{ backgroundStyle=id; editing=true; renderBackgrounds(); preview(); };
    grid.append(button);
  }
}

function preview() {
  const pill=$('island-preview');
  pill.style.background=backgrounds.find(x=>x[0]===backgroundStyle)?.[2] || $('background').value;
  if (backgroundStyle==='Solid') pill.style.background=$('background').value;
  pill.style.borderColor=$('accent').value;
  pill.style.width=Math.min(100,+$('width').value/650*100)+'%';
  pill.style.opacity=$('opacity').value;
  pill.querySelector('i').style.background=$('accent').value;
  $('width-value').textContent=$('width').value+' px';
  $('opacity-value').textContent=Math.round($('opacity').value*100)+'%';
}

async function applyEditor() {
  const result=await api('theme','POST',{
    background:'#EB'+$('background').value.slice(1), accent:'#FF'+$('accent').value.slice(1),
    width:+$('width').value, opacity:+$('opacity').value, backgroundStyle
  });
  editing=false; update(result); return result;
}

$('pair-form').onsubmit=async event=>{
  event.preventDefault();
  try {
    const response=await fetch('/api/pair',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({code:$('code').value})});
    if (!response.ok) throw Error(response.status===429?'محاولات كثيرة. حاول بعد دقيقة.':'الرمز غير صحيح أو انتهت صلاحيته.');
    token=(await response.json()).token; sessionStorage.setItem('e_token',token);
    $('pair-error').textContent=''; showDashboard();
  } catch(error) { $('pair-error').textContent=error.message; }
};

document.querySelectorAll('nav button').forEach(button=>button.onclick=()=>{
  document.querySelectorAll('nav button').forEach(item=>item.classList.remove('active'));
  button.classList.add('active');
  document.querySelectorAll('.tab').forEach(tab=>tab.hidden=tab.id!==button.dataset.tab);
});

['background','accent','width','opacity'].forEach(id=>$(id).oninput=()=>{ editing=true; preview(); });
$('apply').onclick=async()=>{ try { await applyEditor(); $('design-result').textContent='تم تطبيق التعديل على الكمبيوتر'; } catch(error) { $('design-result').textContent=error.message; } };
$('save-theme-form').onsubmit=async event=>{
  event.preventDefault();
  try { await applyEditor(); await api('themes','POST',{name:$('theme-name').value.trim()}); $('theme-name').value=''; await loadThemes(); $('design-result').textContent='تم حفظ تصميمك'; }
  catch(error) { $('design-result').textContent=error.message; }
};

document.querySelectorAll('[data-command]').forEach(button=>button.onclick=async()=>{
  if (button.dataset.command==='system.lock' && !confirm('قفل شاشة الكمبيوتر الآن؟')) return;
  if (button.dataset.command==='call.camera' && !confirm('تبديل الكاميرا في تطبيق المكالمة الآن؟ تأكد من حالتها داخل التطبيق.')) return;
  try {
    $('command-result').textContent=(await api('command','POST',{id:button.dataset.command})).result;
    if (button.dataset.command === 'game.toggle') await refresh();
  }
  catch(error) { $('command-result').textContent=error.message; }
});
$('call-app').onchange=async()=>{ try { update(await api('call-app','POST',{app:$('call-app').value})); } catch(error) { $('command-result').textContent=error.message; } };
document.querySelectorAll('[data-timer]').forEach(button=>button.onclick=async()=>{
  try { update(await api('timer','POST',{action:'start',minutes:+button.dataset.timer})); }
  catch(error) { $('command-result').textContent=error.message; }
});
$('timer-pause').onclick=async()=>{ try { update(await api('timer','POST',{action:'pause'})); } catch(error) { $('command-result').textContent=error.message; } };
$('timer-reset').onclick=async()=>{ try { update(await api('timer','POST',{action:'reset'})); } catch(error) { $('command-result').textContent=error.message; } };
$('timer-custom-start').onclick=async()=>{
  const minutes = Number($('timer-custom').value);
  if (!Number.isInteger(minutes) || minutes < 1 || minutes > 120) { $('command-result').textContent='اختار وقتًا من 1 إلى 120 دقيقة.'; return; }
  try { update(await api('timer','POST',{action:'start',minutes})); $('command-result').textContent=`بدأ مؤقت ${minutes} دقيقة.`; }
  catch(error) { $('command-result').textContent=error.message; }
};

$('chat-form').onsubmit=async event=>{
  event.preventDefault(); const text=$('chat-input').value; addMessage(text,true); $('chat-input').value='';
  try { addMessage((await api('chat','POST',{text})).reply,false); }
  catch(error) { addMessage(error.message,false); }
};
function addMessage(text,me) { const message=document.createElement('div'); message.className='message'+(me?' me':''); message.dir='auto'; message.textContent=text; $('chat-messages').append(message); $('chat-messages').scrollTop=$('chat-messages').scrollHeight; }
$('message-form').onsubmit=async event=>{
  event.preventDefault();
  const text=$('message-input').value.trim();
  if (!text) return;
  try { await api('messages','POST',{text}); $('message-input').value=''; $('message-error').textContent=''; await refresh(); }
  catch(error) { $('message-error').textContent=error.message; }
};
$('disconnect').onclick=async()=>{ try { await api('revoke','POST'); } catch {} forgetToken(); };
showDashboard();
