import { spawn } from 'node:child_process'
import { openSync, closeSync } from 'node:fs'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { join } from 'node:path'
import { createHash, randomBytes } from 'node:crypto'
import { createServer } from 'node:net'

export const exists = async path => { try { await readFile(path); return true } catch (error) { if (error.code === 'ENOENT') return false; throw error } }
export const fingerprint = async path => createHash('sha256').update(await readFile(path)).digest('hex')

export async function localSettings(directory) {
  const path = join(directory, 'settings.json')
  if (await exists(path)) {
    const settings = JSON.parse(await readFile(path, 'utf8'))
    if (settings.version !== 1 || !['databasePassword', 'signingKey', 'workerPassword'].every(key => /^[a-f0-9]{64}$/.test(settings[key] || '')))
      throw new Error('Local settings are invalid. Keep the existing database and restore its settings.json backup.')
    return settings
  }
  if (await exists(join(directory, 'postgres', 'PG_VERSION')))
    throw new Error('The local database exists but settings.json is missing. Restore its settings before starting.')
  const settings = { version: 1, databasePassword: randomBytes(32).toString('hex'), signingKey: randomBytes(32).toString('hex'), workerPassword: randomBytes(32).toString('hex') }
  await writeFile(path, JSON.stringify(settings, null, 2) + '\n', { mode: 0o600, flag: 'wx' })
  return settings
}

export function postgresOptions(port, platform = process.platform) {
  // Windows already disables Unix sockets; single quotes are literal there.
  return `-h 127.0.0.1 -p ${port}${platform === 'win32' ? '' : " -c unix_socket_directories=''"}`
}

export async function freePort(preferred) {
  for (let port = preferred; port < preferred + 30; port++) {
    const available = await new Promise((resolve, reject) => {
      const server = createServer()
      server.once('error', error => error.code === 'EADDRINUSE' ? resolve(false) : reject(error))
      server.listen(port, '127.0.0.1', () => server.close(() => resolve(true)))
    })
    if (available) return port
  }
  throw new Error(`No free localhost port near ${preferred}. Close unused local applications.`)
}

export async function acquireLock(directory) {
  const path = join(directory, 'start.lock')
  for (let attempt = 0; attempt < 2; attempt++) {
    try {
      await writeFile(path, String(process.pid), { flag: 'wx', mode: 0o600 })
      return path
    } catch (error) {
      if (error.code !== 'EEXIST') throw error
      const pid = Number(await readFile(path, 'utf8'))
      if (!Number.isInteger(pid) || pid <= 0) throw new Error('Local startup lock is invalid. Check that the previous launcher has stopped.')
      try { process.kill(pid, 0) } catch (error) {
        if (error.code !== 'ESRCH') throw error
        const { unlink } = await import('node:fs/promises')
        await unlink(path)
        continue
      }
      throw new Error('This project is already running. Use its terminal or stop it with Ctrl+C.')
    }
  }
  throw new Error('Could not acquire the local startup lock.')
}

export function probe(command, args) {
  return new Promise(resolve => {
    const child = spawn(command, args, { windowsHide: true, timeout: 15000, stdio: ['ignore', 'pipe', 'ignore'] })
    let output = ''
    child.stdout.on('data', data => { output += data })
    child.once('error', () => resolve(null))
    child.once('close', code => resolve(code === 0 ? output : null))
  })
}

export function processes(logDirectory, cwd) {
  const children = new Set()
  async function stopChild(child) {
    if (child.exitCode !== null || child.signalCode !== null) return
    if (process.platform === 'win32') {
      await new Promise(resolve => {
        const killer = spawn('taskkill.exe', ['/PID', String(child.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore' })
        killer.once('error', resolve); killer.once('close', resolve)
      })
    } else {
      child.kill('SIGTERM')
      await Promise.race([child.done, new Promise(resolve => { const timer = setTimeout(() => { child.kill('SIGKILL'); resolve() }, 5000); timer.unref() })])
    }
  }
  function start(label, command, args, options = {}) {
    const logPath = join(logDirectory, label + '.log')
    const log = openSync(logPath, 'a', 0o600)
    const child = spawn(command, args, { cwd, windowsHide: true, ...options, stdio: ['ignore', log, log] })
    closeSync(log)
    children.add(child)
    child.done = new Promise(resolve => {
      let error
      child.once('error', value => { error = value })
      child.once('close', code => { children.delete(child); resolve({ code, error }) })
    })
    child.label = label
    return child
  }
  async function run(label, command, args, options) {
    const child = start(label, command, args, options)
    const result = await child.done
    if (result.code !== 0 || result.error) throw new Error(`${label} failed. Details: ${join(logDirectory, label + '.log')}`)
  }
  return { start, run, stopAll: async () => { for (const child of [...children].reverse()) await stopChild(child) } }
}

export async function dependencies(directory, marker, run, npmCli) {
  const hash = `${process.platform}-${process.arch}-${process.versions.node}-${await fingerprint(join(directory, 'package-lock.json'))}-${await fingerprint(join(directory, 'package.json'))}`
  if (await exists(join(directory, 'node_modules', '.package-lock.json')) && await exists(marker) && (await readFile(marker, 'utf8')) === hash) return
  await mkdir(join(directory, 'node_modules'), { recursive: true })
  await run(directory.endsWith('web') ? 'web-install' : 'local-install', process.execPath, [npmCli, 'ci', '--no-audit', '--no-fund'], { cwd: directory })
  await writeFile(marker, hash)
}
