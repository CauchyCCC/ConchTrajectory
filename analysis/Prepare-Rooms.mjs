// Rebuild small collision-only fixtures from the locally installed game. The file
// is private test input under .cache, excluded from all source and plugin packages.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { tables, label } from './scene-meta.mjs';

const game = process.argv[2] || 'C:\\Program Files (x86)\\Steam\\steamapps\\common\\Hollow Knight Silksong';
const scenes = path.join(game,'Hollow Knight Silksong_Data','StreamingAssets','aa','StandaloneWindows64','scenes_scenes_scenes');
const here = path.dirname(fileURLToPath(import.meta.url));
const dir = path.resolve(here,'../.cache/Lab/BepInEx');
const text = [];
const pt = (b,i) => [b.readFloatLE(i),b.readFloatLE(i+4)];
const add = (a,b) => [a[0]+b[0],a[1]+b[1]];
const sub = (a,b) => [a[0]-b[0],a[1]-b[1]];
const refs = b => Array.from({length:b.readInt32LE(0)},(_,i)=>b.readBigInt64LE(8+i*12));
const layer = b => b.readInt32LE(4+12*b.readInt32LE(0));
function at(obj,m,p) {
  let trans = m.get(refs(obj.bytes)[0]), active = true;
  for(let n=0;trans && n<100;++n) {
    const b=trans.bytes, go=m.get(b.readBigInt64LE(4));
    if (go.bytes.at(-1) === 0 && label(go) !== 'Normal World') active=false;
    const x=b.readFloatLE(12), y=b.readFloatLE(16), z=b.readFloatLE(20), w=b.readFloatLE(24);
    const a=p[0]*b.readFloatLE(40), c=p[1]*b.readFloatLE(44);
    p=add(pt(b,28),[a*(1-2*y*y-2*z*z)+c*2*(x*y-w*z),a*2*(x*y+w*z)+c*(1-2*x*x-2*z*z)]);
    trans=m.get(b.readBigInt64LE(60+12*b.readInt32LE(52)));
  }
  return {p,active};
}

function put(...args) {
  if (args.some(n=>typeof n==='number' && !Number.isFinite(n))) throw new Error("Nonfinite geometry");
  text.push(args.map(k=>typeof k==='number' ? +k.toFixed(6) : k).join('\t'));
}
for (const [room,owner,offset] of [
  ['coral_03','Coral Conch Shooter',[0,0]],
  ['coral_11','Driller A',[9,8]],
  ['coral_23','Coral Conch Shooter Heavy',[0,0]],
  ['coral_27','Coral Conch Driller Giant Solo',[0,4]]
]) {
  const {objects:m,schemas}=[...tables(fs.readFileSync(path.join(scenes,room+'.bundle')))].at(-1);
  const all=[...m.values()].filter(o=>o.type===1);
  const shooter=all.find(o=>label(o)===owner);
  if(!shooter) throw new Error('Missing '+owner);
  const origin=add(at(shooter,m,[0,0]).p,offset);
  const start=text.length;
  put('ROOM',room);
  // Only the Unity 6000.0.50f1 collider layouts verified on the target build.
  if (!schemas.get(68)?.some(f=>f.field==='m_AdjacentEndPoint') ||
      !schemas.get(61)?.some(f=>f.field==='m_Size'))
    throw new Error('Unexpected collider layout');
  for (const o of all) {
    const blocker = layer(o.bytes)===15 && label(o)==='Conch Projectile Blocker';
    if (layer(o.bytes)!==8 && !blocker) continue;
    if (!at(o,m,[0,0]).active) continue;
    for (const ref of refs(o.bytes)) {
      const c=m.get(ref);
      if (!c || ![60,61,68].includes(c.type)) continue;
      const b=c.bytes;
      if (!b[12] || (!!b[60]) !== blocker) continue;
      const local = pt(b,72);
      const world = p=>sub(at(o,m,add(local,p)).p,origin);
      const visible = points => [0,1].every(i=>{
        const values=points.map(p=>p[i]);
        return Math.min(...values)<[23,17][i] && Math.max(...values)>-[23,17][i];
      });
      if (c.type===61) {
        if(b.length!==148) throw new Error('Unexpected BoxCollider2D layout');
        const [w,h]=pt(b,136), center=world([0,0]);
        const x=sub(world([w,0]),center), y=sub(world([0,h]),center);
        if (visible([world([-w/2,-h/2]),world([w/2,h/2]),world([w/2,-h/2]),world([-w/2,h/2])]))
          put(blocker?'ROOF':'BOX',...center,Math.hypot(...x),Math.hypot(...y),Math.atan2(x[1],x[0])*180/Math.PI,b.readFloatLE(144));
        continue;
      }
      let p=c.type===68?84:136;
      const count=()=>{p+=4; const v=b.readInt32LE(p-4); if(v<0||v>100000) throw new Error('Bad collider array'); return v;};
      const paths=c.type===68?1:count();
      for(let i=0;i<paths;i++) {
        const n=count(), points=[];
        for(let j=0;j<n;j++){points.push(world(pt(b,p)));p+=8;}
        if (n>1 && visible(points)) put(c.type===68?'EDGE':'POLY',...points.flat());
      }
    }
  }
  console.log(room,owner,'selected',text.length-start-1,'static shapes');
  if(text.length-start < 2) throw new Error('No terrain near '+owner);
}
fs.mkdirSync(dir,{recursive:true});
fs.writeFileSync(path.join(dir,'rooms.tsv'),text.join('\n')+'\n');
