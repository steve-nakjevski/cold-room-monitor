import { execFileSync } from 'node:child_process';

// A stack of its own, next to the one for development: other ports, other data.
export const project = 'coldroom-e2e';
export const ports = { broker: 1884, database: 5434, server: 5081, web: 4201, demo: 4202 };

const compose = ['compose', '-p', project, '-f', '../compose.yaml'];

/** Sends readings of one room the way the collector does, in the order given. */
export function send(roomId: number, readings: { measuredAt: Date; temperature: number }[]): void {
  const messages = readings.map((reading) => JSON.stringify({ roomId, ...reading }));
  const publish = ['mosquitto_pub', '-u', 'collector', '-P', 'collector-local', '-q', '1'];
  const topic = `coldroom/rooms/${roomId}/readings`;

  // With -l every line is a message.
  execFileSync('docker', [...compose, 'exec', '-T', 'broker', ...publish, '-t', topic, '-l'], {
    cwd: import.meta.dirname,
    input: messages.join('\n') + '\n',
  });
}

export function removeStack(): void {
  execFileSync('docker', [...compose, 'down', '-v'], { cwd: import.meta.dirname, stdio: 'pipe' });
}
