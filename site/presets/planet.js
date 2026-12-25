/* Melotte · shaded worlds. One procedural sphere and a tilted dust disk.
   Orthographic rays +Z, world units measured in planetary radii. */
(() => {
  'use strict';
  const vertex = `
    attribute vec2 point;
    varying vec2 uv;
    void main() {
      uv = point * vec2(2.4, 1.5);
      gl_Position = vec4(point, 0., 1.);
    }`;
  const fragment = `
    precision highp float;
    varying vec2 uv;
    uniform sampler2D field;
    uniform vec3 dark, mid, light, glow;
    uniform float opening, tilt, rings, turn, pixel;
    uniform int terrain;
    const float tau = 6.28318530718;
    mat2 rot(float a) { return mat2(cos(a), -sin(a), sin(a), cos(a)); }

    // Value noise in three dimensions. Two neighbouring slices share a texel.
    float noise3(vec3 p) {
      vec3 i = floor(p), f = fract(p);
      f = f*f*(3. - 2.*f);
      vec2 xy = i.xy + vec2(37.,17.)*i.z + f.xy + .5;
      vec2 n = texture2D(field, xy / 256.).rg;
      return mix(n.r, n.g, f.z);
    }
    float clouds(vec3 p) {
      float v = .51 * noise3(p);
      p = p.zyx * 2.08 + 4.2;
      v += .26 * noise3(p);
      p = p.yzx * 2.1 + 8.3;
      v += .135 * noise3(p);
      v += .07 * noise3(p * 2.15);
      return v;
    }
    vec3 surface(vec3 p, out float relief) {
      relief = 0.;
      if (terrain == 3) return dark;
      p.xz = rot(turn) * p.xz;
      vec3 warp = vec3(noise3(p * 3.2), noise3(p.zyx * 4.1), clouds(p * 5.)) - .5;
      float base = clouds(3.*p + warp * 1.55);
      float fine = clouds(p * 43. + warp * 5.);
      if (terrain == 0) {
        // Small whorls shear into the latitudinal winds.
        float y = p.y + .023*warp.y + .072*(base-.5) + .008*(fine-.5);
        float jet = noise3(vec3(13.5*y,1.3,1.2));
        float waves = noise3(vec3(5.,68.*y,9.7)) - .5;
        float flecks = noise3(vec3(y*238.,p.z*6.,p.x*6.));
        float storm = smoothstep(.5,.79,clouds(vec3(p.x*11.,y*65.,p.z*13.) + 2.7*warp));
        float v = .53*jet + .35*base + .32*waves + .12*flecks + .42*storm;
        vec3 pigment = mix(dark*1.6,mid,smoothstep(.04,.55,v));
        pigment = mix(pigment,glow,.54*smoothstep(.27,.75,base+waves*.42));
        pigment = mix(pigment,light, smoothstep(.4,.91,v));
        return pigment * (.91+.18*fine);
      }
      float high = clouds(p*13. + 2.*warp + base);
      float layers = .52*base + .28*high + .2*fine;
      float grit = noise3(228.*p);
      if (terrain == 2) {
        float seam = abs(layers-.48);
        float frost = smoothstep(.22,.74,layers + (grit-.5)*.045);
        float crack = 1. - smoothstep(.001,.012,seam);
        vec3 ocean = mix(dark,mid,frost);
        relief = .5*(high-.5) + .23*(fine-.5) + .12*crack;
        return mix(ocean,light,smoothstep(.47,.67,layers) + .48*crack);
      }
      vec3 rock = mix(dark,mid,smoothstep(.24,.56,layers));
      rock = mix(rock,light,.8*smoothstep(.48,.71,layers));
      float ridge = abs(clouds(p*25. + 4.0*warp) - .56);
      relief = .85*(high-.5) + .55*(fine-.5) + .24*grit - .32*ridge;
      return rock * (.87 + .19*grit + .23*high);
    }
    float dust(float radius) {
      if (radius < 1.23 || radius > 2.26) return 0.;
      float t = (radius-1.23) / 1.03;
      float a = smoothstep(.0,.27,t) * (1.-smoothstep(.76,.88,t));
      a *= 1. - .94*smoothstep(.43,.441,t)*(1.-smoothstep(.47,.478,t));
      a *= 1. - .74*smoothstep(.595,.603,t)*(1.-smoothstep(.614,.62,t));
      float filament = noise3(vec3(139.*t,0.,0.));
      float v = a*(.5+.32*noise3(vec3(37.*t,4.,7.))+.18*filament);
      return min(1., v + .57*exp(-abs(t-.91)*240.)+.45*exp(-abs(t-.996)*172.)
                      +.67*exp(-abs(t-.406)*208.)+.42*exp(-abs(t-.15)*236.));
    }
    void main() {
      vec2 p = rot(tilt) * uv;
      float r = length(p);
      vec3 sun = normalize(vec3(-.72,.79,.15));
      if (terrain == 1) sun = normalize(vec3(.84,.55,-.16));
      if (terrain == 2) sun = normalize(vec3(-.54,.56,-.11));
      if (terrain == 3) sun = normalize(vec3(-.11,.16,-1.));
      sun.xy = rot(tilt) * sun.xy;
      float o = opening, c = sqrt(1.-o*o);
      vec3 pole = vec3(0.,c,o);
      float ringZ = -p.y*c/o;
      vec3 ringPos = vec3(p, ringZ);
      float rho = length(ringPos);
      float radius = max(r-1.,0.);
      float fringe = max(0., dot(p/max(r,.01),normalize(sun.xy))*.5+.5);
      float haze = (exp(-radius*7.)*.28 + exp(-radius*34.)*.63 + exp(-radius*140.)*.42);
      vec3 air = mix(glow,light,fringe);
      float alpha = min(.99, haze*(.09+.91*fringe*fringe));
      vec3 color = air*alpha;
      if (r <= 1.+pixel) {
        vec3 n = normalize(vec3(p,sqrt(max(0.,1.-r*r))));
        vec3 sphere = vec3(n.x, dot(n,pole), dot(n,vec3(0.,-o,c)));
        float relief;
        vec3 albedo = surface(sphere,relief);
        float direct = dot(n,sun);
        float wrap = max(0.,(direct+.14)/1.14);
        float day = smoothstep(-.21,.38,direct);
        float brightness = (.22+.8*sqrt(wrap)+relief)*day;
        float scatter = pow(1.-n.z,2.);
        vec3 lit = mix(dark*.88, albedo, max(.0,brightness));
        lit += glow*(.064+.065*day)*(.5+.5*n.x);
        lit += light*(.033+.11*day)*pow(max(0.,direct),4.);
        // Ring shadow falls on the hemisphere opposite the light.
        if (rings>.0 && dot(sun,pole)>.02) {
          float h = -dot(n,pole)/dot(sun,pole);
          if (h>0.) lit *= 1.-.52*dust(length(n+sun*h))*rings;
        }
        lit += mix(glow,air,day)*scatter*(.25+.75*day);
        lit += vec3(.6,.81,1.)*pow(scatter,5.)*fringe;
        if (terrain == 3) {
          lit = dark*.8 + glow*(.095 + .32*scatter) + air*pow(scatter,5.)*(.25+fringe);
        }
        float opacity = 1.-smoothstep(1.-pixel,1.+pixel,r);
        color = mix(color,lit,opacity);
        alpha = mix(alpha,1.,opacity);
      }
      if (rings>0. && (r>1. || ringZ>0.) && rho<2.27 && rho>1.22) {
        float den = dust(rho);
        float side = dot(ringPos,sun);
        float shadow = length(ringPos - sun * min(side,0.));
        float illumination = .22 + .78*smoothstep(.93,1.13,shadow);
        vec3 dustColor = mix(glow,light,.54+.4*sin(11.*rho+.8));
        dustColor = mix(dustColor,vec3(1.),.24+.19*cos(52.*rho));
        dustColor *= illumination * (.77+.35*den);
        float opacity = min(1.,rings*den);
        color = mix(color,dustColor,opacity);
        alpha += (1.-alpha)*opacity;
      }
      gl_FragColor = vec4(min(vec3(alpha),color),alpha);
    }`;

  // The WebGL context is local to the decorative canvas. No GPU fingerprinting,
  // remote textures, time loop, pointer tracking or fixed frame-rate timer.
  function create(canvas, baking = false) {
    const gl = canvas.getContext('webgl', {
      alpha:true, antialias:false, depth:false, stencil:false, premultipliedAlpha:true,
      preserveDrawingBuffer:baking, powerPreference:'low-power', failIfMajorPerformanceCaveat:!baking
    });
    if (!gl) return null;
    const program = gl.createProgram();
    function attach(type, code) {
      const shader = gl.createShader(type);
      gl.shaderSource(shader,code);
      gl.compileShader(shader);
      gl.attachShader(program,shader);
      gl.deleteShader(shader);
    }
    attach(gl.VERTEX_SHADER, vertex);
    attach(gl.FRAGMENT_SHADER, fragment);
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program,gl.LINK_STATUS)) {
      if (baking) throw new Error(gl.getProgramInfoLog(program));
      gl.deleteProgram(program);
      return null;
    }
    gl.disable(gl.DITHER);
    gl.useProgram(program);
    const buf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER,buf);
    gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1, 3,-1, -1,3]),gl.STATIC_DRAW);
    const point = gl.getAttribLocation(program,'point');
    gl.enableVertexAttribArray(point);
    gl.vertexAttribPointer(point,2,gl.FLOAT,false,0,0);
    const uniforms = Object.fromEntries(['field','dark','mid','light','glow','tilt','rings','pixel',
      'terrain','opening','turn'].map(name=>[name,gl.getUniformLocation(program,name)]));
    const texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D,texture);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
    gl.uniform1i(uniforms.field,0);
    let lastSeed;
    function noiseTexture(seed) {
      const bytes = new Uint8Array(256*256*4);
      let value = seed;
      for (let i=0;i<bytes.length;i+=4) {
        value = (Math.imul(value,1664525)+1013904223)>>>0;
        bytes[i] = value>>>24;
      }
      for (let y=0;y<256;y++) for (let x=0;x<256;x++) {
        const j = ((y+17)&255)*256+((x+37)&255);
        bytes[4*(y*256+x)+1] = bytes[4*j];
        bytes[4*(y*256+x)+3] = 255;
      }
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,256,256,0,gl.RGBA,gl.UNSIGNED_BYTE,bytes);
      lastSeed=seed;
    }
    const rgb = hex => [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255);
    return {
      draw(preset,spin = 0, pitch = 0) {
        if (gl.isContextLost()) return false;
        if (lastSeed !== preset.seed) noiseTexture(preset.seed);
        gl.viewport(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight);
        gl.uniform3fv(uniforms.dark,rgb(preset.shadow));
        gl.uniform3fv(uniforms.mid,rgb(preset.middle));
        gl.uniform3fv(uniforms.light,rgb(preset.light));
        gl.uniform3fv(uniforms.glow,rgb(preset.accent));
        gl.uniform1i(uniforms.terrain,['gas','rock','ice','eclipse'].indexOf(preset.terrain));
        gl.uniform1f(uniforms.pixel,2.4/gl.drawingBufferWidth);
        gl.uniform1f(uniforms.opening,preset.opening + pitch);
        gl.uniform1f(uniforms.tilt,preset.tilt*Math.PI/180);
        gl.uniform1f(uniforms.rings,preset.rings);
        gl.uniform1f(uniforms.turn,spin);
        gl.drawArrays(gl.TRIANGLES,0,3);
        return true;
      },
      destroy() {
        gl.deleteTexture(texture);
        gl.deleteBuffer(buf);
        gl.deleteProgram(program);
      }
    };
  }
  self.MelottePlanet = {create};
})();
