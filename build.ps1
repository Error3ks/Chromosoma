param([string]$Output = (Join-Path $PSScriptRoot 'bin\Chromosoma.exe'))

$ErrorActionPreference = 'Stop'
$Output = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Force (Split-Path -Parent $Output) | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$media = "/reference:$framework\WPF\PresentationCore.dll,$framework\WPF\WindowsBase.dll"
& "$framework\csc.exe" /nologo /target:winexe "/out:$Output" /reference:System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll $media (Join-Path $PSScriptRoot 'Chromosoma.cs')
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
Get-Item -LiteralPath $Output
