import { test } from 'node:test'
import assert from 'node:assert/strict'
import { mkdtemp, mkdir, writeFile, readFile, rm, stat } from 'node:fs/promises'
import { join } from 'node:path'
import { tmpdir } from 'node:os'
import { createHash } from 'node:crypto'
import { createServer } from 'node:net'
import { localSettings, acquireLock, freePort, processes, postgresOptions } from '../local-tools.mjs'
import { sdkArchive, download } from '../local-sdk.mjs'

async function temporary(t) {
  const directory = await mkdtemp(join(tmpdir(), 'eelarve local test '))
  t.after(() => rm(directory, { recursive: true, force: true }))
  return directory
}

test('credentials are unique, persistent, private and never recreated over an existing cluster', async t => {
  const directory = await temporary(t)
  const settings = await localSettings(directory)
  assert.notEqual(settings.databasePassword, settings.signingKey)
  assert.equal(settings.workerPassword.length, 64)
  assert.deepEqual(await localSettings(directory), settings)
  if (process.platform !== 'win32') assert.equal((await stat(join(directory, 'settings.json'))).mode & 0o777, 0o600)
  await rm(join(directory, 'settings.json'))
  await mkdir(join(directory, 'postgres'))
  await writeFile(join(directory, 'postgres', 'PG_VERSION'), '17')
  await assert.rejects(() => localSettings(directory), /settings.json is missing/)
})

test('a second launcher does not take over a running instance', async t => {
  const directory = await temporary(t)
  const path = await acquireLock(directory)
  assert.equal(Number(await readFile(path, 'utf8')), process.pid)
  await assert.rejects(() => acquireLock(directory), /already running/)
})

test('occupied ports are skipped instead of stopping another application', async t => {
  const server = createServer()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => new Promise(resolve => server.close(resolve)))
  const port = server.address().port
  const alternative = await freePort(port)
  assert.notEqual(alternative, port)
})

test('failed child processes report their own log and clean up without a shell', async t => {
  const directory = await temporary(t)
  const runner = processes(directory, directory)
  await assert.rejects(() => runner.run('failure', process.execPath, ['-e', 'console.error("test failure"); process.exit(2)']), /failure.log/)
  assert.match(await readFile(join(directory, 'failure.log'), 'utf8'), /test failure/)
  const worker = runner.start('worker', process.execPath, ['-e', 'setInterval(() => {}, 1000)'])
  await runner.stopAll()
  await worker.done
  assert(worker.exitCode !== null || worker.signalCode !== null)
})

test('SDK selection uses the platform archive and rejects untrusted or incomplete metadata', () => {
  const hash = 'a'.repeat(128)
  const files = ['win-x64', 'linux-x64'].map(rid => ({ rid, hash, url: `https://builds.dotnet.microsoft.com/sdk-${rid}.${rid === 'win-x64' ? 'zip' : 'tar.gz'}` }))
  const metadata = { releases: [{ sdks: [{ version: '10.0.405', files }] }] }
  assert.equal(sdkArchive(metadata, 'win-x64').url, files[0].url)
  assert.equal(sdkArchive(metadata, 'linux-x64').url, files[1].url)
  assert.throws(() => sdkArchive({ releases: [] }, 'win-x64'), /invalid/)
  assert.throws(() => sdkArchive({ releases: [{ sdk: { version: '10.0.405', files: [{ ...files[0], url: 'https://other.invalid/sdk.zip' }] } }] }, 'win-x64'), /invalid/)
})

test('download verifies bytes and removes an archive with a bad checksum', async t => {
  const directory = await temporary(t)
  const content = Buffer.from('SDK download verification')
  const url = `data:application/octet-stream;base64,${content.toString('base64')}`
  const path = join(directory, 'sdk.zip')
  await download(url, path, createHash('sha512').update(content).digest('hex'))
  assert.deepEqual(await readFile(path), content)
  await assert.rejects(() => download(url, path, '0'.repeat(128)), /checksum/)
  await assert.rejects(() => stat(path), /ENOENT/)
})

test('Windows PostgreSQL options never pass a quoted Unix socket directory', () => {
  assert.deepEqual(postgresOptions(54329, 'win32').split(' '), ['-h', '127.0.0.1', '-p', '54329'])
  assert.equal(postgresOptions(54329, 'linux'), "-h 127.0.0.1 -p 54329 -c unix_socket_directories=''")
})
