# Stream Deck 0.3.3

Panel táctil horizontal para controlar una PC con Windows desde Android. Nozomi ocupa la cápsula de la izquierda. El centro reúne CPU, RAM, actividad de disco y el volumen de Windows. A la derecha, **Escritorio**, **OBS**, **Discord** y **Spotify** muestran hasta seis acciones por página en dos columnas. El único enlace del teléfono a la PC es el cable USB. La configuración se guarda en el editor nativo de Windows. Si un perfil tiene más botones de los que caben, el panel los reparte en páginas.

El nombre visible en Android, el panel y el editor de Windows es **Stream Deck**. Se conservan el paquete Android, el ejecutable `PhoneBox.exe` y la carpeta local de Windows para actualizar sobre el vínculo y la configuración existentes.

## Reloj

La pestaña **Reloj** muestra la hora local en formato de 24 horas y la fecha en español. Usa el reloj del teléfono y funciona sin USB ni internet. El temporizador se ajusta al siguiente minuto y vuelve a leer la fecha al regresar al panel. El sprite sentado está en [panel/nozomi-clock.png](panel/nozomi-clock.png). El saludo y la animación de la cápsula siguen disponibles en los perfiles.

Con el cable conectado, los botones multimedia controlan la sesión de Spotify en Windows. El deslizador y los botones − y + solo modifican el volumen de Spotify en el mezclador. Cada pulsación cambia cinco puntos. El deslizador se aplica al soltarlo. Escritorio conserva el volumen general. El botón de micrófono lee y alterna el silencio de la entrada multimedia predeterminada de Windows sin modificar su ganancia. No cambia las opciones de OBS, Discord o del transmisor USB. Silenciar esa entrada afecta a las aplicaciones que la usen.

Si el enlace se pierde, Reloj muestra **PC desconectada** y deshabilita las acciones remotas. La actividad usa FLAG_KEEP_SCREEN_ON mientras está visible, como en los demás perfiles. Al enviar Stream Deck al fondo, Android vuelve a aplicar la política de pantalla del dispositivo.

## Ver la demostración

Abre [panel/demo.html](panel/demo.html) en un navegador con los archivos de la carpeta `panel` juntos. También puedes pulsar **Abrir demostración** en el editor de Windows. La etiqueta **Datos simulados** permanece visible. En **Ajustes** puedes simular la pérdida del USB, el cierre de OBS y distintos estados de Discord. Una llamada activa o entrante destaca la pestaña Discord sin cambiar el perfil. La música de Spotify y las acciones de llamada de la demo son simuladas.

## Generar e instalar en Windows

Necesitas Windows 10 versión 2004 o posterior, o Windows 11 de 64 bits, y el [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0) para compilar. La primera compilación descarga la referencia oficial del SDK de Windows desde NuGet. Desde la raíz del proyecto, ejecuta en PowerShell:

```powershell
dotnet publish .\windows\PhoneBox.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:NuGetAudit=false -p:DebugType=None -o .\dist\windows
.\dist\windows\PhoneBox.exe
```

El resultado es `dist\windows\PhoneBox.exe`. Puedes copiar el ejecutable a la carpeta que elijas y abrirlo con doble clic. Una PC sin el SDK necesita **.NET Desktop Runtime 9** y **ASP.NET Core Runtime 9** de la misma arquitectura. Para un ejecutable con los runtimes incluidos, cambia `--self-contained false` por `--self-contained true`. Esa compilación puede descargar componentes desde NuGet. Para Windows ARM de 64 bits cambia `win-x64` por `win-arm64`.

Abrir el EXE manualmente muestra el editor. El inicio automático con Windows usa --startup y permanece en la bandeja. Abre el editor con **Abrir editor** en el menú del icono, con doble clic en el icono o ejecutando de nuevo `PhoneBox.exe`. Cerrar la ventana mantiene el enlace USB activo. Usa **Salir** en la bandeja antes de reemplazar el ejecutable. Para arrancar al iniciar sesión, activa **Iniciar con Windows** en la bandeja o en la pestaña **Windows** del editor. Si mueves el EXE, vuelve a activar la opción desde su nueva ubicación. En el primer arranque de 0.2.0 se copia `profiles.json` a `profiles.antes-0.2.json`. El puerto local 43171 sirve la demostración.

## Generar e instalar en Android

Si tienes el APK de prueba, conecta un teléfono con **Depuración USB** y ejecuta con Android SDK Platform-Tools instalado:

```powershell
adb install -r .\dist\android\PhoneBox-debug.apk
```

Para el APK 0.3.3 del Moto Z2 se necesita Android 8 o superior ARM64, WebView Chromium 74 o posterior para el panel, JDK 17, Gradle 9.4.1, Android Gradle Plugin 9.2.0, Android SDK Platform 37.2, Build-Tools 36.0.0 y Platform-Tools. Gradle descarga GeckoView desde Maven de Mozilla. El APK incluye el motor web y ocupa más espacio.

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

1. Coloca la carpeta completa `platform-tools` junto a `PhoneBox.exe` o instala Android SDK Platform-Tools en el PATH de Windows. Para el inicio automático, usa una de esas ubicaciones en vez de agregar ADB solo al PATH de una sesión de PowerShell. Si ADB falta al arrancar, PhoneBox vuelve a buscarlo. Copiar la carpeta junto al EXE permite recuperar el enlace con el proceso abierto.
2. Inicia Stream Deck, conecta un solo teléfono con un cable de datos y autoriza la PC en la pantalla del Android. Stream Deck detecta el dispositivo autorizado y prepara automáticamente el enlace USB.
3. En el primer uso, pulsa **Generar código** en el editor. En Android abre **Ajustes**, escribe los seis dígitos y pulsa **Emparejar**.
4. Al retirar y volver a conectar el cable, el enlace se restablece automáticamente con la misma PC mientras Stream Deck siga abierto. Si no conecta, usa `adb -d get-state` para confirmar que Windows detecta el teléfono autorizado.

El editor permite revocar los vínculos. Windows conserva perfiles, ajustes de OBS y vínculos en `%LOCALAPPDATA%\PhoneBox`. Para respaldar esa carpeta, cierra Stream Deck primero. Android conserva el vínculo USB y los ajustes de Nozomi.

## Configurar OBS y los botones

Usa **OBS WebSocket 5.x**, incluido en OBS Studio 28 o posterior. En OBS abre **Herramientas → Ajustes del servidor WebSocket**, habilita el servidor y copia el puerto y la contraseña al editor. El puerto predeterminado es **4455**. Stream Deck se enlaza a OBS mediante `127.0.0.1`. [Documentación de OBS WebSocket](https://github.com/obsproject/obs-websocket#readme).

- En la pestaña **OBS** guarda la conexión y pulsa **Actualizar destinos**. Después, en **Botones y atajos → OBS**, elige las dos escenas y la fuente de audio.
- Toca a Nozomi para consultar el enlace o el estado del perfil. `panel/nozomi.png` tiene fondo transparente.

## Botones y atajos

En **Botones y atajos** selecciona un perfil. **Subir** y **Bajar** cambian el orden de lectura, incluso entre tipos de acción. **Ocultar** retira una ficha fija sin perder su configuración. Para recuperarla, selecciónala en la biblioteca de su perfil. Los botones personalizados se pueden eliminar. Cada perfil admite 48 botones, más las opciones Aleatorio y Repetir en Spotify. Pulsa **Guardar y sincronizar** y deja el USB conectado durante la actualización. Android conserva la división en páginas de seis y Windows muestra doce por página.

**Accesos rápidos** es una opción del selector de perfiles del editor. En el teléfono aparece al final de las páginas de Escritorio. Al actualizar, se conservan los perfiles y se toman como lista inicial los seis accesos anteriores. Para personalizarlos:

1. Selecciona **Accesos rápidos** y pulsa una acción de la biblioteca para vincularla. Su configuración se edita en el perfil original. **Abrir programa** y **Enviar atajo** permiten crear acciones propias.
2. Usa **Subir**, **Bajar** o **Quitar**. Quitar un vínculo conserva la acción original. Eliminar un botón personalizado del perfil original retira también el acceso que apuntaba a él.
3. Guarda. Una lista vacía oculta la sección. Android recibe solo los datos de presentación y envía el identificador a Windows para ejecutar cada acción.

- **Abrir programa**: elige un `.exe`.
- **Enviar atajo**: haz clic en el campo y pulsa la combinación. Se admiten `Ctrl`, `Shift`, `Alt` y `Win` con letras, números, `F1`–`F24`, teclado numérico y teclas de navegación. Solo las teclas F pueden ir sin modificador.
- **Atajo global**: envía las teclas sin cambiar de ventana. La aplicación debe tener registrado el mismo atajo como global. La ventana que esté delante también recibe las teclas, así que conviene una combinación que el juego no use.
- **A la ventana activa**: si escribes una aplicación (nombre del proceso), el botón aparece como no disponible mientras otra esté al frente.
- **Probar** da 3 segundos para cambiar a la ventana de destino antes de enviar un atajo.

Android envía solo el identificador del botón; Windows resuelve la acción con su configuración local. Windows no permite que Stream Deck envíe teclas a un programa que se ejecuta como administrador.

## Discord

Micrófono, Ensordecer y Cámara solo envían teclas: no abren, restauran ni enfocan Discord. Registra las mismas combinaciones en **Ajustes de usuario → Atajos de teclado** de Discord. Los predeterminados `Ctrl+Shift+M` y `Ctrl+Shift+D` funcionan en segundo plano en el cliente de escritorio, según [Discord](https://discord.com/blog/how-to-use-keyboard-shortcuts-on-discord-create-custom-keybinds). **Abrir Discord** es el único botón que trae la ventana al frente.

| Función | Implementación | Estado real |
| --- | --- | --- |
| Micrófono de Discord | Atajo editable. Predeterminado `Ctrl+Shift+M`. El panel muestra **Atajo enviado**. | Sin confirmar. El micrófono de OBS y el audio de Windows son controles independientes. |
| Audio de llamada | Atajo editable de ensordecimiento. Predeterminado `Ctrl+Shift+D`. El panel muestra **Atajo enviado**. | Sin confirmar. |
| Cámara | Sin atajo asignado aparece **No disponible en segundo plano**. Con un atajo que Discord reconozca, se envía como los anteriores. | Sin confirmar. |
| Abrir Discord | Activa Discord y, según el destino elegido, envía `Ctrl+Alt+A` para volver al canal de voz o abre la ventana. | Se informa el envío del atajo. |
| Salir | Botón deshabilitado con el motivo visible. La demo confirma antes de simular la salida. | Requiere acceso autorizado al estado y al control de voz. |
| Sonidos | Dos botones editables con archivos **WAV locales de hasta 20 MB**. Windows los reproduce por su salida de audio. | Stream Deck confirma la solicitud de reproducción. El sonido se identifica como **Solo en la PC** y no se mezcla directamente en la llamada. |
| Entrada, salida y llamada entrante | Detecta si el cliente está abierto en Windows. La demo incluye **Sin llamada**, **Llamada activa** y **Llamada entrante**. | Muestra **Discord cerrado** si el cliente está cerrado y **Estado no disponible** si está abierto. La detección de llamada y los botones de aceptar/rechazar requieren una integración autorizada y un evento verificable. |

Los permisos locales `rpc.voice.read` y `rpc.voice.write` de Discord están reservados para socios aprobados. El Social SDK también exige una integración aprobada para leer la configuración de voz del cliente. Esta versión utiliza el cliente oficial y sus atajos. [Permisos de Discord OAuth2](https://docs.discord.com/developers/topics/oauth2#shared-resources-oauth2-scopes) · [Referencia del Social SDK](https://discord.com/developers/docs/social-sdk/classdiscordpp_1_1Client.html).

## Spotify en Windows

Abre el cliente de escritorio de Spotify y reproduce una pista para que Windows publique su sesión. El perfil muestra canción, artista, reproducción o pausa, y portada y progreso cuando la sesión entrega esos datos. **Spotify cerrado** indica que no se detecta el cliente. **Sin pista activa** indica que el cliente existe pero todavía no expone una pista. Los botones que la sesión no admite se deshabilitan. Puedes editar el nombre, icono y orden de las fichas desde Windows.

Stream Deck enumera las sesiones multimedia de Windows y compara su identificador con los identificadores de Spotify. La instalación de Microsoft Store usa `SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify`. Las acciones se envían a esa sesión concreta incluso cuando otro reproductor es el activo de Windows. **Abrir Spotify** usa el protocolo local del cliente. [Sesiones multimedia de Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession).

### Buscar canciones y cambiar de playlist

1. En [Spotify Developer Dashboard](https://developer.spotify.com/dashboard), registra una app Personal y agrega exactamente `http://127.0.0.1:43171/spotify/callback` como URI de redirección. Si vas a vincular otra cuenta, agrégala en **User Management**.
2. Abre Spotify en Windows. En el editor de Stream Deck, abre **Spotify**, pega el **Client ID** y escribe el nombre de la PC tal como aparece en el selector de dispositivos de Spotify. Pulsa **Vincular cuenta** y completa la autorización en el navegador.
3. Con el teléfono conectado por USB, abre **Spotify → Buscar**. DJ X va primero, seguido de las canciones fijadas y de hasta 24 canciones o álbumes recientes. Al escribir, puedes buscar canciones, álbumes y playlists. Al enviar una búsqueda se cierra el teclado.
4. En **Mis playlists**, el panel recorre automáticamente todas las páginas de listas que Spotify devuelve para la cuenta vinculada. El contador corresponde a las listas recibidas, sin sumar el acceso a DJ X. La aplicación oficial puede mostrar además radios, mixes y otras colecciones ausentes de la API. Toca una lista para consultar sus canciones y pulsa la lupa para buscar también en las páginas siguientes. Los botones de reproducción actúan en Spotify en la PC. **DJ X** abre el acceso de Spotify en Windows. **Más controles** muestra los botones configurados en el editor.

Usa el pin de una canción o playlist para priorizarla en el teléfono. Los pines se conservan en el almacenamiento local del panel para ese emparejamiento. El botón de tres líneas abre el menú de orden. Dentro de una playlist puedes buscar por título o artista y ordenar alfabéticamente o por fecha de adición. En **Mis playlists** el orden por fecha se basa en cuándo PhoneBox vio cada lista por primera vez. Spotify sí entrega la fecha de alta de las canciones dentro de una lista y puede omitirla en entradas antiguas. [Playlists guardadas](https://developer.spotify.com/personal/documentation/web-api/reference/get-a-list-of-current-users-playlists) · [Contenido de playlists](https://developer.spotify.com/personal/documentation/web-api/reference/get-playlists-items).

El editor de Windows incluye los pasos en la pestaña **Spotify**. Si ya vinculaste tu cuenta, pulsa **Vincular Spotify** otra vez para autorizar el historial. Las playlists que Spotify restringe pueden abrirse desde el botón con icono de enlace. [Historial de Spotify](https://developer.spotify.com/personal/documentation/web-api/reference/get-recently-played).

Buscar y cargar listas usa la conexión a internet de Windows. Spotify exige Premium para la cuenta propietaria de la app Personal y para iniciar una canción o playlist por la Web API. El Client ID puede guardarse en el editor y la autorización se protege en el perfil de Windows. Los controles de reproducción y volumen existentes siguen usando la sesión local de Spotify. [Acceso Personal](https://developer.spotify.com/personal/documentation/web-api/concepts/access-tiers) · [Reproducción desde la Web API](https://developer.spotify.com/personal/documentation/web-api/reference/start-a-users-playback).

El fondo Frutiger Aero es compartido por las vistas del panel. En Android puedes desactivar las burbujas y líneas animadas desde **Ajustes**. El marco de Chats usa ese tema y la página embebida mantiene su propia apariencia.

## Latencia de las acciones

Cifras de la versión 0.1.4; no se han vuelto a medir en 0.2.0.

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

Si se interrumpe la conexión durante una acción, Stream Deck muestra que faltó la confirmación y consulta el estado real al reconectar. El servidor deduplica los identificadores de solicitud. El teléfono espera otra pulsación consciente antes de volver a enviar un control que alterna estado.

## Verificación

En 0.3.3, las pruebas [Reloj](tests/clock.html), [accesos rápidos](tests/quick.html), [WhatsApp](tests/whatsapp.html) y [saludo](tests/saludo.html) se ejecutan localmente en Chromium. La batería tests/smoke.py usa un directorio de prueba independiente y los puertos locales 43172 y 43173. Se verifican perfiles antiguos, sincronización de referencias, orden y persistencia tras reiniciar, además de las pruebas existentes.

El APK 0.3.3 recibió seis accesos por USB. Con el cable retirado el usuario confirmó el avance de la hora, el estado desconectado y los controles desactivados. El último intervalo observado fue de 15 minutos sin interacción con la pantalla encendida. Se interrumpió la espera de 30 minutos por indicación del usuario.

En el Moto Z2 se comprobó Anterior, Siguiente y reproducción/pausa con Spotify. La prueba de volumen cambió el mezclador de Spotify de 100 a 95, 100 y 57 con el control táctil, con Windows en 30. Se observó un cambio externo a 68 en el panel y se restauró el valor 100. Se alternó el silencio de la entrada y se verificó la ganancia en 100. La cámara, el envío de archivos y el acceso a WhatsApp se documentan en el apartado 2.

La prueba automática usa la API de Stream Deck en Windows y un servidor WebSocket 5 simulado con contraseña. Sal de Stream Deck desde la bandeja y cierra la actividad de Android antes de esta prueba. El servidor temporal usa un conjunto de vínculos separado. Ejecuta lo siguiente con Python 3.10 o posterior.

```powershell
python .\tests\smoke.py .\dist\windows\PhoneBox.exe
```

La prueba modifica temporalmente el volumen, lo restaura, reproduce un WAV breve y solicita abrir `whoami.exe`. Guarda configuraciones de prueba independientes en `dist\smoke-*`. Comprueba autenticación, métricas, audio, migración de perfiles, acciones OBS simuladas, límites de Discord, deduplicación y persistencia al reiniciar.

### Estado de 0.2.5 · B1 de micrófono USB

1. Abre Stream Deck en ambas plataformas y conecta el Moto Z2 con el cable de datos. Conserva el vínculo USB habitual.
2. En el Moto Z2 abre **Ajustes → Micrófono USB → Iniciar**. Android solicita permiso de micrófono. El estado muestra **Transmitiendo** y aparece **MIC** en el encabezado.
3. En el editor nativo abre **Micrófono USB** para ver el nivel y los cortes. La **Escucha de prueba** sale por el dispositivo de reproducción predeterminado y arranca apagada. Los auriculares evitan realimentación durante esa prueba.
4. Pulsa **Detener** para cortar el audio. Salir de la app en Android o retirar el cable también lo corta. Al volver, hay que pulsar **Iniciar** de nuevo.

El flujo usa PCM mono de 16 bits y 16 kHz, en tramas de 20 ms, por un socket autenticado separado de las peticiones del panel. Reutiliza el puerto ADB inverso en loopback. Android conserva un máximo de tres tramas pendientes y descarta las más antiguas cuando se llena. Windows procesa el audio en directo y el producto no ofrece grabación ni guarda el audio.

**Pruebas.** Android 9 y Chromium 74 en el Moto Z2 con Wi-Fi apagado. En una ejecución se recibieron 1 975 tramas (39,5 s de PCM), cero omitidas y cero pausas de 45 ms o más. En una comprobación posterior el panel mostró 3 ms desde que `AudioRecord` entregó una trama hasta que Android recibió la confirmación de Windows, de los cuales 2 ms correspondieron al envío y su confirmación. Esta lectura puntual excluye los 20 ms necesarios para llenar una trama y la latencia de reproducción o de una llamada. El usuario confirmó que se entendía la voz en el WAV de una compilación de prueba anterior, que el volumen respondió durante la transmisión y que el panel quedó **Listo** al retirar y reconectar el cable. La entrega quita la grabación WAV a petición del usuario. Se compiló el EXE y se verificó la firma del APK.

### B2 completada · Micrófono de Steam para llamadas por USB

Si Windows ya tiene el par **Steam Streaming Microphone**, PhoneBox puede usarlo como entrada de voz en Discord. El editor localiza el par de reproducción y captura por el nombre de interfaz que comunica Windows. El audio va del Moto Z2 a PhoneBox por el enlace ADB inverso y de ahí al dispositivo virtual de reproducción. El PCM y las colas de audio viven en memoria.

1. En el editor de Windows abre **Micrófono USB** y activa **Enviar a Steam Streaming Microphone** antes de iniciar una transmisión. La opción se apaga al cerrar el proceso de Windows.
2. En **Discord → Ajustes de usuario → Voz y vídeo**, selecciona **Micrófono (Steam Streaming Microphone)** como entrada. Conserva tu salida de Discord habitual y los dispositivos predeterminados de Windows.
3. En el Moto Z2, apaga el Wi-Fi para la prueba y deja el cable de datos conectado. En **Ajustes → Micrófono USB**, pulsa **Iniciar**. El editor de Windows muestra **Enviando a Steam Streaming Microphone**.
4. Al retirar el cable o pulsar **Detener**, PhoneBox descarta la cola de salida. Pulsa **Iniciar** para transmitir de nuevo.

Se probó el par de Steam que ya estaba instalado con una señal sintética analizada en memoria. Con el Wi-Fi del Moto Z2 apagado, el EXE recibió 876 tramas por USB sin omisiones ni pausas de 45 ms o más en una sesión de comprobación y envió el audio al dispositivo de Steam. El usuario aprobó esta configuración tras una llamada real de Discord en la que la otra persona confirmó que oyó su voz. En la segunda prueba de desconexión, confirmó que dejó de oírla con el cable fuera. Windows dejó de recibir tramas, mostró **Sin transmisión** en la siguiente comprobación (0,81 s después de la primera detección del USB ausente) y no reanudó el micrófono al reconectar. No se grabó ni se guardó audio en ninguna comprobación.

### Controlador SysVAD de PhoneBox · Alternativa pendiente de firma

El controlador propio **Micrófono PhoneBox** ya compila para Windows 11 x64. InfVerif e Inf2Cat validaron el INF y generaron el catálogo. El EXE con el puente de B2 pasó tests/smoke.py y el APK es el mismo de B1. Falta la firma de Microsoft para instalar el dispositivo y probar una llamada en Discord por USB, con el Wi-Fi del Moto Z2 apagado y sin guardar audio. La firma requiere una cuenta de hardware de Partner Center con un certificado EV de firma de código. Consulta la [compilación, paquete, firma, instalación y prueba](drivers/phonebox-mic/README.md).

### Estado de 0.2.4 · Fase A de WhatsApp

- **Moto Z2.** Se instaló el APK con firma verificada sobre la app existente. Se revisó el diseño en Chromium 74 a 740 × 360 y 568 × 320 y se restauró la resolución original del teléfono al terminar.
- **Windows.** Se compiló el editor WinForms. En Chrome, un puente aislado comprobó que caben cuatro chats en la lista a ambos tamaños, los controles de 36 px, el compositor, la búsqueda, las iniciales sin símbolos, las seis respuestas en dos filas y el flujo de Deshacer.
- **Prueba real pendiente.** Se revisó la vista en el Moto Z2. Queda por comprobar con avisos reales que cuatro conversaciones llenen la lista y que el compositor envíe una respuesta a partir de una notificación con la acción Responder. Los chats se obtienen de notificaciones. La lista completa, los grupos y Archivados se consultan en la app oficial.

### Estado de 0.2.3

- **Android.** El APK firmado se instaló sobre la app existente del Moto Z2. Se comprobó el diseño de WhatsApp y la escritura con el teclado real a 568 × 320 en Chromium 74. Un video del teléfono confirmó el parpadeo alineado y la reacción de Nozomi al toque. El ajuste de encuadre solo cambia la ventana del SVG y conserva las coordenadas de los párpados. La resolución original se restauró al terminar.
- **Navegador.** Se probaron 740 × 360 y 568 × 320. Se comprobaron el centrado y los objetivos táctiles de Volver y Configuración, los destinatarios, la derivación a WhatsApp, el área del compositor con teclado reducido y la navegación durante la reacción de Nozomi. El puente de prueba usa datos locales de prueba.
- **Windows.** Compiló el ejecutable con el nombre de producto **Stream Deck**. El archivo y las claves de configuración conservan sus nombres de compatibilidad.
- **Verificación sin USB.** Pendiente de confirmar en esta versión la selección de un contacto, la consulta de Archivados y un intercambio real de mensajes en el teléfono vinculado.

### Estado de 0.2.2

- **Android.** Se compiló y verificó la firma del APK. Se instaló en el Moto Z2 con Chromium 74 y se comprobó la ficha en la primera página de Escritorio.
- **Windows.** El EXE de la rama actualizada compiló con los iconos de la rama. Las funciones de WhatsApp están en Android.
- **Navegador.** Se verificaron 740 × 360 y 568 × 320 con un puente de prueba aislado, con la PC marcada como desconectada. Se comprobó navegación, contador, búsqueda, vista previa oculta, texto literal, cancelación, envío rápido simulado y preparación del mensaje nuevo.
- **Prueba real con la PC desconectada.** El usuario confirmó que el Moto Z2 vinculado recibió el mensaje con el cable USB retirado y que la respuesta enviada desde Stream Deck llegó a la otra cuenta. El APK final limita los datos que carga la vista a las vistas previas y la conversación elegida. Este ajuste se comprobó con el puente de prueba del navegador.

### Estado de 0.2.1

- **Windows.** Se compiló el EXE y se abrió el editor WinForms con la cuadrícula nativa. Pasó `tests/smoke.py`, incluido el cambio y la restauración del volumen de salida y la ganancia del micrófono. La regresión con OBS simulado confirmó que el volumen sigue respondiendo durante una consulta lenta.
- **Chrome.** Se verificaron 740 × 360 y 568 × 320. Las seis acciones de Escritorio quedaron visibles en dos columnas. A 568 × 320 midieron 106 × 54 px cada una. Se comprobó Ajustes y se recorrieron los flujos simulados de OBS y Spotify.
- **Moto Z2.** Se instaló el APK firmado de 0.2.1. Con Chromium 74 se revisaron Escritorio, OBS, Discord, Spotify, Ajustes y el estado desconectado. Por USB se mostraron métricas de CPU, RAM, disco y GPU, además de los niveles de audio de Windows. También se repitió la prueba a 568 × 320 en ese WebView. Quedaron visibles las seis acciones de Escritorio y Emparejar en Ajustes. La resolución del teléfono se restauró al terminar.
- **Pendientes de prueba real.** La sesión de Spotify estaba cerrada durante la captura del teléfono. Falta probar con una pista qué cambios acepta el cliente para posición, aleatorio y repetir y comprobar su volumen en el mezclador. También quedan por comprobar la apertura real de Cámara y la suspensión completa. La comprobación automática verifica que suspender exige confirmación.

### Estado de 0.2.0

- **Windows.** Se compiló el EXE 0.2.0 y se abrió la ventana nativa «PhoneBox · Editor». Pasó `tests/smoke.py`, incluidos el volumen y el silencio reales, la apertura de un ejecutable propio, el rechazo de un atajo cuando el proceso requerido no estaba activo, OBS simulado, deduplicación y persistencia.
- **Moto Z2.** Se compiló y verificó la firma del APK 0.2.0 (código 6) y se instaló con el vínculo USB existente. Con una copia de los perfiles, el panel mostró métricas reales, conservó «Programa propio» y «Atajo propio» tras reiniciar Windows Stream Deck y ejecutó la solicitud de apertura desde el teléfono. El atajo de prueba apareció deshabilitado con el motivo de ventana activa. Se corrigió el desbordamiento de la cabecera desconectada que podía dejar Ajustes fuera de la pantalla.
- **Demostración.** Se conservan las comprobaciones previas de Chromium a 740 × 360, paginación, transparencia de Nozomi y alineación de sus párpados.
- **Prueba real de Discord aplazada.** Falta verificar por separado en el cliente los cambios de micrófono y ensordecimiento, con Discord minimizado durante una llamada y un juego conservando el foco.

### Comprobaciones de 0.1.4

Se verificó la distribución a 740 × 360 y 568 × 320 en Chrome, con seis controles de Escritorio visibles en ambas resoluciones y botones de al menos 48 × 48 px. Se probaron la paginación de Discord y la ficha y los controles simulados de Spotify. En el Moto Z2 se conservó el vínculo USB al actualizar, se confirmó el envío de los dos atajos de Discord y se reprodujo un WAV en Windows. El cambio visible de los iconos de Discord requiere verificación dentro del cliente.

- **USB físico.** Con el Wi-Fi apagado se observó la retirada del cable y el regreso del Moto Z2. Stream Deck repuso la regla USB, recuperó las métricas y mostró los botones de volumen disponibles con el vínculo existente. La prueba restauró el Wi-Fi al terminar.
- **Spotify real.** Desde el Moto Z2 se pausó, reanudó y cambió de pista en el cliente de Microsoft Store. Un cambio ejecutado desde Windows se reflejó en el panel, que también recibió una portada real. Chrome mantuvo su estado durante la prueba.
- **Windows.** Pasó la prueba de regresión con OBS simulado, incluida una consulta que demoró 1,1 s y durante la cual el volumen local devolvió su estado actualizado sin esperar por OBS.

En un teléfono y con OBS real, verifica lo siguiente por USB con el Wi-Fi apagado:

1. Alterna **Escritorio** y **OBS**. Comprueba CPU, RAM y disco. Cambia el volumen desde ambos dispositivos, silencia y abre un programa permitido.
2. Cambia entre las dos escenas. Silencia y reactiva el micrófono. Inicia una grabación de prueba. Pulsa **Detener**, cancela, vuelve a abrir el diálogo y confirma. Comprueba el archivo producido por OBS. Cambia la escena, el silencio y la grabación también desde OBS.
3. Cierra OBS y confirma **OBS desconectado**. Prueba un botón de Escritorio y vuelve a abrir OBS. Comprueba que el estado se actualiza.
4. Corta el enlace de Stream Deck. Comprueba **PC desconectada**, **Datos desactualizados**, los controles deshabilitados y la reacción de Nozomi. Reconecta el cable y comprueba que se recupera el estado sin volver a emparejar ni ejecutar comandos.
5. Cambia un nombre, icono, orden o destino desde Windows. Reinicia Stream Deck en los dos equipos y verifica los cambios y el vínculo guardado.
6. Abre el cliente oficial de Discord, entra a un canal de prueba y acciona los atajos de micrófono y ensordecimiento desde el teléfono. Comprueba el cambio dentro de Discord y **Atajo enviado** en Stream Deck. Repítelo con Discord minimizado y otra aplicación o un juego al frente, y comprueba que el foco no cambia. Verifica que **Cámara** sin atajo aparece como no disponible. Sal manualmente de la llamada. Prueba un sonido WAV y comprueba que Escritorio y OBS siguen disponibles tras cerrar Discord.
7. Con Spotify y otro reproductor abiertos, pausa, reanuda y cambia de pista desde Android. Comprueba que el otro reproductor conserva su estado y que al efectuar un cambio en Spotify desde Windows se actualiza la ficha del teléfono.

## Próximos cambios (pendientes de implementar)

Orden de trabajo: verificación de 0.2.0, segundo plano, rediseño Frutiger Aero, WhatsApp y prueba mínima del Soundboard de Discord.

### 0. Compilar y comprobar 0.2.0

Compilación y pruebas registradas en **Estado de 0.2.0**.

### 1. Stream Deck en segundo plano en la PC

Implementado con un icono de bandeja y una sola instancia por sesión. **Iniciar con Windows** registra el ejecutable con `--startup` en la clave `Run` del usuario. El proceso usa el audio y el teclado de esa sesión. La segunda ejecución manual abre el editor del proceso existente.

- **Windows.** Pasó `tests/smoke.py`. Se comprobó el arranque con `--startup` sin ventana ni cambio de foco, la apertura del editor en el mismo proceso al volver a ejecutar el EXE y el cierre del editor sin detener el proceso. La casilla escribió la entrada de inicio esperada y se devolvió a su ajuste original.
- **Moto Z2.** Se restauró el vínculo habitual después de la prueba aislada. Con el editor cerrado, el panel siguió recibiendo métricas por USB.
- **Pendiente.** Verificar el inicio automático después de reiniciar físicamente la PC, iniciar sesión y conectar el Moto Z2 sin abrir el editor.

### 2. WhatsApp en el panel · 0.3

**Vista integrada experimental**. Un toque en Escritorio → WhatsApp carga https://web.whatsapp.com/ en GeckoView con vista de escritorio. Si aparece el QR, usa Dispositivos vinculados en tu teléfono principal. La sesión web se guarda en el perfil local del motor y se puede revocar desde el principal. Requiere internet en el Moto Z2. La página no dispone de los puentes del panel. Solo se permite navegar al sitio oficial. El selector de Android permite elegir una imagen o vídeo por vez. La entrega depende del sitio y debe comprobarse en destino. La vista se integra bajo las pestañas de Stream Deck dentro de MainActivity. La página ocupa las dos columnas de chats y mensajes junto a Nozomi. El motor de la página no recibe los puentes del panel. La extensión local de teclado distingue campos editables y otros controles sin leer mensajes. El tamaño se adapta a la pantalla. Atrás vuelve a Escritorio y conserva la página inactiva hasta 15 minutos si hay memoria y Android mantiene el proceso. El panel prepara el motor local a los 2,5 segundos de inicio, salvo con poca memoria o ahorro de energía. Por defecto espera a que abras la ficha para solicitar WhatsApp. En Ajustes puedes activar «Precargar WhatsApp al iniciar» para que el sitio empiece a cargar antes del toque. Puede consumir datos y mostrarte en línea. La página en espera no tiene permisos de cámara ni acceso al puente USB. Después se libera la página y se mantiene el perfil vinculado. El zoom automático al escribir está desactivado y Android ajusta el espacio disponible al mostrar el teclado. El tamaño del teclado depende de Android. Para tomar una foto se requiere permiso de cámara de Android y autorizar el acceso del sitio. Solo se admite la cámara trasera, comprobada en el Moto Z2. Pulsa **Permitir cámara**. Si GeckoView no identifica una cámara trasera se rechaza la solicitud sin activar la frontal. La autorización del sitio dura mientras siga abierta la vista para esa cámara. Vuelve a Escritorio para finalizar la autorización del sitio. GeckoView solicita el tema oscuro mediante la preferencia del navegador. Si WhatsApp tiene guardado un tema claro, se cambia en la opción Tema del sitio. Se rechazan las solicitudes de micrófono. Tras conceder la cámara, salir de la vista cierra la página sin conservarla en memoria. No se han verificado llamadas.

**Pruebas en Moto Z2 (Android 9)**. El WebView instalado (Chrome 101) se quedó en el aviso de usar una computadora. Con GeckoView el usuario vinculó la cuenta, abrió un chat leído sin notificación, encontró un contacto privado y regresó a la sesión. El usuario confirmó que mejoró la escritura y envió texto sin USB. El usuario confirmó que pudo usar stickers tras el ajuste del teclado. Queda pendiente confirmar por separado la recepción en destino y la apertura en el panel de foto, sticker y video sin cable. Antes de integrar la web en MainActivity, Android registró 1155 ms al mostrar la actividad y 230 ms al reabrirla (una muestra, sin medir sincronización de chats). En Windows se comprobó únicamente la página de vinculación en WebView2. El saludo registró tres ciclos de 1928, 1926 y 1922 ms. Durante el último ciclo los botones de volumen respondieron visualmente en 30 y 21 ms, con confirmaciones en 398 y 31 ms. Las pruebas locales tests/saludo.html y tests/whatsapp.html pasaron en Chrome.

La ficha de Escritorio es el único acceso. Se retiraron la pestaña Chats, la pantalla Avisos y el acceso a la agenda y al servicio de notificaciones.

- En Windows, **Botones y atajos → Escritorio → WhatsApp** permite marcar **Mostrar en Escritorio** y cambiar de lugar con **Subir** o **Bajar**. Si se ocultó, selecciónala en **Biblioteca → Sistema**. Guarda y deja que Android actualice por USB antes de desconectar. Se conserva localmente la última posición recibida. La PC solo envía la posición o la indicación de ocultar la ficha, sin acceso a mensajes, borradores, avisos ni agenda.

### 3. Soundboard de Discord

Objetivo: mostrar los sonidos de efectos disponibles en la llamada y reproducirlos desde el panel, para que los escuchen los demás. Los botones WAV actuales solo suenan en la PC.

Ruta propuesta: RPC local de Discord con una aplicación propia en el Developer Portal. Sin aprobación, RPC solo funciona para la lista de testers de la aplicación (hasta 50), suficiente para uso personal ([documentación](https://docs.discord.com/developers/topics/rpc)). Los comandos `GET_SOUNDBOARD_SOUNDS` y `PLAY_SOUNDBOARD_SOUND` (permisos `rpc` y `rpc.voice.write`) aparecen en [documentación no oficial](https://docs.discord.food/topics/rpc), no en la oficial.

- Primero, una prueba mínima: autorizar, listar los sonidos y reproducir uno en una llamada real. Si falla, detenerse y explicar el motivo antes de buscar otra ruta.
- Guardar el secreto del cliente y los tokens solo en `%LOCALAPPDATA%\PhoneBox`, protegidos con DPAPI. Nunca en Git ni en Android.
- No usar tokens de usuario, selfbots ni clientes modificados.
- Paginar los sonidos en el perfil Discord y desactivar los que no se puedan usar, con el motivo.
- Si la prueba funciona, evaluar usar el mismo RPC para confirmar el estado de micrófono y ensordecimiento.

La [API para bots](https://docs.discord.com/developers/resources/soundboard) queda como alternativa solo para servidores propios: reproduce el sonido el bot, que debe estar en el canal de voz.

Aceptación: otra persona en la llamada escucha el sonido elegido, sin que Discord tome el foco.

### 4. Rediseño Frutiger Aero

Implementado en 0.2.1 a partir de la composición aprobada y de las referencias de [Escritorio](docs/design/dashboard.jpg), [Spotify](docs/design/spotify.jpg) y [editor](docs/design/editor.jpg). El panel usa HTML, CSS y JavaScript compatibles con Chromium 74. El editor conserva controles nativos de WinForms, una cuadrícula de botones configurados y la acción **Guardar y sincronizar**.

- **Escritorio.** La cápsula de Nozomi queda a la izquierda, con la telemetría y los deslizadores al centro y seis acciones por página a la derecha. CPU, RAM, disco y el motor de GPU más ocupado se leen de Windows. La ficha de RAM muestra GiB usados y totales. Se oculta GPU cuando el contador no está disponible. El volumen de salida y la ganancia de la entrada predeterminada aplican el cambio al soltar el deslizador. La página **Accesos** usa los botones guardados de los otros perfiles, la Cámara de Windows y la suspensión con confirmación cuando Windows la permite. Puedes crear tus propios accesos a Administrador de tareas y Recortes en el editor con Ctrl+Shift+Esc y Win+Shift+S.
- **OBS, Discord y Ajustes.** OBS conserva sus cambios de escena, fuente de micrófono y confirmación de detención. Discord conserva los atajos existentes y sus mensajes de disponibilidad. Ajustes mantiene el emparejamiento por USB y los controles de Nozomi.
- **Spotify.** La ficha muestra la pista, portada, estado y posición cuando están disponibles. Windows indica si la sesión admite cambiar de posición, aleatorio o repetición. El volumen corresponde a las sesiones de audio de Spotify en la salida predeterminada de Windows. La onda se anima al reproducir. La cola y las listas de reproducción quedan fuera de esta fase. [Sesión multimedia de Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssession) · [Core Audio](https://learn.microsoft.com/windows/win32/coreaudio/core-audio-interfaces).
- **Datos.** El panel conectado muestra las lecturas reales. Sin enlace, los valores muestran **—** y las acciones quedan deshabilitadas. Los datos simulados pertenecen a la demostración identificada como tal.

#### Discord

Depende de la prueba RPC del punto 3. Los comandos de voz están en la [documentación oficial](https://docs.discord.com/developers/topics/rpc).

| Elemento | Fuente real |
| --- | --- |
| Canal y participantes | `GET_SELECTED_VOICE_CHANNEL` y eventos `VOICE_STATE_*` |
| Quién habla | `SPEAKING_START` / `SPEAKING_STOP` |
| Volumen por persona | `SET_USER_VOICE_SETTINGS` |
| Voice Volume, Mic Gain, Mute, Deafen | `GET_VOICE_SETTINGS` / `SET_VOICE_SETTINGS` |
| Disconnect | `SELECT_VOICE_CHANNEL` con canal nulo, con confirmación |
| Soundboard | Punto 3 |
| Camera, Share Screen, Overlay, Clips, Push To Talk, Invite, Mute Server, Deafen All | Sin ruta verificada: ocultar. Solo usar un atajo propio si Discord permite asignarlo. |

Sin RPC autorizado, mostrar los controles actuales por atajo, sin participantes ni niveles.

Al tocar a Nozomi se reproduce Nozomi_Saludo.webp una vez (1,92 s). Se mantiene el indicador de estado con las animaciones desactivadas.

#### WhatsApp

El panel conserva la cápsula, la lista y la conversación del [diseño](docs/design/whatsapp.png). La ficha local usa el mismo recurso verde en el editor y Android. Consulta el apartado 2 para permisos y límites de la versión actual.

## Código

- `panel/` contiene la interfaz compartida, la imagen frontal de Nozomi y el modo demo.
- `android/` contiene la app Android y el puente local USB.
- `windows/` contiene el editor, el servicio de Windows, la integración OBS WebSocket y la configuración local.
- `tests/smoke.py` ejecuta las pruebas automatizadas con Windows real y OBS simulado. El servidor de prueba usa 43172 para evitar interferir con el vínculo USB real en 43170. Comprueba también la visibilidad y posición de la ficha local.
- Abre `tests/whatsapp.html` en un perfil de navegador temporal para simular dos conversaciones sin WhatsApp ni datos reales. El título cambia a «WhatsApp OK» al verificar privacidad, texto ausente, búsqueda, borradores, selección, respuesta simulada y posición de la ficha sin conexión.
