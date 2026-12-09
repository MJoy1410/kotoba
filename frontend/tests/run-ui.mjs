import { spawnSync } from 'node:child_process'

// This runner builds a disposable UI-test bundle with an intercepted HTTPS API origin.
// No database, Google secrets or bypass of TLS verification is used for these tests.
const env = { ...process.env, VITE_API_ORIGIN: 'https://localhost:7041' }
for (const args of [
  ['node_modules/typescript/bin/tsc', '-b'],
  ['node_modules/vite/bin/vite.js', 'build'],
  ['node_modules/@playwright/test/cli.js', 'test', ...process.argv.slice(2)],
]) {
  const result = spawnSync(process.execPath, args, { stdio: 'inherit', env })
  if (result.error) {
    console.error(result.error.message)
    process.exit(1)
  }
  if (result.status !== 0) process.exit(result.status ?? 1)
}
