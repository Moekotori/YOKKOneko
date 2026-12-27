import { apply, dimensions, fit, parse } from './layout.js';

const templates = {
    song: '<div class="key-count"></div><div class="track"><small class="artist"></small><b class="title"></b><div class="difficulty"></div></div>',
    score: '<div class="line"><small class="mode"></small><small class="rate"></small></div><div class="points"></div><div class="line grade"><b class="accuracy"></b><span class="combo"></span><span class="miss"></span></div>',
    curve: '<div class="line"><small class="curve-name"></small><span class="time"></span></div><div class="graph"><div class="bars"></div><i class="needle"></i></div>',
    keys: '<div class="line"><b class="speed"></b><small class="hands"></small></div><div class="caps"></div>',
    timing: '<div class="line"><b class="ur"></b><small class="offset"></small></div><div class="error"><i></i></div><div class="line"><small class="early"></small><small class="late"></small></div>',
    target: '<div class="line"><small>MAX ACC</small><small class="goal"></small><small class="target-name"></small></div><div class="line goal-values"><b class="max-acc"></b><b class="target-acc"></b><b class="margin"></b></div>',
    run: '<div class="line"><small>SESSION</small><small>ATTEMPT</small><small>BEST ACC</small></div><div class="line run-values"><b class="duration"></b><b class="attempt"></b><b class="best"></b></div>'
};
const clock = ms => {
    const seconds = Math.max(0, Math.floor(ms / 1000));
    return Math.floor(seconds / 60) + ':' + String(seconds % 60).padStart(2, '0');
};
const percent = v => v == null ? '—' : v.toFixed(2) + '%';
const signed = (v, decimals) => v == null ? '—' : (v > 0 ? '+' : '') + v.toFixed(decimals);
const frames = { playing: 'LIVE', paused: 'PAUSED', results: 'RESULT' };

// Chart strings only ever enter textContent. Both the studio and browser
// source use these very same elements, sizes and formatting.
export function mount(canvas) {
    const parts = {};
    for (const [name, html] of Object.entries(templates)) {
        const el = document.createElement('section');
        el.dataset.widget = name;
        el.className = 'widget ' + name;
        el.style.width = dimensions[name][0] + 'px';
        el.style.height = dimensions[name][1] + 'px';
        el.innerHTML = html;
        canvas.append(el);
        parts[name] = el;
    }
    const nodes = Object.fromEntries(Array.from(canvas.querySelectorAll('.widget [class]'), el => [el.classList[0], el]));
    const set = (name, value) => {
        const node = nodes[name];
        if (node.textContent !== value) node.textContent = value;
    };
    let generation, edge = 0, lastCurve = '', lanes = [];
    const pressedUntil = [];
    const buildLanes = count => {
        nodes.caps.replaceChildren();
        lanes = [];
        nodes.caps.classList.toggle('dense', count > 10);
        for (let i = 0; i < count; i++) {
            const cap = document.createElement('div');
            cap.className = 'cap';
            cap.innerHTML = '<i></i><b></b>';
            if (2 * i + 1 === count) cap.classList.add('center');
            nodes.caps.append(cap);
            lanes.push(cap);
        }
    };
    function render(data) {
        const { song, play, keys, timing, training, curve } = data;
        canvas.classList.toggle('blank', !song || !play || !frames[data.state]);
        if (!song || !play) return;
        if (generation !== data.generation || lanes.length !== song.keys) {
            generation = data.generation;
            edge = 0;
            pressedUntil.length = 0;
            buildLanes(song.keys);
        }
        set('key-count', song.keys + 'K');
        set('artist', song.artist);
        set('title', song.title);
        set('difficulty', song.difficulty + (song.mods ? '   ·   ' + song.mods : ''));
        set('mode', (play.failed ? 'FAILED' : frames[data.state]) +
            (play.mode === 'auto' ? '   /   AUTO' : play.mode === 'replay' ? '   /   REPLAY' : ''));
        set('rate', play.rate.toFixed(2) + '×');
        set('points', String(play.score).padStart(7, '0'));
        set('accuracy', percent(play.accuracy));
        set('combo', play.combo + '×');
        set('miss', play.hits.miss + ' MISS');
        const end = curve?.endMs || play.endMs;
        const progress = Math.min(1, Math.max(0, play.chartMs / Math.max(1, end)));
        set('time', clock(Math.min(end, play.chartMs)) + '   /   ' + clock(end));
        set('curve-name', curve ? curve.metric.toUpperCase() : 'PROGRESS');
        const fingerprint = curve?.values.join(',') || '';
        if (lastCurve !== fingerprint) {
            lastCurve = fingerprint;
            nodes.bars.replaceChildren(...(curve?.values || []).map(value => {
                const bar = document.createElement('i');
                bar.style.height = Math.max(4, value) + '%';
                return bar;
            }));
        }
        nodes.graph.style.setProperty('--progress', progress * 100 + '%');
        set('speed', keys.kps + ' KPS');
        set('hands', 'L ' + keys.left + (song.keys % 2 ? '   C ' + keys.center : '') + '   R ' + keys.right + '     ↑ ' + keys.peak);
        const now = performance.now();
        for (const press of keys.edges) {
            if (press.id > edge && press.counted && keys.timeMs - press.timeMs < 100)
                pressedUntil[press.lane] = now + 68;
        }
        edge = keys.edgeCount;
        keys.lanes.forEach((load, i) => {
            const cap = lanes[i];
            const lit = data.state === 'playing' && ((keys.downMask & (1 << i)) || now < pressedUntil[i]);
            cap.classList.toggle('down', Boolean(lit));
            cap.firstChild.style.height = Math.min(100, load.kps * 100 / Math.max(8, load.peak)) + '%';
            if (cap.lastChild.textContent !== String(load.kps)) cap.lastChild.textContent = load.kps;
        });
        set('ur', (timing.recentUr?.toFixed(1) ?? '—') + ' UR');
        set('offset', signed(timing.meanMs, 1) + ' ms');
        const both = timing.early + timing.late;
        const early = both ? Math.round(100 * timing.early / both) : 50;
        nodes.error.firstChild.style.width = early + '%';
        set('early', 'EARLY  ' + (both ? early + '%' : '—'));
        set('late', (both ? 100 - early + '%' : '—') + '  LATE');
        set('max-acc', percent(play.ceiling));
        set('goal', training.source === 'Dan' ? 'DAN' : 'TARGET');
        set('target-name', training.invalid ? 'VOID' : 'MARGIN');
        set('target-acc', percent(training.target));
        set('margin', signed(training.margin, 2));
        nodes.margin.classList.toggle('lost', training.margin < 0 || Boolean(training.invalid));
        parts.run.classList.toggle('absent', play.mode !== 'manual');
        set('duration', clock(training.playedMs ?? 0));
        set('attempt', '#' + (training.attempts ?? 0));
        set('best', percent(training.bestAccuracy));
    }
    return { parts, render };
}

export function connect(receive, status = () => {}) {
    let stopped = false, retry, socket;
    const open = () => {
        socket = new WebSocket('ws://' + location.host + '/ws/v1?hz=30');
        socket.onopen = () => status(true);
        socket.onmessage = event => receive(JSON.parse(event.data));
        socket.onclose = () => {
            if (stopped) return;
            status(false);
            receive({state: 'idle'});
            retry = setTimeout(open, 1200);
        };
    };
    open();
    return () => { stopped = true; clearTimeout(retry); socket.close(); };
}

const output = document.querySelector('#output');
if (output) {
    output.className = 'surface blank';
    const scene = mount(output);
    apply(output, parse(location.search));
    fit(document.body, output);
    const stop = connect(scene.render);
    addEventListener('pagehide', stop, { once: true });
}
