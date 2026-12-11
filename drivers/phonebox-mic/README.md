# Micrófono PhoneBox · SysVAD

Esta adaptación de SysVAD prepara una entrada virtual de 48 kHz, mono y PCM de 16 bits llamada **Micrófono PhoneBox**. PhoneBox.exe remuestrea el PCM de 16 a 48 kHz y lo envía en directo a una propiedad KS propia. La cola es acotada. El controlador descarta los datos tras 100 ms de inactividad y rellena con ceros lo que falte. PhoneBox.exe también pide limpiar el búfer al cerrar el enlace. La app no graba el audio. El INF configura el dispositivo para que Windows conserve su entrada predeterminada.

## Desarrollo y compilación

Usa Visual Studio con C++ y el WDK/SDK compatibles con el commit de [SysVAD oficial](https://github.com/microsoft/Windows-driver-samples/tree/bc620750290b6bd463a8168ade5e54255ab9cac7/audio/sysvad). Ese commit referencia el WDK 28000.3231. El código de Microsoft conserva su licencia y se obtiene del repositorio oficial al preparar la compilación. Consulta la [guía del WDK](https://learn.microsoft.com/en-us/windows-hardware/drivers/download-the-wdk).

```powershell
git clone --filter=blob:none --sparse https://github.com/microsoft/Windows-driver-samples.git .\dist\sysvad
git -C .\dist\sysvad checkout --detach bc620750290b6bd463a8168ade5e54255ab9cac7
git -C .\dist\sysvad sparse-checkout set audio/sysvad
python .\drivers\phonebox-mic\prepare.py .\dist\sysvad
msbuild .\dist\sysvad\audio\sysvad\TabletAudioSample\TabletAudioSample.vcxproj /t:Build /p:Configuration=Release /p:Platform=x64 /p:SignMode=Off
```

### Compilación directa verificada

También se compiló x64 en este equipo con MSVC 14.44 de Visual Studio 2022 17.14.5 y los paquetes de Microsoft **Microsoft.Windows.WDK.x64**, **Microsoft.Windows.SDK.CPP** y **Microsoft.Windows.SDK.CPP.x64** en la versión **10.0.28000.3231**. Los tres paquetes se descargaron de NuGet y se verificaron con `dotnet nuget verify --all`. Se extrajeron en la carpeta local de compilación. Visual Studio 2026 Build Tools 18.8.3 no quedó instalado. La compilación directa invoca CL, LINK y StampInf sin depender de la integración de MSBuild con el IDE.

Después de ejecutar `prepare.py`, asigna las raíces de los kits extraídos (subcarpeta `c` de cada paquete WDK y SDK.CPP) y la carpeta del compilador MSVC. Las carpetas de salida deben ser nuevas.

```powershell
.\drivers\phonebox-mic\build-direct.ps1 -SysvadDirectory .\dist\sysvad\audio\sysvad -WdkRoot $wdk -SdkRoot $sdk -MsvcRoot $msvc -OutputDirectory .\dist\phonebox-mic-x64
.\drivers\phonebox-mic\package.ps1 -BuildDirectory .\dist\phonebox-mic-x64 -WdkRoot $wdk -OutputDirectory .\dist\phonebox-mic-cab
```

El script de paquete ejecuta InfVerif e Inf2Cat y genera `PhoneBoxMic-attestation-unsigned.cab`. El CAB contiene INF, SYS, PDB y CAT en el subdirectorio `PhoneBoxMic`. El INF identifica el dispositivo como `ROOT\PHONEBOXMIC` en Windows 11 x64.

### Firma para probar con las protecciones activadas

La firma por atestación requiere una organización inscrita en el Windows Hardware Developer Program mediante Partner Center y un certificado **EV de firma de código** asociado a ella. Usa ese certificado para firmar el CAB con SHA-256 y enviarlo desde el panel de hardware. Microsoft devuelve el paquete con su catálogo firmado. Comprueba el paquete devuelto con SignTool bajo la política de kernel, sin editar los archivos firmados:

```powershell
signtool verify /kp /v /c PhoneBoxMic.cat PhoneBoxMic.sys
signtool verify /kp /v /c PhoneBoxMic.cat PhoneBoxMic.inf
```

[Requisitos de atestación y envío](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-attestation)

## Instalación y desinstalación

Estos comandos de **prueba de desarrollo**, desde PowerShell como administrador, requieren el paquete firmado y el DevGen del WDK. El EXE de PhoneBox y la app de Android no instalan el controlador automáticamente.

```powershell
.\drivers\phonebox-mic\device.ps1 -Action Install -Package C:\ruta\paquete-firmado -DevGen C:\ruta\del\WDK\devgen.exe
.\drivers\phonebox-mic\device.ps1 -Action Uninstall
```

La desinstalación busca el identificador y el INF de PhoneBox. Si Windows indica que hace falta reiniciar, reinicia antes de reinstalar. Se conservan Secure Boot, Integridad de memoria y el micrófono predeterminado de Windows.

Para distribuir, valida el controlador con Driver Verifier en una máquina de desarrollo separada y con HLK, y presenta el paquete en el programa de hardware de Microsoft. La firma por atestación cubre los escenarios de prueba admitidos. La publicación por Windows Update al público requiere HLK y WHCP. El instalador de producción debe crear el nodo raíz mediante las API de instalación de Windows. DevGen es exclusivo de pruebas y no se redistribuye. [Opciones de firma](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings) · [DevGen](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/devgen-command-syntax)

## Prueba de aceptación pendiente

1. Instala el paquete firmado. En **Configuración → Sistema → Sonido → Entrada**, comprueba que aparece **Micrófono PhoneBox** y que Windows conserva la entrada predeterminada anterior.
2. En **Discord → Ajustes de usuario → Voz y vídeo**, selecciona **Micrófono PhoneBox**. Inicia la transmisión por USB con el Wi-Fi del Moto Z2 apagado. Entra en una llamada de prueba y pide a la otra persona que confirme si oye tu voz. No grabes audio.
3. En la misma llamada, retira el cable mientras hablas. Pide a la otra persona que confirme que la voz se cortó. Al reconectar, comprueba que la transmisión requiere pulsar Iniciar otra vez.
4. Desinstala y comprueba que la entrada desaparece.

Se compiló y enlazó el controlador x64. InfVerif validó el INF e Inf2Cat generó el catálogo sin errores ni advertencias. SignTool confirmó que el paquete generado carece de firma. Los almacenes locales no tienen un certificado de firma de código y el usuario no tiene acceso a una cuenta de hardware de Partner Center ni al certificado EV. Secure Boot está activado. El instalador del dispositivo y la prueba en Discord quedan pendientes del paquete firmado por Microsoft.
