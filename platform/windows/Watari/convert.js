// Keep image sampling, ZIP I/O and resource limits in the host.
const painter = {
    async paint(w, h, layers) {
        return host.Paint(w, h, JSON.stringify(layers));
    },
    async pixels(art, w = art.width, h = art.height) {
        if (!(w > 0 && h > 0 && w * h <= 16777216)) throw Error('Image size');
        const pixels = new Uint8ClampedArray(w * h * 4);
        host.Pixels(w, h, JSON.stringify([{ art, x: 0, y: 0, width: w, height: h }]), pixels.buffer);
        return pixels;
    },
    async average(art) {
        return Watari.mean(await this.pixels(art, Math.min(64, art.width), Math.min(64, art.height)));
    }
};

function finish(output) {
    for (const [name, data] of output.files) {
        if (typeof data === 'string') host.WriteText(name, data);
        else host.Write(name, data instanceof Blob ? data.id : data);
    }
}

async function exportSkin(json, target) {
    const skin = JSON.parse(json);
    const { layout, name, author } = skin;
    skin.judgements = new Map(skin.ratings.flatMap((value, i) => value ? [[Watari.RANKS[i], value]] : []));
    for (const digits of [skin.score, skin.combo]) {
        if (digits) digits.glyphs = new Map(Object.entries(digits.glyphs));
    }
    skin.extras = new Map(Object.entries(skin.extras));
    const sets = new Map();
    for (const { set, sound, id, extension } of skin.sounds) {
        if (!sets.has(set)) sets.set(set, new Map());
        sets.get(set).set(sound, { file: Blob.from(id), extension });
    }
    skin.sounds = Watari.soundsOf(sets, 'normal');
    const style = target === '.qs' || target === '.msp' ? 'tail' : 'lazer';
    const held = await Watari.withHolds(layout, style, painter, new Map(), target !== '.zip');
    skin.layouts = [held];
    const out = new Watari.Output(painter);
    const title = Watari.plain(name) || 'Skin';
    const creator = Watari.plain(author) || 'Unknown';
    switch (target) {
        case '.osk': await Watari.writeOsu(skin, title, creator, 0, out); break;
        case '.qs': await Watari.writeQuaver(skin, title, creator, out); break;
        case '.zip':
            await Watari.writeEtterna(skin, title, creator, out);
            for (const [path, text] of out.files) {
                if (path.endsWith('/metrics.ini'))
                    out.files.set(path, text.replace('[Global]', () => '[Global]\r\nName=' + title + '\r\nAuthor=' + creator));
            }
            break;
        case '.msz': await Watari.writeMalody(skin, title, creator, 0, out); break;
        case '.msp': await Watari.writeMalodyV(skin, held, title, creator, 0, out); break;
        default: throw Error('Unsupported target');
    }
    finish(out);
}

async function importMalody(json) {
    const files = JSON.parse(json).map((path, i) => ({
        path, read: async limit => Blob.from(host.Read(i, limit))
    }));
    const folder = new Watari.Folder(new Watari.Files(files), '');
    const counts = [...Watari.malodyScripts(folder).keys()].filter(k => k === 4 || k === 7);
    const skin = counts.length ? (await Watari.readMalody(folder, counts)).skin
        : Watari.isMalodyV(folder) && await Watari.readMalodyV(folder);
    if (!skin || typeof skin === 'string') return;
    skin.layouts = skin.layouts.filter(l => l.keys === 4 || l.keys === 7);
    if (!skin.layouts.length) return;
    const out = new Watari.Output(painter);
    await Watari.writeOsu(skin, Watari.plain(skin.name), Watari.plain(skin.author), 0, out);
    finish(out);
}
