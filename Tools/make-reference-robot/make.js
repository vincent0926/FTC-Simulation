// 產生參考機器人（階段 3）：GLB（零件分開、有名字）+ 對應的 RobotConfig JSON。
// 用法：node Tools/make-reference-robot/make.js [輸出資料夾]    預設 Assets/StreamingAssets/robots/reference
// 座標：寫入的是 Unity 座標（x 右、y 上、z 車頭）；glTF 是右手系，glTFast 匯入時把 x 取負，所以這裡寫入時先取負。
// 這台車只用來開發與測試匯入流程，尺寸符合 FTC 18 in 見方。
const path = require('path');
const fs = require('fs');
const { Document, NodeIO } = require(path.join(__dirname, '..', 'step2glb', 'node_modules', '@gltf-transform', 'core'));

const out = process.argv[2] || path.join(__dirname, '..', '..', 'Assets', 'StreamingAssets', 'robots', 'reference');
fs.mkdirSync(out, { recursive: true });

const doc = new Document();
const buffer = doc.createBuffer();
const scene = doc.createScene('Scene');
doc.getRoot().setDefaultScene(scene);

// ---- 幾何 ----
function box(w, h, d) {
  const hx = w / 2, hy = h / 2, hz = d / 2;
  const faces = [ // [法向量, 4 個頂點(從外面看逆時針)]
    [[0, 0, 1], [[-hx, -hy, hz], [hx, -hy, hz], [hx, hy, hz], [-hx, hy, hz]]],
    [[0, 0, -1], [[hx, -hy, -hz], [-hx, -hy, -hz], [-hx, hy, -hz], [hx, hy, -hz]]],
    [[1, 0, 0], [[hx, -hy, hz], [hx, -hy, -hz], [hx, hy, -hz], [hx, hy, hz]]],
    [[-1, 0, 0], [[-hx, -hy, -hz], [-hx, -hy, hz], [-hx, hy, hz], [-hx, hy, -hz]]],
    [[0, 1, 0], [[-hx, hy, hz], [hx, hy, hz], [hx, hy, -hz], [-hx, hy, -hz]]],
    [[0, -1, 0], [[-hx, -hy, -hz], [hx, -hy, -hz], [hx, -hy, hz], [-hx, -hy, hz]]],
  ];
  const pos = [], nrm = [], idx = [];
  for (const [n, vs] of faces) {
    const b = pos.length / 3;
    for (const v of vs) { pos.push(...v); nrm.push(...n); }
    idx.push(b, b + 1, b + 2, b, b + 2, b + 3);
  }
  return { pos, nrm, idx };
}

// 圓柱，軸 = X（輪子、滾輪、飛輪都是左右軸）
function cylX(r, width, seg = 28) {
  const pos = [], nrm = [], idx = [], hx = width / 2;
  for (let i = 0; i < seg; i++) {
    const a0 = (i / seg) * Math.PI * 2, a1 = ((i + 1) / seg) * Math.PI * 2;
    const p = (a, x) => [x, Math.cos(a) * r, Math.sin(a) * r];
    const n = (a) => [0, Math.cos(a), Math.sin(a)];
    const b = pos.length / 3;
    pos.push(...p(a0, -hx), ...p(a0, hx), ...p(a1, hx), ...p(a1, -hx));
    nrm.push(...n(a0), ...n(a0), ...n(a1), ...n(a1));
    idx.push(b, b + 2, b + 1, b, b + 3, b + 2);   // 從外面看逆時針
  }
  for (const s of [1, -1]) {
    const c = pos.length / 3;
    pos.push(s * hx, 0, 0); nrm.push(s, 0, 0);
    for (let i = 0; i <= seg; i++) {
      const a = (i / seg) * Math.PI * 2;
      pos.push(s * hx, Math.cos(a) * r, Math.sin(a) * r); nrm.push(s, 0, 0);
    }
    for (let i = 0; i < seg; i++) idx.push(...(s > 0 ? [c, c + 1 + i + 1, c + 1 + i] : [c, c + 1 + i, c + 1 + i + 1]));
  }
  return { pos, nrm, idx };
}

function material(name, rgb) {
  return doc.createMaterial(name).setBaseColorFactor([...rgb, 1]).setMetallicFactor(0).setRoughnessFactor(0.8);
}

function part(name, geo, mat, x, y, z) {
  const prim = doc.createPrimitive()
    .setAttribute('POSITION', doc.createAccessor().setType('VEC3').setArray(new Float32Array(geo.pos)).setBuffer(buffer))
    .setAttribute('NORMAL', doc.createAccessor().setType('VEC3').setArray(new Float32Array(geo.nrm)).setBuffer(buffer))
    .setIndices(doc.createAccessor().setType('SCALAR').setArray(new Uint16Array(geo.idx)).setBuffer(buffer))
    .setMaterial(mat);
  const mesh = doc.createMesh(name).addPrimitive(prim);
  const node = doc.createNode(name).setMesh(mesh).setTranslation([-x, y, z]);   // x 取負（見檔頭）
  scene.addChild(node);
  return node;
}

const gray = material('plate', [0.55, 0.57, 0.62]);
const dark = material('dark', [0.20, 0.21, 0.24]);
const tire = material('tire', [0.08, 0.08, 0.09]);
const gold = material('gold', [0.75, 0.60, 0.15]);
const red = material('red', [0.85, 0.15, 0.15]);
const green = material('green', [0.2, 0.7, 0.3]);

// ---- 尺寸（公尺）----
const WHEEL_R = 0.048, WHEEL_W = 0.038, TRACK = 0.205, BASE = 0.16;
part('Chassis', box(0.38, 0.03, 0.40), gray, 0, 0.065, 0);
part('SideL', box(0.012, 0.07, 0.40), dark, -0.19, 0.10, 0);
part('SideR', box(0.012, 0.07, 0.40), dark, 0.19, 0.10, 0);
part('Electronics', box(0.30, 0.05, 0.14), dark, 0, 0.115, -0.13);
part('Bumper', box(0.40, 0.05, 0.02), red, 0, 0.09, 0.205);
part('ShooterHousing', box(0.20, 0.10, 0.16), gray, 0, 0.23, -0.02);
for (const [n, sx, sz] of [['Wheel_FL', -1, 1], ['Wheel_FR', 1, 1], ['Wheel_BL', -1, -1], ['Wheel_BR', 1, -1]])
  part(n, cylX(WHEEL_R, WHEEL_W), tire, sx * TRACK, WHEEL_R, sz * BASE);
part('IntakeRoller', cylX(0.03, 0.30), gold, 0, 0.07, 0.19);
part('Feeder', cylX(0.02, 0.12), green, 0, 0.17, -0.02);
part('Flywheel', cylX(0.048, 0.10), gold, 0, 0.28, 0.0);
part('CompressionPlate', box(0.12, 0.012, 0.10), red, 0, 0.34, 0.02);

const io = new NodeIO();
io.write(path.join(out, 'reference.glb'), doc).then(() => {
  const v = (x, y, z) => ({ x, y, z });
  const wheel = (node, corner) => ({
    NodePath: node, Role: 1, Corner: corner, HardwareName: '', MotorId: 'gobilda-5203-312', GearRatio: 1, Reversed: false,
    RadiusM: WHEEL_R, SpinAxis: v(1, 0, 0),
  });
  const roller = (node, role, name, motor, gear, radius) => ({
    NodePath: node, Role: role, Corner: 0, HardwareName: name, MotorId: motor, GearRatio: gear, Reversed: false,
    RadiusM: radius, SpinAxis: v(1, 0, 0),
  });
  const pitch = 70 * Math.PI / 180;   // CELL 朝上開口在 1.1 m 高、與地面成 30° 往下：球要比 30° 更陡地落下才進得去
  const cfg = {
    Version: 1, Name: 'reference', GlbFile: 'reference.glb', ModelScale: 1, ModelRotationEuler: v(0, 0, 0),
    MassKg: 12, CollisionCenter: v(0, 0.15, 0), CollisionSize: v(0.4572, 0.3, 0.4572), AutoCollision: true,
    IntakeCenter: v(0, 0.07, 0.235), IntakeSize: v(0.30, 0.10, 0.08),
    LauncherPosition: v(0, 0.36, 0.08), LauncherDirection: v(0, Math.sin(pitch), Math.cos(pitch)),
    Capacity: 3, FlywheelInertiaKgM2: 0.0004,
    Parts: [
      wheel('Wheel_FL', 1), wheel('Wheel_FR', 2), wheel('Wheel_BL', 3), wheel('Wheel_BR', 4),
      roller('IntakeRoller', 2, 'intake', 'gobilda-5203-1150', 1, 0.03),
      roller('Flywheel', 3, 'flywheel', 'gobilda-5203-6000', 1, 0.048),
      roller('Feeder', 4, 'feeder', 'rev-core-hex', 1, 0.02),
      { NodePath: 'CompressionPlate', Role: 5, Corner: 0, HardwareName: 'compression', MotorId: '', GearRatio: 1, Reversed: false, RadiusM: 0, SpinAxis: v(1, 0, 0) },
    ],
    Compression: [{ Angle: 0, Efficiency: 0.3 }, { Angle: 180, Efficiency: 1.0 }],
  };
  fs.writeFileSync(path.join(out, 'reference.json'), JSON.stringify(cfg, null, 2));
  console.log('wrote', out);
});
