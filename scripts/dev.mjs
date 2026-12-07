import { spawn } from 'node:child_process'
import process from 'node:process'

const isWindows = process.platform === 'win32'
const npmCommand = isWindows ? 'npm.cmd' : 'npm'

const children = []
let shuttingDown = false

function start(command, args, options = {}) {
  const child = spawn(command, args, {
    stdio: 'inherit',
    shell: isWindows,
    ...options,
  })
  children.push(child)
  child.on('exit', (code) => {
    if (!shuttingDown && code !== 0) {
      console.error(`Process exited unexpectedly: ${command} ${args.join(' ')} (code ${code})`)
      shutdown(code ?? 1)
    }
  })
  return child
}

function stopChild(child) {
  if (!child.pid || child.killed) return

  if (isWindows) {
    spawn('taskkill', ['/pid', String(child.pid), '/T', '/F'], { stdio: 'ignore' })
  } else {
    child.kill('SIGTERM')
  }
}

function shutdown(exitCode = 0) {
  if (shuttingDown) return
  shuttingDown = true
  for (const child of children) {
    stopChild(child)
  }
  setTimeout(() => process.exit(exitCode), 500).unref()
}

process.on('SIGINT', () => shutdown(0))
process.on('SIGTERM', () => shutdown(0))

start('dotnet', [
  'run',
  '--project',
  'src/server/SocialApp.Api',
  '--urls',
  'http://localhost:5188',
], {
  shell: false,
})

const npmExecPath = process.env.npm_execpath
const clientCommand = npmExecPath ? process.execPath : npmCommand
const clientArgs = npmExecPath ? [npmExecPath, 'run', 'dev'] : ['run', 'dev']

start(clientCommand, clientArgs, {
  cwd: 'src/client',
  shell: !npmExecPath && isWindows,
})

console.log('SocialApp development servers started. Press Ctrl+C to stop both.')
console.log('Frontend: http://127.0.0.1:5173/')
console.log('Backend health check: http://localhost:5188/health')
