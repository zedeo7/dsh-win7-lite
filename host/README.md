# Host-side Pinggy watcher

[`Pinggy-Watch.ps1`](Pinggy-Watch.ps1) keeps the Pinggy tunnel for the bridge alive and publishes the current URL as a signed announcement on the repository's `relay` branch.

## What it does

1. Starts an SSH HTTPS tunnel to `127.0.0.1:8766` using Pinggy's free endpoint.
2. Parses the random `*.run.pinggy-free.link` URL from the SSH output.
3. Signs `schema + URL + issuedAt + expiresAt` with RSA-SHA256 using a private key protected by Windows DPAPI.
4. Pushes `relay.json` to the `relay` branch through Git.
5. Watches the SSH session; when it exits or the provider drops it, reconnects and publishes the new URL.
6. Renews the announcement before `expiresAt` while the same session remains alive.

The announcement never contains the bridge access token.

## Requirements

- Windows PowerShell 5.1
- OpenSSH (`C:\Windows\System32\OpenSSH\ssh.exe`)
- Git with an existing GitHub credential helper that works without an interactive prompt
- The repository's `relay` branch must exist before the first run
- Private key file at `%LOCALAPPDATA%\DshNativeBridge\discovery-private.dpapi` (DPAPI, `CurrentUser`)

## Run

From the repository root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\host\Pinggy-Watch.ps1
```

The script clones the `relay` branch into `%LOCALAPPDATA%\DshNativeBridge\relay-repo` if it is not present, then starts the tunnel and publishes the announcement. Logs are written to `%LOCALAPPDATA%\DshNativeBridge\watch\watch.log`.

The bridge must already be running and listening on `127.0.0.1:8766`.

To sign and publish a known URL once, without starting the watcher loop:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\host\Pinggy-Watch.ps1 -OnceUrl "https://xxxx.run.pinggy-free.link"
```

The script is not installed as a Windows service or scheduled task. Keep its console process running if you want automatic reconnect and announcement updates.

## Key management

The private key must never be committed. This deployment stores it as DPAPI ciphertext in the current Windows user's profile. The public key is embedded in [`src/Discovery.cs`](../src/Discovery.cs) so clients can verify announcements offline from the transport provider.

If you fork this project or host your own bridge, you need your own signing key pair, your own `relay` branch, and replace both `PublicKeyXml` and the default manifest URL in `src/Discovery.cs`, then rebuild the client. The prebuilt executable only trusts the owner's embedded key and the owner's `relay` announcements. Without automatic discovery, users can still paste a Pinggy URL manually in the client.
