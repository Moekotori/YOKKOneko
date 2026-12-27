// Design coordinates are independent of OBS resolution and the player's HUD.
export const dimensions = {
    song: [470, 106], score: [416, 146], curve: [470, 94], keys: [470, 164],
    timing: [416, 108], target: [416, 100], run: [416, 92]
};
export const widgets = Object.keys(dimensions);
const defaults = {
    stage: [[46, 46], [1458, 46], [46, 168], [46, 870], [1458, 926], [1458, 208], [1458, 818]],
    bottom: [[42, 936], [1462, 895], [42, 826], [42, 646, 85, false], [1462, 770, 100, false],
        [1462, 650, 100, false], [1462, 542, 100, false]],
    analysis: [[45, 45, 94], [1440, 45], [45, 835], [45, 649], [1440, 835],
        [1440, 718], [1440, 610]]
};
export const clamp = (value, low, high) => Math.min(high, Math.max(low, Math.round(value)));
export function place(id, [x, y, scale = 100, show = true]) {
    const [w, h] = dimensions[id];
    const zoom = clamp(scale, 55, 155);
    return [clamp(x, 0, Math.floor(1920 - w * zoom / 100)), clamp(y, 0, Math.floor(1080 - h * zoom / 100)), zoom, Boolean(show)];
}
export function preset(name) {
    const mode = Object.hasOwn(defaults, name) ? name : 'stage';
    const items = {};
    widgets.forEach((id, i) => { items[id] = place(id, defaults[mode][i]); });
    return { mode, items, accent: 'ff90b7', opacity: 86 };
}
export function parse(query) {
    const q = new URLSearchParams(query);
    const config = preset(q.get('mode'));
    if (/^[0-9a-f]{6}$/i.test(q.get('ink'))) config.accent = q.get('ink');
    if (q.has('bg') && Number.isFinite(+q.get('bg'))) config.opacity = clamp(+q.get('bg'), 0, 100);
    for (const id of widgets) {
        const entry = q.get(id)?.split(',').map(Number);
        if (entry?.length === 4 && entry.every(Number.isFinite)) config.items[id] = place(id, entry);
    }
    return config;
}
export function query(config) {
    const q = new URLSearchParams({ mode: config.mode, ink: config.accent, bg: config.opacity });
    const original = preset(config.mode);
    for (const id of widgets) {
        const item = config.items[id];
        if (item.join() !== original.items[id].join()) q.set(id, item.map(Number).join(','));
    }
    return q.toString().replaceAll('%2C', ',');
}
export function apply(canvas, config) {
    canvas.style.setProperty('--accent', '#' + config.accent);
    canvas.style.setProperty('--alpha', config.opacity / 100);
    for (const id of widgets) {
        const [x, y, scale, show] = config.items[id];
        const el = canvas.querySelector('[data-widget="' + id + '"]');
        el.hidden = !show;
        el.style.transform = 'translate(' + x + 'px,' + y + 'px) scale(' + scale / 100 + ')';
    }
}
export function fit(container, canvas) {
    const resize = () => {
        const scale = Math.min(container.clientWidth / 1920, container.clientHeight / 1080);
        canvas.style.transform = 'translate(-50%,-50%) scale(' + scale + ')';
    };
    new ResizeObserver(resize).observe(container);
    resize();
}
