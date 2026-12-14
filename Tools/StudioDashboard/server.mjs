#!/usr/bin/env node
// SNOW studio live dashboard. No dependencies: node Tools/StudioDashboard/server.mjs
// Agents report with log.mjs (POST /api/log). The page gets updates over SSE (/api/stream).
// Also watches the repo's git log and working tree so commits and file changes show up live.
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { execFile } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..');
const port = Number(process.env.STUDIO_PORT || 4747);
const agentsDir = process.env.STUDIO_AGENTS_DIR || path.resolve(repo, '..', 'game-studios', '.claude', 'agents');
const liveDir = path.join(repo, '.studio-live');
const logFile = path.join(liveDir, 'events.jsonl');
fs.mkdirSync(liveDir, { recursive: true });

// ---- roster from game-studios agent definitions ----
function loadRoster() {
  const roster = {};
  let files = [];
  try { files = fs.readdirSync(agentsDir).filter(f => f.endsWith('.md')); } catch { /* no roster dir */ }
  for (const f of files) {
    const text = fs.readFileSync(path.join(agentsDir, f), 'utf8');
    const m = text.match(/^---\n([\s\S]*?)\n---/);
    const meta = {};
    if (m) for (const line of m[1].split('\n')) {
      const kv = line.match(/^(\w+):\s*(.*)$/);
      if (kv) meta[kv[1]] = kv[2].replace(/^"|"$/g, '');
    }
    const name = meta.name || f.replace(/\.md$/, '');
    roster[name] = { name, description: meta.description || '', model: meta.model || 'inherit' };
  }
  return roster;
}
const roster = loadRoster();

// ---- state ----
const agents = {};      // name -> { state, task, msg, updated, events }
const feed = [];        // recent events, newest last
const commits = [];
let tree = { changed: 0, files: [] };
const clients = new Set();
const MAX_FEED = 400;

function apply(ev) {
  feed.push(ev);
  if (feed.length > MAX_FEED) feed.shift();
  if (!ev.agent) return;
  const a = agents[ev.agent] || (agents[ev.agent] = { state: 'idle', task: '', msg: '', updated: 0, events: 0, started: ev.t });
  if (ev.state) a.state = ev.state;
  if (ev.task) a.task = ev.task;
  if (ev.msg) a.msg = ev.msg;
  if (ev.with) a.with = ev.with;
  a.updated = ev.t;
  a.events += 1;
}

// replay today's log so a restart keeps the picture
try {
  for (const line of fs.readFileSync(logFile, 'utf8').split('\n')) {
    if (!line.trim()) continue;
    try { apply(JSON.parse(line)); } catch { /* skip bad line */ }
  }
} catch { /* first run */ }

function broadcast(type, data) {
  const payload = `event: ${type}\ndata: ${JSON.stringify(data)}\n\n`;
  for (const res of clients) res.write(payload);
}

function record(ev) {
  ev.t = ev.t || Date.now();
  fs.appendFileSync(logFile, JSON.stringify(ev) + '\n');
  apply(ev);
  broadcast('event', ev);
}

// ---- git watcher ----
function git(args) {
  return new Promise(resolve => execFile('git', ['-C', repo, ...args], { maxBuffer: 4 << 20 }, (err, out) => resolve(err ? '' : out)));
}
let lastHead = '';
async function pollGit() {
  const head = (await git(['rev-parse', 'HEAD'])).trim();
  const branch = (await git(['rev-parse', '--abbrev-ref', 'HEAD'])).trim();
  if (head && head !== lastHead) {
    const out = await git(['log', '-25', '--format=%h%x1f%ct%x1f%s']);
    const list = out.trim().split('\n').filter(Boolean).map(l => {
      const [h, ct, s] = l.split('\x1f');
      return { hash: h, t: Number(ct) * 1000, subject: s };
    });
    const fresh = lastHead ? list.filter(c => !commits.some(o => o.hash === c.hash)) : [];
    commits.splice(0, commits.length, ...list);
    lastHead = head;
    broadcast('commits', { branch, commits });
    for (const c of fresh.reverse()) record({ kind: 'commit', msg: `${c.hash} ${c.subject}` });
  }
  const st = await git(['status', '--porcelain']);
  const files = st.split('\n').filter(Boolean).map(l => l.slice(3)).filter(f => !f.startsWith('.studio-live'));
  if (files.length !== tree.changed || files.join() !== tree.files.join()) {
    tree = { changed: files.length, files: files.slice(0, 40), branch };
    broadcast('tree', tree);
  }
}
setInterval(pollGit, 3000);
// page auto-reloads when index.html changes
let reloadTimer = null;
fs.watch(path.join(here, 'index.html'), () => { clearTimeout(reloadTimer); reloadTimer = setTimeout(() => broadcast('reload', {}), 300); });
pollGit();

// mark agents that went quiet as stale on the page (the page does the timing)

// ---- http ----
function snapshot() {
  return { roster, agents, feed: feed.slice(-150), commits, tree, now: Date.now(), repo: path.basename(repo) };
}

const server = http.createServer((req, res) => {
  const url = new URL(req.url, 'http://x');
  if (req.method === 'GET' && (url.pathname === '/' || url.pathname === '/index.html')) {
    res.writeHead(200, { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store' });
    return fs.createReadStream(path.join(here, 'index.html')).pipe(res);
  }
  if (req.method === 'GET' && url.pathname === '/api/state') {
    res.writeHead(200, { 'content-type': 'application/json' });
    return res.end(JSON.stringify(snapshot()));
  }
  if (req.method === 'GET' && url.pathname === '/api/stream') {
    res.writeHead(200, { 'content-type': 'text/event-stream', 'cache-control': 'no-store', connection: 'keep-alive' });
    res.write(`event: snapshot\ndata: ${JSON.stringify(snapshot())}\n\n`);
    clients.add(res);
    const ping = setInterval(() => res.write(': ping\n\n'), 15000);
    req.on('close', () => { clients.delete(res); clearInterval(ping); });
    return;
  }
  if (req.method === 'POST' && url.pathname === '/api/log') {
    let body = '';
    req.on('data', c => { body += c; if (body.length > 64 << 10) req.destroy(); });
    req.on('end', () => {
      try {
        const ev = JSON.parse(body);
        const clean = {};
        for (const k of ['agent', 'state', 'task', 'msg', 'with', 'kind']) if (typeof ev[k] === 'string') clean[k] = ev[k].slice(0, 400);
        record(clean);
        res.writeHead(204); res.end();
      } catch { res.writeHead(400); res.end('bad json'); }
    });
    return;
  }
  res.writeHead(404); res.end('not found');
});

server.listen(port, '127.0.0.1', () => {
  console.log(`SNOW studio dashboard: http://localhost:${port}  (roster: ${Object.keys(roster).length} agents from ${agentsDir})`);
});
