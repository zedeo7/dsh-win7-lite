[CmdletBinding()]
param(
    [string]$RepoUrl = 'https://github.com/zedeo7/dsh-win7-lite.git',
    [string]$RepoBranch = 'relay',
    [string]$PrivateKeyPath = (Join-Path $env:LOCALAPPDATA 'DshNativeBridge\discovery-private.dpapi'),
    [string]$WorkDir = (Join-Path $env:LOCALAPPDATA 'DshNativeBridge\watch'),
    [string]$RelayRepo = (Join-Path $env:LOCALAPPDATA 'DshNativeBridge\relay-repo'),
    [string]$PinggyUser = 'free@a.pinggy.io',
    [int]$LocalPort = 8766,
    [int]$ManifestLifetimeMinutes = 75,
    [int]$RenewBeforeMinutes = 20,
    [int]$ReconnectDelaySeconds = 5,
    [string]$OnceUrl
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Security
$env:GIT_TERMINAL_PROMPT = '0'
$env:GCM_INTERACTIVE = 'Never'

New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null
$script:LogFile = Join-Path $WorkDir 'watch.log'

function Write-WatchLog {
    param([string]$Message, [string]$Level = 'INFO')
    $line = '{0} {1} {2}' -f ([DateTime]::Now.ToString('yyyy-MM-dd HH:mm:ss')), $Level, $Message
    Add-Content -LiteralPath $script:LogFile -Value $line -Encoding UTF8
    Write-Host $line
}

function Get-PrivateKeyXml {
    if (-not (Test-Path -LiteralPath $PrivateKeyPath -PathType Leaf)) {
        throw "Discovery private key not found at $PrivateKeyPath"
    }
    $encoded = (Get-Content -LiteralPath $PrivateKeyPath -Raw -Encoding ASCII).Trim()
    $blob = [Convert]::FromBase64String($encoded)
    $clear = [Security.Cryptography.ProtectedData]::Unprotect(
        $blob,
        $null,
        [Security.Cryptography.DataProtectionScope]::CurrentUser)
    return [Text.Encoding]::UTF8.GetString($clear)
}

function Push-Announcement {
    param([string]$Url)

    if ($Url -notmatch '^https://[a-z0-9-]+\.run\.pinggy-free\.link$') {
        throw "Refusing to publish a non-Pinggy announcement URL: $Url"
    }

    $issued = [DateTime]::UtcNow
    $expires = $issued.AddMinutes($ManifestLifetimeMinutes)
    $inv = [Globalization.CultureInfo]::InvariantCulture
    $issuedText = $issued.ToString('yyyy-MM-ddTHH:mm:ssZ', $inv)
    $expiresText = $expires.ToString('yyyy-MM-ddTHH:mm:ssZ', $inv)
    $payload = [string]::Join("`n", @('1', $Url, $issuedText, $expiresText))

    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $rsa.FromXmlString((Get-PrivateKeyXml))
        $signature = $rsa.SignData(
            [Text.Encoding]::UTF8.GetBytes($payload),
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
    finally {
        $rsa.Dispose()
    }

    $manifest = [ordered]@{
        schema = 1
        url = $Url
        issuedAt = $issuedText
        expiresAt = $expiresText
        signature = [Convert]::ToBase64String($signature)
    }
    $json = ($manifest | ConvertTo-Json -Compress) + "`n"
    $manifestPath = Join-Path $RelayRepo 'relay.json'

    try {
        if (-not (Test-Path -LiteralPath (Join-Path $RelayRepo '.git') -PathType Container)) {
            throw "Relay work tree is missing at $RelayRepo. Run with an existing relay branch clone first."
        }
        $previousEap = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            Push-Location -LiteralPath $RelayRepo
            try {
                & git fetch --quiet origin $RepoBranch 2>$null | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "git fetch origin $RepoBranch failed" }
                & git reset --hard --quiet ("origin/" + $RepoBranch) 2>$null | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "git reset to origin/$RepoBranch failed" }

                [IO.File]::WriteAllText($manifestPath, $json, (New-Object Text.UTF8Encoding($false)))
                & git add -- relay.json 2>$null | Out-Null
                if ($LASTEXITCODE -ne 0) { throw 'git add relay.json failed' }
                & git -c user.name=zedeo7 -c user.email=373599183+zedeo7@users.noreply.github.com commit --quiet -m ("Update signed relay announcement " + $issuedText) -- relay.json 2>$null | Out-Null
                if ($LASTEXITCODE -ne 0) { throw 'git commit relay.json failed' }
                & git push --quiet origin $RepoBranch 2>$null | Out-Null
                if ($LASTEXITCODE -ne 0) { throw "git push origin $RepoBranch failed" }
            }
            finally {
                Pop-Location
            }
        }
        finally {
            $ErrorActionPreference = $previousEap
        }
        Write-WatchLog ("Published signed relay URL={0} expiresUTC={1}" -f $Url, $expiresText)
        return [pscustomobject]@{
            Success = $true
            Url = $Url
            ExpiresUtc = $expires
        }
    }
    catch {
        Write-WatchLog ("Publish failed: {0}" -f $_.Exception.Message) 'ERROR'
        return [pscustomobject]@{
            Success = $false
            Url = $Url
            ExpiresUtc = [DateTime]::MinValue
        }
    }
}

if (-not (Test-Path -LiteralPath (Join-Path $RelayRepo '.git') -PathType Container)) {
    Write-WatchLog "Relay clone missing; cloning branch '$RepoBranch' into $RelayRepo"
    $previousEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & git clone --quiet --branch $RepoBranch --single-branch $RepoUrl $RelayRepo 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Unable to clone relay branch '$RepoBranch'." }
        & git -C $RelayRepo config core.autocrlf false | Out-Null
    }
    finally {
        $ErrorActionPreference = $previousEap
    }
}

if ($OnceUrl) {
    $result = Push-Announcement -Url $OnceUrl
    if ($result.Success) { exit 0 }
    exit 1
}

$ssh = Join-Path $env:WINDIR 'System32\OpenSSH\ssh.exe'
if (-not (Test-Path -LiteralPath $ssh -PathType Leaf)) {
    throw 'OpenSSH client was not found.'
}
if (-not (Test-Path -LiteralPath (Join-Path $RelayRepo '.git') -PathType Container)) {
    throw "Relay work tree is missing at $RelayRepo. Clone branch '$RepoBranch' first."
}

$askpass = Join-Path $WorkDir 'askpass-empty.cmd'
[IO.File]::WriteAllText($askpass, "@echo off`r`necho.`r`n", (New-Object Text.ASCIIEncoding))
$knownHosts = Join-Path $WorkDir 'known_hosts_pinggy'
$env:SSH_ASKPASS = $askpass
$env:SSH_ASKPASS_REQUIRE = 'force'
$env:DISPLAY = '1'

Write-WatchLog "Starting Pinggy watcher. LocalPort=$LocalPort ManifestLifetimeMinutes=$ManifestLifetimeMinutes"

while ($true) {
    $stdout = Join-Path $WorkDir 'pinggy-watch.out.log'
    $stderr = Join-Path $WorkDir 'pinggy-watch.err.log'
    foreach ($path in @($stdout, $stderr)) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
    }

    $sshArgs = @(
        '-T', '-p', '443',
        '-o', 'PreferredAuthentications=password',
        '-o', 'PubkeyAuthentication=no',
        '-o', 'NumberOfPasswordPrompts=1',
        '-o', 'StrictHostKeyChecking=accept-new',
        '-o', ("UserKnownHostsFile=" + $knownHosts),
        '-o', 'ServerAliveInterval=30',
        '-o', 'ServerAliveCountMax=4',
        ('-R0:127.0.0.1:' + $LocalPort),
        $PinggyUser
    )

    $proc = $null
    try {
        $proc = Start-Process -FilePath $ssh -ArgumentList $sshArgs -WindowStyle Hidden -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
        Write-WatchLog ("Pinggy SSH started pid={0}" -f $proc.Id)
        $lastPublishedUrl = ''
        $lastPublishedExpires = [DateTime]::MinValue
        $nextPublishAttempt = [DateTime]::MinValue

        while (-not $proc.HasExited) {
            Start-Sleep -Seconds 2
            $text = ''
            if (Test-Path -LiteralPath $stdout) {
                $text += Get-Content -LiteralPath $stdout -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
            }
            if (Test-Path -LiteralPath $stderr) {
                $text += Get-Content -LiteralPath $stderr -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
            }
            $clean = $text -replace "`e\[[0-9;?]*[A-Za-z]", ''
            $matches = [regex]::Matches($clean, 'https://[a-z0-9-]+\.run\.pinggy-free\.link')
            if ($matches.Count -eq 0) { continue }

            $candidate = $matches[$matches.Count - 1].Value.ToLowerInvariant()
            $now = [DateTime]::UtcNow
            $needsPublish = ($candidate -ne $lastPublishedUrl) -or
                ($now -ge $lastPublishedExpires.AddMinutes(-$RenewBeforeMinutes))
            if (-not $needsPublish -or $now -lt $nextPublishAttempt) { continue }

            $result = Push-Announcement -Url $candidate
            if ($result.Success) {
                $lastPublishedUrl = $candidate
                $lastPublishedExpires = $result.ExpiresUtc
                $nextPublishAttempt = $now
            }
            else {
                $nextPublishAttempt = $now.AddSeconds(30)
            }
        }

        $exitCode = $proc.ExitCode
        Write-WatchLog ("Pinggy SSH exited code={0}; reconnecting in {1}s" -f $exitCode, $ReconnectDelaySeconds) 'WARN'
    }
    catch {
        Write-WatchLog ("Watcher error: {0}" -f $_.Exception.Message) 'ERROR'
    }
    finally {
        if ($proc -ne $null) {
            try {
                if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
            }
            catch {
            }
        }
    }

    Start-Sleep -Seconds $ReconnectDelaySeconds
}
