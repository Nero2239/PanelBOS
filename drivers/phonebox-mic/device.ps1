#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Install','Uninstall')][string]$Action,
    [string]$Package,
    [string]$DevGen
)

$ErrorActionPreference = 'Stop'
$hardwareId = 'ROOT\PHONEBOXMIC'

function Find-PhoneBoxDevice {
    Get-PnpDevice -ErrorAction SilentlyContinue | Where-Object InstanceId -Like 'ROOT\*' | Where-Object {
        $property = Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName 'DEVPKEY_Device_HardwareIds' -ErrorAction SilentlyContinue
        $property.Data -contains $hardwareId
    }
}

function Invoke-PnpUtil {
    & "$env:WINDIR\System32\pnputil.exe" @args
    if ($LASTEXITCODE -notin 0, 3010) {
        throw "PnPUtil terminó con código $LASTEXITCODE."
    }
}

if ($Action -eq 'Install') {
    if (-not $Package -or -not $DevGen) {
        throw 'Indica -Package con la carpeta firmada y -DevGen con la ruta de la herramienta del WDK.'
    }
    $root = (Resolve-Path -LiteralPath $Package).Path
    $inf = Join-Path $root 'PhoneBoxMic.inf'
    $cat = Join-Path $root 'PhoneBoxMic.cat'
    $sys = Join-Path $root 'PhoneBoxMic.sys'
    foreach ($file in @($inf, $cat, $sys)) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "No se encontró $file." }
    }
    if ((Get-AuthenticodeSignature -LiteralPath $cat).Status -ne 'Valid') {
        throw 'El catálogo de PhoneBox no tiene una firma válida en este equipo.'
    }
    if (-not (Select-String -LiteralPath $inf -SimpleMatch $hardwareId -Quiet)) {
        throw 'El INF no contiene el identificador de PhoneBox.'
    }

    $existing = @(Find-PhoneBoxDevice)
    if ($existing.Length -gt 1) { throw 'Hay más de un dispositivo PhoneBox. Revisa los dispositivos antes de instalar.' }
    $tool = (Resolve-Path -LiteralPath $DevGen).Path
    Invoke-PnpUtil /add-driver $inf
    if ($existing.Length -eq 0) {
        & $tool /add /bus ROOT /hardwareid $hardwareId
        if ($LASTEXITCODE -ne 0) { throw "DevGen terminó con código $LASTEXITCODE." }
    }
    Invoke-PnpUtil /add-driver $inf /install
    $installed = @(Find-PhoneBoxDevice)
    if ($installed.Length -ne 1 -or $installed[0].Status -ne 'OK') {
        throw 'Windows no dejó el dispositivo PhoneBox listo. Consulta su estado en el Administrador de dispositivos.'
    }
} else {
    foreach ($device in @(Find-PhoneBoxDevice)) {
        Invoke-PnpUtil /remove-device $device.InstanceId
    }
    $packages = Get-WindowsDriver -Online | Where-Object {
        $_.ProviderName -eq 'PhoneBox' -and
            (Split-Path -Path $_.OriginalFileName -Leaf) -ieq 'PhoneBoxMic.inf'
    }
    foreach ($driver in $packages) {
        if ($driver.Driver -match '^oem\d+\.inf$') {
            Invoke-PnpUtil /delete-driver $driver.Driver /uninstall
        }
    }
}
