"""Aplica la adaptación de PhoneBox a una copia desechable del SysVAD oficial."""

import argparse
from pathlib import Path
import re
import subprocess


REVISION = "bc620750290b6bd463a8168ade5e54255ab9cac7"
HERE = Path(__file__).resolve().parent


def replace_once(text, original, replacement):
    if text.count(original) != 1:
        raise ValueError(f"Ancla inesperada: {original!r}")
    return text.replace(original, replacement, 1)


def source(root, relative):
    return (root / relative).read_text(encoding="utf-8-sig")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("checkout", type=Path, help="Checkout desechable de Windows-driver-samples")
    args = parser.parse_args()
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=args.checkout, text=True).strip()
    if revision != REVISION:
        parser.error(f"Se necesita el commit SysVAD {REVISION}.")
    if subprocess.check_output(["git", "status", "--porcelain"], cwd=args.checkout).strip():
        parser.error("El checkout SysVAD debe estar limpio.")
    root = args.checkout / "audio" / "sysvad"
    tablet = "TabletAudioSample/"
    files = {}

    adapter = source(root, "adapter.cpp")
    adapter = replace_once(adapter, "#include <sysvad.h>", '#include <sysvad.h>\n#include "PhoneBoxPcmInput.h"')
    adapter = replace_once(adapter, '    DPF(D_TERSE, ("[DriverEntry]"));',
                           '    DPF(D_TERSE, ("[DriverEntry]"));\n    PhoneBoxInitializePcm();')
    files["adapter.cpp"] = adapter

    stream = source(root, "EndpointsCommon/minwavertstream.cpp")
    stream = replace_once(stream, "#include <sysvad.h>",
                          '#include <sysvad.h>\n#include "../PhoneBoxPcmInput.h"')
    stream = replace_once(stream, "m_ToneGenerator.GenerateSine(m_pDmaBuffer + bufferOffset, runWrite);",
                          "PhoneBoxReadPcm(m_pDmaBuffer + bufferOffset, runWrite);")
    files["EndpointsCommon/minwavertstream.cpp"] = stream

    # The main project and its library omit Bluetooth and USB sideband.
    # Upstream also references sideband in these eight controls without a guard.
    engine_path = "EndpointsCommon/MiniportAudioEngineNode.cpp"
    engine = source(root, engine_path)
    engine, count = re.subn(
        r"(^    if \(IsSidebandDevice\(\).*?^    })(\n    else)?",
        lambda match: "#if defined(SYSVAD_BTH_BYPASS) || defined(SYSVAD_USB_SIDEBAND)\n"
                      + match[0] + "\n#endif",
        engine, flags=re.MULTILINE | re.DOTALL,
    )
    if count != 8:
        raise ValueError("Deben existir ocho controles de audio sideband en SysVAD.")
    files[engine_path] = engine


    pairs = source(root, tablet + "minipairs.h")
    pairs = replace_once(pairs, "#define g_cRenderEndpoints  (SIZEOF_ARRAY(g_RenderEndpoints))",
                         "static const ULONG g_cRenderEndpoints = 0;")
    pairs = replace_once(pairs, "    &MicInMiniports,\n    &MicArray1Miniports,\n    &MicArray2Miniports,\n    &MicArray3Miniports,",
                         "    &MicInMiniports,")
    files[tablet + "minipairs.h"] = pairs

    wave = source(root, tablet + "micinwavtable.h")
    wave = replace_once(wave, "#define _SYSVAD_MICINWAVTABLE_H_", '#define _SYSVAD_MICINWAVTABLE_H_\n\n#include "../PhoneBoxPcmInput.h"')
    wave, rate_count = re.subn(r"(#define MICIN_MIN_SAMPLE_RATE +)8000", r"\g<1>48000", wave)
    wave, input_count = re.subn(r"(#define MICIN_MAX_INPUT_STREAMS +)5", r"\g<1>1", wave)
    if rate_count != 1 or input_count != 1:
        raise ValueError("Tabla de captura de SysVAD inesperada.")
    start = wave.index("MicInPinSupportedDeviceFormats[]")
    formats_start = wave.index("{ // 0", start)
    mode_start = wave.index("MODE_AND_DEFAULT_FORMAT MicInPinSupportedDeviceModes", formats_start)
    last_format = wave.rindex("{ // ", formats_start, mode_start)
    if "48000," not in wave[last_format:mode_start]:
        raise ValueError("Falta el formato PCM de 48 kHz.")
    wave = wave[:formats_start] + wave[last_format:].replace(wave[last_format:wave.index("\n", last_format)],
                                                           "{ // PCM mono 48 kHz", 1)
    wave = re.sub(r"&MicInPinSupportedDeviceFormats\[[^\n]+?\]\.DataFormat,[^\n]*",
                  "&MicInPinSupportedDeviceFormats[0].DataFormat,", wave)
    wave = replace_once(
        wave,
        "PCPROPERTY_ITEM PropertiesMicInWaveFilter[] =\n{",
        """PCPROPERTY_ITEM PropertiesMicInWaveFilter[] =
{
    { &PhoneBoxPcmPropertySet, 0, KSPROPERTY_TYPE_SET, PhoneBoxSetPcm },
    { &PhoneBoxPcmPropertySet, 1, KSPROPERTY_TYPE_SET, PhoneBoxSetPcm },""",
    )
    wave = replace_once(
        wave,
        "PCFILTER_DESCRIPTOR MicInWaveMiniportFilterDescriptor",
        """GUID PhoneBoxWaveCategories[] =
{
    KSCATEGORY_AUDIO, KSCATEGORY_REALTIME, KSCATEGORY_CAPTURE, PhoneBoxPcmInterface
};

static
PCFILTER_DESCRIPTOR MicInWaveMiniportFilterDescriptor""",
    )
    wave = replace_once(
        wave,
        "0,                                          // CategoryCount\n    NULL                                        // Categories  - use defaults (audio, render, capture)",
        "SIZEOF_ARRAY(PhoneBoxWaveCategories),\n    PhoneBoxWaveCategories",
    )
    files[tablet + "micinwavtable.h"] = wave

    topology = source(root, tablet + "micintoptable.h")
    topology = replace_once(topology, "{d48deb08-fd1c-4d1e-b821-9064d49ae96e}",
                            "{0eb32082-bc91-46dd-a714-0564cd921dff}")
    topology = replace_once(topology, "0xd48deb08, 0xfd1c, 0x4d1e, 0xb8, 0x21, 0x90, 0x64, 0xd4, 0x9a, 0xe9, 0x6e",
                            "0x0eb32082, 0xbc91, 0x46dd, 0xa7, 0x14, 0x05, 0x64, 0xcd, 0x92, 0x1d, 0xff")
    files[tablet + "micintoptable.h"] = topology

    project = source(root, tablet + "TabletAudioSample.vcxproj")
    project = project.replace("<TargetName>TabletAudioSample</TargetName>", "<TargetName>PhoneBoxMic</TargetName>")
    project = project.replace(";SYSVAD_BTH_BYPASS;SYSVAD_USB_SIDEBAND", "")
    project = replace_once(project, '    <ClCompile Include="..\\adapter.cpp" />',
                           '    <ClCompile Include="..\\adapter.cpp" />\n    <ClCompile Include="..\\PhoneBoxPcmInput.cpp" />')
    project = replace_once(project, '<Inf Exclude="@(Inx)" Include="*.inx" />', '<Inf Include="PhoneBoxMic.inx" />')
    # Build EndpointsCommon when MSBuild is invoked on this project directly.
    project = project.replace(r";.\..\EndpointsCommon\$(IntDir)\EndpointsCommon.lib", "")
    project = replace_once(
        project,
        '<Inf Include="PhoneBoxMic.inx" />',
        r"""<ProjectReference Include="..\EndpointsCommon\EndpointsCommon.vcxproj">
      <Project>{33E61864-6F2C-4F9F-BE70-8F8985A4F283}</Project>
      <LinkLibraryDependencies>true</LinkLibraryDependencies>
    </ProjectReference>
    <Inf Include="PhoneBoxMic.inx" />""",
    )
    files[tablet + "TabletAudioSample.vcxproj"] = project

    common_project = "EndpointsCommon/EndpointsCommon.vcxproj"
    common = source(root, common_project)
    files[common_project] = common.replace(";SYSVAD_BTH_BYPASS;SYSVAD_USB_SIDEBAND", "")

    sources = {"PhoneBoxPcmInput.h": "PcmInput.h", "PhoneBoxPcmInput.cpp": "PcmInput.cpp",
               tablet + "PhoneBoxMic.inx": "PhoneBoxMic.inx"}
    for target, authored in sources.items():
        files[target] = (HERE / authored).read_text(encoding="utf-8")
    for relative, contents in files.items():
        encoding = "utf-16" if relative.endswith(".inx") else "utf-8"
        (root / relative).write_text(contents, encoding=encoding)
    print(root / tablet / "TabletAudioSample.vcxproj")


if __name__ == "__main__":
    main()
