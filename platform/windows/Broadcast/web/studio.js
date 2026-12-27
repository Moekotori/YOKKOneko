import { apply, fit, parse, place, preset, query, widgets } from './layout.js';
import { mount, connect } from './overlay.js';
import { t } from './language.js';
import { sample, backdrop } from './sample.js';

const get = id => document.getElementById(id);
document.querySelectorAll('[data-t]').forEach(el => el.textContent = t(el.dataset.t));
document.title = 'YOKKO Neko · ' + t('heading');
const storage = 'neko.stream.v1';
let saved;
try { saved = localStorage.getItem(storage); } catch { /* OBS may disable storage. */ }
let config = parse(new URLSearchParams(location.search).has('mode') ? location.search : saved || '');
const canvas = get('preview');
const scene = mount(canvas);
const frame = document.querySelector('.frame');
fit(frame, canvas);
let selected = 'song', source = '4', live = { state:'idle' }, keyCount;
const modes = {}, picks = {}, checks = {}, colors = {};
get('ws').value = 'ws://' + location.host + '/ws/v1';

function display() {
    const data = source === 'live' ? live : sample(+source);
    const keys = data.song?.keys || 4;
    if (keyCount !== keys) {
        keyCount = keys;
        backdrop(get('lanes'), keys);
        get('lanes').hidden = ![4, 7].includes(keys);
    }
    scene.render(data);
    get('waiting').hidden = Boolean(data.song);
}
function setSource(next) {
    source = next;
    for (const item of get('source').children)
        item.setAttribute('aria-pressed', item.value === source);
    get('help').textContent = t(source === 'live' ? 'actual' : 'preview');
    display();
}
for (const item of get('source').children) item.onclick = () => setSource(item.value);
get('background').onchange = e => frame.classList.toggle('clear', !e.target.checked);
const stop = connect(data => {
    live = data;
    if (source === 'live') display();
}, online => {
    get('connection').textContent = t(online ? 'online' : 'offline');
    get('connection').classList.toggle('online', online);
    get('waiting').textContent = t(online ? 'waiting' : 'offline');
});
addEventListener('pagehide', stop, { once: true });

function refresh(save = true) {
    apply(canvas, config);
    for (const [mode, button] of Object.entries(modes))
        button.setAttribute('aria-pressed', mode === config.mode);
    for (const id of widgets) {
        picks[id].setAttribute('aria-pressed', id === selected);
        checks[id].checked = config.items[id][3];
        scene.parts[id].classList.toggle('selected', id === selected);
    }
    for (const [color, button] of Object.entries(colors))
        button.setAttribute('aria-pressed', color === config.accent);
    get('custom').value = '#' + config.accent;
    get('scale').value = config.items[selected][2];
    get('size').value = get('scale').value + '%';
    get('opacity').value = config.opacity;
    get('alpha').value = config.opacity + '%';
    const encoded = query(config);
    get('url').value = location.origin + '/overlay?' + encoded;
    get('open').href = get('url').value;
    if (save) {
        try { localStorage.setItem(storage, encoded); } catch { /* The URL still carries all edits. */ }
    }
}
function move(x, y, scale) {
    config.items[selected] = place(selected, [x, y, scale, config.items[selected][3]]);
}
function button(parent, label) {
    const el = document.createElement('button');
    el.textContent = label;
    parent.append(el);
    return el;
}
for (const mode of ['stage','bottom','analysis']) {
    const el = button(document.querySelector('.modes'), t(mode));
    el.className = mode;
    el.prepend(document.createElement('i'));
    el.onclick = () => { config = { ...preset(mode), accent:config.accent, opacity:config.opacity }; refresh(); };
    modes[mode] = el;
}
get('reset').onclick = () => { config = preset(config.mode); refresh(); };
for (const id of widgets) {
    const row = document.createElement('div');
    get('list').append(row);
    picks[id] = button(row, t(id));
    const check = document.createElement('input');
    check.type = 'checkbox';
    check.setAttribute('aria-label', t(id));
    row.append(check);
    checks[id] = check;
    picks[id].onclick = () => { selected = id; refresh(false); };
    check.onchange = () => { selected = id; config.items[id][3] = check.checked; refresh(); };
    const el = scene.parts[id];
    el.tabIndex = 0;
    el.setAttribute('aria-label', t(id));
    el.onfocus = () => { selected = id; refresh(false); };
    let drag;
    el.onpointerdown = e => {
        if (!e.isPrimary || e.button !== 0) return;
        e.preventDefault();
        el.focus({preventScroll:true});
        el.setPointerCapture(e.pointerId);
        const [x, y, scale] = config.items[id];
        drag = {x, y, scale, left:e.clientX, top:e.clientY, factor:1920 / canvas.getBoundingClientRect().width};
    };
    el.onpointermove = e => {
        if (!drag || !el.hasPointerCapture(e.pointerId) || selected !== id) return;
        move(drag.x + (e.clientX - drag.left) * drag.factor, drag.y + (e.clientY - drag.top) * drag.factor, drag.scale);
        apply(canvas, config);
    };
    el.onlostpointercapture = () => { drag = null; refresh(); };
    el.onkeydown = e => {
        const delta = {ArrowLeft:[-1,0], ArrowRight:[1,0], ArrowUp:[0,-1], ArrowDown:[0,1]}[e.key];
        if (!delta) return;
        e.preventDefault();
        const [x,y,scale] = config.items[id];
        const step = e.shiftKey ? 10 : 1;
        move(x + delta[0] * step, y + delta[1] * step, scale);
        refresh();
    };
}
for (const hex of ['ff90b7','ffbb72','7be4c9','8abaff','b89cff','f5f5ff']) {
    const el = button(get('colors'), '');
    el.setAttribute('aria-label', '#' + hex);
    el.style.backgroundColor = '#' + hex;
    el.onclick = () => { config.accent = hex; refresh(); };
    colors[hex] = el;
}
get('custom').setAttribute('aria-label', t('color'));
get('custom').oninput = e => { config.accent = e.target.value.slice(1); refresh(); };
get('opacity').oninput = e => { config.opacity = +e.target.value; refresh(); };
get('scale').oninput = e => {
    const [x,y] = config.items[selected];
    move(x, y, +e.target.value);
    refresh();
};
let timeout;
async function copy(input) {
    clearTimeout(timeout);
    try {
        await navigator.clipboard.writeText(input.value);
        get('notice').textContent = t('copied');
    } catch {
        input.select();
        get('notice').textContent = t('select');
    }
    timeout = setTimeout(() => get('notice').textContent = '', 2600);
}
get('copy').onclick = () => copy(get('url'));
get('copyWs').onclick = () => copy(get('ws'));
setSource(source);
refresh(false);
