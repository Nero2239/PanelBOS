# PhoneBox 0.1.1

Panel táctil en horizontal para controlar una PC con Windows desde un teléfono Android. Incluye métricas de CPU, RAM y actividad total de disco, volumen del dispositivo de salida predeterminado, perfiles **Escritorio** y **OBS**, y un editor local en Windows. Usa por USB o por Wi-Fi de la red local. Ambos enlaces pueden funcionar sin internet después de instalar las herramientas y compilar.

## Ver la demostración

Abre [panel/demo.html](panel/demo.html) en un navegador con los archivos de la carpeta `panel` juntos. También puedes pulsar **Abrir demostración** en el editor de Windows. La demo lleva la etiqueta **Datos simulados** y funciona sin el servicio de PhoneBox, Android u OBS. En **Ajustes** puedes alternar USB, Wi-Fi y PC desconectada, simular el cierre de OBS, ocultar a Nozomi o desactivar su reacción animada. En el perfil OBS puedes iniciar y detener una grabación simulada.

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

1. Inicia PhoneBox y conecta el teléfono con un cable de datos. Apaga el Wi-Fi del teléfono para verificar el enlace de forma independiente.
2. Ejecuta `adb devices` y comprueba que el teléfono figure como `device`. Después ejecuta:

   ```powershell
   adb reverse tcp:43170 tcp:43170
   adb reverse --list
   ```

3. Pulsa **Generar código** en el editor. En el teléfono abre PhoneBox → **Ajustes**, selecciona **USB por adb reverse**, escribe el código USB y pulsa **Emparejar**.
4. Si al reconectar el cable desaparece la regla de `adb reverse`, ejecuta el comando de nuevo. PhoneBox recuperará el estado y el vínculo guardado cuando vuelva a alcanzar la PC.

## Emparejar por Wi-Fi

1. Conecta la PC y el teléfono a la misma red local. La PC puede estar conectada por Ethernet. Obtén la IPv4 privada de la interfaz activa con `ipconfig`. Cierra PhoneBox y reinícialo con esa dirección:

   ```powershell
   .\dist\windows\PhoneBox.exe --lan 192.168.1.25
   ```

2. Si el cortafuegos bloquea el enlace en tu red privada, permite conexiones TCP entrantes a **43172** desde la subred local para **PhoneBox.exe**. El editor y el puerto USB usan la interfaz de loopback.
3. En el editor pulsa **Generar código**. En el teléfono, selecciona **Wi-Fi local**, introduce la IPv4 y el código Wi-Fi completo, incluida la huella después del guion. Retira el cable para verificar este modo.
4. Genera un código distinto para emparejar cada modo. Los códigos son de un solo uso y vencen a los cinco minutos. Puedes alternar entre ambos modos en **Ajustes**; cargan los mismos perfiles de Windows. Si cambia la IPv4 de tu PC, inicia PhoneBox con la nueva dirección y vuelve a emparejar por Wi-Fi.

Wi-Fi usa HTTPS con un certificado local cuya huella verifica el teléfono. El editor permite revocar todos los vínculos. Windows conserva perfiles, ajustes de OBS, vínculos y certificado en `%LOCALAPPDATA%\PhoneBox`. Para respaldar esa carpeta, cierra primero PhoneBox. Contiene la contraseña local de OBS y la clave de Wi-Fi. Android conserva los vínculos y los ajustes de Nozomi en el almacenamiento de la aplicación.

## Configurar OBS y los botones

Usa **OBS WebSocket 5.x**, incluido en OBS Studio 28 o posterior. En OBS abre **Herramientas → Ajustes del servidor WebSocket**, habilita el servidor y copia el puerto y la contraseña al editor. El puerto predeterminado es **4455**. PhoneBox se enlaza a OBS mediante `127.0.0.1`. [Documentación de OBS WebSocket](https://github.com/obsproject/obs-websocket#readme).

- Guarda la conexión. En **Perfiles → OBS**, elige dos escenas y una fuente de audio desde el catálogo de OBS. Si las cambiaste en OBS, pulsa **Actualizar destinos** y guarda el perfil.
- En **Escritorio**, los destinos disponibles incluyen el navegador predeterminado (abre la demo local), el Explorador, OBS instalado en su ruta estándar y ejecutables seleccionados mediante **Elegir .exe…**. La confirmación de apertura indica que Windows recibió la solicitud.
- Cambia nombres, iconos y orden desde el editor. El volumen siempre está disponible en el centro. Los botones de escena y micrófono requieren un destino guardado; la grabación se controla con el botón del perfil OBS. Android envía el identificador de un botón y Windows toma su destino de la configuración local.
- Toca a Nozomi para consultar el enlace y, en el perfil OBS, la grabación. Su marco cambia con el enlace y confirma las acciones. Se usa `panel/nozomi.png`, la imagen frontal original proporcionada, con un encuadre superior en pantallas de poca altura. Es una imagen fija. Para añadir parpadeo en una versión posterior hace falta una segunda expresión o un recurso con capas de ojos, además de la animación de interfaz existente.

## Verificación

La prueba automática usa la API de PhoneBox en Windows y un servidor WebSocket 5 simulado con contraseña. Cierra cualquier instancia abierta de PhoneBox y ejecuta lo siguiente con Python 3.10 o posterior. Para comprobar también HTTPS, añade como tercer argumento la IPv4 privada de la PC.

```powershell
python .\tests\smoke.py .\dist\windows\PhoneBox.exe
python .\tests\smoke.py .\dist\windows\PhoneBox.exe 192.168.1.25
```

La prueba modifica temporalmente el volumen, lo restaura y solicita abrir `whoami.exe`. Guarda configuraciones de prueba independientes en `dist\smoke-*`. Comprueba autenticación, métricas, volumen y silencio, perfiles, apertura de un ejecutable, acciones OBS simuladas, deduplicación y persistencia al reiniciar.

Se ejecutó la prueba con el EXE publicado por HTTP loopback y HTTPS en la interfaz local. Se verificaron la firma del APK de depuración, la demo a 740 × 360 en Chrome y el emparejamiento por USB en un Moto Z2 con WebView 74. El teléfono recibió las métricas de Windows y, con el Wi-Fi apagado, cambió el volumen de 30 % a 35 %. La prueba restauró el volumen y el Wi-Fi. La verificación del enlace Wi-Fi desde el teléfono quedó pendiente. El OBS instalado es 27.0.1 y las pruebas de escena, micrófono y grabación se ejecutaron contra un servidor WebSocket 5 simulado.

En un teléfono y con OBS real, repite lo siguiente una vez por USB con Wi-Fi apagado y otra por Wi-Fi con el cable retirado:

1. Alterna **Escritorio** y **OBS**. Comprueba CPU, RAM y disco. Cambia el volumen desde ambos dispositivos, silencia y abre un programa permitido.
2. Cambia entre las dos escenas. Silencia y reactiva el micrófono. Inicia una grabación de prueba. Pulsa **Detener**, cancela, vuelve a abrir el diálogo y confirma. Comprueba el archivo producido por OBS. Cambia la escena, el silencio y la grabación también desde OBS.
3. Cierra OBS y confirma **OBS desconectado**. Prueba un botón de Escritorio y vuelve a abrir OBS. Comprueba que el estado se actualiza.
4. Corta el enlace de PhoneBox. Comprueba **PC desconectada**, **Datos desactualizados**, los controles deshabilitados y la reacción de Nozomi. Restablece el enlace y comprueba el estado actual.
5. Cambia un nombre, icono, orden o destino desde Windows. Reinicia PhoneBox en los dos equipos y verifica los cambios y el vínculo guardado.

## Código

- `panel/` contiene la interfaz compartida, la imagen frontal de Nozomi y el modo demo.
- `android/` contiene la app Android y el puente local para las dos conexiones.
- `windows/` contiene el editor, el servicio de Windows, la integración OBS WebSocket y la configuración local.
- `tests/smoke.py` ejecuta las pruebas automatizadas con Windows real y OBS simulado.
