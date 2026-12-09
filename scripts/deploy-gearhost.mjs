import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const publishDir = path.join(root, 'artifacts', 'publish')
const stagingDir = path.join(root, 'artifacts', 'deploy-staging')
const zipPath = path.join(root, 'artifacts', 'deploy.zip')
const manifestPath = path.join(root, 'artifacts', 'deploy-manifest.md')
const secretsDir = 'D:/Try'

// ---- secrets (never printed) ----
function readLines(file) {
  const full = path.join(secretsDir, file)
  if (!fs.existsSync(full)) throw new Error(`Missing secrets file: ${full}`)
  return fs.readFileSync(full, 'utf8').split(/\r?\n/).map(l => l.trim()).filter(Boolean)
}
const token = readLines('gearhost-deploy-token.txt')[0]
const [googleId, googleSecret] = readLines('oauth-google.txt')
const [facebookId, facebookSecret] = readLines('oauth-facebook.txt')

// ---- verify publish output ----
if (!fs.existsSync(path.join(publishDir, 'SocialApp.Api.dll'))) {
  throw new Error('artifacts/publish not found — run `npm run publish` first')
}

// ---- write production config (artifact only, never committed) ----
fs.writeFileSync(path.join(publishDir, 'appsettings.Production.json'), JSON.stringify({
  Database: { Provider: 'SqlServer', ApplyMigrations: true },
  Authentication: {
    Google: { ClientId: googleId, ClientSecret: googleSecret },
    Facebook: { ClientId: facebookId, ClientSecret: facebookSecret },
  },
  Logging: { LogLevel: { Default: 'Information', 'Microsoft.AspNetCore': 'Warning' } },
}, null, 2))

// root index.html required by hosting layer
fs.copyFileSync(path.join(publishDir, 'wwwroot', 'index.html'), path.join(publishDir, 'index.html'))

// ---- staging with trimming ----
const DROP_PATTERNS = [
  /^runtimes\/(linux|osx|unix|win-arm64)/,  // non-x64-windows natives
  /^runtimes\/win-x86\//,                    // server is x64
  /e_sqlite3/i,                              // production uses SqlServer
  /msalruntime/i,                            // only needed for Azure AD sql auth modes
]
function isDropped(rel) {
  return DROP_PATTERNS.some(re => re.test(rel))
}

fs.rmSync(stagingDir, { recursive: true, force: true })
const entries = []
function walk(dir) {
  for (const name of fs.readdirSync(dir)) {
    const full = path.join(dir, name)
    const rel = path.relative(publishDir, full).replaceAll('\\', '/')
    if (fs.statSync(full).isDirectory()) {
      walk(full)
    } else if (!isDropped(rel)) {
      const size = fs.statSync(full).size
      entries.push({ rel, size })
      const dest = path.join(stagingDir, rel)
      fs.mkdirSync(path.dirname(dest), { recursive: true })
      fs.copyFileSync(full, dest)
    }
  }
}
walk(publishDir)

// ---- zip via PowerShell ----
fs.rmSync(zipPath, { force: true })
execFileSync('powershell', ['-NoProfile', '-Command',
  `Compress-Archive -Path '${stagingDir}\\*' -DestinationPath '${zipPath}' -CompressionLevel Optimal`],
  { stdio: 'inherit' })
const zipSize = fs.statSync(zipPath).size

// ---- manifest ----
entries.sort((a, b) => b.size - a.size)
const totalBytes = entries.reduce((sum, e) => sum + e.size, 0)
const mb = n => (n / 1024 / 1024).toFixed(2)
console.log(`\nFiles: ${entries.length} | uncompressed: ${mb(totalBytes)} MB | zip: ${mb(zipSize)} MB`)

const lines = [
  '# Deploy Manifest',
  '',
  `- Date: ${new Date().toISOString()}`,
  `- Files: ${entries.length}`,
  `- Uncompressed total: ${mb(totalBytes)} MB (${totalBytes} bytes)`,
  `- Zip size: ${mb(zipSize)} MB`,
  '',
  '| File | Size (bytes) |',
  '|---|---|',
  ...entries.map(e => `| ${e.rel} | ${e.size} |`),
  '',
]

// ---- push ----
console.log('Pushing to GearHost...')
const form = new FormData()
form.append('artifact', new Blob([fs.readFileSync(zipPath)], { type: 'application/zip' }), 'site.zip')
const resp = await fetch('https://octane.gearhost.com/push/', {
  method: 'POST',
  headers: { Authorization: `Bearer ${token}` },
  body: form,
})
const resultText = await resp.text()
let result = {}
try { result = JSON.parse(resultText) } catch { /* non-json */ }
console.log(`Push HTTP ${resp.status}: ${resultText.slice(0, 300)}`)

if (!resp.ok || result.status !== 'success') {
  lines.push('', `## Push result: FAILED (HTTP ${resp.status})`, '```', resultText.slice(0, 500), '```')
  fs.writeFileSync(manifestPath, lines.join('\n'))
  throw new Error(`Deploy failed: HTTP ${resp.status}`)
}

// ---- verification ----
// Mirror deploy always preserves env/, .well-known/, .git* on the server.
// Those files are not in our zip, so server count may exceed local count
// by the number of preserved files (typically +1 for env/ connection string).
const serverFiles = result.files ?? null
const delta = serverFiles === null ? null : serverFiles - entries.length
const countOk = delta !== null && delta >= 0 && delta <= 5
lines.push('', '## Push verification', '',
  `- Server reported files: ${serverFiles}`,
  `- Local manifest files: ${entries.length}`,
  `- Delta: ${delta} (expected: small positive — mirror deploy preserves env/, .well-known/, .git* on server)`,
  `- Verdict: ${countOk ? 'OK' : 'SUSPICIOUS — investigate'}`,
  `- Server message: ${result.message ?? ''}`,
  `- Expected webroot usage: ~${mb(totalBytes)} MB uncompressed (compare with panel usage)`, '')
fs.writeFileSync(manifestPath, lines.join('\n'))

console.log(`File count: local ${entries.length} vs server ${serverFiles} (delta ${delta}, preserved env/ files) — ${countOk ? 'OK' : 'SUSPICIOUS'}`)
console.log(`Manifest written: ${manifestPath}`)
if (!countOk) {
  process.exitCode = 1
}
