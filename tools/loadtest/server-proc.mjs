// Sobe o servidor como processo filho (Windows: o .exe direto; Linux: mono).
import { spawn } from 'node:child_process';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
export const exe = join(root, 'build', 'server', 'Nexoria.Server.exe');

export function startServer({ port, data = mkdtempSync(join(tmpdir(), 'nx-')), extra = [] } = {}) {
  const args = [exe, '--port', String(port), '--data', data, '--web', join(root, 'build', 'server', 'web'), '--bind', '127.0.0.1', ...extra];
  const cmd = process.platform === 'win32' ? args.shift() : 'mono';
  const proc = spawn(cmd, args, { stdio: ['ignore', 'pipe', 'pipe'] });
  const s = { proc, data, port, metrics: [], log: [] };
  proc.stdout.on('data', d => {
    for (const line of d.toString().split('\n')) {
      if (!line.trim()) continue;
      if (line.startsWith('METRICS ')) s.metrics.push({ at: Date.now(), ...JSON.parse(line.slice(8)) });
      else s.log.push(line);
    }
  });
  proc.stderr.on('data', d => s.log.push('[stderr] ' + d));
  s.ready = new Promise((res, rej) => {
    const t = setInterval(() => { if (s.log.some(l => l.includes('Ctrl+C'))) { clearInterval(t); res(); } }, 50);
    setTimeout(() => { clearInterval(t); rej(new Error('servidor não subiu: ' + s.log.join('\n'))); }, 15000);
  });
  s.stop = () => new Promise(res => { proc.once('exit', res); proc.kill('SIGINT'); setTimeout(() => proc.kill('SIGKILL'), 8000); });
  return s;
}
