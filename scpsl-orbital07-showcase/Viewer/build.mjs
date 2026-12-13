import { existsSync, readFileSync as read, writeFileSync as write } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const dir = dirname(fileURLToPath(import.meta.url));
const source = process.argv[2] || resolve(dir, '../Orbital07.glb');
const target = process.argv[3] || resolve(dir, 'Orbital07.html');
const ferryFile = process.argv[4] || resolve(dir, '../Ferry02.glb');
const ferryTable = process.argv[5] || resolve(dir, '../LabAPI/Ferry02.csv');
const text = name => read(resolve(dir, name), 'utf8');
function packGLB(fileName) {
  const bytes = read(fileName);
  if (bytes.toString('ascii', 0, 4) !== 'glTF' || bytes.readUInt32LE(4) !== 2
      || bytes.readUInt32LE(8) !== bytes.length) throw Error('需要完整的 glTF 2.0 二进制文件');
  const info = JSON.parse(bytes.toString('utf8', 20, 20 + bytes.readUInt32LE(12)));
  for (const file of [...(info.images || []), ...(info.buffers || [])]) {
    if (file.uri && !file.uri.startsWith('data:')) throw Error('GLB 文件引用了外部资源，请在导出时嵌入');
  }
  console.log(fileName, '网格', info.meshes.length, '动画', info.animations?.length ?? 0);
  return gzipSync(bytes, {level: 7}).toString('base64');
}
function readPrimitives(manifest) {
  if (!existsSync(manifest)) return [];
  const [head, ...rows] = read(manifest,'utf8').trim().split(/\r?\n/);
  if (head !== 'group,name,shape,x,y,z,sx,sy,sz,qx,qy,qz,qw,rgb') throw Error('无法识别 SL 部件清单');
  if (rows.length < 2 || rows.length > 348) throw Error('SL 部件清单数量超出允许范围 (2..348): ' + rows.length);
  const seen = new Set();
  let hasStation = false, hasPod = false;
  const out = rows.map((row,index) => {
    const [group,name,shape,...fields] = row.split(',');
    const rgb = fields.pop(), values = fields.map(Number);
    if (!['station','pod'].includes(group) || !name || seen.has(name)
        || !['Cube','Cylinder','Sphere'].includes(shape)
        || !/^[0-9A-Fa-f]{6}$/.test(rgb) || values.length!==10 || !values.every(Number.isFinite)
        || values.slice(3,6).some(n=>n<=0) || Math.abs(Math.hypot(...values.slice(6))-1)>.0005) {
      throw Error('清单第 '+(index+2)+' 行有误，部件 '+name);
    }
    seen.add(name);
    if (group === 'station') hasStation = true; else hasPod = true;
    return [group,shape,parseInt(rgb,16),...values];
  });
  if (!hasStation || !hasPod) throw Error('清单缺少 station 或 pod 组');
  return out;
}
const ferryRows = existsSync(ferryFile) ? readPrimitives(ferryTable) : [];
const parts = {
  SL: JSON.stringify(readPrimitives(resolve(dir, '../LabAPI/Orbital07.csv'))),
  LICENSE: '/*\n' + text('THREE-LICENSE.txt') + '*/',
  LIBRARY: text('engine.min.js'),
  CLIENT: text('viewer.js'),
  DATA: packGLB(source),
  FERRY: ferryRows.length ? packGLB(ferryFile) : '',
  FERRYSIMPLE: JSON.stringify(ferryRows),
};
const html = text('layout.html').replace(/__VIEWER_([A-Z]+)__/g, (_, key) => parts[key]);
write(target, html);
console.log(`生成 ${target}   ${(Buffer.byteLength(html) / 1048576).toFixed(1)} MiB`);
