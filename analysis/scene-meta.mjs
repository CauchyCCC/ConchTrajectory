// Unity 6 serialized object index for local diagnostics. No textures, audio or sprites are decoded.
const align = (n, a) => Math.ceil(n / a) * a;

function readTable(b) {
  if (b.readUInt32BE(8) !== 22) throw new Error('Expected Unity serialized format 22');
  const base = Number(b.readBigUInt64BE(32));
  const length = Number(b.readBigUInt64BE(24));
  let p = b.indexOf(0, 48) + 1;
  const int = () => { p += 4; return b.readInt32LE(p - 4); };
  const string = () => { const end = b.indexOf(0, p); if (end < p) throw new Error('Truncated metadata'); const s = b.toString('utf8',p,end); p = end + 1; return s; };
  p += 4;
  if (!b[p++]) throw new Error('Type tree is required');
  const numTypes = int(), types = [], schemas = new Map();
  for (let i = 0; i < numTypes; i++) {
    const id = int();
    types.push(id);
    p += 3 + (id === 114 ? 32 : 16);
    const nodes = int(), size = int();
    if ([1,4,50,58,60,61,66,68,70,197,210].includes(id)) {
      const pool = p + nodes * 32, fields = [];
      function readName(at) {
        const v = b.readUInt32LE(at);
        if ((v >>> 31) === 1) return '#' + (v & 0x7fffffff);
        return b.toString('utf8', pool + v, b.indexOf(0, pool + v));
      }
      for(let n=0; n < nodes; ++n) {
        const off = p + 32 * n;
        fields.push({level:b[off+2], type:readName(off+4), field:readName(off+8), size:b.readInt32LE(off+12), aligned:!!(b.readUInt32LE(off+20)&0x4000)});
      }
      schemas.set(id, fields);
    }
    p += nodes * 32 + size;
    const dep = int(); p += dep * 4;
  }
  const objects = new Map();
  const total = int();
  if (total < 0 || total > 1000000) throw new Error('Bad object count');
  for (let i = 0; i < total; i++) {
    p = align(p, 4);
    const id = b.readBigInt64LE(p), start = Number(b.readBigUInt64LE(p+8)) + base;
    p += 16;
    const size = int(), type = types[int()];
    if (start + size > length) throw new Error('Object outside serialized file');
    objects.set(id, {id, type, bytes: b.subarray(start,start+size)});
  }
  const scripts = int();
  for (let i=0; i<scripts; ++i) p = align(p+4,4) + 8;
  const externals = [''];
  const numExt = int();
  for (let i=0; i<numExt; ++i) {
    string(); p += 20;
    externals.push(string().split('/').at(-1).toLowerCase());
  }
  return {objects, externals, length, schemas};
}

export function* tables(buffer) {
  // This build uses an LZ4-compressed directory followed by a single raw data block.
  if (buffer.toString('ascii',0,7) !== 'UnityFS' || buffer.readUInt32BE(40) !== 0x243)
    throw new Error('Unexpected UnityFS header');
  let start = align(48 + buffer.readUInt32BE(32), 16);
  while (start + 60 < buffer.length && buffer.readUInt32BE(start + 8) === 22) {
    const table = readTable(buffer.subarray(start));
    yield table;
    if (!table.length) throw new Error('Empty data');
    start = align(start + table.length, 16);
  }
}

export function label(obj) {
  if (!obj || obj.type !== 1) return '?';
  const b = obj.bytes;
  const p = 8 + 12 * b.readInt32LE(0);
  return b.toString('utf8',p+4,p+4+b.readInt32LE(p));
}
