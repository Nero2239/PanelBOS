"""Prueba Windows y OBS WebSocket 5 simulado. Requiere Python 3.10+ y PowerShell."""
import base64
import hashlib
import http.client
import json
import math
import os
from pathlib import Path
import socketserver
import ssl
import struct
import subprocess
import sys
import threading
import time
import uuid
import wave

ROOT = Path(__file__).resolve().parents[1]
EDITOR = "127.0.0.1:43173"
USB = "127.0.0.1:43172"
HEADERS = {"Origin": "http://" + EDITOR, "X-PhoneBox-Editor": "1"}
OBS_PASSWORD = "prueba-local"
TEST_DIR = ROOT / "dist" / ("smoke-" + uuid.uuid4().hex[:8])


def digest(value):
    return base64.b64encode(hashlib.sha256(value.encode()).digest()).decode()


class ObsHandler(socketserver.StreamRequestHandler):
    def send(self, op, data):
        raw = json.dumps({"op": op, "d": data}).encode()
        size = bytes([len(raw)]) if len(raw) < 126 else b"\x7e" + struct.pack(">H", len(raw))
        self.wfile.write(b"\x81" + size + raw)
        self.wfile.flush()

    def receive(self):
        try:
            header = self.rfile.read(2)
        except ConnectionResetError:
            return None
        if not header or header[0] == 0x88:
            return None
        length = header[1] & 127
        if length >= 126:
            length = int.from_bytes(self.rfile.read(2 if length == 126 else 8), "big")
        mask = self.rfile.read(4)
        return json.loads(bytes(byte ^ mask[i % 4] for i, byte in enumerate(self.rfile.read(length))))

    def handle(self):
        headers = {}
        if not self.rfile.readline():
            return
        while (line := self.rfile.readline().strip()):
            name, value = line.decode().split(":", 1)
            headers[name.lower()] = value.strip()
        key = headers.get("sec-websocket-key")
        if key is None:
            return
        accept = base64.b64encode(hashlib.sha1((key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").encode()).digest())
        self.wfile.write(b"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + b"\r\n\r\n")
        self.send(0, {"rpcVersion": 1, "authentication": {"salt": "salt", "challenge": "challenge"}})
        identify = self.receive()
        if not identify or identify["d"].get("authentication") != digest(digest(OBS_PASSWORD + "salt") + "challenge"):
            return
        self.send(2, {"negotiatedRpcVersion": 1})
        while (message := self.receive()) is not None:
            request = message["d"]
            kind = request["requestType"]
            data = request.get("requestData", {})
            result = True
            response = {}
            if kind == "GetCurrentProgramScene" and self.server.slow:
                self.server.waiting.set()
                time.sleep(1.1)
            with self.server.guard:
                if not self.server.enabled:
                    return
                state = self.server.state
                if kind == "GetCurrentProgramScene":
                    response = {"currentProgramSceneName": state["scene"]}
                elif kind == "GetSceneList":
                    response = {"scenes": [{"sceneName": name} for name in ("Principal", "Alterna")]}
                elif kind == "GetInputList":
                    response = {"inputs": [{"inputName": name} for name in ("Mic/Aux", "Imagen")]}
                elif kind == "GetRecordStatus":
                    response = {"outputActive": state["recording"]}
                elif kind in ("GetInputMute", "ToggleInputMute"):
                    result = data.get("inputName") == "Mic/Aux"
                    if result and kind == "ToggleInputMute":
                        state["muted"] = not state["muted"]
                        state["micChanges"] += 1
                    response = {"inputMuted": state["muted"]}
                elif kind == "SetCurrentProgramScene":
                    state["scene"] = data["sceneName"]
                elif kind in ("StartRecord", "StopRecord"):
                    state["recording"] = kind == "StartRecord"
                else:
                    result = False
            self.send(7, {"requestId": request["requestId"], "requestType": kind,
                          "requestStatus": {"result": result, "code": 100 if result else 600},
                          "responseData": response})


def send(address, route, method="GET", body=None, headers=None, pin=None):
    values = {"Content-Type": "application/json", **(headers or {})}
    if pin:
        for attempt in range(3):
            connection = http.client.HTTPSConnection(address, timeout=3, context=ssl._create_unverified_context())
            try:
                connection.connect()
                break
            except (TimeoutError, ssl.SSLEOFError):
                connection.close()
                if attempt == 2:
                    raise
        fingerprint = hashlib.sha256(connection.sock.getpeercert(binary_form=True)).hexdigest().upper()
        if not fingerprint.startswith(pin):
            connection.close()
            raise AssertionError("Huella TLS distinta")
    else:
        connection = http.client.HTTPConnection(address, timeout=8)
    try:
        connection.request(method, route, body=None if body is None else json.dumps(body), headers=values)
        response = connection.getresponse()
        raw = response.read()
        result = json.loads(raw) if raw and "application/json" in (response.getheader("Content-Type") or "") else raw
        return response.status, result
    finally:
        connection.close()


def get(address, route, **kwargs):
    status, body = send(address, route, **kwargs)
    assert status == 200, (route, status, body)
    return body


def wait_state(headers, predicate, address=USB, pin=None):
    limit = time.monotonic() + 12
    while time.monotonic() < limit:
        try:
            status, state = send(address, "/api/state", headers=headers, pin=pin)
            if status == 200 and predicate(state):
                return state
        except OSError:
            pass
        time.sleep(.25)
    raise AssertionError("No se recibió el estado esperado")


def action_payload(state, button, intent=None):
    return {"session": state["session"], "revision": state["revision"],
            "requestId": str(uuid.uuid4()), "buttonId": button, "intent": intent}


def action(headers, body, ok=True, address=USB, pin=None):
    result = get(address, "/api/action", method="POST", body=body, headers=headers, pin=pin)
    assert result["ok"] == ok, result
    return result


def exercise(headers, obs_server, address=USB, pin=None, launch=False):
    def wait(predicate):
        return wait_state(headers, predicate, address, pin)

    def press(state, button, intent=None, ok=True):
        return action(headers, action_payload(state, button, intent), ok, address, pin)

    state = wait(lambda item: item["obs"]["connected"] and item["system"]["cpu"] is not None)
    system = state["system"]
    assert all(isinstance(system[key], int) and 0 <= system[key] <= 100 for key in ("cpu", "ram", "disk")), system
    volume = system["volume"]
    if volume is not None:
        change = "up" if volume <= 90 else "down"
        restore = "down" if change == "up" else "up"
        payload = action_payload(state, change)
        try:
            action(headers, payload, address=address, pin=pin)
            changed = wait(lambda item: item["system"]["volume"] != volume)
            expected = volume + (5 if change == "up" else -5)
            assert changed["system"]["volume"] == expected, changed["system"]
            action(headers, payload, address=address, pin=pin)
            assert wait(lambda item: True)["system"]["volume"] == expected
        finally:
            current = wait_state(headers, lambda item: True)
            if current["system"]["volume"] != volume:
                action(headers, action_payload(current, restore))
        assert wait(lambda item: True)["system"]["volume"] == volume
        try:
            press(state, "mute")
            wait(lambda item: item["system"]["muted"] != system["muted"])
        finally:
            current = wait_state(headers, lambda item: True)
            if current["system"]["muted"] != system["muted"]:
                action(headers, action_payload(current, "mute"))
        wait(lambda item: item["system"]["muted"] == system["muted"])
        print("Volumen y silencio reales de Windows verificados y restaurados.")
    else:
        print("Audio omitido: no hay salida de Windows en esta sesión.")
    if launch:
        assert "apertura enviada" in press(state, "browser")["message"]
        print("Apertura de un ejecutable configurado en Windows confirmada.")
    press(state, "scene-b")
    wait(lambda item: item["obs"]["scene"] == "Alterna")
    payload = action_payload(state, "mic")
    before = obs_server.state["micChanges"]
    action(headers, payload, address=address, pin=pin)
    action(headers, payload, address=address, pin=pin)
    assert obs_server.state["micChanges"] == before + 1
    wait(lambda item: item["obs"]["micMuted"])
    press(state, "record", "start")
    wait(lambda item: item["obs"]["recording"])
    press(state, "record", ok=False)
    wait(lambda item: item["obs"]["recording"])
    press(state, "record", "stop")
    wait(lambda item: item["obs"]["recording"] is False)
    with obs_server.guard:
        obs_server.state.update(scene="Principal", muted=False)
    wait(lambda item: item["obs"]["scene"] == "Principal" and item["obs"]["micMuted"] is False)
    print(f"{'HTTPS local' if pin else 'HTTP loopback'}: métricas, OBS simulado, duplicados y cambios externos verificados.")
    return payload


def exercise_levels(headers, state):
    system = state["system"]
    assert isinstance(system["canSleep"], bool)
    if system["ramTotalGiB"] is not None:
        assert 0 <= system["ramUsedGiB"] <= system["ramTotalGiB"]
    if system["gpu"] is not None:
        assert 0 <= system["gpu"] <= 100
    action(headers, action_payload(state, "system-sleep"), ok=False)
    for button, key in (("system-volume", "volume"), ("system-mic", "micGain")):
        for invalid in (-1, 101, None):
            action(headers, dict(action_payload(state, button), value=invalid), ok=False)
        before = system[key]
        if before is None:
            print(f"{key}: dispositivo no disponible; se verificó la validación.")
            continue
        desired = before + 5 if before <= 95 else before - 5
        try:
            reply = action(headers, dict(action_payload(state, button), value=desired))
            assert abs(reply["system"][key] - desired) <= 2, reply
            wait_state(headers, lambda current: current["system"][key] == reply["system"][key])
        finally:
            action(headers, dict(action_payload(state, button), value=before))
        print(f"{key}: nivel absoluto aplicado y restaurado.")


def start(exe):
    TEST_DIR.mkdir(parents=True, exist_ok=True)
    with (TEST_DIR / "server.log").open("ab") as log:
        process = subprocess.Popen([str(exe), "--no-editor"],
                                   env={**os.environ, "PHONEBOX_DATA_DIR": str(TEST_DIR), "PHONEBOX_TEST_API": "1"}, stdout=log, stderr=log)
    try:
        for _ in range(60):
            if process.poll() is not None:
                break
            try:
                get(EDITOR, "/editor/config")
                return process
            except (OSError, AssertionError):
                time.sleep(.15)
        raise RuntimeError((TEST_DIR / "server.log").read_text(encoding="utf-8", errors="replace"))
    except BaseException:
        stop(process)
        raise


def stop(process):
    process.terminate()
    process.wait(10)


def main():
    exe = Path(sys.argv[1]).resolve()
    TEST_DIR.mkdir(parents=True)
    tone = TEST_DIR / "phonebox.wav"
    with wave.open(str(tone), "wb") as wav:
        wav.setparams((1, 2, 8000, 0, "NONE", "not compressed"))
        wav.writeframes(b"".join(struct.pack("<h", int(700 * math.sin(2 * math.pi * 440 * i / 8000)))
                                  for i in range(1600)))
    (TEST_DIR / "profiles.json").write_text(json.dumps({
        "desktop": [
            {"id": i, "name": i, "icon": icon, "action": kind, "target": target}
            for i, icon, kind, target in (
                ("down", "minus", "down", ""), ("up", "plus", "up", ""), ("mute", "speaker", "mute", ""),
                ("browser", "globe", "open", "browser"), ("files", "folder", "open", "explorer"), ("obs", "obs", "open", "obs")
            )
        ],
        "obs": [
            {"id": i, "name": i, "icon": icon, "action": kind, "target": ""}
            for i, icon, kind in (("scene-a", "layers", "scene"), ("scene-b", "layers", "scene"),
                                  ("mic", "mic", "mic"), ("record", "record", "record"))
        ],
        "obsPort": 4455, "obsPassword": ""
    }), encoding="utf-8")
    with socketserver.ThreadingTCPServer(("127.0.0.1", 0), ObsHandler) as fixture:
        fixture.daemon_threads = True
        fixture.guard = threading.Lock()
        fixture.enabled = True
        fixture.slow = False
        fixture.waiting = threading.Event()
        fixture.state = {"scene": "Principal", "muted": False, "recording": False, "micChanges": 0}
        threading.Thread(target=fixture.serve_forever, daemon=True).start()
        process = start(exe)
        try:
            for path in ("/panel/demo.html", "/panel/panel.js", "/panel/nozomi.png", "/panel/clock.js", "/panel/clock.css", "/panel/nozomi-clock.png"):
                assert get(EDITOR, path), path
            assert send(USB, "/editor/config")[0] == 404
            assert send(EDITOR, "/")[0] == 404, "El editor HTML ya no debe existir"
            assert send(EDITOR, "/editor/pair", "POST")[0] == 403
            assert send(USB, "/api/state")[0] == 401
            config = get(EDITOR, "/editor/config")["config"]
            assert len(config["discord"]) == 7, "El perfil Discord debe aparecer en configuraciones anteriores"
            assert len(config["spotify"]) == 6, "El perfil Spotify debe aparecer en configuraciones anteriores"
            assert [item["id"] for item in config["quickAccess"]] == [
                "discord-open", "discord-mute", "record", "spotify-open", "windows-camera", "system-sleep"]
            config["quickAccess"] = []
            assert send(EDITOR, "/editor/config", "PUT", config, HEADERS)[0] == 204
            assert get(EDITOR, "/editor/config")["config"]["quickAccess"] == []
            config["quickAccess"] = [
                {"id": i, "name": "", "icon": "", "target": "", "action": "reference"}
                for i in ("record", "discord-open", "spotify-toggle", "windows-camera", "files", "up", "mute")]
            config["quickAccess"].append(dict(id="custom-quick", name="Acceso propio", icon="star",
                                              action="open", target="explorer"))
            config["desktop"][0]["hidden"] = True
            config.update(obsPort=fixture.server_address[1], obsPassword=OBS_PASSWORD)
            assert send(EDITOR, "/editor/config", "PUT", config, HEADERS)[0] == 204
            catalog = get(EDITOR, "/editor/catalog")
            assert set(catalog["scenes"]) == {"Principal", "Alterna"} and catalog["audioInputs"] == ["Mic/Aux"]
            for item, name in zip(config["obs"], ("Principal", "Alterna", "Mic/Aux", "")):
                item["target"] = name
            config["desktop"].reverse()
            config["desktop"][0].update(name="OBS de prueba", icon="star")
            config["discord"][0]["target"] = "Alt+F9"
            config["discord"][-1].update(name="Prueba WAV", icon="star", target=str(tone))
            config["discord"][-2:] = config["discord"][-2:][::-1]
            config["spotify"][0].update(name="Pausa Spotify", icon="pause")
            program = str(Path(os.environ["SystemRoot"]) / "System32" / "whoami.exe")
            config["spotify"] += [
                {"id": "custom-prueba-programa", "name": "Programa propio", "icon": "star", "action": "open",
                 "target": program, "mode": "", "app": ""},
                {"id": "custom-prueba-atajo", "name": "Atajo propio", "icon": "bolt", "action": "hotkey",
                 "target": "Ctrl+Shift+F12", "mode": "active", "app": "aplicacion-que-no-existe"},
            ]
            # Abre un ejecutable efímero del sistema y verifica el acuse de Windows.
            next(item for item in config["desktop"] if item["id"] == "browser")["target"] = (
                str(Path(os.environ["SystemRoot"]) / "System32" / "whoami.exe")
            )
            assert send(EDITOR, "/editor/config", "PUT", config, HEADERS)[0] == 204
            code = get(EDITOR, "/editor/pair", method="POST", headers=HEADERS)
            assert send(USB, "/api/pair", "POST", {"code": ("000000" if code["usb"] != "000000" else "999999")})[0] == 403
            token = get(USB, "/api/pair", method="POST", body={"code": code["usb"]})["token"]
            headers = {"Authorization": "Bearer " + token}
            assert send(USB, "/api/pair", "POST", {"code": code["usb"]})[0] == 403
            state = wait_state(headers, lambda item: item["obs"]["connected"])
            assert state["whatsAppSlot"] == 5
            quick_ids = [item["id"] for item in config["quickAccess"]]
            assert [item["id"] for item in state["quickAccess"]] == quick_ids
            assert state["quickAccess"][2]["name"] == "Pausa Spotify"
            assert state["desktop"][-1]["hidden"]
            assert isinstance(state["system"].get("micMuted"), (bool, type(None)))
            for visible, slot in [(False, -1), (True, 1)]:
                config.update(whatsAppPosition=1, whatsAppVisible=visible)
                assert send(EDITOR, "/editor/config", "PUT", config, HEADERS)[0] == 204
                state = wait_state(headers, lambda item: item["whatsAppSlot"] == slot)
                assert all(b["id"] != "android-whatsapp" for b in state["desktop"])
            print("WhatsApp: posición y visibilidad sin comando remoto.")
            assert state["spotify"]["status"] in ("closed", "no-track", "unavailable", "playing", "paused")
            assert state["discord"]["status"] in ("closed", "unknown")
            if state["discord"]["status"] == "closed":
                action(headers, action_payload(state, "discord-mute"), ok=False)
                action(headers, action_payload(state, "discord-deafen"), ok=False)
            assert "requiere" in action(headers, action_payload(state, "discord-leave"), ok=False)["message"].lower()
            assert state["discordButtons"][-2]["detail"] == "Solo en la PC"
            assert str(tone) not in json.dumps(state) and "Alt+F9" not in json.dumps(state)
            assert "salida de la PC" in action(headers, action_payload(state, "discord-sound-2"))["message"]
            custom = {item["id"]: item for item in state["spotifyButtons"]}
            assert custom["custom-prueba-atajo"]["configured"] is False
            assert "al frente" in custom["custom-prueba-atajo"]["reason"]
            assert "Ctrl+Shift+F12" not in json.dumps(state) and "whoami" not in json.dumps(state)
            action(headers, action_payload(state, "custom-prueba-atajo"), ok=False)
            action(headers, action_payload(state, "custom-prueba-programa"))
            camera = next(item for item in state["discordButtons"] if item["id"] == "discord-camera")
            assert camera["configured"] is False and "segundo plano" in camera["reason"]
            print("Botones propios: programa abierto y atajo de ventana activa bloqueado sin cambiar el foco.")
            print(f"Discord: migración, estado {state['discord']['status']}, acción restringida y WAV local verificados.")
            # Una consulta OBS lenta no debe retener una acción local ni su confirmación.
            volume = state["system"]["volume"]
            if volume is not None:
                increase = volume <= 90
                fixture.slow = True
                try:
                    assert fixture.waiting.wait(4), "OBS simulado no inició la consulta lenta"
                    before = time.monotonic()
                    reply = action(headers, action_payload(state, "up" if increase else "down"))
                    assert time.monotonic() - before < .85, "La consulta de OBS bloqueó el volumen"
                    assert reply["system"]["volume"] == volume + (5 if increase else -5)
                finally:
                    fixture.slow = False
                    actual = wait_state(headers, lambda item: True)
                    if actual["system"]["volume"] != volume:
                        action(headers, action_payload(state, "down" if increase else "up"))
                print("Volumen inmediato con OBS ocupado y estado devuelto en el acuse.")
            old = exercise(headers, fixture, launch=True)
            exercise_levels(headers, wait_state(headers, lambda item: True))


            fixture.enabled = False
            offline = wait_state(headers, lambda item: not item["obs"]["connected"])
            assert offline["system"]["ram"] is not None and len(offline["desktop"]) == 6
            action(headers, action_payload(offline, "scene-a"), ok=False)
            fixture.enabled = True
            wait_state(headers, lambda item: item["obs"]["connected"])
            print("Caída y recuperación de OBS verificadas con Escritorio disponible.")
            stop(process)
            process = start(exe)
            state = wait_state(headers, lambda item: item["obs"]["connected"])
            assert state["desktop"][0]["name"] == "OBS de prueba" and state["desktop"][0]["icon"] == "star"
            assert state["obsButtons"][2]["detail"] == "Mic/Aux"
            saved_discord = get(EDITOR, "/editor/config")["config"]["discord"]
            assert saved_discord[0]["target"] == "Alt+F9"
            assert saved_discord[-2] == config["discord"][-2]
            assert [item["id"] for item in state["quickAccess"]] == quick_ids
            assert state["desktop"][-1]["hidden"]
            assert state["spotifyButtons"][0]["name"] == "Pausa Spotify"
            assert [item["id"] for item in state["spotifyButtons"][-2:]] == ["custom-prueba-programa", "custom-prueba-atajo"]
            action(headers, old, ok=False)
            assert send(EDITOR, "/editor/revoke", "POST", headers=HEADERS)[0] == 204
            assert send(USB, "/api/state", headers=headers)[0] == 401
            print("Perfiles, destinos, autenticación, revocación y reinicio verificados.")
        finally:
            if process.poll() is None:
                stop(process)
            fixture.shutdown()


if __name__ == "__main__":
    main()