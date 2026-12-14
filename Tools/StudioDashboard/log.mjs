#!/usr/bin/env node
// Report an agent's status to the studio dashboard.
// node Tools/StudioDashboard/log.mjs <agent> <state> "<message>" [--task "..."] [--with other-agent]
// state: idle | working | reviewing | blocked | done | handoff
// If the dashboard is not running, the event is appended to .studio-live/events.jsonl and shows up on next start.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
const opts = {};
const pos = [];
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--task') opts.task = args[++i];
  else if (args[i] === '--with') opts.with = args[++i];
  else pos.push(args[i]);
}
const [agent, state, msg] = pos;
if (!agent || !state) {
  console.error('usage: log.mjs <agent> <state> "<message>" [--task "..."] [--with other-agent]');
  process.exit(2);
}
const ev = { agent, state, msg: msg || '', ...opts };
const port = Number(process.env.STUDIO_PORT || 4747);
try {
  const r = await fetch(`http://127.0.0.1:${port}/api/log`, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(ev), signal: AbortSignal.timeout(2000) });
  if (!r.ok) throw new Error(String(r.status));
} catch {
  const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
  fs.mkdirSync(path.join(repo, '.studio-live'), { recursive: true });
  fs.appendFileSync(path.join(repo, '.studio-live', 'events.jsonl'), JSON.stringify({ ...ev, t: Date.now() }) + '\n');
}
