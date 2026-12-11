[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BuildDirectory,
    [Parameter(Mandatory)][string]$WdkRoot,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$kit = (Resolve-Path -LiteralPath $WdkRoot).Path
$infVerif = Join-Path $kit 'tools\10.0.28000.0\x64\InfVerif.exe'
$inf2Cat = Join-Path $kit 'bin\10.0.28000.0\x86\Inf2Cat.exe'
$required = @('PhoneBoxMic.inf', 'PhoneBoxMic.sys', 'PhoneBoxMic.pdb')
foreach ($file in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $build $file) -PathType Leaf)) {
        throw "Missing build output: $file"
    }
}
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a new output directory.' }
$out = (New-Item -ItemType Directory -Path $OutputDirectory).FullName
$driver = (New-Item -ItemType Directory -Path (Join-Path $out 'PhoneBoxMic')).FullName
foreach ($file in $required) {
    Copy-Item -LiteralPath (Join-Path $build $file) -Destination $driver
}

& $infVerif /w (Join-Path $driver 'PhoneBoxMic.inf')
if ($LASTEXITCODE -ne 0) { throw "InfVerif: $LASTEXITCODE" }
& $inf2Cat "/driver:$driver" /os:10_CO_X64,10_NI_X64,10_GE_X64
if ($LASTEXITCODE -ne 0) { throw "Inf2Cat: $LASTEXITCODE" }

$cabName = 'PhoneBoxMic-attestation-unsigned.cab'
$ddf = Join-Path $out 'PhoneBoxMic.ddf'
@(
    '.OPTION EXPLICIT'
    '.Set Cabinet=on'
    '.Set Compress=on'
    '.Set CompressionType=MSZIP'
    '.Set MaxDiskSize=0'
    ".Set CabinetNameTemplate=$cabName"
    '.Set DiskDirectoryTemplate=.'
    '.Set DestinationDir=PhoneBoxMic'
    ($required + 'PhoneBoxMic.cat' | ForEach-Object { "PhoneBoxMic\$_" })
) | Set-Content -LiteralPath $ddf -Encoding ascii
Push-Location -LiteralPath $out
try {
    & "$env:WINDIR\System32\makecab.exe" /F $ddf
    if ($LASTEXITCODE -ne 0) { throw "MakeCAB: $LASTEXITCODE" }
} finally {
    Pop-Location
}
Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $out $cabName)
