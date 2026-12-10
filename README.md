# PhoneBox 0.1.4

Panel táctil horizontal para controlar una PC con Windows desde Android. Nozomi ocupa la cápsula de la izquierda. El centro reúne CPU, RAM, actividad de disco y el volumen de Windows. A la derecha, **Escritorio**, **OBS**, **Discord** y **Spotify** muestran hasta seis acciones por página en dos columnas. El único enlace del teléfono a la PC es el cable USB. La configuración se guarda en el editor de Windows.

## Ver la demostración

Abre [panel/demo.html](panel/demo.html) en un navegador con los archivos de la carpeta `panel` juntos. También puedes pulsar **Abrir demostración** en el editor de Windows. La etiqueta **Datos simulados** permanece visible. En **Ajustes** puedes simular la pérdida del USB, el cierre de OBS y distintos estados de Discord. Una llamada activa o entrante destaca la pestaña Discord sin cambiar el perfil. La música de Spotify y las acciones de llamada de la demo son simuladas.

## Generar e instalar en Windows

Necesitas Windows 10 versión 2004 o posterior, o Windows 11 de 64 bits, y el [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0) para compilar. La primera compilación descarga la referencia oficial del SDK de Windows desde NuGet. Desde la raíz del proyecto, ejecuta en PowerShell:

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
- Cambia nombres, iconos, orden dentro del grupo y destinos desde el editor. El volumen siempre está disponible en el centro. Los botones de escena y micrófono requieren un destino guardado. Android envía el identificador del botón y Windows toma su destino de la configuración local.
- Toca a Nozomi para consultar el enlace o el estado del perfil. Su marco cambia con el enlace y muestra las confirmaciones dentro de la cápsula. Se conserva el retrato frontal de `panel/nozomi.png`, con los párpados animados y el movimiento del PR de USB. Puedes ocultarla o desactivar las animaciones en Ajustes.

## Discord

Abre **Perfiles → Discord** en el editor. Si personalizas los atajos de micrófono y ensordecimiento, registra las mismas combinaciones en **Ajustes de usuario → Atajos de teclado** de Discord. PhoneBox admite `Ctrl`, `Shift` y `Alt` combinados con una letra, un número o una tecla F1–F12. Los atajos se envían después de confirmar que la ventana de Discord está en primer plano. Si Windows impide activarla, haz clic en Discord y vuelve a pulsar el botón. [Atajos de teclado de Discord](https://support.discord.com/hc/en-us/articles/31232432266647-Discord-Commands-Shortcuts-and-Navigation-Guide).

| Función | Implementación | Estado real |
| --- | --- | --- |
| Micrófono de Discord | Atajo editable. Predeterminado `Ctrl+Shift+M`. El panel muestra **Atajo enviado**. | Sin confirmar. El micrófono de OBS y el audio de Windows son controles independientes. |
| Audio de llamada | Atajo editable de ensordecimiento. Predeterminado `Ctrl+Shift+D`. El panel muestra **Atajo enviado**. | Sin confirmar. |
| Cámara | Abre o activa Discord e indica que el video se controla desde la llamada en Windows. | Sin lectura ni cambio de video desde el panel. |
| Abrir llamada | Activa Discord y, según el destino elegido, envía `Ctrl+Alt+A` para volver al canal de voz o abre la ventana. | Se informa el envío del atajo. |
| Salir | Botón deshabilitado con el motivo visible. La demo confirma antes de simular la salida. | Requiere acceso autorizado al estado y al control de voz. |
| Sonidos | Dos botones editables con archivos **WAV locales de hasta 20 MB**. Windows los reproduce por su salida de audio. | PhoneBox confirma la solicitud de reproducción. El sonido se identifica como **Solo en la PC** y no se mezcla directamente en la llamada. |
| Entrada, salida y llamada entrante | Detecta si el cliente está abierto en Windows. La demo incluye **Sin llamada**, **Llamada activa** y **Llamada entrante**. | Muestra **Discord cerrado** si el cliente está cerrado y **Estado no disponible** si está abierto. La detección de llamada y los botones de aceptar/rechazar requieren una integración autorizada y un evento verificable. |

Los permisos locales `rpc.voice.read` y `rpc.voice.write` de Discord están reservados para socios aprobados. El Social SDK también exige una integración aprobada para leer la configuración de voz del cliente. Esta versión utiliza el cliente oficial y sus atajos. [Permisos de Discord OAuth2](https://docs.discord.com/developers/topics/oauth2#shared-resources-oauth2-scopes) · [Referencia del Social SDK](https://discord.com/developers/docs/social-sdk/classdiscordpp_1_1Client.html).

## Spotify en Windows

Abre el cliente de escritorio de Spotify y reproduce una pista para que Windows publique su sesión. El perfil muestra canción, artista, reproducción o pausa, y portada y progreso cuando la sesión entrega esos datos. **Spotify cerrado** indica que no se detecta el cliente. **Sin pista activa** indica que el cliente existe pero todavía no expone una pista. Los botones que la sesión no admite se deshabilitan. Puedes editar el nombre, icono y orden de los cuatro botones desde Windows.

PhoneBox enumera las sesiones multimedia de Windows y compara su identificador con los identificadores de Spotify. La instalación de Microsoft Store usa `SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify`. Las acciones se envían a esa sesión concreta incluso cuando otro reproductor es el activo de Windows. **Abrir Spotify** usa el protocolo local del cliente. [Sesiones multimedia de Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession).

## Latencia de las acciones

Medianas en milisegundos, obtenidas en el mismo Moto Z2 con el cable USB, la misma PC y OBS configurado pero sin responder. Se enviaron cuatro cambios de volumen y tres reproducciones de un WAV del perfil Discord por versión. El WAV mide una acción local de ese perfil. Los atajos y la entrega de audio a Discord quedan fuera de estas cifras.

| Etapa | Volumen antes | Volumen después | WAV antes | WAV después |
| --- | ---: | ---: | ---: | ---: |
| Toque al primer indicador visual, medido tras dos cuadros | 39,5 | 31,5 | 41 | 38 |
| Espera en el ejecutor del puente Android | 1 | 1 | 0 | 0 |
| Ida y vuelta del puente, incluido Windows | 1.452,5 | 18,5 | 1.454 | 12 |
| Recepción en Windows a inicio de la acción | 0 | 0 | 0 | 0 |
| Ejecución local en Windows | 4,45 | 5,25 | 0,7 | 0,6 |
| Espera después de ejecutar la acción en Windows | 1.426,5 | 0 | 1.426,3 | 0 |
| Toque al acuse recibido en Android | 1.488 | 40,5 | 1.492 | 38 |
| Toque al acuse visible, medido tras dos cuadros | 1.541 | 63 | 1.539 | 64 |

La demora principal era la consulta de OBS que se hacía después de cada acción, incluso para volumen y WAV. Las consultas de audio, OBS y Spotify se muestrean por separado y el puente Android tiene ejecutores distintos para lectura y acciones. El resultado actualiza el control sin esperar al ciclo de métricas. Las mediciones usan relojes monotónicos locales. La ida y vuelta incluye ambos tramos USB y no atribuye milisegundos a un solo sentido.

Si se interrumpe la conexión durante una acción, PhoneBox muestra que faltó la confirmación y consulta el estado real al reconectar. El servidor deduplica los identificadores de solicitud. El teléfono espera otra pulsación consciente antes de volver a enviar un control que alterna estado.

## Verificación

La prueba automática usa la API de PhoneBox en Windows y un servidor WebSocket 5 simulado con contraseña. Cierra cualquier instancia abierta de PhoneBox y ejecuta lo siguiente con Python 3.10 o posterior.

```powershell
python .\tests\smoke.py .\dist\windows\PhoneBox.exe
```

La prueba modifica temporalmente el volumen, lo restaura, reproduce un WAV breve y solicita abrir `whoami.exe`. Guarda configuraciones de prueba independientes en `dist\smoke-*`. Comprueba autenticación, métricas, audio, migración de perfiles, acciones OBS simuladas, límites de Discord, deduplicación y persistencia al reiniciar.

Se verificó la distribución a 740 × 360 y 568 × 320 en Chrome, con seis controles de Escritorio visibles en ambas resoluciones y botones de al menos 48 × 48 px. Se probaron la paginación de Discord y la ficha y los controles simulados de Spotify. En el Moto Z2 se conservó el vínculo USB al actualizar, se confirmó el envío de los dos atajos de Discord y se reprodujo un WAV en Windows. El cambio visible de los iconos de Discord requiere verificación dentro del cliente.

- **USB físico.** Con el Wi-Fi apagado se observó la retirada del cable y el regreso del Moto Z2. PhoneBox repuso la regla USB, recuperó las métricas y mostró los botones de volumen disponibles con el vínculo existente. La prueba restauró el Wi-Fi al terminar.
- **Spotify real.** Desde el Moto Z2 se pausó, reanudó y cambió de pista en el cliente de Microsoft Store. Un cambio ejecutado desde Windows se reflejó en el panel, que también recibió una portada real. Chrome mantuvo su estado durante la prueba.
- **Windows.** Pasó la prueba de regresión con OBS simulado, incluida una consulta que demoró 1,1 s y durante la cual el volumen local devolvió su estado actualizado sin esperar por OBS.

En un teléfono y con OBS real, verifica lo siguiente por USB con el Wi-Fi apagado:

1. Alterna **Escritorio** y **OBS**. Comprueba CPU, RAM y disco. Cambia el volumen desde ambos dispositivos, silencia y abre un programa permitido.
2. Cambia entre las dos escenas. Silencia y reactiva el micrófono. Inicia una grabación de prueba. Pulsa **Detener**, cancela, vuelve a abrir el diálogo y confirma. Comprueba el archivo producido por OBS. Cambia la escena, el silencio y la grabación también desde OBS.
3. Cierra OBS y confirma **OBS desconectado**. Prueba un botón de Escritorio y vuelve a abrir OBS. Comprueba que el estado se actualiza.
4. Corta el enlace de PhoneBox. Comprueba **PC desconectada**, **Datos desactualizados**, los controles deshabilitados y la reacción de Nozomi. Reconecta el cable y comprueba que se recupera el estado sin volver a emparejar ni ejecutar comandos.
5. Cambia un nombre, icono, orden o destino desde Windows. Reinicia PhoneBox en los dos equipos y verifica los cambios y el vínculo guardado.
6. Abre el cliente oficial de Discord, entra a un canal de prueba y acciona los atajos de micrófono y ensordecimiento desde el teléfono. Comprueba el cambio dentro de Discord y **Atajo enviado** en PhoneBox. Pulsa **Cámara** y verifica que puedas acceder a sus controles en Windows. Sal manualmente de la llamada. Prueba un sonido WAV y comprueba que Escritorio y OBS siguen disponibles tras cerrar Discord.
7. Con Spotify y otro reproductor abiertos, pausa, reanuda y cambia de pista desde Android. Comprueba que el otro reproductor conserva su estado y que al efectuar un cambio en Spotify desde Windows se actualiza la ficha del teléfono.

## Código

- `panel/` contiene la interfaz compartida, la imagen frontal de Nozomi y el modo demo.
- `android/` contiene la app Android y el puente local USB.
- `windows/` contiene el editor, el servicio de Windows, la integración OBS WebSocket y la configuración local.
- `tests/smoke.py` ejecuta las pruebas automatizadas con Windows real y OBS simulado.
