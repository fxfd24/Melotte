// Exercise the real projection math. Canvas calls are recorded, not rasterized here.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

let transforms = 0;
const noop = () => {};
const gradient = () => ({ addColorStop: noop });
const context = {
  arc: noop, beginPath: noop, closePath: noop, drawImage: noop, fill: noop, fillRect: noop,
  lineTo: noop, moveTo: noop, quadraticCurveTo: noop, restore: noop, rotate: noop, save: noop,
  scale: noop, stroke: noop, translate: noop, createLinearGradient: gradient, createRadialGradient: gradient,
  setTransform(...args) {
    assert.ok(args.every(Number.isFinite), 'Invalid tunnel transform');
    transforms++;
  },
};
const canvas = () => ({ getContext: () => context });
const environment = {
  URL, URLSearchParams, navigator: {}, location: { search: '' }, matchMedia: () => ({ matches: false }),
  document: { currentScript: { src: 'file:///atlas.js' }, querySelector: canvas, createElement: canvas },
  Path2D: class { moveTo() {} quadraticCurveTo() {} bezierCurveTo() {} closePath() {} addPath() {} },
};
const sky = fs.readFileSync(path.join(__dirname, 'presets/atlas/sky.js'), 'utf8');
const frame = vm.runInNewContext(sky + `
  (route, phase, width, height) => {
    path = route;
    w = width; h = height; S = min(w, h); dpr = 1;
    tunnel(0.047 + phase * 0.162, 0, {
      centerX: w / 2, centerY: h / 2, arrival: 0.5, star: 1, flare: 0.1, distance: 0,
    });
  }`, environment);

// At the exact wrap the last ring used to sample beyond the end of the path.
for (const route of [0, 1]) {
  for (const [width, height] of [[390, 844], [1536, 864]]) {
    for (const phase of [0.7951155562501085, 2.965593582330572, 4.050832595370804]) {
      for (const delta of [-1e-8, 0, 1e-8]) {
        transforms = 0;
        frame(route, phase + delta, width, height);
        assert.ok(transforms > 2, 'The tunnel must still draw rings at a cycle boundary');
      }
    }
  }
}
