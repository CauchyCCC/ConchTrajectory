// Local, read-only metadata inspection for Windows 1.0.30000 and 1.1.33502 bundles.
// Reads object ids, owner names and references only. No asset payloads are exported.
import fs from 'node:fs';
import path from 'node:path';

const game = process.argv[2] || 'C:\\Program Files (x86)\\Steam\\steamapps\\common\\Hollow Knight Silksong';
const aa = path.join(game, 'Hollow Knight Silksong_Data', 'StreamingAssets', 'aa', 'StandaloneWindows64');
const targets = new Map();
const byScene = new Map();
import {tables, label} from './scene-meta.mjs';

for (const group of ['areacoral','areaarboriumareacoralareamemory','areacoralareamemory']) {
  const file = path.join(aa, 'localpoolprefabs_assets_' + group + '.bundle');
  const b = fs.readFileSync(file);
  const cab = b.toString('ascii',48,200).match(/CAB-[a-f0-9]{32}/i)?.[0].toLowerCase();
  if (!cab) throw new Error('Missing CAB directory record');
  for (const {objects} of tables(b)) {
    for (const obj of objects.values()) {
      const name = label(obj);
      if (!/^(Conch Projectile( Heavy( BT)?)?|Coral Flyer Throw Projectile)$/.test(name)) continue;
      const id = Buffer.alloc(8); id.writeBigInt64LE(obj.id);
      targets.set(name,{id,cab});
    }
  }
}
if (targets.size !== 4) throw new Error('Expected four projectile candidates, got ' + targets.size);

function inspect(file) {
  const b = fs.readFileSync(file);
  if (![...targets.values()].some(t => b.includes(t.id))) return;
  const report = new Set();
  for (const {objects,externals} of tables(b)) {
    for (const {type,bytes} of objects.values()) {
      if (type !== 114 || bytes.length < 12) continue;
      for (const [projectile,target] of targets) {
        const idx = externals.indexOf(target.cab);
        if (idx < 1) continue;
        const needle = Buffer.alloc(12); needle.writeInt32LE(idx); target.id.copy(needle,4);
        if (!bytes.includes(needle)) continue;
        const name = label(objects.get(bytes.readBigInt64LE(4)));
        const owner = name.replace(/ \(\d+\)$/, '');
        const flags = ['EXTEND BOUNCES SLIGHTLY', 'EXTEND BOUNCES', 'PROJECTILE BREAK'].filter(
          evt => {const s = Buffer.from(evt), n = Buffer.alloc(4); n.writeInt32LE(s.length); return bytes.includes(Buffer.concat([n,s]));});
        const key = owner + ' -> ' + projectile + (flags.length ? ' [' + flags.join(', ') + ']' : '');
        if (owner !== '?' && !/Pool|Manager|Container|Preload/i.test(owner)) report.add(key);
      }
    }
  }
  if (report.size) byScene.set(path.basename(file), [...report].sort());
}
const scenes = path.join(aa, 'scenes_scenes_scenes');
const all = process.argv.includes('--all');
for(const entry of fs.readdirSync(scenes, {withFileTypes:true})) {
  if(!entry.isFile() || (!all && !/coral|arborium/i.test(entry.name))) continue;
  inspect(path.join(scenes,entry.name));
}
for(const [scene,items] of byScene) console.log(scene + ' | ' + items.join(' | '));
if (!byScene.size) throw new Error('No direct references were found');
