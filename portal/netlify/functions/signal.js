/* Netlify Function wrapper for the Gen Flow signal handler.
   Only WebRTC signaling passes through here — never file bytes. */
import signalHandler from '../../api/signal.js';

export async function handler(event) {
  const body = event.body || '{}';
  const listeners = {};
  const req = {
    method: event.httpMethod,
    headers: event.headers || {},
    on(ev, cb) { listeners[ev] = cb; },
    destroy() {}
  };
  const res = {
    statusCode: 200,
    headers: {},
    body: '',
    setHeader(k, v) { this.headers[k] = v; },
    end(payload) { this.body = payload || ''; }
  };
  const pending = signalHandler(req, res);
  // Feed the request body through the stream-style interface the core handler expects.
  if (listeners.data) listeners.data(body);
  if (listeners.end) listeners.end();
  await pending;
  return { statusCode: res.statusCode, headers: res.headers, body: res.body || '' };
}
