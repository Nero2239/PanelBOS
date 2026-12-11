[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SysvadDirectory,
    [Parameter(Mandatory)][string]$WdkRoot,
    [Parameter(Mandatory)][string]$SdkRoot,
    [Parameter(Mandatory)][string]$MsvcRoot,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$sysvad = (Resolve-Path -LiteralPath $SysvadDirectory).Path
$wdk = (Resolve-Path -LiteralPath $WdkRoot).Path
$sdk = (Resolve-Path -LiteralPath $SdkRoot).Path
$msvc = (Resolve-Path -LiteralPath $MsvcRoot).Path
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a new output directory.' }
$output = (New-Item -ItemType Directory -Path $OutputDirectory).FullName

$kitVersion = '10.0.28000.0'
$kmdfVersion = '1.15'
$include = @(
    $sysvad
    "$sysvad\EndpointsCommon"
    "$sysvad\TabletAudioSample"
    "$wdk\Include\$kitVersion\km\crt"
    "$wdk\Include\$kitVersion\km"
    "$sdk\Include\$kitVersion\shared"
    "$wdk\Include\$kitVersion\shared"
    "$wdk\Include\wdf\kmdf\$kmdfVersion"
    "$msvc\include"
    "$sdk\Include\$kitVersion\um"
) | ForEach-Object { "/I$_" }
$flags = @(
    '/nologo', '/c', '/kernel', '/GS', '/std:c++17', '/W3', '/O2', '/guard:cf',
    '/Z7', '/Gy', '/Zc:threadSafeInit-', '/D_AMD64_', '/D_WIN64', '/D_AMD64',
    '/D_USE_WAVERT_', '/DNTDDI_VERSION=0x0A000012', '/D_WIN32_WINNT=0x0A00',
    '/D_NEW_DELETE_OPERATORS_', '/D_USE_IPortClsRuntimePower'
)
foreach ($name in 'EndpointsCommon', 'TabletAudioSample') {
    $project = Join-Path $sysvad "$name\$name.vcxproj"
    [xml]$xml = Get-Content -Raw -LiteralPath $project
    $sources = $xml.Project.ItemGroup.ClCompile | Where-Object Include |
        ForEach-Object { Join-Path (Split-Path $project) $_.Include }
    & "$msvc\bin\Hostx64\x64\cl.exe" @flags @include "/Fo$output\" @sources
    if ($LASTEXITCODE -ne 0) { throw "CL ($name): $LASTEXITCODE" }
}

$objects = Get-ChildItem -LiteralPath $output -Filter '*.obj' | Select-Object -ExpandProperty FullName
$libs = @(
    'ntoskrnl.lib', 'hal.lib', 'wdmsec.lib', 'portcls.lib', 'stdunk.lib', 'libcntpr.lib',
    'ks.lib', 'ksguid.lib', 'bufferoverflowfastfailk.lib', 'wdfdriverentry.lib', 'wdfldr.lib'
)
& "$msvc\bin\Hostx64\x64\link.exe" /NOLOGO /KERNEL /DRIVER /SUBSYSTEM:NATIVE /MACHINE:X64 `
    /ENTRY:FxDriverEntry /NODEFAULTLIB /MANIFEST:NO /DYNAMICBASE /NXCOMPAT /INTEGRITYCHECK `
    /GUARD:CF /DEBUG:FULL /OPT:REF /OPT:ICF /RELEASE /WX `
    "/OUT:$output\PhoneBoxMic.sys" "/PDB:$output\PhoneBoxMic.pdb" `
    "/LIBPATH:$wdk\Lib\$kitVersion\km\x64" "/LIBPATH:$wdk\Lib\wdf\kmdf\x64\$kmdfVersion" @libs @objects
if ($LASTEXITCODE -ne 0) { throw "Link: $LASTEXITCODE" }

$inf = Join-Path $output 'PhoneBoxMic.inf'
Copy-Item -LiteralPath (Join-Path $sysvad 'TabletAudioSample\PhoneBoxMic.inx') -Destination $inf
& "$wdk\bin\$kitVersion\x64\stampinf.exe" -f $inf -a amd64 -k $kmdfVersion
if ($LASTEXITCODE -ne 0) { throw "StampInf: $LASTEXITCODE" }
