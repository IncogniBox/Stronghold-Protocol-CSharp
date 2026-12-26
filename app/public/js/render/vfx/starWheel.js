import { trapTile, REST_LONG_EVERY } from './boardTrap.js';
import { starGarden } from './starGarden.js';

const navy = 0x192c57;
const edge = 0x39578b;
const bronze = 0xb67329;
const gold = 0xffc460;
const ivory = 0xfff2c4;
const cyan = 0x53e5ed;
const quarterTurn = Math.PI / 2;

function starShape(three) {
  const shape = new three.Shape();
  shape.moveTo(0, 1);
  shape.quadraticCurveTo(.09, .12, .74, 0);
  shape.quadraticCurveTo(.09, -.12, 0, -1);
  shape.quadraticCurveTo(-.09, -.12, -.74, 0);
  shape.quadraticCurveTo(-.09, .12, 0, 1);
  return new three.ShapeGeometry(shape, 4);
}

function makeStars(three, root, center) {
  const material = new three.MeshBasicMaterial({ side: three.DoubleSide, transparent: true, depthWrite: false });
  const stars = new three.InstancedMesh(starShape(three), material, 16);
  stars.position.copy(center);
  stars.rotation.x = -.26;
  stars.frustumCulled = false;
  stars.visible = false;
  root.add(stars);
  const pose = new three.Object3D();
  const tint = new three.Color();
  return {
    draw(kind, progress) {
      stars.visible = progress < 1;
      if (!stars.visible) return;
      const cheer = kind === 'cheer';
      const battle = kind === 'battle' || kind === 'thread';
      const pout = kind === 'pout';
      stars.count = cheer ? 16 : pout ? 7 : 10;
      const ease = 1 - (1 - progress) ** 3;
      material.opacity = Math.min(1, (1 - progress) * 3);
      for (let index = 0; index < stars.count; index++) {
        const angle = index * Math.PI * 2 / stars.count + progress * .6;
        const radius = pout ? 41 - 23 * ease : battle ? 70 - 54 * ease : 22 + (30 + index % 3 * 7) * ease;
        const lift = pout ? -(32 + index % 3 * 10) * progress ** 2 : cheer ? progress * (65 + index % 4 * 12) : 0;
        pose.position.set(Math.cos(angle) * radius, Math.sin(angle) * radius + lift, 17);
        pose.rotation.z = Math.sin(angle * 3) * .36;
        pose.scale.setScalar((index % 2 ? 5 : 10) * Math.sin(Math.PI * progress));
        pose.updateMatrix();
        stars.setMatrixAt(index, pose.matrix);
        stars.setColorAt(index, tint.setHex(kind === 'alert' ? 0xff8977 : pout ? (index % 2 ? 0xa7caff : cyan) : index % 2 ? ivory : battle ? cyan : gold));
      }
      stars.instanceMatrix.needsUpdate = true;
      stars.instanceColor.needsUpdate = true;
    },
    destroy() {
      stars.dispose();
      material.dispose();
    },
  };
}

function makeThreadTrail(three, root, center) {
  const group = new three.Group();
  group.name = 'StarThread';
  group.position.copy(center);
  group.rotation.x = -.26;
  root.add(group);
  const material = new three.MeshBasicMaterial({color: gold, transparent: true, depthWrite: false});
  const spiral = Array.from({length: 97}, (_, index) => {
    const portion = index / 96;
    const angle = portion * Math.PI * 3.5;
    const radius = 8 + portion * 39;
    return new three.Vector3(Math.sin(angle)*radius, Math.cos(angle)*radius, 19);
  });
  const crown = [[0,0],[-4,53],[-28,68],[-55,93],[-22,82],[0,111],[21,82],[48,93],[27,68],[-28,68]]
    .map(([left, height]) => new three.Vector3(left, height, 19));
  function trail(path, segments, thickness) {
    const geometry = new three.TubeGeometry(path, segments, thickness, 6, false);
    const line = new three.Mesh(geometry, material);
    line.visible = false;
    group.add(line);
    return line;
  }
  const thread = trail(new three.CatmullRomCurve3(spiral), 144, 1.1);
  const route = new three.CurvePath();
  for (let index=1; index<crown.length; index++) route.add(new three.LineCurve3(crown[index-1], crown[index]));
  const constellation = trail(route, 180, .85);
  const lights = new three.InstancedMesh(starShape(three), new three.MeshBasicMaterial({
    color: ivory, transparent: true, depthWrite: false, side: three.DoubleSide
  }), crown.length);
  lights.frustumCulled = false;
  group.add(lights);
  const shuttle = trail(new three.CatmullRomCurve3([
    [50,-26,18], [67,1,20], [41,47,21], [-6,58,20], [-43,28,20], [-30,-9,20], [0,0,21]
  ].map(point => new three.Vector3(...point))), 96, .9);
  const pose = new three.Object3D();
  const distances = [0, ...route.getCurveLengths()].map(value=>value / route.getLength());
  return {
    draw(kind, progress) {
      const cheer = kind === 'cheer';
      const tap = kind === 'tap' || kind === 'thread';
      group.visible = progress < 1 && (cheer || tap || kind === 'intro' || kind === 'dream');
      if (!group.visible) return;
      thread.visible = !cheer && !tap;
      shuttle.visible = tap;
      constellation.visible = cheer;
      const line = tap ? shuttle : cheer ? constellation : thread;
      const travel = tap ? .5 - .5 * Math.cos(Math.PI * Math.min(1, progress / .82))
        : Math.min(1, progress / (cheer ? .62 : .79));
      const fade = Math.min(1, (1-progress)*4);
      const segments = line.geometry.parameters.tubularSegments;
      const start = tap ? Math.floor(segments * Math.max(0, (progress - .35) / .65)) : 0;
      line.geometry.setDrawRange(start * 36, (Math.floor(segments*travel) - start) * 36);
      material.opacity = fade;
      material.color.setHex(kind==='dream' || tap ? cyan : gold);
      lights.material.opacity = fade;
      const path = line.geometry.parameters.path;
      path.getPointAt(travel, pose.position);
      pose.scale.setScalar(11 * Math.min(1, (1-travel)*8, tap ? progress * 8 : 1));
      pose.updateMatrix();
      lights.setMatrixAt(0,pose.matrix);
      lights.count = 1;
      if (cheer) for (let index=1; index<crown.length-1; index++) {
        if (distances[index]>travel) break;
        const glow = Math.min(1, (travel-distances[index])*12);
        pose.position.copy(crown[index]);
        pose.position.z += 1;
        pose.scale.setScalar(glow * (index===5 ? 13 : 6 + 2*Math.sin(progress*16+index)));
        pose.updateMatrix();
        lights.setMatrixAt(lights.count++,pose.matrix);
      }
      lights.instanceMatrix.needsUpdate = true;
    },
    destroy() {
      material.dispose();
      lights.material.dispose();
      lights.dispose();
    }
  };
}

export function buildWheel(board, canMove = () => true) {
  const three = board.THREE;
  const root = new three.Group();
  root.name = 'StarWindowSpinningWheel';
  root.rotation.set(quarterTurn, .38, 0);
  const frame = new three.Group();
  const rotor = new three.Group();
  const pendant = new three.Group();
  const bobbin = new three.Group();
  root.add(frame, rotor, pendant, bobbin);
  const spun = new three.Group();
  root.add(spun);
  const axisHeight = 86;
  rotor.position.set(-15, axisHeight, 0);
  rotor.rotation.x = -.26;
  pendant.position.set(62, 54, 2);
  bobbin.position.set(35, 60, 0);

  const enamel = new three.MeshStandardMaterial({ vertexColors: true, roughness: .42, metalness: .16 });
  const gilt = new three.MeshStandardMaterial({ vertexColors: true, roughness: .32, metalness: .46, emissive: 0x482303 });
  const shine = new three.MeshBasicMaterial({ vertexColors: true });
  const batches = new Map();
  function part(parent, geometry, color, position, rotation = [0, 0, 0]) {
    const shade = typeof color === 'function' ? color : null;
    const material = color === gold || color === bronze ? gilt : shade || color === cyan || color === ivory ? shine : enamel;
    if (!batches.has(parent)) batches.set(parent, new Map());
    const group = batches.get(parent);
    if (!group.has(material)) group.set(material, { positions: [], normals: [], colors: [], indices: [] });
    const batch = group.get(material);
    const offset = batch.positions.length / 3;
    geometry.applyMatrix4(new three.Matrix4().makeRotationFromEuler(new three.Euler(...rotation)));
    geometry.translate(...position);
    const tint = new three.Color(shade ? 0xffffff : color);
    const { position: vertices, normal } = geometry.attributes;
    batch.positions.push(...vertices.array);
    batch.normals.push(...normal.array);
    for (let index = 0; index < vertices.count; index++) {
      // Bake local gradients into the existing batches, without extra textures or passes.
      if (shade) shade(tint, vertices.getX(index), vertices.getY(index), vertices.getZ(index),
        normal.getX(index), normal.getY(index), normal.getZ(index));
      batch.colors.push(tint.r, tint.g, tint.b);
    }
    const count = geometry.index?.count ?? vertices.count;
    for (let index = 0; index < count; index++) batch.indices.push(offset + (geometry.index ? geometry.index.getX(index) : index));
    geometry.dispose();
  }
  function rod(parent, start, end, radius, color) {
    const from = new three.Vector3(...start);
    const to = new three.Vector3(...end);
    const axis = to.clone().sub(from);
    const tube = new three.CylinderGeometry(radius, radius, axis.length(), 12);
    tube.applyQuaternion(new three.Quaternion().setFromUnitVectors(new three.Vector3(0, 1, 0), axis.normalize()));
    part(parent, tube, color, from.lerp(to, .5).toArray());
  }
  function thread(points, radius = .56) {
    const curve = new three.CatmullRomCurve3(points.map(point => new three.Vector3(...point)));
    part(spun, new three.TubeGeometry(curve, points.length * 6, radius, 6, false), ivory, [0, 0, 0]);
    return curve;
  }
  function gem(parent, position, size, color) {
    part(parent, new three.OctahedronGeometry(1).scale(...size), color, position);
  }

  for (const [height, radius, thickness, color] of [[3, 49, 6, navy], [6, 49, 1.5, gold], [8, 46, 3, edge], [10, 43, 1, navy]]) {
    part(frame, new three.CylinderGeometry(radius, radius, thickness, 48).scale(1, 1, .6), color, [0, height, 0]);
  }
  for (const radius of [33, 42]) {
    part(frame, new three.TorusGeometry(radius, .85, 6, 48).scale(1, .6, 1), gold, [0, 10.6, 0], [quarterTurn, 0, 0]);
  }
  for (let index = 0; index < 24; index++) {
    const angle = index * Math.PI / 12;
    const major = index % 3 === 0;
    const mark = new three.BoxGeometry(major ? 2 : 1, 1, major ? 8 : 4).rotateY(angle).scale(1, 1, .6);
    part(frame, mark, major ? ivory : gold, [37 * Math.sin(angle), 11, 22.2 * Math.cos(angle)]);
  }
  for (const side of [-1, 1]) {
    for (const foot of [-1, 1]) {
      rod(frame, [side*33, 10, foot*13], [side*26, 34, foot*7], 3.6, navy);
      part(frame, new three.CylinderGeometry(4, 5, 3, 12), gold, [side*33, 12, foot*13]);
    }
    rod(frame, [-15, 12, side*23], [-15, axisHeight, side*11], 2.8, navy);
    for (const height of [13, 37, 74]) {
      const depth = side * (23 - (height - 12) * 12 / (axisHeight - 12));
      rod(frame, [-15, height-1.4, depth], [-15, height+1.4, depth], 3.7, gold);
    }
  }
  for (const [height, thickness, color] of [[30, 2, bronze], [35, 8, navy], [40, 2, gold]]) {
    part(frame, new three.BoxGeometry(91, thickness, 25), color, [0, height, 0]);
  }
  for (const left of [-34, -17, 0, 17, 34]) gem(frame, [left, 35, 13], [3, 3, 1.5], gold);

  part(rotor, new three.RingGeometry(23, 37, 48), navy, [0, 0, -3]);
  const honey = new three.Color(0xffcc73);
  const brassLight = new three.Color(0xfff7cb);
  part(rotor, new three.TorusGeometry(39, 4.8, 16, 72), (t, x, y, z, nx, ny, nz) => {
    const light = Math.max(0, .82 * nz + .49 * ny - .28 * nx);
    t.setHex(0x582c25).lerp(honey, light ** 3).lerp(brassLight, light ** 24);
  }, [0, 0, 0]);
  for (const [radius, thickness, depth, color] of [[39, 1, 4.4, gold], [39, 1, -4.4, bronze],
    [23, .9, -2, gold],
    [35, 1.2, 2, gold], [43, .9, 1, edge], [32, .5, 1, ivory]]) {
    part(rotor, new three.TorusGeometry(radius, thickness, 8, 48), color, [0, 0, depth]);
  }
  for (let i = 0; i < 36; i++) {
    const a = i * Math.PI / 18;
    part(rotor, new three.BoxGeometry(.68, i % 3 ? 2 : 4, .5), gold,
      [29 * Math.sin(a), 29 * Math.cos(a), -2.6], [0, 0, -a]);
  }
  for (let index = 0; index < 6; index++) {
    const angle = index * Math.PI / 3;
    const radial = (distance, depth) => [Math.sin(angle)*distance, Math.cos(angle)*distance, depth];
    rod(rotor, radial(0, 0), radial(37, 0), 1.8, bronze);
    part(rotor, new three.CylinderGeometry(4, 1, 22, 5), gold, radial(15, 0), [0, 0, -angle]);
    part(rotor, new three.ConeGeometry(4, 9, 5), ivory, radial(30, 0), [0, 0, -angle]);
    part(rotor, new three.SphereGeometry(1.8, 8, 6), gold, radial(39, 4.6));
    gem(rotor, [28 * Math.sin(angle + Math.PI / 6), 28 * Math.cos(angle + Math.PI / 6), -2], [1.3, 2.3, 1], ivory);
  }
  rod(frame, [-15, axisHeight, -14], [-15, axisHeight, 14], 3, bronze);
  rod(rotor, [0, 0, -6], [0, 0, 9], 8, gold);
  rod(rotor, [0, 0, 9], [0, 0, 15], 6, navy);
  part(rotor, new three.TorusGeometry(5.8, .75, 6, 24), gold, [0, 0, 15]);
  gem(rotor, [0, 0, 16], [5, 5, 4], cyan);

  rod(frame, [38, 40, 0], [38, 59, 0], 3, bronze);
  rod(bobbin, [-15, 0, 0], [15, 0, 0], 2, gold);
  rod(bobbin, [-10, 0, 0], [10, 0, 0], 8, 0xffefd5);
  for (const end of [-11, 11]) rod(bobbin, [end-1, 0, 0], [end+1, 0, 0], 10, gold);
  const winding = Array.from({ length: 145 }, (_, i) => {
    const a = i * Math.PI / 6;
    const radius = 8 + .7 * Math.sin(i * Math.PI / 144);
    return new three.Vector3(i / 8 - 9, radius * Math.cos(a), radius * Math.sin(a));
  });
  part(bobbin, new three.TubeGeometry(new three.CatmullRomCurve3(winding), 288, .74, 6),
    (t, x, y, z, nx, ny, nz) => t.setHex(0xa97653).lerp(brassLight, Math.max(0, .62 * ny + .76 * nz)),
    [0, 0, 0]);
  const rimPath = Array.from({ length: 15 }, (_, index) => {
    const angle = -Math.PI + index * Math.PI / 9;
    const point = new three.Vector3(39 * Math.sin(angle), 39 * Math.cos(angle), 6);
    return point.applyEuler(rotor.rotation).add(rotor.position).toArray();
  });
  const silk = thread([...rimPath, [25, 65, 12], [29, 56, 11], [35, 60, 8]], .68);
  const glint = new three.Mesh(starShape(three), new three.MeshBasicMaterial({
    color: 0xfff9da, transparent: true, depthWrite: false, side: three.DoubleSide,
  }));
  glint.rotation.x = rotor.rotation.x;
  glint.visible = false;
  root.add(glint);
  thread([[38, 67, 3], [53, 69, 3], [60, 65, 2], [62, 54, 2]]);
  rod(pendant, [0, 0, 0], [0, -21, 0], .5, gold);
  gem(pendant, [0, -23, 0], [3, 10, 3], ivory);
  gem(pendant, [0, -23, 0], [7, 3, 3], gold);
  gem(pendant, [0, -12, 0], [2, 3, 2], cyan);

  const garden = starGarden(three, root, part, rod, { navy, gold, ivory, cyan });
  for (const [parent, group] of batches) {
    for (const [material, batch] of group) {
      const geometry = new three.BufferGeometry();
      geometry.setAttribute('position', new three.Float32BufferAttribute(batch.positions, 3));
      geometry.setAttribute('normal', new three.Float32BufferAttribute(batch.normals, 3));
      geometry.setAttribute('color', new three.Float32BufferAttribute(batch.colors, 3));
      geometry.setIndex(batch.indices);
      parent.add(new three.Mesh(geometry, material));
    }
  }
  const shadow = new three.MeshBasicMaterial({ color: 0x16152d, transparent: true, opacity: .32, depthWrite: false });
  const contact = new three.Mesh(new three.CircleGeometry(1, 40), shadow);
  contact.rotation.x = -quarterTurn;
  contact.scale.set(54, 34, 1);
  contact.position.set(2, .5, -2);
  frame.add(contact);
  const stars = makeStars(three, root, rotor.position);
  const trail = makeThreadTrail(three, root, rotor.position);
  board.dynamic.add(root);
  const baseGlow = gilt.emissive.clone();
  const warm = new three.Color(0xffa32c);
  const cool = new three.Color(0x349bd8);
  const warning = new three.Color(0xfd6753);
  let paused = false;
  let phase = null;
  let speed = .38;
  let time = 0;
  let travel = 0;
  let quiet = 0;
  let effect = {kind:'intro',age:0,duration:1.45};
  const handle = {
    root,
    hit(x, y) {
      const { w, h } = board.size;
      const ray = new three.Raycaster();
      ray.setFromCamera({ x: 2 * x / w - 1, y: 1 - 2 * y / h }, board.camera);
      const local = ray.ray.clone().applyMatrix4(rotor.matrixWorld.clone().invert());
      const point = local.intersectPlane(new three.Plane(new three.Vector3(0, 0, 1), 0), new three.Vector3());
      return (point && point.lengthSq() <= 44 ** 2) || ray.intersectObjects([frame, bobbin, pendant], true).length > 0;
    },
    trigger(kind) {
      if (kind === 'tap' && (effect?.kind === 'cheer' || effect?.kind === 'pout' ||
          (effect?.kind === 'tap' && effect.age < .25))) return false;
      quiet = 0;
      effect = { kind, age: 0, duration: ({cheer:2.25, dream:2.5, intro:1.45, tap:1.24, pout:1.72, thread:1.88, alert:1.4})[kind] ?? 1.15 };
      return true;
    },
    animate(mode, elapsed, moving) {
      elapsed = Number.isFinite(elapsed) ? Math.max(0, elapsed) : 0;
      const battle = mode === 'battle';
      if (battle && paused && moving) return;
      if (!battle && ['thread','alert'].includes(effect?.kind)) effect = null;
      if (moving && battle && phase !== mode) handle.trigger('battle');
      phase = mode;
      if (!moving) effect = null;
      quiet = !moving || battle || effect ? 0 : quiet + elapsed;
      if (quiet >= REST_LONG_EVERY) handle.trigger('dream');
      if (effect) effect.age += elapsed;
      const progress = effect ? Math.min(1, effect.age / effect.duration) : 1;
      const pulse = progress < 1 ? Math.sin(progress * Math.PI) : 0;
      const kind = effect?.kind;
      const intro = kind === 'intro';
      const dream = kind === 'dream';
      const pout = kind === 'pout';
      const arrive = Math.min(1, progress * 1.55);
      const ease = 1 - (1-arrive)**3;
      rotor.scale.setScalar(intro ? .14 + .86*ease : 1);
      rotor.position.y = axisHeight - (intro ? 38*(1-ease) : 0);
      bobbin.scale.setScalar(intro ? ease : 1);
      pendant.scale.setScalar(intro ? ease : 1);
      trail.draw(kind, progress);
      // The portrait winks at .31 s and lifts its head at .43 s.
      const delay = kind === 'thread' ? .63 : kind === 'tap' ? .31 : kind === 'cheer' ? .43 : pout ? .14 : 0;
      const burst = effect ? Math.max(0, (effect.age - delay) / (effect.duration - delay)) : 1;
      stars.draw(kind, intro || dream ? 1 : Math.min(1, burst));
      gilt.emissive.copy(baseGlow).lerp(kind === 'alert' ? warning : kind === 'battle' || kind === 'thread' || pout ? cool : warm, pulse * (pout ? .24 : .77));
      if (progress === 1) effect = null;
      const wound = intro ? Math.max(0,Math.min(1,(progress-.3)*3)) : 1;
      for (const mesh of spun.children) {
        const total = mesh.geometry.index.count;
        mesh.geometry.setDrawRange(0, Math.floor(total*wound/3)*3);
      }
      glint.visible = moving && wound === 1;
      if (!moving) return;
      time += elapsed;
      garden.sway(time, pulse);
      speed += ((battle ? 1.12 : .38) - speed) * (1 - Math.exp(-elapsed * 4));
      const turn = elapsed * (pout ? speed * (1 - pulse) - .97 * pulse ** 2 :
        speed + (dream ? -1.68*pulse*pulse : pulse * 3));
      rotor.rotation.z -= turn;
      bobbin.rotation.x += turn * 4.7;
      pendant.rotation.z = Math.sin(time * 2.2) * .14 + (pout ? -.31 * pulse : Math.sin(time * 8) * pulse * .25);
      travel = (1 + travel + elapsed * (dream || pout ? .05 : .17) + turn * .16) % 1;
      silk.getPointAt(travel, glint.position);
      glint.position.z += 2;
      glint.scale.setScalar((7 + 3 * pulse) * Math.min(1, travel * 10, (1 - travel) * 10));
      glint.material.color.setHex(battle || dream || pout ? cyan : ivory);
    },
    destroy() {
      board.dynamic.remove(root);
      globalThis.removeEventListener?.('star-window:portrait', respond);
      globalThis.removeEventListener?.('star-window:pause', pause);
      globalThis.removeEventListener?.('star-window:result', settle);
      stars.destroy();
      trail.destroy();
      glint.material.dispose();
      root.traverse(node => node.geometry?.dispose());
      for (const material of [enamel, gilt, shine, shadow]) material.dispose();
      board.devices.delete(handle);
    },
  };
  function respond({ detail }) {
    if (phase === 'battle' && !paused && root.parent && root.visible && canMove() &&
        (detail === 'thread' || detail === 'alert') && (!effect || (effect.kind === 'thread' && detail === 'alert'))) handle.trigger(detail);
    if (root.parent && root.visible && canMove() && (detail === 'tap' || detail === 'pout')) handle.trigger(detail);
  }
  function pause({ detail }) { paused = !!detail; }
  function settle({ detail }) {
    if (!root.parent || !root.visible || !canMove()) return;
    if (detail === 'mint') handle.trigger('cheer');
    else if (detail === 'red') handle.trigger('pout');
    else handle.trigger('dream');
  }
  globalThis.addEventListener?.('star-window:result', settle);
  globalThis.addEventListener?.('star-window:pause', pause);
  globalThis.addEventListener?.('star-window:portrait', respond);
  board.devices.add(handle);
  return handle;
}

export function starWheel(settings) {
  const reduced = globalThis.matchMedia?.('(prefers-reduced-motion: reduce)');
  let wheel;
  const moving = () => settings.themeMotion !== false && !reduced?.matches;
  function update(board, mode, elapsed) {
    if (wheel && !wheel.root.parent) wheel = null;
    if (settings.uiTheme !== 'sleepless-star-window') {
      wheel?.destroy();
      wheel = null;
      return;
    }
    if (wheel) wheel.root.visible = false;
    if (board.stage?.arena && !/sub_01$/.test(board.stage.scenePiece?.group || '')) return;
    const grid = board.board?.grid;
    const tile = trapTile(grid);
    if (!tile) return;
    const { row, col } = tile;
    wheel ??= buildWheel(board, moving);
    wheel.root.visible = true;
    wheel.root.position.set(col, row, Number(grid[row][col].h) || 0);
    wheel.root.scale.setScalar(1 / (grid[row][col+1]?.glyph === '#' ? 82 : 148));
    wheel.animate(mode, elapsed, moving());
  }
  return {
    update,
    tap(x, y) {
      if (wheel?.root.parent && wheel.root.visible && moving() && wheel.hit(x, y) && wheel.trigger('tap')) {
        globalThis.dispatchEvent?.(new Event('star-window:spindle'));
      }
    },
  };
}
