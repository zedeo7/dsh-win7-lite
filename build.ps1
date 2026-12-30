$ErrorActionPreference = 'Stop'

$cscCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $cscCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $csc) {
    throw 'The .NET Framework 4.x C# compiler was not found.'
}
$frameworkDir = Split-Path -Parent $csc
$output = Join-Path $PSScriptRoot 'DshNativeClient.exe'
$sourceDir = Join-Path $PSScriptRoot 'src'
$sources = @(Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) {
    throw 'No client source files were found in src.'
}
$arguments = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    '/codepage:65001',
    '/utf8output',
    ('/out:' + $output),
    ('/r:' + (Join-Path $frameworkDir 'System.Windows.Forms.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Drawing.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Web.Extensions.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Security.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Core.dll'))
) + $sources
& $csc @arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ('Built ' + $output)
