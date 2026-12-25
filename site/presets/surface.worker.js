/* Keep shader compilation and GPU stalls out of scrolling and text layout.
   The main thread always has the matching WebP if WebGL is unavailable. */
'use strict';
importScripts('planet.js');
let surface, renderer;
self.onmessage = ({data}) => {
  const {preset,travel,w,requestId} = data;
  try {
    if (!surface) {
      surface = new OffscreenCanvas(w,w*5/8);
      renderer = self.MelottePlanet.create(surface);
    }
    if (!renderer) throw new Error('No WebGL');
    if (surface.width !== w) {
      surface.width = w;
      surface.height = w*5/8;
    }
    if (!renderer.draw(preset,travel*.46,travel*.064)) throw new Error('Context lost');
    const bitmap = surface.transferToImageBitmap();
    self.postMessage({bitmap,requestId},[bitmap]);
  } catch {
    self.postMessage({requestId});
  }
};
