$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw 'The .NET Framework C# compiler was not found.'
}
$frameworkDir = Split-Path -Parent $csc
$output = Join-Path $PSScriptRoot 'DshNativeClient.exe'
$source = Join-Path $PSScriptRoot 'DshNativeClient.cs'
$arguments = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    ('/out:' + $output),
    ('/r:' + (Join-Path $frameworkDir 'System.Windows.Forms.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Drawing.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Web.Extensions.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Security.dll')),
    ('/r:' + (Join-Path $frameworkDir 'System.Core.dll')),
    $source
)
& $csc @arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ('Built ' + $output)
