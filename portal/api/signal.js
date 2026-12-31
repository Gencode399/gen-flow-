/* Gen Flow signal endpoint — Vercel / Netlify compatible.
   Stores ONLY short-lived WebRTC signaling (SDP, ICE) and room metadata.
   FILE BYTES NEVER PASS THROUGH THIS SERVER. Rooms auto-expire after 7 days. */
const TTL = 7 * 24 * 60 * 60 * 1000;
const MAX_STORE = 500;

// Module-level store (warm lambda reuse). Persistent across invocations on a warm instance.
const globalStore = globalThis.__GENFLOW_ROOMS__ || (globalThis.__GENFLOW_ROOMS__ = new Map());
const presence = globalThis.__GENFLOW_PRESENCE__ || (globalThis.__GENFLOW_PRESENCE__ = { lastReceiverAt: 0 });
const RECEIVER_ONLINE_MS = 15000;

function clean() {
  const now = Date.now();
  for (const [k, v] of globalStore) {
    if (now - v.created > TTL) globalStore.delete(k);
  }
  while (globalStore.size > MAX_STORE) {
    globalStore.delete(globalStore.keys().next().value);
  }
}
function getRoom(room) {
  clean();
  let r = globalStore.get(room);
  if (r && Date.now() - r.created > TTL) { globalStore.delete(room); r = null; }
  return r;
}
function roomOf(peerId) {
  clean();
  for (const [k, v] of globalStore) if (v.sender === peerId) return k;
  return null;
}
function ok(res, data) {
  res.statusCode = 200;
  res.setHeader('Content-Type', 'application/json; charset=utf-8');
  res.setHeader('Cache-Control', 'no-store');
  res.end(JSON.stringify(data));
}
function fail(res, code, msg) {
  res.statusCode = code;
  res.setHeader('Content-Type', 'application/json; charset=utf-8');
  res.end(JSON.stringify({ error: msg }));
}
function readBody(req) {
  return new Promise((resolve, reject) => {
    let s = '';
    req.on('data', c => {
      s += c;
      if (s.length > 400000) { reject(new Error('Payload too large')); req.destroy(); }
    });
    req.on('end', () => {
      try { resolve(JSON.parse(s || '{}')); } catch (e) { reject(new Error('Invalid JSON')); }
    });
    req.on('error', reject);
  });
}

export default async function handler(req, res) {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');
  if (req.method === 'OPTIONS') { res.statusCode = 204; res.end(); return; }
  if (req.method !== 'POST') return fail(res, 405, 'Method not allowed');

  let b;
  try { b = await readBody(req); } catch (e) { return fail(res, 400, e.message); }

  const action = b.action;
  const peerId = String(b.peerId || '').slice(0, 64);
  const room = String(b.room || '').replace(/[^A-Z0-9]/gi, '').toUpperCase().slice(0, 24);
  if (!peerId) return fail(res, 400, 'Missing peerId');

  try {
    if (action === 'create') {
      if (!room || !b.manifest) return fail(res, 400, 'Missing room or manifest');
      const r = getRoom(room) || { room, created: Date.now(), sender: peerId, toReceiver: [], toSender: [], receivers: [], state: 'waiting' };
      r.manifest = b.manifest;
      r.sender = peerId;
      r.created = Date.now();
      r.toReceiver = [];
      r.toSender = [];
      r.state = 'waiting';
      globalStore.set(room, r);
      return ok(res, { ok: true, room });
    }

    if (action === 'inbox') {
      presence.lastReceiverAt = Date.now();
      clean();
      const rooms = [];
      for (const [k, v] of globalStore) {
        if (v.state !== 'done' && v.manifest) {
          rooms.push({ room: k, created: v.created, manifest: v.manifest });
        }
      }
      rooms.sort((a, b2) => b2.created - a.created);
      return ok(res, { rooms: rooms.slice(0, 50) });
    }

    if (action === 'presence') {
      return ok(res, {
        receiverOnline: Date.now() - presence.lastReceiverAt < RECEIVER_ONLINE_MS,
        lastReceiverAt: presence.lastReceiverAt || null,
        serverTime: Date.now()
      });
    }

    if (action === 'poll') {
      if (!room) return fail(res, 400, 'Missing room');
      const r = getRoom(room);
      if (!r) return ok(res, { messages: [], state: 'gone' });
      if (b.role === 'receiver') {
        if (!r.receivers.includes(peerId)) r.receivers.push(peerId);
        const messages = r.toReceiver || [];
        r.toReceiver = [];
        return ok(res, { messages, state: r.state });
      }
      // sender poll: answers + ICE coming from the receiver
      const msgs = r.toSender || [];
      r.toSender = [];
      return ok(res, { messages: msgs, state: r.state });
    }

    if (action === 'offer' || action === 'answer' || action === 'ice') {
      if (!room) return fail(res, 400, 'Missing room');
      const r = getRoom(room);
      if (!r) return fail(res, 404, 'Room expired or not found');
      const lane = Number(b.lane) || 0;
      const msg = { type: action, lane, sdp: b.sdp, candidate: b.candidate, from: peerId, ts: Date.now() };
      // Route by author: sender -> receiver queue, receiver -> sender queue.
      const target = peerId === r.sender ? 'toReceiver' : 'toSender';
      if (!r[target]) r[target] = [];
      r[target].push(msg);
      if (r[target].length > 2000) r[target] = r[target].slice(-1000);
      return ok(res, { ok: true });
    }

    if (action === 'done') {
      const target = room || roomOf(peerId);
      if (target) {
        const r = getRoom(target);
        if (r) r.state = 'done';
      }
      return ok(res, { ok: true });
    }

    return fail(res, 400, 'Unknown action');
  } catch (e) {
    return fail(res, 500, e.message || 'Server error');
  }
}
