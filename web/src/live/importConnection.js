import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr'

export function createImportConnection(getAccessToken) {
  return new HubConnectionBuilder()
    .withUrl('/ws/import', { accessTokenFactory: getAccessToken, transport: HttpTransportType.WebSockets, skipNegotiation: true })
    .withAutomaticReconnect([0, 2000, 5000, 10000])
    .configureLogging(LogLevel.None)
    .build()
}
