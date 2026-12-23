// The network map: each group is a hub with its devices on an ellipse around it, sorted by category.
// Drawing happens only on request, so an idle map costs nothing.

const NODE_RADIUS = 21;
const MOVE_MS = 350;
const CLICK_SLOP = 4;
const LABEL_LENGTH = 18;
const CATEGORIES = ['media', 'printers', 'storage', 'smart-home', 'computers', 'other'];

export function create(canvas, tooltip, dotnet) {
  const ctx = canvas.getContext('2d');
  const stop = new AbortController();
  const camera = { x: 0, y: 0, zoom: 1 };
  const glyphs = new Map();
  let nodes = new Map();
  let hubs = [];
  let shape = '';
  let room = null;
  let sideways = 0;
  let selected = null;
  let hovered = null;
  let userMoved = false;
  let frame = 0;
  let moveStart = 0;
  let colours = null;

  const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

  function requestDraw() {
    frame ||= requestAnimationFrame(draw);
  }

  // A canvas cannot use CSS variables, and light-dark() only resolves on a real element.
  function readColours() {
    const probe = document.createElement('span');
    canvas.parentElement.append(probe);
    const read = name => {
      probe.style.color = `var(--${name})`;
      return getComputedStyle(probe).color;
    };
    colours = Object.fromEntries([...CATEGORIES, 'ink', 'ink-3', 'line', 'canvas', 'surface'].map(n => [n, read(n)]));
    colours.font = getComputedStyle(canvas).fontFamily;
    probe.remove();
  }

  function layOut(groups) {
    // A tall canvas gets tall ellipses, with nearly every label beside its device. The room is for labels,
    // which are drawn larger relative to the devices when the map has to shrink to fit.
    const aspect = canvas.clientWidth / Math.max(1, canvas.clientHeight);
    const portrait = aspect < 0.9;
    const spacing = portrait ? { x: 62, y: 110 } : { x: 110, y: 62 };
    room = portrait ? { x: 225, y: 60 } : { x: 150, y: 48 };
    sideways = portrait ? 0.12 : 0.45;
    const clusters = groups.map(group => {
      // One empty slot between categories sets them apart.
      const slots = [];
      let previous = null;
      for (const node of group.nodes) {
        if (previous && previous !== node.category) slots.push(null);
        slots.push(node);
        previous = node.category;
      }
      if (group.nodes.length && group.nodes[0].category !== previous) slots.push(null);
      const rx = Math.max(portrait ? 95 : 160, slots.length * spacing.x / (2 * Math.PI));
      const ry = Math.max(95, slots.length * spacing.y / (2 * Math.PI));
      return { group, slots, rx, ry, w: 2 * (rx + room.x), h: 2 * (ry + room.y) };
    });

    // Fill rows until they are about as wide as the canvas is, relative to their height.
    const area = clusters.reduce((sum, c) => sum + c.w * c.h, 0);
    const rowWidth = Math.max(Math.sqrt(area * aspect), ...clusters.map(c => c.w));
    const placed = new Map();
    hubs = [];
    let x = 0, y = 0, rowHeight = 0;
    for (const c of clusters) {
      if (x > 0 && x + c.w > rowWidth) {
        x = 0;
        y += rowHeight;
        rowHeight = 0;
      }
      const cx = x + c.w / 2, cy = y + c.h / 2;
      hubs.push({ x: cx, y: cy, label: c.group.label, rx: c.rx, ry: c.ry });
      c.slots.forEach((node, i) => {
        if (!node) return;
        const angle = -Math.PI / 2 + i / c.slots.length * 2 * Math.PI;
        placed.set(node.id, { x: cx + c.rx * Math.cos(angle), y: cy + c.ry * Math.sin(angle), angle, hub: hubs.at(-1) });
      });
      x += c.w;
      rowHeight = Math.max(rowHeight, c.h);
    }
    return placed;
  }

  function update(groups) {
    const nextShape = JSON.stringify(groups.map(g => [g.label, g.nodes.map(n => [n.id, n.category])]));
    const changed = nextShape !== shape;
    const placed = changed ? layOut(groups) : null;
    const next = new Map();
    for (const node of groups.flatMap(g => g.nodes)) {
      const old = nodes.get(node.id);
      const target = placed?.get(node.id) ?? old;
      const from = old ? position(old) : target;
      next.set(node.id, { ...node, x: target.x, y: target.y, angle: target.angle, hub: target.hub, fromX: from.x, fromY: from.y });
    }
    const first = shape === '';
    nodes = next;
    if (hovered && !nodes.has(hovered)) setHovered(null);
    if (changed) {
      shape = nextShape;
      moveStart = first || reducedMotion.matches ? 0 : performance.now();
      if (!userMoved) fit();
    }
    requestDraw();
  }

  function progress() {
    const t = moveStart ? Math.min(1, (performance.now() - moveStart) / MOVE_MS) : 1;
    return 1 - (1 - t) ** 3;
  }

  function position(node) {
    const p = progress();
    return { x: node.fromX + (node.x - node.fromX) * p, y: node.fromY + (node.y - node.fromY) * p };
  }

  function fit() {
    userMoved = false;
    if (hubs.length === 0) return requestDraw();
    const left = Math.min(...hubs.map(h => h.x - h.rx)) - room.x;
    const right = Math.max(...hubs.map(h => h.x + h.rx)) + room.x;
    const top = Math.min(...hubs.map(h => h.y - h.ry)) - room.y;
    const bottom = Math.max(...hubs.map(h => h.y + h.ry)) + room.y;
    camera.zoom = Math.min(1.4, canvas.clientWidth / (right - left), canvas.clientHeight / (bottom - top));
    camera.x = canvas.clientWidth / 2 - (left + right) / 2 * camera.zoom;
    camera.y = canvas.clientHeight / 2 - (top + bottom) / 2 * camera.zoom;
    requestDraw();
  }

  function zoomBy(factor, x = canvas.clientWidth / 2, y = canvas.clientHeight / 2) {
    const zoom = Math.min(4, Math.max(0.15, camera.zoom * factor));
    camera.x = x - (x - camera.x) * zoom / camera.zoom;
    camera.y = y - (y - camera.y) * zoom / camera.zoom;
    camera.zoom = zoom;
    userMoved = true;
    requestDraw();
  }

  function draw() {
    frame = 0;
    if (!colours) readColours();
    const ratio = devicePixelRatio || 1;
    const width = Math.round(canvas.clientWidth * ratio), height = Math.round(canvas.clientHeight * ratio);
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    ctx.clearRect(0, 0, canvas.clientWidth, canvas.clientHeight);
    ctx.translate(camera.x, camera.y);
    ctx.scale(camera.zoom, camera.zoom);

    // Text keeps a readable size when the map is zoomed out to fit.
    const textScale = Math.min(1.8, Math.max(1, 0.85 / camera.zoom));
    ctx.lineWidth = 1.25;
    for (const node of nodes.values()) {
      const p = position(node);
      ctx.strokeStyle = node.id === selected || node.id === hovered ? colours[node.category] : colours.line;
      ctx.beginPath();
      ctx.moveTo(node.hub.x, node.hub.y);
      ctx.lineTo(p.x, p.y);
      ctx.stroke();
    }
    ctx.textBaseline = 'middle';
    for (const hub of hubs) drawHub(hub, textScale);
    for (const node of nodes.values()) drawNode(node, textScale);

    if (moveStart && performance.now() - moveStart < MOVE_MS) requestDraw();
    else moveStart = 0;
  }

  function drawHub(hub, textScale) {
    ctx.font = `600 ${13 * textScale}px ${colours.font}`;
    ctx.textAlign = 'center';
    const width = ctx.measureText(hub.label).width + 24, height = 28 * textScale;
    ctx.fillStyle = colours.surface;
    ctx.strokeStyle = colours['ink-3'];
    ctx.beginPath();
    ctx.roundRect(hub.x - width / 2, hub.y - height / 2, width, height, height / 2);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = colours.ink;
    ctx.fillText(hub.label, hub.x, hub.y);
  }

  function drawNode(node, textScale) {
    const { x, y } = position(node);
    const hue = colours[node.category];
    const active = node.id === selected || node.id === hovered;

    ctx.beginPath();
    ctx.arc(x, y, NODE_RADIUS, 0, 2 * Math.PI);
    ctx.fillStyle = colours.surface;
    ctx.fill();
    ctx.globalAlpha = node.id === selected ? 0.45 : 0.2;
    ctx.fillStyle = hue;
    ctx.fill();
    ctx.globalAlpha = 1;
    ctx.strokeStyle = node.isQuiet ? colours['ink-3'] : hue;
    ctx.lineWidth = active ? 3 : 1.5;
    ctx.setLineDash(node.isQuiet ? [4, 4] : []);
    ctx.stroke();
    ctx.setLineDash([]);

    let glyph = glyphs.get(node.glyph);
    if (!glyph) glyphs.set(node.glyph, glyph = new Path2D(node.glyph));
    ctx.save();
    ctx.translate(x - 12, y - 12);
    ctx.fillStyle = node.isQuiet ? colours['ink-3'] : hue;
    ctx.fill(glyph);
    ctx.restore();

    if (node.isNew) {
      ctx.beginPath();
      ctx.arc(x + NODE_RADIUS * 0.72, y - NODE_RADIUS * 0.72, 5.5, 0, 2 * Math.PI);
      ctx.fillStyle = hue;
      ctx.fill();
      ctx.strokeStyle = colours.canvas;
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    // Labels point away from the hub, where nothing else is drawn.
    const across = Math.cos(node.angle), down = Math.sin(node.angle);
    const side = Math.abs(across) > sideways;
    const gap = NODE_RADIUS + 8;
    ctx.textAlign = side ? (across > 0 ? 'left' : 'right') : 'center';
    ctx.font = `${active ? 650 : 500} ${13 * textScale}px ${colours.font}`;
    ctx.fillStyle = node.isQuiet ? colours['ink-3'] : colours.ink;
    ctx.fillText(
      node.label.length > LABEL_LENGTH ? `${node.label.slice(0, LABEL_LENGTH - 1).trimEnd()}…` : node.label,
      x + (side ? Math.sign(across) * gap : 0),
      y + (side ? 0 : Math.sign(down) * (gap + 6 * textScale)));
  }

  function nodeAt(x, y) {
    const wx = (x - camera.x) / camera.zoom, wy = (y - camera.y) / camera.zoom;
    const reach = Math.max(NODE_RADIUS + 3, 14 / camera.zoom);
    for (const node of nodes.values()) {
      const p = position(node);
      if (Math.hypot(p.x - wx, p.y - wy) <= reach) return node;
    }
    return null;
  }

  function setHovered(node, x = 0, y = 0) {
    if (hovered !== (node?.id ?? null)) {
      hovered = node?.id ?? null;
      canvas.style.cursor = node ? 'pointer' : 'grab';
      requestDraw();
    }
    tooltip.hidden = !node;
    if (!node) return;
    // Names come from the network, so they are only ever set as text.
    tooltip.textContent = `${node.label}\n${node.detail}`;
    tooltip.style.left = `${Math.max(0, Math.min(x + 14, canvas.clientWidth - tooltip.offsetWidth - 4))}px`;
    tooltip.style.top = `${Math.max(0, Math.min(y + 14, canvas.clientHeight - tooltip.offsetHeight - 4))}px`;
  }

  // Panning with one pointer, pinching with two.
  const pointers = new Map();
  let travelled = 0;
  const on = (target, type, handler, options) =>
    target.addEventListener(type, handler, { ...options, signal: stop.signal });

  on(canvas, 'pointerdown', e => {
    if (pointers.size === 0) travelled = 0;
    pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
    canvas.setPointerCapture(e.pointerId);
  });
  on(canvas, 'pointermove', e => {
    const last = pointers.get(e.pointerId);
    if (!last) return setHovered(nodeAt(e.offsetX, e.offsetY), e.offsetX, e.offsetY);
    const now = { x: e.offsetX, y: e.offsetY };
    travelled += Math.hypot(now.x - last.x, now.y - last.y);
    if (pointers.size === 2) {
      const other = [...pointers].find(([id]) => id !== e.pointerId)[1];
      const before = Math.hypot(last.x - other.x, last.y - other.y);
      zoomBy(Math.hypot(now.x - other.x, now.y - other.y) / Math.max(1, before), other.x, other.y);
    } else if (travelled > CLICK_SLOP) {
      camera.x += now.x - last.x;
      camera.y += now.y - last.y;
      userMoved = true;
      setHovered(null);
      requestDraw();
    }
    pointers.set(e.pointerId, now);
  });
  on(canvas, 'pointerup', e => {
    const wasClick = pointers.size === 1 && travelled <= CLICK_SLOP;
    pointers.delete(e.pointerId);
    const node = wasClick ? nodeAt(e.offsetX, e.offsetY) : null;
    if (node) dotnet.invokeMethodAsync('SelectDevice', node.id);
  });
  on(canvas, 'pointercancel', e => pointers.delete(e.pointerId));
  on(canvas, 'pointerleave', () => setHovered(null));
  on(canvas, 'wheel', e => {
    e.preventDefault();
    zoomBy(Math.exp(-e.deltaY * (e.ctrlKey ? 0.01 : 0.0015)), e.offsetX, e.offsetY);
  }, { passive: false });

  // Fluent raises this on <body>, without bubbling, so listen on the way down.
  on(document, 'themeChanged', () => {
    colours = null;
    requestDraw();
  }, { capture: true });

  const resize = new ResizeObserver(() => userMoved ? requestDraw() : fit());
  resize.observe(canvas);

  return {
    update,
    fit,
    zoomIn: () => zoomBy(1.3),
    zoomOut: () => zoomBy(1 / 1.3),
    select(id) {
      selected = id;
      requestDraw();
    },
    dispose() {
      stop.abort();
      resize.disconnect();
      cancelAnimationFrame(frame);
    },
  };
}
