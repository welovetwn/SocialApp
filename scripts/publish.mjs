import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const publishDir = path.join(root, 'artifacts', 'publish')

function run(command, args, cwd = root) {
  console.log(`> ${command} ${args.join(' ')}`)
  execFileSync(command, args, { cwd, stdio: 'inherit' })
}

const npmExecPath = process.env.npm_execpath
if (npmExecPath) {
  run(process.execPath, [npmExecPath, '--prefix', 'src/client', 'run', 'build'])
} else {
  run(process.platform === 'win32' ? 'npm.cmd' : 'npm', ['--prefix', 'src/client', 'run', 'build'])
}

fs.rmSync(publishDir, { recursive: true, force: true })
run('dotnet', ['publish', 'src/server/SocialApp.Api/SocialApp.Api.csproj', '-c', 'Release', '-o', publishDir])

const requiredFiles = [
  path.join(publishDir, 'SocialApp.Api.dll'),
  path.join(publishDir, 'wwwroot', 'index.html'),
]
for (const file of requiredFiles) {
  if (!fs.existsSync(file)) {
    throw new Error(`Publish output is missing ${file}`)
  }
}

console.log(`Publish completed: ${publishDir}`)
