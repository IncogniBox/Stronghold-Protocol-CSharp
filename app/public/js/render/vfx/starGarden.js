export function starGarden(three, root, part, rod, { navy, gold, ivory, cyan }) {
  const garden = new three.Group();
  garden.name = 'MoonlitGarden';
  garden.rotation.y = -root.rotation.y;
  root.add(garden);
  const halfTurn = Math.PI;
  const lawnCenter = -111;
  for (const [height, radius, lower, thickness, color] of [
    [-22, 122, 95, 32, navy], [-7, 123, 122, 3, gold], [-2, 121, 123, 8, 0x236459],
    [2, 115, 120, 4, 0x80a64d],
  ]) {
    part(garden, new three.CylinderGeometry(radius, lower, thickness, 32).scale(1, 1, .61),
      color, [lawnCenter, height, 10]);
  }
  const shrubs = [[-203, 4, 20], [-183, 21, 23], [-155, 33, 13], [-69, 8, 16], [-87, 28, 13]];
  const leaf = new three.Color(0xabca65);
  const shadow = new three.Color(0x123a40);
  part(garden, new three.RingGeometry(0, 115, 64, 16).scale(1, .61, 1), (t, x, y, z) => {
    const edge = Math.hypot(x - lawnCenter, (z - 10) / .61) / 115;
    t.setHex(0x327765).lerp(leaf, .85 - .65 * edge ** 4 + .1 * Math.sin(x * .18 + z * .13));
    let shade = Math.exp(-((x + 133) ** 2 / 2500 + (z - 4) ** 2 / 200));
    for (const [cx, cz, r] of shrubs) {
      shade = Math.max(shade, Math.exp(-((x - cx) ** 2 + (z - cz) ** 2) / (r * r * 1.4)));
    }
    t.lerp(shadow, shade);
  }, [lawnCenter, 4.12, 10], [-halfTurn / 2, 0, 0]);
  const arch = new three.Group();
  arch.position.set(-133, 4, 1);
  arch.rotation.x = -.33;
  garden.add(arch);
  const sky = new three.PlaneGeometry(88, 1, 40, 36);
  const grid = sky.attributes.position;
  for (let i = 0; i < grid.count; i++) {
    grid.setY(i, (grid.getY(i) + .5) * (93 + Math.sqrt(Math.max(0, 44 ** 2 - grid.getX(i) ** 2))));
  }
  const horizon = new three.Color(0x4dafa9);
  const moonlight = new three.Color(0x7fafff);
  part(arch, sky, (t, x, y) => {
    t.setHex(0x101638).lerp(horizon, (1 - y / 137) ** 3);
    t.lerp(moonlight, .62 * Math.exp(-((x + 6) ** 2 + (y - 97) ** 2) / 510));
    t.lerp(moonlight, .7 * Math.exp(-((x - 14) ** 2 + (y - 102) ** 2) / 40));
  }, [0, 0, 0]);
  for (const [radius, width, depth, color] of [[44, 7, 0, 0x287379], [47, 1.7, 5, gold], [39, 1, 5, ivory]]) {
    part(arch, new three.TorusGeometry(radius, width, 8, 40, halfTurn), color, [0, 93, depth]);
    for (const side of [-1, 1]) rod(arch, [side * radius, 0, depth], [side * radius, 93, depth], width, color);
  }
  for (const side of [-1, 1]) {
    const scroll = [[40, 91], [34, 106], [24, 119], [13, 122], [13, 117], [17, 118]];
    const curve = new three.CatmullRomCurve3(scroll.map(([x, y]) => new three.Vector3(side * x, y, 6)));
    part(arch, new three.TubeGeometry(curve, 28, .68, 5), gold, [0, 0, 0]);
    sparkle(arch, [side * 44, 50, 7], 6, gold);
    for (const height of [7, 88, 94]) {
      part(arch, new three.CylinderGeometry(9, 10, 4, 12), gold, [side * 44, height, 0]);
    }
  }
  const moon = new three.Shape();
  moon.moveTo(7, 21);
  moon.bezierCurveTo(-31, 20, -22, -34, 15, -14);
  moon.bezierCurveTo(-7, -15, -11, 9, 7, 21);
  part(arch, new three.ShapeGeometry(moon), ivory, [-4, 97, 3]);
  function sparkle(parent, position, size, color) {
    part(parent, new three.OctahedronGeometry(1).scale(size * .43, size, size * .43), color, position);
    part(parent, new three.OctahedronGeometry(1).scale(size, size * .24, size * .24), color, position);
  }
  function scatter(seed) {
    const value = Math.sin(seed * 71.13) * 13758.55;
    return value - Math.floor(value);
  }
  for (let index = 0; index < 32; index++) {
    const left = scatter(index + 1) * 66 - 33;
    const height = scatter(index + 77) * 103 + 16;
    if (Math.abs(left + 4) < 22 && height > 72) continue;
    sparkle(arch, [left, height, 4], index % 4 ? 2 : 4, index % 3 ? ivory : cyan);
  }
  sparkle(arch, [14, 102, 5], 7, gold);
  sparkle(arch, [0, 138, 7], 12, ivory);
  const mobile = new three.Group();
  mobile.position.set(0, 138, 10);
  arch.add(mobile);
  const cream = new three.Color(0xfff2ce);
  const cloud = (t, x, y, z, nx, ny, nz) =>
    t.setHex(0x7988b5).lerp(cream, Math.min(1, Math.max(0, .54 + .59 * ny + .22 * nz - .18 * nx)));
  for (const [left, height, scale] of [[-28, -78, 1], [25, -97, .72]]) {
    rod(mobile, [left, -12, 0], [left, height, 0], .53, ivory);
    for (const [offset, lift, radius] of [[-12, 0, 8], [11, 0, 9], [0, 4, 12]]) {
      part(mobile, new three.SphereGeometry(radius * scale, 12, 8).scale(1, .81, 1),
        cloud, [left + offset * scale, height + lift * scale, 0]);
    }
    sparkle(mobile, [left, height - 15, 1], 5, gold);
  }
  part(garden, new three.BoxGeometry(95, 6, 13), navy, [-133, 7, 4]);
  part(garden, new three.BoxGeometry(95, 1.5, 14), gold, [-133, 10, 4]);
  const foliage = strength => (t, x, y, z, nx, ny, nz) =>
    t.copy(shadow).lerp(leaf, strength * Math.max(0, .36 + .55 * ny - .19 * nx + .1 * nz));
  for (const [left, depth, radius] of shrubs) {
    part(garden, new three.IcosahedronGeometry(radius, 1), foliage(.46), [left, radius * .69, depth]);
    part(garden, new three.IcosahedronGeometry(radius * .71, 1), foliage(.94), [left - 4, radius * .55, depth + 11]);
    for (let index = 0; index < 7; index++) {
      const angle = index * 2.4;
      const offset = Math.sqrt((index + 1) / 9);
      const center = [left + radius * offset * Math.cos(angle), radius * (.69 + offset * Math.sin(angle)),
        depth + radius * Math.sqrt(1 - offset * offset)];
      part(garden, new three.IcosahedronGeometry(radius * .09), index % 3 ? ivory : cyan, center);
    }
  }
  for (let index = 0; index < 4; index++) {
    part(garden, new three.CylinderGeometry(11, 12, 3, 10).scale(1.45, 1, .63),
      0xedd8b2, [-130 + index * 10, 5, 14 + index * 15]);
  }
  for (let i = 0; i < 130; i++) {
    const x = scatter(i + 522) * 218 - 220;
    const z = scatter(i + 722) * 87 - 12;
    if (Math.hypot(x - lawnCenter, (z - 10) / .61) > 109 || Math.abs(x + 139 - z * .67) < 21) continue;
    for (const side of [-1, 0, 1]) {
      part(garden, new three.ConeGeometry(1.15, 4 + scatter(i + side) * 5, 3),
        side ? 0x408449 : 0x9ab951, [x + side * 1.6, 6, z], [0, 0, -side * .55]);
    }
    if (i % 4) continue;
    for (let p = 0; p < 5; p++) {
      const a = p * 2 * halfTurn / 5;
      part(garden, new three.OctahedronGeometry(1.24), ivory, [x + 1.5 * Math.cos(a), 10 + 1.5 * Math.sin(a), z]);
    }
    part(garden, new three.OctahedronGeometry(1.2), gold, [x, 10, z + .8]);
  }
  for (let index = 0; index < 36; index++) {
    const left = scatter(index + 123) * 154 - 189;
    const depth = scatter(index + 234) * 32 + 31;
    if (Math.abs(left + 139 - depth * .67) < 20 || Math.hypot(left - lawnCenter, (depth - 10) / .61) > 110) continue;
    sparkle(garden, [left, 8 + index % 7, depth], 2 + index % 3, index % 3 ? ivory : gold);
  }
  return {
    sway(time, pulse) {
      mobile.rotation.z = Math.sin(time * .87) * (.038 + pulse * .055);
    },
  };
}
