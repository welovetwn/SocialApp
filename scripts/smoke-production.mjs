import { spawn } from 'node:child_process'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const publishDir = path.join(root, 'artifacts', 'publish')
const port = 5190
const baseUrl = `http://127.0.0.1:${port}`
const databasePath = path.join(os.tmpdir(), `socialapp-production-smoke-${process.pid}.db`)
const logPath = path.join(os.tmpdir(), 'socialapp-production-smoke.log')

if (!fs.existsSync(path.join(publishDir, 'SocialApp.Api.dll'))) {
  throw new Error('artifacts/publish/SocialApp.Api.dll not found. Run npm.cmd run publish first.')
}

fs.writeFileSync(logPath, '')
const server = spawn('dotnet', ['SocialApp.Api.dll'], {
  cwd: publishDir,
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Production',
    ASPNETCORE_URLS: baseUrl,
    Database__Provider: 'Sqlite',
    ConnectionStrings__Sqlite: `Data Source=${databasePath}`,
    Database__ApplyMigrations: 'true',
  },
})

server.stdout.on('data', data => fs.appendFileSync(logPath, data))
server.stderr.on('data', data => fs.appendFileSync(logPath, data))

async function waitForServer() {
  const deadline = Date.now() + 30000
  while (Date.now() < deadline) {
    try {
      const response = await fetch(`${baseUrl}/health`)
      if (response.ok) return
    } catch {
      // Server is still starting.
    }
    await new Promise(resolve => setTimeout(resolve, 500))
  }
  throw new Error(`Server did not start. See ${logPath}`)
}

async function expectStatus(name, url, expected) {
  const response = await fetch(url)
  const body = await response.text()
  console.log(`${name}: ${response.status}`)
  if (response.status !== expected) {
    throw new Error(`${name} returned ${response.status}: ${body.slice(0, 300)}`)
  }
  return response
}

try {
  await waitForServer()
  const home = await expectStatus('home', `${baseUrl}/`, 200)
  await expectStatus('spa fallback', `${baseUrl}/articles`, 200)
  await expectStatus('health', `${baseUrl}/health`, 200)
  const csrf = await fetch(`${baseUrl}/api/posts`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' })
  console.log(`mutation without csrf: ${csrf.status}`)
  if (csrf.status !== 403) throw new Error(`Expected anti-CSRF 403 but got ${csrf.status}`)

  const requiredHeaders = ['x-content-type-options', 'x-frame-options', 'referrer-policy', 'content-security-policy']
  for (const header of requiredHeaders) {
    if (!home.headers.get(header)) throw new Error(`Missing security header: ${header}`)
  }
  console.log('security headers: present')
  console.log(`production smoke test passed; log: ${logPath}`)
} finally {
  server.kill()
  await new Promise(resolve => setTimeout(resolve, 1000))
  for (const file of [databasePath, `${databasePath}-shm`, `${databasePath}-wal`]) {
    fs.rmSync(file, { force: true })
  }
}
