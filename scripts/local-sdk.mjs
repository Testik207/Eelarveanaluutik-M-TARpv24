import { createHash } from 'node:crypto'
import { createWriteStream } from 'node:fs'
import { mkdtemp, rename, rm } from 'node:fs/promises'
import { Readable, Transform } from 'node:stream'
import { pipeline } from 'node:stream/promises'
import { join } from 'node:path'
import { probe } from './local-tools.mjs'

export function sdkArchive(metadata, rid) {
  const sdk = metadata.releases.flatMap(release => release.sdks || [release.sdk]).find(sdk => sdk?.version === '10.0.405')
  const file = sdk?.files?.find(file => file.rid === rid && file.url.endsWith(rid.startsWith('win-') ? '.zip' : '.tar.gz'))
  if (!file || new URL(file.url).hostname !== 'builds.dotnet.microsoft.com' || !/^[a-f0-9]{128}$/i.test(file.hash))
    throw new Error('The official .NET SDK download metadata is invalid.')
  return file
}

export async function download(url, destination, expectedHash, signal) {
  const response = await fetch(url, { signal: AbortSignal.any([AbortSignal.timeout(600000), ...(signal ? [signal] : [])]) })
  if (!response.ok || !response.body) throw new Error(`The .NET SDK download failed (${response.status}). Check the internet connection.`)
  const hash = createHash('sha512')
  const measure = new Transform({ transform(chunk, _, callback) { hash.update(chunk); callback(null, chunk) } })
  try {
    await pipeline(Readable.fromWeb(response.body), measure, createWriteStream(destination, { mode: 0o600 }))
    if (hash.digest('hex').toLowerCase() !== expectedHash.toLowerCase()) throw new Error('The .NET SDK checksum does not match. The downloaded file was discarded.')
  } catch (error) { await rm(destination, { force: true }); throw error }
}

export async function dotnetSdk(directory, run, signal) {
  const local = join(directory, 'dotnet', process.platform === 'win32' ? 'dotnet.exe' : 'dotnet')
  const hasSdk = output => /^10\.0\.\d+ /m.test(output || '')
  if (hasSdk(await probe(local, ['--list-sdks']))) return local
  if (hasSdk(await probe('dotnet', ['--list-sdks']))) return 'dotnet'
  console.log('Downloading a local .NET 10 SDK. This is needed only on the first start.')
  const response = await fetch('https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json', { signal: AbortSignal.any([AbortSignal.timeout(60000), ...(signal ? [signal] : [])]) })
  if (!response.ok) throw new Error('Could not download the official .NET SDK information. Check the internet connection.')
  const file = sdkArchive(await response.json(), process.platform === 'win32' ? 'win-x64' : 'linux-x64')
  const archive = join(directory, process.platform === 'win32' ? 'sdk.zip' : 'sdk.tar.gz')
  await download(file.url, archive, file.hash, signal)
  const stage = await mkdtemp(join(directory, 'sdk-install-'))
  try {
    if (process.platform === 'win32')
      await run('sdk-extract', 'powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', 'Expand-Archive -LiteralPath $env:EELARVE_ARCHIVE -DestinationPath $env:EELARVE_SDK_STAGE -Force'], {
        env: { ...process.env, EELARVE_ARCHIVE: archive, EELARVE_SDK_STAGE: stage }
      })
    else await run('sdk-extract', 'tar', ['-xzf', archive, '-C', stage])
    if (!hasSdk(await probe(join(stage, process.platform === 'win32' ? 'dotnet.exe' : 'dotnet'), ['--list-sdks']))) throw new Error('The downloaded .NET SDK could not start.')
    await rm(join(directory, 'dotnet'), { recursive: true, force: true })
    await rename(stage, join(directory, 'dotnet'))
  } finally { await rm(archive, { force: true }); await rm(stage, { recursive: true, force: true }) }
  return local
}
