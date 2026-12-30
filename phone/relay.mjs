// One process behind a trusted HTTPS reverse proxy. No account database,
// filesystem uploads, payload logging, cookies, WebSocket or public listener.
import http from 'node:http'
import { randomBytes, timingSafeEqual } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'

const packetLimit = 256 * 1024 + 1024
const files = new Map([
  ['/', ['text/html', 'index.html']],
  ['/phone.css', ['text/css', 'phone.css']],
  ['/phone.js', ['text/javascript', 'phone.js']],
  ['/scan.js', ['text/javascript', 'scan.js']],
  ['/cipher.js', ['text/javascript', 'cipher.js']]
].map(([path, [type, file]]) => [path, [type, readFileSync(new URL(file, import.meta.url))]]))
const security = {
  'Cache-Control': 'no-store',
  'Referrer-Policy': 'no-referrer',
  'X-Content-Type-Options': 'nosniff',
  'X-Frame-Options': 'DENY',
  'Permissions-Policy': 'camera=(), microphone=(), geolocation=()',
  'Content-Security-Policy': "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"
}
function send(res, status, packet, extra = {}) {
  if (res.writableEnded || res.destroyed) return
  res.writeHead(status, { ...security, 'Content-Type':'application/octet-stream', ...extra })
  res.end(packet)
}
function same(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string') return false
  const x = Buffer.from(a), y = Buffer.from(b)
  return x.length === y.length && timingSafeEqual(x, y)
}
function deliver(room) {
  if (!room.waiting || room.phone || !room.queue.length) return
  const next = room.queue.shift()
  room.phone = next.res
  room.phoneEnd = next.until
  room.turn = randomBytes(12).toString('base64url')
  room.packet = next.data
  const { waiting, packet, turn } = room
  room.packet = room.waiting = null
  send(waiting, 200, packet, { 'X-Atleyra-Turn':turn })
}
function finish(room, status, packet) {
  if (room.phone) send(room.phone, status, packet)
  room.phone = room.packet = room.turn = null
  deliver(room)
}
function readPacket(req, expected) {
  return new Promise((resolve, reject) => {
    const parts = []
    let total = 0
    req.on('data', part => {
      total += part.length
      if (total > expected) { req.destroy(); reject(new Error('length')); return }
      parts.push(part)
    })
    req.on('end', () => total === expected ? resolve(Buffer.concat(parts)) : reject(new Error('length')))
    req.on('error', reject)
  })
}
export function makeRelay({origin, invite, maxRooms = 24, loopbackLab = false}) {
  if (!/^[a-zA-Z0-9_-]{24,96}$/.test(invite ?? '')) throw new Error('Set ATLEYRA_INVITE to a random 24–96 character deployment secret')
  if (!(loopbackLab && origin === 'http://127.0.0.1:0') &&
      (!/^https:\/\/[a-z0-9][a-z0-9.-]+\.[a-z0-9]+$/.test(origin) || origin.length > 45 || new URL(origin).origin !== origin))
    throw new Error('Set ATLEYRA_ORIGIN to the HTTPS origin, no path, up to 45 characters')
  const rooms = new Map()
  function expire(id) {
    const room = rooms.get(id)
    if (!room) return
    if (room.waiting) send(room.waiting, 410)
    room.waiting = null
    for (const {res} of room.queue) send(res, 410)
    room.queue = []
    finish(room, 410)
    rooms.delete(id)
  }
  const clock = setInterval(() => {
    const now = Date.now()
    for (const [id, room] of rooms) {
      if (room.last + 45000 <= now || room.end <= now) { expire(id); continue }
      if (room.waiting && room.waitEnd <= now) {
        send(room.waiting, 204)
        room.waiting = null
      }
      room.queue = room.queue.filter(e => {
        if (e.until > now && !e.res.destroyed) return true
        send(e.res, 504)
        return false
      })
      if (room.phone && room.phoneEnd <= now) finish(room, 504)
    }
  }, 500).unref()
  async function handle(req, res) {
    const route = req.url
    const h = req.headers
    if (req.method === 'GET' && files.has(route)) {
      const [type, bytes] = files.get(route)
      return send(res, 200, bytes, { 'Content-Type': type + '; charset=utf-8' })
    }
    const id = h['x-atleyra-room']
    const length = Number(h['content-length'])
    if (req.method !== 'POST' || !/^\/v1\/(open|message|wait|answer|close)$/.test(route) ||
        !/^[a-zA-Z0-9_-]{16}$/.test(id ?? '') || h['transfer-encoding'] || h['content-encoding'] ||
        h['content-type'] !== 'application/octet-stream' || !Number.isInteger(length) || length < 0 || length > packetLimit)
      return send(res, 400)
    if (route !== '/v1/message' && (h.origin || !/^Bearer [A-Za-z0-9_-]{43}$/.test(h.authorization ?? '')))
      return send(res, 403)
    if (route === '/v1/open') {
      if (!same(invite, h['x-atleyra-invite']) || length) return send(res, 403)
      if (rooms.has(id) || rooms.size >= maxRooms) return send(res, 409)
      const now = Date.now()
      rooms.set(id, { owner:h.authorization, last:now, end:now + 63 * 60000, total:0, cycle:now, count:0, queue:[], reading:0 })
      return send(res, 201)
    }
    const room = rooms.get(id)
    if (!room) return send(res, 410)
    if (route === '/v1/message') {
      const site = loopbackLab ? 'http://127.0.0.1:' + server.address().port : origin
      if (h.origin !== site || length < 29) return send(res, 403)
      const now = Date.now()
      if (room.cycle + 1000 < now) { room.cycle = now; room.count = 0 }
      // Several phones may scan one group QR at the same time. Retain at
      // most one bounded request per participant and serialize the PC turns.
      if (++room.count > 120 || room.reading + room.queue.length + Number(!!room.phone) >= 32) return send(res, 429)
      room.reading++
      let data
      try { data = await readPacket(req, length) } finally { room.reading-- }
      if (rooms.get(id) !== room) return send(res, 410)
      room.total += length
      if (room.total > 256 * 1024 * 1024) { expire(id); return send(res, 413) }
      if (res.destroyed) return
      const turn = {res, data, until:now + 16000}
      room.queue.push(turn)
      res.on('close', () => {
        if (room.phone === res) return finish(room, 410)
        const pos = room.queue.indexOf(turn)
        if (pos >= 0) room.queue.splice(pos, 1)
      })
      return deliver(room)
    }
    if (!same(room.owner, h.authorization)) return send(res, 403)
    room.last = Date.now()
    if (route === '/v1/close') { expire(id); return send(res, 204) }
    if (route === '/v1/wait') {
      if (room.waiting || length) return send(res, 409)
      room.waiting = res
      room.waitEnd = Date.now() + 13000
      res.on('close', () => { if (room.waiting === res) room.waiting = null })
      return deliver(room)
    }
    const turn = h['x-atleyra-turn']
    if (!room.phone || !same(turn, room.turn) || room.packet) return send(res, 410)
    const data = await readPacket(req, length)
    if (rooms.get(id) !== room || !same(turn, room.turn)) return send(res, 410)
    room.total += length
    if (room.total > 256 * 1024 * 1024) { expire(id); return send(res, 413) }
    finish(room, length ? 200 : 403, data)
    return send(res, 204)
  }
  const server = http.createServer({ maxHeaderSize:8192, headersTimeout:5000, requestTimeout:10000 }, (req, res) => {
    handle(req, res).catch(() => send(res, 400))
  })
  server.maxConnections = maxRooms * 6 + 16
  server.setTimeout(22000, socket => socket.destroy())
  server.on('close', () => { clearInterval(clock); for (const id of rooms.keys()) expire(id) })
  return server
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const relay = makeRelay({origin:process.env.ATLEYRA_ORIGIN, invite:process.env.ATLEYRA_INVITE})
  relay.listen(Number(process.env.PORT ?? 8740), '127.0.0.1', () => console.log('Atleyra relay listening on loopback'))
}
