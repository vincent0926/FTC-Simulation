// 從 convert.js 轉出的場地 glb 量測零件位置(CAD 座標;換到場地座標:z 取負),結果整理在 docs/field-measurements.md
// 用法: node measure.js <BIOBUZZ.glb>
const { NodeIO } = require('@gltf-transform/core');
(async () => {
  const doc = await new NodeIO().read(process.argv[2]);
  const nodes = doc.getRoot().listNodes();
  const pts = n => { const out=[]; for (const pr of n.getMesh().listPrimitives()) { const a = pr.getAttribute('POSITION').getArray(); for (let i=0;i<a.length;i+=3) out.push([a[i],a[i+1],a[i+2]]); } return out; };
  const get = s => pts(nodes.find(n => n.getName().includes(s)));
  const f = v => '(' + v.map(x => x.toFixed(4)).join(',') + ')';
  // A-frame legs: per quadrant, low-end and high-end centroid
  const legs = get('A-Frame Leg');
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    const q = legs.filter(p => Math.sign(p[0]) === sx && Math.sign(p[2]) === sz);
    if (!q.length) { console.log('leg quadrant', sx, sz, 'none'); continue; }
    const ys = q.map(p => p[1]); const ymin = Math.min(...ys), ymax = Math.max(...ys);
    const lo = q.filter(p => p[1] < ymin + 0.02), hi = q.filter(p => p[1] > ymax - 0.02);
    const c = a => [0, 1, 2].map(k => a.reduce((s, p) => s + p[k], 0) / a.length);
    let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of q)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);}
    console.log('leg', sx, sz, 'n', q.length, 'low', f(c(lo)), 'high', f(c(hi)), 'bbox', f(mn), f(mx));
  }
  for (const nm of ['Sheet Metal Foot Bar', 'A-Frame Top Bar', 'Axle Holder', 'A-Frame Top Corner', 'ACM Panel']) {
    const q = get(nm);
    for (const sx of [-1, 1]) { const s = q.filter(p => Math.sign(p[0]) === sx); let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of s)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);} console.log(nm, sx, f(mn), f(mx)); }
  }
  // Hive base tube PCA in y-z
  for (const h of ['Red Hive', 'Blue Hive']) {
    const q = pts(nodes.find(n => n.getName().includes(h) && n.getName().includes('Basket Base Tube')));
    const my = q.reduce((s, p) => s + p[1], 0) / q.length, mz = q.reduce((s, p) => s + p[2], 0) / q.length;
    let syy = 0, szz = 0, syz = 0; for (const p of q) { const dy = p[1] - my, dz = p[2] - mz; syy += dy * dy; szz += dz * dz; syz += dy * dz; }
    const ang = 0.5 * Math.atan2(2 * syz, szz - syy) * 180 / Math.PI;
    console.log(h, 'base tube centroid y,z', my.toFixed(4), mz.toFixed(4), 'tilt deg (dy/dz, + = high at +z cad)', ang.toFixed(2));
    for (const part of ['Nylon Spacer', 'Goal Pivot Bracket', 'Damper <', 'Blumotion']) {
      const nd = nodes.find(n => n.getName().includes(h) && n.getName().includes(part)); if (!nd) continue;
      const s = pts(nd); let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of s)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);}
      console.log('  ', part, f(mn), f(mx), 'center', f(mn.map((v, i) => (v + mx[i]) / 2)));
    }
  }
  // perimeter inner faces: glass / rail vertices nearest center on each side
  for (const nm of ['Side Glass', 'Rail with Rivet']) {
    const q = get(nm);
    const side = (k, s) => { const v = q.filter(p => Math.sign(p[k]) === s && Math.abs(p[k]) > 1.6 && Math.abs(p[2 - k]) < 1.5).map(p => Math.abs(p[k])); return v.length ? Math.min(...v).toFixed(4) + '..' + Math.max(...v).toFixed(4) : 'none'; };
    console.log(nm, '-x', side(0, -1), '+x', side(0, 1), '-z', side(2, -1), '+z', side(2, 1), 'ymax', Math.max(...q.map(p => p[1])).toFixed(4));
  }
  const tiles = get('Soft Tiles'); console.log('tiles x', Math.min(...tiles.map(p=>p[0])).toFixed(4), Math.max(...tiles.map(p=>p[0])).toFixed(4), 'ytop', Math.max(...tiles.map(p=>p[1])).toFixed(4), 'ybot', Math.min(...tiles.map(p=>p[1])).toFixed(4));
  // flower axes
  for (let i = 1; i <= 4; i++) { const q = pts(nodes.find(n => n.getName().includes('Flower Assembly <' + i + '>') && n.getName().includes('HIPS Pipe'))); let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of q)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);} console.log('flower', i, 'pipe axis cad x,z', ((mn[0]+mx[0])/2).toFixed(4), ((mn[2]+mx[2])/2).toFixed(4), 'y', mn[1].toFixed(4), mx[1].toFixed(4)); }
  // FLOWER 各層相對管軸的最小半徑(= 孔徑)與高度
  for (let i = 1; i <= 4; i++) {
    const sel = nodes.filter(n => n.getName().includes('Flower Assembly <' + i + '>'));
    const pp = pts(sel.find(n => n.getName().includes('HIPS Pipe')));
    let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of pp)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);}
    const cx=(mn[0]+mx[0])/2, cz=(mn[2]+mx[2])/2;
    for (const nd of sel) {
      const ps = pts(nd); if (ps.length < 20) continue;
      let rmin=1e9,rmax=0,ymin=1e9,ymax=-1e9;
      for (const p of ps){const r=Math.hypot(p[0]-cx,p[2]-cz);rmin=Math.min(rmin,r);rmax=Math.max(rmax,r);ymin=Math.min(ymin,p[1]);ymax=Math.max(ymax,p[1]);}
      console.log('flower', i, nd.getName().split(' / ').pop().slice(0,40).padEnd(40), 'rmin', rmin.toFixed(4), 'rmax', rmax.toFixed(4), 'y', ymin.toFixed(4), ymax.toFixed(4));
    }
  }
  // 膠帶(LOADING ZONE / GARDEN / 聯盟區)外框
  for (const nd of nodes.filter(n => n.getName().includes('Gaffer Tape'))) {
    const ps = pts(nd); let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9]; for(const p of ps)for(let a=0;a<3;a++){mn[a]=Math.min(mn[a],p[a]);mx[a]=Math.max(mx[a],p[a]);}
    console.log(nd.getName().split(' / ').pop().padEnd(44), f(mn), f(mx));
  }
})();
