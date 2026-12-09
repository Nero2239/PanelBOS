# PhoneBox 0.1.2

Panel táctil en horizontal para controlar una PC con Windows desde un teléfono Android. Incluye métricas de CPU, RAM y actividad total de disco, volumen del dispositivo de salida predeterminado, perfiles **Escritorio** y **OBS**, y un editor local en Windows. El teléfono se conecta por cable USB. El panel y las acciones locales funcionan sin internet.

## Ver la demostración

Abre [panel/demo.html](panel/demo.html) en un navegador con los archivos de la carpeta `panel` juntos. También puedes pulsar **Abrir demostración** en el editor de Windows. La demo lleva la etiqueta **Datos simulados** y funciona sin el servicio de PhoneBox, Android u OBS. En **Ajustes** puedes alternar USB y PC desconectada, simular el cierre de OBS, ocultar a Nozomi o desactivar su reacción animada. En el perfil OBS puedes iniciar y detener una grabación simulada.

## Generar e instalar en Windows

Necesitas Windows 10 u 11 de 64 bits y el [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0) para compilar. Desde la raíz del proyecto, ejecuta en PowerShell:

```powershell
dotnet publish .\windows\PhoneBox.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:NuGetAudit=false -p:DebugType=None -o .\dist\windows
.\dist\windows\PhoneBox.exe
```

El resultado es `dist\windows\PhoneBox.exe`. Puedes copiar el ejecutable a la carpeta que elijas y abrirlo con doble clic. Una PC sin el SDK necesita **.NET Desktop Runtime 9** y **ASP.NET Core Runtime 9** de la misma arquitectura. Para un ejecutable con los runtimes incluidos, cambia `--self-contained false` por `--self-contained true`. Esa compilación puede descargar componentes desde NuGet. Para Windows ARM de 64 bits cambia `win-x64` por `win-arm64`.

PhoneBox abre el editor en [127.0.0.1:43171](http://127.0.0.1:43171/). Deja la consola abierta mientras uses el panel. Para cerrarlo, pulsa `Ctrl+C` en la consola. Para actualizarlo, cierra PhoneBox y reemplaza el ejecutable con el de la siguiente versión.

## Generar e instalar en Android

Si tienes el APK de prueba, conecta un teléfono con **Depuración USB** y ejecuta con Android SDK Platform-Tools instalado:

```powershell
adb install -r .\dist\android\PhoneBox-debug.apk
```

Necesitas Android 8.0 o superior y WebView basado en Chromium 74 o posterior. En Windows instala [Android Studio o las herramientas del SDK](https://developer.android.com/studio), **Android SDK Platform 35**, **Build-Tools 34.0.0** y **Android SDK Platform-Tools**. El proyecto usa **JDK 17**, [Gradle 8.9](https://services.gradle.org/distributions/) y [Android Gradle Plugin 8.7.3](https://developer.android.com/build/releases/agp-8-7-0-release-notes). La primera compilación descarga sus dependencias.

Abre la carpeta `android` en Android Studio y conserva `panel` a su lado. En **Build → Build APK(s)**, genera el APK de depuración. Para generar el mismo APK desde PowerShell con Gradle y Java configurados:

```powershell
$env:ANDROID_HOME = "$env:LOCALAPPDATA\Android\Sdk"
$env:Path = "$env:ANDROID_HOME\platform-tools;$env:Path"
gradle -p .\android :app:assembleDebug
adb devices
adb install -r .\android\app\build\outputs\apk\debug\app-debug.apk
```

Habilita **Depuración USB** en las opciones para desarrolladores y acepta la clave de esta PC en el teléfono. Conserva la misma firma para instalar futuras versiones con `adb install -r` y mantener los ajustes del teléfono. Para una compilación firmada con tu propia clave, usa **Generate Signed App Bundle or APK → APK** y aumenta `versionCode` en `android/app/build.gradle` al publicar una actualización. Android puede pedirte desinstalar la versión anterior si cambias de firma.

## Emparejar por USB

1. Instala Android SDK Platform-Tools en el PATH de Windows o coloca la carpeta completa `platform-tools` junto a `PhoneBox.exe`.
2. Inicia PhoneBox, conecta un solo teléfono con un cable de datos y autoriza la PC en la pantalla del Android. PhoneBox detecta el dispositivo autorizado y prepara automáticamente el enlace USB.
3. En el primer uso, pulsa **Generar código** en el editor. En Android abre **Ajustes**, escribe los seis dígitos y pulsa **Emparejar**.
4. Al retirar y volver a conectar el cable, el enlace se restablece automáticamente con la misma PC mientras PhoneBox siga abierto. Si no conecta, usa `adb -d get-state` para confirmar que Windows detecta el teléfono autorizado.

El editor permite revocar los vínculos. Windows conserva perfiles, ajustes de OBS y vínculos en `%LOCALAPPDATA%\PhoneBox`. Para respaldar esa carpeta, cierra PhoneBox primero. Android conserva el vínculo USB y los ajustes de Nozomi.

## Configurar OBS y los botones

Usa **OBS WebSocket 5.x**, incluido en OBS Studio 28 o posterior. En OBS abre **Herramientas → Ajustes del servidor WebSocket**, habilita el servidor y copia el puerto y la contraseña al editor. El puerto predeterminado es **4455**. PhoneBox se enlaza a OBS mediante `127.0.0.1`. [Documentación de OBS WebSocket](https://github.com/obsproject/obs-websocket#readme).

- Guarda la conexión. En **Perfiles → OBS**, elige dos escenas y una fuente de audio desde el catálogo de OBS. Si las cambiaste en OBS, pulsa **Actualizar destinos** y guarda el perfil.
- En **Escritorio**, los destinos disponibles incluyen el navegador predeterminado (abre la demo local), el Explorador, OBS instalado en su ruta estándar y ejecutables seleccionados mediante **Elegir .exe…**. La confirmación de apertura indica que Windows recibió la solicitud.
- Cambia nombres, iconos y orden desde el editor. El volumen siempre está disponible en el centro. Los botones de escena y micrófono requieren un destino guardado; la grabación se controla con el botón del perfil OBS. Android envía el identificador de un botón y Windows toma su destino de la configuración local.
- Toca a Nozomi para consultar el enlace y, en el perfil OBS, la grabación. Su marco cambia con el enlace y confirma las acciones. Se usa `panel/nozomi.png`, la imagen frontal original proporcionada, con un encuadre superior en pantallas de poca altura. Los párpados animados se superponen al retrato original. Nozomi parpadea y se mueve suavemente a intervalos variables. Puedes desactivar las animaciones en Ajustes.

## Verificación

La prueba automática usa la API de PhoneBox en Windows y un servidor WebSocket 5 simulado con contraseña. Cierra cualquier instancia abierta de PhoneBox y ejecuta lo siguiente con Python 3.10 o posterior.

```powershell
python .\tests\smoke.py .\dist\windows\PhoneBox.exe
```

La prueba modifica temporalmente el volumen, lo restaura y solicita abrir `whoami.exe`. Guarda configuraciones de prueba independientes en `dist\smoke-*`. Comprueba autenticación, métricas, volumen y silencio, perfiles, apertura de un ejecutable, acciones OBS simuladas, deduplicación y persistencia al reiniciar.

En un teléfono y con OBS real, verifica lo siguiente por USB con el Wi-Fi apagado:

1. Alterna **Escritorio** y **OBS**. Comprueba CPU, RAM y disco. Cambia el volumen desde ambos dispositivos, silencia y abre un programa permitido.
2. Cambia entre las dos escenas. Silencia y reactiva el micrófono. Inicia una grabación de prueba. Pulsa **Detener**, cancela, vuelve a abrir el diálogo y confirma. Comprueba el archivo producido por OBS. Cambia la escena, el silencio y la grabación también desde OBS.
3. Cierra OBS y confirma **OBS desconectado**. Prueba un botón de Escritorio y vuelve a abrir OBS. Comprueba que el estado se actualiza.
4. Corta el enlace de PhoneBox. Comprueba **PC desconectada**, **Datos desactualizados**, los controles deshabilitados y la reacción de Nozomi. Reconecta el cable y comprueba que se recupera el estado sin volver a emparejar ni ejecutar comandos.
5. Cambia un nombre, icono, orden o destino desde Windows. Reinicia PhoneBox en los dos equipos y verifica los cambios y el vínculo guardado.

## Código

- `panel/` contiene la interfaz compartida, la imagen frontal de Nozomi y el modo demo.
- `android/` contiene la app Android y el puente local USB.
- `windows/` contiene el editor, el servicio de Windows, la integración OBS WebSocket y la configuración local.
- `tests/smoke.py` ejecuta las pruebas automatizadas con Windows real y OBS simulado.
