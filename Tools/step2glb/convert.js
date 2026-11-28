// 把 STEP 轉成單一 glb(每個零件一個 node,保留名稱),並輸出 <out>.parts.json(每個零件的外框,場地座標量測用)
// 用法: node convert.js <STEP資料夾 或 單一 .step 組合檔> <輸出.glb> [最小尺寸m=0.02]
//  - 資料夾:FRC 版做法,Onshape 一個零件一個 STEP 檔
//  - 單一檔:Onshape 匯出的整個組合(例如 FTC 官方場地),依組合樹每個有 mesh 的節點一個零件,名稱 = 組合路徑
const fs = require('fs');
const path = require('path');
const occt = require('occt-import-js');
const { Document, NodeIO } = require('@gltf-transform/core');

const READ_OPTS = { linearUnit: 'meter', linearDeflectionType: 'bounding_box_ratio', linearDeflection: 0.004, angularDeflection: 0.6 };

function bounds(meshes) {
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  for (const m of meshes) {
    const p = m.attributes.position.array;
    for (let k = 0; k < p.length; k += 3) for (let a = 0; a < 3; a++) { mn[a] = Math.min(mn[a], p[k + a]); mx[a] = Math.max(mx[a], p[k + a]); }
  }
  return { mn, mx, size: [mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]], center: [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2] };
}

(async () => {
  const src = process.argv[2], out = process.argv[3];
  const minDim = parseFloat(process.argv[4] || '0.02');
  const o = await occt();

  const doc = new Document();
  const buffer = doc.createBuffer();
  const scene = doc.createScene('model');
  doc.getRoot().setDefaultScene(scene);
  const mats = new Map();
  const matFor = (c) => {
    const key = c ? c.map(x => Math.round(x * 20)).join(',') : 'gray';
    if (!mats.has(key)) {
      const m = doc.createMaterial('m' + mats.size)
        .setBaseColorFactor(c ? [c[0], c[1], c[2], 1] : [0.6, 0.62, 0.66, 1])
        .setMetallicFactor(0.2).setRoughnessFactor(0.6);
      mats.set(key, m);
    }
    return mats.get(key);
  };

  const info = [];
  let kept = 0, skippedTiny = 0, skippedHardware = 0, failed = 0, totalTris = 0;
  const t0 = Date.now();

  // 一個零件(一組 mesh)加入 glb;checkHardware 只用在「一檔一零件」模式
  const addPart = (name, meshes, file, checkHardware) => {
    if (!meshes.length) return;
    const b = bounds(meshes);
    const maxDim = Math.max(...b.size);
    if (maxDim < minDim) { skippedTiny++; return; }
    // 零件沒被擺到整車座標(中心在原點附近且很小)= 五金,略過
    if (checkHardware && Math.hypot(...b.center) < 0.02 && maxDim < 0.15) { skippedHardware++; return; }
    const mesh = doc.createMesh(name);
    for (const m of meshes) {
      const pos = new Float32Array(m.attributes.position.array);
      const nor = m.attributes.normal ? new Float32Array(m.attributes.normal.array) : null;
      const idx = new Uint32Array(m.index.array);
      const prim = doc.createPrimitive()
        .setAttribute('POSITION', doc.createAccessor().setType('VEC3').setArray(pos).setBuffer(buffer))
        .setIndices(doc.createAccessor().setType('SCALAR').setArray(idx).setBuffer(buffer))
        .setMaterial(matFor(m.color));
      if (nor) prim.setAttribute('NORMAL', doc.createAccessor().setType('VEC3').setArray(nor).setBuffer(buffer));
      mesh.addPrimitive(prim);
      totalTris += idx.length / 3;
    }
    scene.addChild(doc.createNode(name).setMesh(mesh));
    info.push({ name, file, center: b.center.map(x => +x.toFixed(4)), size: b.size.map(x => +x.toFixed(4)) });
    kept++;
  };

  if (fs.statSync(src).isDirectory()) {
    const files = fs.readdirSync(src).filter(f => f.toLowerCase().endsWith('.step')).sort();
    for (let i = 0; i < files.length; i++) {
      const f = files[i];
      const name = f.replace(/^.*Top Level - /, '').replace(/\.step$/i, '');
      let r;
      try { r = o.ReadStepFile(fs.readFileSync(path.join(src, f)), READ_OPTS); } catch (e) { failed++; continue; }
      if (!r.success || !r.meshes || r.meshes.length === 0) { failed++; continue; }
      addPart(name, r.meshes, f, true);
      if (i % 100 === 0) console.log(`${i}/${files.length} kept=${kept} tris=${totalTris} ${((Date.now() - t0) / 1000).toFixed(0)}s`);
    }
  } else {
    const r = o.ReadStepFile(fs.readFileSync(src), READ_OPTS);
    if (!r.success || !r.meshes) { console.error('STEP read failed'); process.exit(1); }
    console.log(`read ${r.meshes.length} meshes in ${((Date.now() - t0) / 1000).toFixed(0)}s`);
    const walk = (n, prefix) => {
      const p = prefix ? prefix + ' / ' + n.name : n.name;
      // occt 會把子組合攤平成同一節點下的多個 mesh;依 mesh 名稱分組,每組一個零件
      const groups = new Map();
      for (const i of n.meshes) {
        const m = r.meshes[i], k = m.name || 'mesh';
        if (!groups.has(k)) groups.set(k, []);
        groups.get(k).push(m);
      }
      for (const [k, ms] of groups) addPart(n.meshes.length > 1 || k !== n.name ? p + ' / ' + k : p, ms, path.basename(src), false);
      for (const c of n.children) walk(c, p);
    };
    walk(r.root, '');
  }
  fs.mkdirSync(path.dirname(out), { recursive: true });
  await new NodeIO().write(out, doc);
  fs.writeFileSync(out.replace(/\.glb$/i, '.parts.json'), JSON.stringify(info, null, 1));
  console.log(`DONE kept=${kept} tiny=${skippedTiny} hardware=${skippedHardware} failed=${failed} tris=${totalTris} MB=${(fs.statSync(out).size / 1048576).toFixed(1)} time=${((Date.now() - t0) / 1000).toFixed(0)}s`);
})();
