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

El paquete debe contener PhoneBoxMic.inf, PhoneBoxMic.sys y PhoneBoxMic.cat. Revisa el INF con InfVerif y verifica el catálogo y sus miembros con SignTool bajo la política de modo kernel. El resultado sin firma sirve para revisión y para preparar un envío de firma. Para instalar, Windows debe confiar en la firma del paquete. El INF identifica el dispositivo como ROOT\PHONEBOXMIC en Windows 11 x64.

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
2. En **Discord → Ajustes de usuario → Voz y vídeo**, selecciona **Micrófono PhoneBox**. Inicia la transmisión con el Wi-Fi del Moto Z2 apagado y comprueba que una frase se oye en la prueba de micrófono.
3. Detén la transmisión y comprueba que Discord recibe silencio. Reiníciala manualmente y retira el cable. Comprueba silencio y que no se reanuda al reconectar.
4. Desinstala y comprueba que la entrada desaparece.

La adaptación se aplicó al commit de Microsoft. MSBuild de Visual Studio 2022 devolvió **MSB8020** para **WindowsKernelModeDriver10.0**. Las versiones del SDK instaladas carecen de **km/ntddk.h**. Falta compilar con el WDK, firmar el catálogo y probar la entrada. Hasta entonces, el EXE permite comprobar el transporte de B1 con nivel y escucha directa.
