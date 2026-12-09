import { mkdir, readFile, writeFile, unlink, rm } from 'node:fs/promises'
import { join, dirname, delimiter } from 'node:path'
import { fileURLToPath } from 'node:url'
import { spawn } from 'node:child_process'
import http from 'node:http'
import { exists, acquireLock, localSettings, freePort, processes, dependencies, probe, postgresOptions } from './local-tools.mjs'
import { dotnetSdk } from './local-sdk.mjs'

const root = dirname(dirname(fileURLToPath(import.meta.url)))
const local = join(root, '.local')
const logs = join(local, 'logs')
const database = join(local, 'postgres')
let runner, lock, binaries, postgresStarted = false, stopping = false, cleanupPromise
const abort = new AbortController()
const services = []
const cancelled = () => { if (stopping) throw new Error('Startup cancelled.') }

async function shutdown(code = 0) {
  if (cleanupPromise) return cleanupPromise
  stopping = true
  cleanupPromise = (async () => {
    console.log('\nStopping local services...')
    await runner?.stopAll()
    if (postgresStarted && await probe(binaries.pg_ctl, ['status', '-D', database])) {
      try { await runner.run('postgres-stop', binaries.pg_ctl, ['stop', '-D', database, '-m', 'fast', '-w', '-t', '20']) }
      catch { console.error('PostgreSQL could not stop cleanly. Details: .local/logs/postgres-stop.log'); code = 1 }
    }
    if (lock) { await rm(join(local, 'running.json'), { force: true }); await unlink(lock).catch(() => {}) }
    process.exitCode = code
  })()
  return cleanupPromise
}
function requestStop() { stopping = true; abort.abort(); void runner?.stopAll() }
process.on('SIGINT', requestStop)
process.on('SIGTERM', requestStop)

async function ready(url, child) {
  const deadline = Date.now() + 45000
  while (Date.now() < deadline) {
    cancelled()
    if (child.exitCode !== null || child.signalCode !== null) throw new Error(`${child.label} stopped. Details: .local/logs/${child.label}.log`)
    try { if ((await fetch(url, { signal: AbortSignal.timeout(1000) })).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`${child.label} did not become ready. Details: .local/logs/${child.label}.log`)
}

async function main() {
  const [major, minor] = process.versions.node.split('.').map(Number)
  if (!(major >= 24 || major === 22 && minor >= 12)) throw new Error('Install Node.js 22.12 or Node.js 24 or newer, then run npm start again.')
  if (process.arch !== 'x64' || !['win32', 'linux'].includes(process.platform)) throw new Error('The local launcher supports Windows x64 and Linux x64.')
  if (!process.env.npm_execpath) throw new Error('Run this launcher with npm start from the project folder.')
  const noProxy = [process.env.NO_PROXY, process.env.no_proxy, 'localhost', '127.0.0.1'].filter(Boolean).join(',')
  http.setGlobalProxyFromEnv?.({ ...process.env, NO_PROXY: noProxy, no_proxy: noProxy })
  await mkdir(logs, { recursive: true })
  lock = await acquireLock(local)
  runner = processes(logs, root)
  await mkdir(join(local, 'tmp'), { recursive: true, mode: 0o700 })
  const settings = await localSettings(local)
  console.log('Preparing Eelarveanalüütik. First startup may take a few minutes.')
  await dependencies(root, join(local, 'root-dependencies'), runner.run, process.env.npm_execpath)
  cancelled()
  const dotnet = await dotnetSdk(local, runner.run, abort.signal)
  const environment = {
    ...process.env, DOTNET_NOLOGO: '1', DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    DOTNET_ENVIRONMENT: 'Development', ASPNETCORE_ENVIRONMENT: 'Development',
    DOTNET_CLI_HOME: join(local, 'dotnet-home'), NUGET_PACKAGES: join(local, 'nuget'),
    ...(process.platform === 'linux' ? { TMPDIR: join(local, 'tmp'), XDG_RUNTIME_DIR: join(local, 'tmp'), XDG_DATA_HOME: join(local, 'xdg') } : {}),
    Logging__LogLevel__Default: 'Warning', Logging__LogLevel__Microsoft: 'Warning'
  }
  if (dotnet !== 'dotnet') {
    environment.DOTNET_ROOT = dirname(dotnet)
    environment.PATH = dirname(dotnet) + delimiter + process.env.PATH
  }
  cancelled()
  await dependencies(join(root, 'web'), join(local, 'web-dependencies'), runner.run, process.env.npm_execpath)
  console.log('Building API and Worker...')
  await runner.run('build', dotnet, ['build', 'Eelarveanaluutik.sln', '--artifacts-path', join(local, 'build'), '-m:1', '-nr:false', '-p:UseSharedCompilation=false'], { env: environment })
  cancelled()
  try { binaries = await import(`@embedded-postgres/${process.platform === 'win32' ? 'windows' : 'linux'}-x64`) }
  catch { throw new Error('Portable PostgreSQL could not be installed. Details: .local/logs/local-install.log') }
  const databasePort = await freePort(54329)
  const apiPort = await freePort(5151)
  const webPort = await freePort(5173)
  const apiUrl = `http://127.0.0.1:${apiPort}`
  const webUrl = `http://127.0.0.1:${webPort}`
  const passwordFile = join(local, 'postgres-password')
  if (!await exists(join(database, 'PG_VERSION'))) {
    console.log('Creating the local PostgreSQL database...')
    const entries = await import('node:fs/promises').then(fs => fs.readdir(database).catch(error => error.code === 'ENOENT' ? [] : Promise.reject(error)))
    if (entries.length) throw new Error('The local database folder is incomplete. Keep it and check .local/logs/postgres-init.log before retrying.')
    await writeFile(passwordFile, settings.databasePassword, { mode: 0o600 })
    try { await runner.run('postgres-init', binaries.initdb, ['-D', database, '-U', 'eelarve_local', '--pwfile', passwordFile, '--auth=scram-sha-256', '--encoding=UTF8', '--locale=C']) }
    finally { await rm(passwordFile, { force: true }) }
  }
  cancelled()
  postgresStarted = true
  if (await probe(binaries.pg_ctl, ['status', '-D', database]))
    await runner.run('postgres-stop', binaries.pg_ctl, ['stop', '-D', database, '-m', 'fast', '-w', '-t', '20'])
  try {
    await runner.run('postgres-start', binaries.pg_ctl, ['start', '-D', database, '-l', join(logs, 'postgres.log'), '-w', '-t', '30', '-o', postgresOptions(databasePort)])
  } catch (error) {
    const details = await readFile(join(logs, 'postgres.log'), 'utf8').catch(() => '')
    const tail = details.trim().split(/\r?\n/).slice(-15).join('\n')
    throw new Error(`${error.message}${tail ? '\nPostgreSQL server log:\n' + tail : ''}`)
  }
  cancelled()
  const { Client } = await import('pg')
  const client = new Client({ host: '127.0.0.1', port: databasePort, database: 'postgres', user: 'eelarve_local', password: settings.databasePassword, connectionTimeoutMillis: 5000 })
  await client.connect()
  try {
    if (!(await client.query('SELECT 1 FROM pg_database WHERE datname = $1', ['eelarveanaluutik'])).rowCount) await client.query('CREATE DATABASE eelarveanaluutik')
  } finally { await client.end() }
  Object.assign(environment, {
    ConnectionStrings__BudgetDatabase: `Host=127.0.0.1;Port=${databasePort};Database=eelarveanaluutik;Username=eelarve_local;Password=${settings.databasePassword};SSL Mode=Disable`,
    Jwt__SigningKey: settings.signingKey, SeedDemoData: 'false',
    LocalWorker__Email: 'local-worker@eelarve.invalid', LocalWorker__Password: settings.workerPassword,
    Cors__AllowedOrigins__0: webUrl, Cors__AllowedOrigins__1: `http://localhost:${webPort}`
  })
  cancelled()
  console.log('Preparing tables and the Worker account...')
  const apiDll = join(local, 'build', 'bin', 'Eelarveanaluutik.Api', 'debug', 'Eelarveanaluutik.Api.dll')
  await runner.run('database-setup', dotnet, [apiDll, '--prepare-local'], { env: environment })
  cancelled()
  const api = runner.start('api', dotnet, [apiDll, '--urls', apiUrl], { env: environment }); services.push(api)
  await ready(apiUrl + '/api/health', api)
  const workerEnvironment = {
    ...environment, ImportApi__BaseUrl: apiUrl + '/', ImportApi__Email: environment.LocalWorker__Email, ImportApi__Password: settings.workerPassword
  }
  for (const key of Object.keys(workerEnvironment)) if (/^(ConnectionStrings|Jwt|LocalWorker)/.test(key)) delete workerEnvironment[key]
  const worker = runner.start('worker', dotnet, [join(local, 'build', 'bin', 'Eelarveanaluutik.Worker', 'debug', 'Eelarveanaluutik.Worker.dll')], { env: workerEnvironment }); services.push(worker)
  const web = runner.start('web', process.execPath, [join(root, 'web', 'node_modules', 'vite', 'bin', 'vite.js'), '--host', '127.0.0.1', '--port', String(webPort), '--strictPort'], { cwd: join(root, 'web'), env: { ...process.env, API_PROXY_TARGET: apiUrl } }); services.push(web)
  await ready(webUrl, web)
  // Check real service authentication before saying the whole application is ready.
  const login = await fetch(apiUrl + '/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: environment.LocalWorker__Email, password: settings.workerPassword }) })
  if (!login.ok) throw new Error('The local Worker account could not sign in. Details: .local/logs/worker.log')
  const account = await login.json()
  const pending = await fetch(apiUrl + '/api/imports/pending', { headers: { Authorization: `Bearer ${account.accessToken}` } })
  if (!pending.ok) throw new Error('The Worker account cannot access the import queue.')
  cancelled()
  console.log(`\nReady: ${webUrl}\nSwagger: ${apiUrl}/swagger\nKeep this terminal open. Stop everything with Ctrl+C.`)
  await writeFile(join(local, 'running.json'), JSON.stringify({ webUrl, apiUrl, databasePort, pid: process.pid }))
  if (!process.argv.includes('--no-browser')) {
    const opener = process.platform === 'win32' ? ['rundll32.exe', ['url.dll,FileProtocolHandler', webUrl]] : ['xdg-open', [webUrl]]
    const child = spawn(opener[0], opener[1], { windowsHide: true, stdio: 'ignore' }); child.on('error', () => {}); child.unref()
  }
  await Promise.race(services.map(child => child.done.then(() => {
    if (!stopping) throw new Error(`${child.label} stopped. Details: .local/logs/${child.label}.log`)
  })))
}
let exitCode = 0
main().catch(error => { if (!stopping) { console.error('\n' + error.message); exitCode = 1 } }).finally(() => shutdown(exitCode))
