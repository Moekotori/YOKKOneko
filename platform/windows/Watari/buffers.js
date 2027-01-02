// Minimal in-memory Web APIs used by Watari. Binary data stays in the worker's
// bounded store. Only a requested byte range crosses into the JS heap.
class Blob {
    constructor(parts) {
        if (!parts) return;
        const [view] = parts;
        this.id = host.StoreBytes(view.buffer.slice(view.byteOffset, view.byteOffset + view.byteLength));
        this.size = view.byteLength;
        this.offset = 0;
    }
    static from(id, size = host.Size(id), offset = 0) {
        return Object.assign(new Blob(), { id, size, offset });
    }
    slice(start, end) {
        return Blob.from(this.id, Math.max(0, Math.min(end, this.size) - start), this.offset + start);
    }
    async arrayBuffer() {
        const data = new ArrayBuffer(this.size);
        host.Copy(this.id, this.offset, data);
        return data;
    }
    async text() { return new TextDecoder().decode(await this.arrayBuffer()); }
    toJSON() { return this.id; }
}

class TextEncoder {
    encode(text) {
        const length = encodeURIComponent(text).replace(/%[0-9a-f]{2}/gi, '.').length;
        const bytes = new Uint8Array(length);
        host.Encode(text, bytes.buffer);
        return bytes;
    }
}
class TextDecoder {
    constructor(encoding = 'utf-8', options = {}) {
        this.gbk = encoding === 'gbk';
        this.fatal = Boolean(options.fatal);
    }
    decode(raw) {
        const bytes = ArrayBuffer.isView(raw) ? raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.byteLength) : raw;
        return host.Decode(bytes, this.gbk, this.fatal);
    }
}
