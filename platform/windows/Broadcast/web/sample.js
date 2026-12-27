// Preview only. The OBS source never imports sample data or the backdrop.
export function sample(count) {
    const values = Array.from({length:112}, (_, i) => Math.round(13 + Math.abs(
        Math.sin(i * .16) * 39 + Math.cos(i * .35) * 19 + Math.sin(i * 2.32) * 8) + (i > 71 && i < 95 ? 18 : 0)));
    const lanes = [5, 7, 4, 6, 3, 5, 7].slice(0, count).map((kps, i) => ({kps, peak: 9 + i % 3}));
    const sum = list => list.reduce((n, a) => n + a.kps, 0);
    const half = Math.floor(count / 2);
    return {
        state: 'playing', generation: -count,
        song: {title: 'Blue Signal', artist: 'YOKKO Neko', difficulty: 'Pulse', mods: '1.20×', keys: count},
        play: {chartMs: 84200, endMs: 156000, mode: 'manual', score: 756320, rate: 1.2, combo: 128, hits: {miss: 2}, accuracy: 98.65, ceiling: 99.27},
        training: {source: 'Personal', target: 98, margin: 1.27, attempts: 12, playedMs: 876000, bestAccuracy: 97.3},
        keys: {kps: sum(lanes), peak: 46, left: sum(lanes.slice(0,half)), right: sum(lanes.slice(-half)), center: count % 2 ? 6 : 0, lanes, edges: [], downMask: 5},
        timing: {recentUr: 78.2, meanMs: -4.3, early: 26, late: 35},
        curve: {metric:'pressure', endMs:156000, values}
    };
}

export function backdrop(container, count) {
    const labels = count === 4 ? ['D','F','J','K'] : ['S','D','F','SPACE','J','K','L'];
    container.replaceChildren(...labels.map((label,i) => {
        const lane = document.createElement('div');
        lane.className = label === 'SPACE' ? 'middle' : '';
        const key = document.createElement('span');
        key.textContent = label;
        lane.append(key);
        for (const [y, h] of [[6,1],[17,13],[29,1],[41,1],[49,1],[59,10],[72,1],[78,1]]) {
            if ((y + i * 3) % 7 > 1) continue;
            const note = document.createElement('i');
            note.classList.toggle('hold', h > 1);
            note.style.top = y + '%';
            note.style.height = h + '%';
            lane.append(note);
        }
        return lane;
    }));
}
