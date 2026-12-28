// Starts the website: node index.js. The settings are in config.js.
import { createApp } from './app.js';
import { readConfig } from './config.js';

const config = readConfig();

// One bad request must not end the evening for everybody else.
process.on('uncaughtException', (error) => config.log(`uncaught: ${error.stack}`));
process.on('unhandledRejection', (error) => config.log(`unhandled: ${error?.stack ?? error}`));

let app;
try {
  app = createApp(config);
  const port = await app.listen();
  config.log(`Thoth & Ma'at is on http://${config.host}:${port}, players in ${config.dataFolder}, builds in ${config.buildsFolder}`);
} catch (error) {
  config.log(error.code === 'EADDRINUSE' ? `port ${config.port} is in use: is the server running already? (or set PORT)` : `cannot start: ${error.stack}`);
  process.exit(1);
}

let stopping = false;
async function stop(signal) {
  if (stopping) return;
  stopping = true;
  config.log(`${signal}: stopping`);
  await app.close();
  process.exit(0);
}
// SIGHUP and SIGBREAK: the window of the terminal was closed on Windows.
for (const signal of ['SIGINT', 'SIGTERM', 'SIGHUP', 'SIGBREAK']) {
  try { process.on(signal, () => stop(signal)); } catch { /* SIGBREAK is known on Windows only */ }
}
