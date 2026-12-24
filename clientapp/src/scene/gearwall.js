// Tường bánh răng: mỗi bánh là một nhóm phụ tùng, to nhỏ theo số tồn; các bánh ăn khớp thật nên quay ngược chiều nhau đúng tỉ số răng.
// data: [{ name, qty, low }] tối đa 8 nhóm, xếp theo tồn giảm dần
import { CanvasTexture, CircleGeometry, Color, CylinderGeometry, ExtrudeGeometry, Group, Mesh, MeshBasicMaterial, MeshStandardMaterial, Path, PlaneGeometry, Shape, SRGBColorSpace, TorusGeometry } from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { box, clamp, dirt, noise, normalsOf, paint, pixels, rnd } from './stage.js';

const FONT = '"Archivo Variable", "Be Vietnam Pro", Arial, sans-serif';
const MAX = 8; const M = 0.135; // mô-đun răng, chung cho mọi bánh thì mới ăn khớp

/** Biên dạng bánh răng: chân, sườn cong, đỉnh; lỗ giảm trọng khoét theo kích thước. */
function gearShape(teeth) {
  const r = (teeth * M) / 2; const top = r + M * 0.92; const root = r - M * 1.12; const s = new Shape(); const p = (Math.PI * 2) / teeth;
  const side = [[-0.5, root], [-0.31, root], [-0.245, r * 0.5 + root * 0.5], [-0.17, r * 0.62 + top * 0.38], [-0.1, top], [0.1, top], [0.17, r * 0.62 + top * 0.38], [0.245, r * 0.5 + root * 0.5], [0.31, root]];
  for (let i = 0; i < teeth; i++) for (const [a, q] of side) { const t = (i + a) * p; if (!i && a === -0.5) s.moveTo(Math.cos(t) * q, Math.sin(t) * q); else s.lineTo(Math.cos(t) * q, Math.sin(t) * q); }
  s.closePath(); const spokes = r > 1.45 ? 6 : 5; const a0 = r * 0.66; const a1 = r * 0.84;
  if (r > 0.9) for (let k = 0; k < spokes; k++) { const c = (k / spokes) * Math.PI * 2; const w = (Math.PI / spokes) * 0.68; const h = new Path(); h.absarc(0, 0, a1, c - w, c + w, false); h.absarc(0, 0, a0, c + w * 0.92, c - w * 0.92, true); h.closePath(); s.holes.push(h); }
  return { s, r, a0 };
}

export function build({ scene, key, lamp, redraw }) {
  scene.traverse((o) => { if (o.isMesh && o.material.type === 'ShadowMaterial') o.visible = false; }); scene.background = new Color('#dfe5ec'); scene.environmentIntensity = 0.5;
  key.color.set('#fff6e8'); key.intensity = 2.5; key.position.set(-7, 9, 13); Object.assign(key.shadow.camera, { left: -10, right: 10, top: 7, bottom: -7, far: 60 }); key.shadow.mapSize.set(2048, 2048); key.shadow.radius = 5; key.shadow.camera.updateProjectionMatrix();
  const std = (o) => new MeshStandardMaterial(o); const put = (geo, mat, parent = scene, cast = true) => { const m = new Mesh(geo, mat); m.castShadow = cast; m.receiveShadow = true; parent.add(m); return m; };
  const N = noise(256, 5, 5);

  /* ---- tường tấm thép đục lỗ, khung nhôm, vít ---- */
  const peg = paint(1024, 1024, (g, w, h) => {
    g.fillStyle = '#b4c0cd'; g.fillRect(0, 0, w, h); for (let y = 0; y < h; y += 1) { g.fillStyle = `rgba(${rnd() > 0.5 ? '255,255,255' : '70,86,104'},${rnd() * 0.08})`; g.fillRect(0, y, w, 1); }
    for (let y = 16; y < h; y += 32) for (let x = 16; x < w; x += 32) { g.fillStyle = 'rgba(255,255,255,.75)'; g.beginPath(); g.arc(x + 0.8, y + 1.4, 7.4, 0, 7); g.fill(); g.fillStyle = '#55636f'; g.beginPath(); g.arc(x, y, 6.6, 0, 7); g.fill(); g.fillStyle = '#26313b'; g.beginPath(); g.arc(x - 0.6, y - 1.2, 5.4, 0, 7); g.fill(); }
    for (let i = 0; i < 90; i++) { g.strokeStyle = `rgba(80,94,110,${rnd() * 0.22})`; g.lineWidth = 0.7 + rnd(); const x = rnd() * w; const y = rnd() * h; g.beginPath(); g.moveTo(x, y); g.lineTo(x + rnd() * 90 - 45, y + rnd() * 34 - 17); g.stroke(); }
  }, { repeat: [5, 2.5] });
  put(new PlaneGeometry(26, 13), std({ map: peg, roughness: 0.42, metalness: 0.35 }), scene, false);
  const alu = std({ color: '#aeb9c5', roughness: 0.3, metalness: 0.85, normalMap: normalsOf(noise(128, 30, 3), 128, 0.4, { repeat: [6, 1] }) }); const dark = std({ color: '#2a333d', roughness: 0.55, metalness: 0.5 });
  const posts = [-9.2, -3.05, 3.05, 9.2]; put(mergeGeometries(posts.map((x) => box(0.17, 13, 0.13, x, 0, 0.065))), alu);
  put(mergeGeometries(posts.flatMap((x) => [-2.6, -0.4, 1.8, 3.4].map((y) => new CylinderGeometry(0.045, 0.045, 0.04, 6).rotateX(Math.PI / 2).translate(x, y, 0.14)))), dark, scene, false);

  /* ---- kệ dưới: hộp phụ tùng, lọc dầu, đĩa phanh, vòng bi ---- */
  const shelfY = -3.02; put(new RoundedBoxGeometry(22, 0.13, 1.5, 2, 0.03).translate(0, shelfY - 0.07, 0.75), alu); put(box(22, 0.2, 0.03, 0, shelfY - 0.12, 1.51), std({ color: '#305eb7', roughness: 0.4 }), scene, false);
  put(new PlaneGeometry(26, 4).translate(0, shelfY - 2.1, 0.7), std({ color: '#a9b5c1', roughness: 0.8 }), scene, false);
  const label = (code, c) => paint(256, 192, (g, w, h) => { g.fillStyle = c; g.fillRect(0, 0, w, h); for (let i = 0; i < 700; i++) { g.fillStyle = `rgba(0,0,0,${rnd() * 0.05})`; g.fillRect(rnd() * w, rnd() * h, 5, 1); } g.fillStyle = '#f7f8fa'; g.fillRect(16, 52, w - 32, 94); g.fillStyle = '#1b2733'; g.font = `700 25px ${FONT}`; g.fillText(code, 28, 84); for (let x = 28; x < 172; x += 2 + rnd() * 5) g.fillRect(x, 98, 1 + rnd() * 2.6, 36); g.fillStyle = c; g.fillRect(190, 98, 34, 34); g.fillStyle = 'rgba(255,255,255,.85)'; g.fillRect(16, 20, 92, 12); dirt(g, w, h, 0.12); });
  const cart = [['BRK-5810', '#2c56a8'], ['OIL-2630', '#e9edf1'], ['IGN-1884', '#c7473a'], ['SUS-5461', '#41505f'], ['ELE-3730', '#d9a93b'], ['BDY-9820', '#6d8bbf']].map(([a, c]) => std({ map: label(a, c), roughness: 0.62 }));
  const rotor = () => { const s = new Shape(); s.absarc(0, 0, 0.46, 0, Math.PI * 2); const c = new Path(); c.absarc(0, 0, 0.12, 0, Math.PI * 2); s.holes.push(c); for (let i = 0; i < 26; i++) { const a = i * 0.98; const r = 0.27 + (i % 3) * 0.063; const h = new Path(); h.absarc(Math.cos(a) * r, Math.sin(a) * r, 0.017, 0, Math.PI * 2); s.holes.push(h); } return new ExtrudeGeometry(s, { depth: 0.06, bevelSize: 0.01, bevelThickness: 0.01, bevelSegments: 2, curveSegments: 24 }); };
  const steel = std({ color: '#c8cfd6', roughness: 0.28, metalness: 0.95 }); const filt = [std({ map: label('HMC 26300', '#f4f5f6'), roughness: 0.35, metalness: 0.2 }), std({ map: label('OIL FILTER', '#305eb7'), roughness: 0.35, metalness: 0.2 })];
  for (let x = -9.4, k = 0; x < 9.4; k++) {
    const t = k % 7;
    if (t === 2) { put(rotor().rotateX(-0.16).translate(x + 0.48, shelfY + 0.47, 0.5), steel); x += 1.12; }
    else if (t === 4) { for (let i = 0; i < 2; i++) { put(new CylinderGeometry(0.21, 0.21, 0.5, 28).translate(x + 0.22 + i * 0.48, shelfY + 0.27, 0.72), filt[i]); put(new CylinderGeometry(0.215, 0.2, 0.07, 28).translate(x + 0.22 + i * 0.48, shelfY + 0.55, 0.72), dark); } x += 1.1; }
    else if (t === 6) { for (let i = 0; i < 3; i++) put(new TorusGeometry(0.17 + i * 0.045, 0.045, 10, 30).rotateX(Math.PI / 2).translate(x + 0.32, shelfY + 0.27 - i * 0.1, 0.7), steel); x += 0.8; }
    else {
      const w = 0.62 + rnd() * 0.5; const h = 0.42 + rnd() * 0.24; const m = put(new RoundedBoxGeometry(w, h, 0.62, 2, 0.015).translate(0, h / 2, 0), cart[k % 6]); m.position.set(x + w / 2, shelfY, 0.62); m.rotation.y = rnd() * 0.16 - 0.08;
      if (rnd() > 0.5) { const q = put(new RoundedBoxGeometry(w * 0.8, 0.36, 0.52, 2, 0.015).translate(0, 0.18, 0), cart[(k + 3) % 6]); q.position.set(x + w / 2, shelfY + h, 0.6); q.rotation.y = rnd() * 0.3 - 0.15; }
      x += w + 0.13;
    }
  }

  /* ---- bánh răng ---- */
  const brush = paint(512, 512, (g, w, h) => { g.fillStyle = '#d7dbe0'; g.fillRect(0, 0, w, h); for (let r = 2; r < 370; r += 1.1) { const v = rnd(); g.strokeStyle = v > 0.5 ? `rgba(255,255,255,${rnd() * 0.42})` : `rgba(52,62,74,${rnd() * 0.3})`; g.lineWidth = 1; const a = rnd() * 6; g.beginPath(); g.arc(w / 2, h / 2, r, a, a + 4 + rnd() * 2.2); g.stroke(); } for (let i = 0; i < 26; i++) { g.fillStyle = `rgba(70,54,34,${rnd() * 0.12})`; g.beginPath(); g.ellipse(rnd() * w, rnd() * h, rnd() * 40, rnd() * 18, rnd() * 3, 0, 7); g.fill(); } });
  const rough = pixels(256, (i) => { const v = 80 + N[i] * 110; return [v, v, v]; }, { color: false, repeat: [2, 2] });
  const metals = ['#7f9fdb', '#dfe4ea', '#c9a14f', '#64717f', '#d3d9e0', '#5f86cf', '#b98d4a', '#8e9aa6'].map((c) => std({ color: c, map: brush, roughnessMap: rough, roughness: 0.62, metalness: 0.88 })); const plate = std({ color: '#f3f5f8', roughness: 0.55, metalness: 0.05 });
  const gears = metals.map((metal, i) => {
    const g = new Group(); g.userData.i = i; scene.add(g); const spin = new Group(); const disc = new Group(); g.add(spin, disc); const c = document.createElement('canvas'); c.width = c.height = 512; const map = new CanvasTexture(c); map.colorSpace = SRGBColorSpace; map.anisotropy = 8;
    return { g, spin, disc, c, map, face: new MeshBasicMaterial({ map, toneMapped: false }), beacon: lamp(0, 0, 0.6, 0.01, '#ff4a2a', disc), metal, r: 1, hub: 1, teeth: 0, phase: 0, dir: 1, pop: 0, low: 0 };
  });
  const flat = (geo, r) => { const p = geo.attributes.position; const u = geo.attributes.uv; for (let i = 0; i < p.count; i++) u.setXY(i, 0.5 + p.getX(i) / (r * 2.2), 0.5 + p.getY(i) / (r * 2.2)); return geo; };
  const rebuild = (d, teeth) => {
    if (d.teeth === teeth) return; d.teeth = teeth; for (const m of [...d.spin.children, ...d.disc.children]) if (m.isMesh) { m.removeFromParent(); m.geometry.dispose(); }
    const { s, r, a0 } = gearShape(teeth); d.r = r; d.hub = Math.max(0.5, a0 * 0.93);
    put(flat(new ExtrudeGeometry(s, { depth: 0.3, bevelSize: 0.022, bevelThickness: 0.03, bevelSegments: 2, curveSegments: 24 }), r), d.metal, d.spin);
    const lip = [r * 0.87, a0 * 1.02].map((q) => new TorusGeometry(q, 0.026, 8, 72).translate(0, 0, 0.335)); for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2; lip.push(new CylinderGeometry(0.036, 0.036, 0.06, 6).rotateX(Math.PI / 2).translate(Math.cos(a) * r * 0.905, Math.sin(a) * r * 0.905, 0.35)); } put(mergeGeometries(lip), dark, d.spin, false);
    put(new CircleGeometry(r * 0.95, 32), new MeshBasicMaterial({ visible: false }), d.disc, false); // lỗ giảm trọng vẫn nhận chuột
    put(new CylinderGeometry(d.hub, d.hub * 1.04, 0.16, 64).rotateX(Math.PI / 2).translate(0, 0, 0.42), plate, d.disc); put(new TorusGeometry(d.hub * 0.985, 0.032, 12, 80).translate(0, 0, 0.5), steel, d.disc); put(new CircleGeometry(d.hub * 0.95, 64).translate(0, 0, 0.508), d.face, d.disc, false);
  };
  const draw = (d, it) => {
    const g = d.c.getContext('2d'); const w = 512; const bg = g.createRadialGradient(190, 150, 30, 256, 256, 300); bg.addColorStop(0, '#ffffff'); bg.addColorStop(1, '#dbe2ea'); g.fillStyle = bg; g.fillRect(0, 0, w, w); g.textAlign = 'center'; g.fillStyle = '#17294a';
    const q = it.qty.toLocaleString('vi-VN'); let f = 156; do { g.font = `800 ${f}px ${FONT}`; f -= 6; } while (g.measureText(q).width > 400); g.fillText(q, 256, 256);
    g.font = `700 68px ${FONT}`; const lines = ['']; for (const word of it.name.split(' ')) { const t = `${lines.at(-1)} ${word}`.trim(); if (g.measureText(t).width > 400 && lines.at(-1)) lines.push(word); else lines[lines.length - 1] = t; } lines.slice(0, 2).forEach((t, i) => g.fillText(t, 256, 334 + i * 66));
    if (it.low) { g.fillStyle = '#b3261e'; g.font = `800 62px ${FONT}`; g.fillText(`${it.low} mã thiếu`, 256, 110); } d.map.needsUpdate = true;
  };

  let shown = []; let turn = 0; let speed = 0.6;
  return {
    eye: [0, 0.15, 17.5], look: [0, -0.12, 0], fov: 23, aspect: 1.85, sway: 3.4, hot: gears.map((d) => d.g),
    setData(list) {
      const items = (list || []).slice(0, MAX); const top = Math.max(1, ...items.map((i) => i.qty)); const order = [3, 5, 1, 0, 2, 6, 4, 7].filter((i) => i < items.length); // bánh lớn nằm giữa
      gears.forEach((d, i) => { d.g.visible = i < items.length; }); shown = order.map((i) => gears[i]);
      let px = 0; let py = -0.35; let prev = null; const pos = [];
      order.forEach((i, n) => {
        const d = gears[i]; rebuild(d, Math.round(20 + Math.sqrt(Math.max(0, items[i].qty) / top) * 9)); d.low = items[i].low; draw(d, items[i]); d.dir = n % 2 ? -1 : 1; d.phase = 0;
        if (prev) { const dist = prev.r + d.r; const y = clamp(n % 2 ? 1.05 : -0.95, py - dist * 0.78, py + dist * 0.78); const a = Math.asin((y - py) / dist); px += Math.cos(a) * dist; py = y; d.phase = a + Math.PI - Math.PI / d.teeth + ((a - prev.phase) * prev.teeth) / d.teeth; } // răng bánh này rơi đúng khe bánh trước
        pos.push([px, py]); prev = d;
      });
      if (prev) { const left = shown[0].r; const s = Math.min(1.12, 12.1 / (px + left + prev.r)); shown.forEach((d, n) => { d.g.position.set((pos[n][0] - (px + prev.r - left) / 2) * s, pos[n][1] * s + 0.55, 0.42 * s); d.g.scale.setScalar(s); }); } redraw();
      document.fonts?.load?.(`800 90px ${FONT}`).then(() => order.forEach((i) => draw(gears[i], items[i])), () => {});
    },
    update(t, dt, { open, live, mouse }) {
      const e = 1 - Math.pow(0.92, dt); const mx = live ? mouse.x : 0; speed += ((0.6 + mx * 2.2) - speed) * e; turn += (speed * dt) / 60; // chuột sang trái thì cả dàn quay ngược
      shown.forEach((d) => { d.spin.rotation.z = d.phase + (d.dir * turn * 6) / d.teeth; d.pop += ((gears[open] === d ? 1 : 0) - d.pop) * e; d.disc.position.z = d.pop * 0.34; d.disc.scale.setScalar(1 + d.pop * 0.1); d.beacon.position.set(d.r * 0.71, d.r * 0.71, 0.5); d.beacon.scale.setScalar(d.low ? 0.4 + Math.max(0, Math.sin(t * 3)) * 0.4 : 0.001); }); redraw();
    },
  };
}
