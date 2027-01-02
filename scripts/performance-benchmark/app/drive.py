"""Conduce Enki con entrada real (xdotool) y resume lo que deja InteractionTrace en el log.

Cada lanzamiento usa una copia nueva de la configuración sintética, así que todos parten de lo mismo.
Escenarios: arranque, secciones, preparadas, memoria, editor, reposo, pestañas, rueda, monton, captura.
"""
import json
import math
import os
import re
import shutil
import statistics
import subprocess
import sys
import tempfile
import time
import unicodedata

ENKI, VAULT_DIR, SCENARIO, REPEATS = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4])
SECTIONS = {
    "Inicio": "ctrl+1", "Notas": "ctrl+2", "Kanban": "ctrl+3", "Calendario": "ctrl+4", "Archivos": "ctrl+5",
    "Sesiones": "ctrl+6", "Papelera": "ctrl+7", "Habilidades": "ctrl+8", "Estadísticas": "ctrl+shift+t",
    "Ajustes": "ctrl+comma",
}
TRACE = re.compile(r"\[interaccion\] t=(\d+) (.*)")


def xdo(*args):
    return subprocess.run(["xdotool", *args], check=True, capture_output=True, text=True).stdout.strip()


def quantiles(values):
    ordered = sorted(values)
    return statistics.median(ordered), ordered[math.ceil(len(ordered) * 0.95) - 1]


def row(name, values, unit="ms"):
    if not values:
        print(f"{name:<46} sin datos")
        return
    median, p95 = quantiles(values)
    print(f"{name:<46}{median:9.0f}{p95:9.0f}{max(values):9.0f} {unit}  n={len(values)}")


class App:
    def __init__(self, trace=True, **settings):
        self.home = tempfile.mkdtemp(prefix="enki-banco-")
        shutil.copytree(os.path.join(VAULT_DIR, "config"), os.path.join(self.home, "config"))
        shutil.rmtree(os.path.join(self.home, "config/Enki/logs"), ignore_errors=True)
        if settings:
            # Las preferencias viven en el vault: se restauran al cerrar.
            self.vault_settings = os.path.join(VAULT_DIR, "vault/.enki/settings.json")
            self.saved = open(self.vault_settings, encoding="utf-8").read()
            data = json.loads(self.saved)
            data.update(settings)
            with open(self.vault_settings, "w", encoding="utf-8") as file:
                json.dump(data, file)
        else:
            self.saved = None
        env = dict(os.environ, ENKI_TRACE_UI="1" if trace else "0", HOME=self.home, XDG_CONFIG_HOME=f"{self.home}/config",
                   XDG_DATA_HOME=f"{self.home}/data", XDG_CACHE_HOME=f"{self.home}/cache",
                   AVALONIA_IM_MODULE="none")  # En la sesión virtual no hay método de entrada que entregue el texto.
        for name in ("XMODIFIERS", "GTK_IM_MODULE", "QT_IM_MODULE"):
            env.pop(name, None)
        env.pop("WAYLAND_DISPLAY", None)
        self.process = subprocess.Popen([ENKI], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        self.window = None

    def lines(self):
        folder = os.path.join(self.home, "config/Enki/logs")
        if not os.path.isdir(folder):
            return []
        return [line.rstrip("\n") for name in sorted(os.listdir(folder))
                for line in open(os.path.join(folder, name), encoding="utf-8")]

    def startup(self):
        return {m[1]: int(m[2]) for line in self.lines()
                if (m := re.search(r"\[arranque\] ([^:]+): (\d+) ms \(\+", line))}

    def wait_log(self, text, timeout):
        limit = time.monotonic() + timeout
        while time.monotonic() < limit:
            if any(text in line for line in self.lines()):
                return True
            if self.process.poll() is not None:
                raise RuntimeError("Enki se cerró:\n" + "\n".join(self.lines()[-15:]))
            time.sleep(0.05)
        return False

    def ready(self, timeout=120):
        if not self.wait_log("] cortina retirada", timeout):
            raise RuntimeError("La cortina no se retiró:\n" + "\n".join(self.lines()[-15:]))
        self.window = xdo("search", "--onlyvisible", "--pid", str(self.process.pid)).split("\n")[-1]
        xdo("windowfocus", self.window)
        time.sleep(0.2)

    def events(self, since=0):
        return [(int(m[1]), m[2]) for line in self.lines() if (m := TRACE.search(line)) and int(m[1]) >= since]

    def act(self, *args, settle=1500.0):
        """Envía una entrada y devuelve (fotograma, reposo, bloqueo máximo) en ms, contados desde el envío."""
        start = time.monotonic_ns() // 1_000_000
        xdo(*args)
        limit = time.monotonic() + settle
        while time.monotonic() < limit:
            events = self.events(start)
            rest = [t for t, text in events if text.startswith("reposo")]
            if rest:
                time.sleep(0.06)
                events = self.events(start)
                frame = next(t for t, text in events if text.startswith("respuesta"))
                blocks = [int(m[1]) for _, text in events if (m := re.match(r"bloqueo (\d+) ms", text))]
                return frame - start, max(t for t, text in events if text.startswith("reposo")) - start, max(blocks, default=0)
            time.sleep(0.02)
        raise RuntimeError("Sin respuesta:\n" + "\n".join(self.lines()[-15:]))

    def settle(self, since, expected=1, timeout=1500):
        """Espera a que las expected entradas enviadas desde since tengan respuesta y reposo. Hay que contar las
        enviadas: con la interfaz bloqueada, la traza aún no sabe de ellas."""
        limit = time.monotonic() + timeout
        while time.monotonic() < limit:
            texts = [text for _, text in self.events(since)]
            answered = sum(t.startswith("respuesta") for t in texts)
            if expected <= answered <= sum(t.startswith("reposo") for t in texts):
                return
            time.sleep(0.05)
        raise RuntimeError("La interfaz no llegó a reposo")

    def memory(self):
        values = dict(re.findall(r"^(Pss|Private_Dirty):\s+(\d+)", open(f"/proc/{self.process.pid}/smaps_rollup").read(), re.M))
        return int(values["Pss"]) / 1024, int(values["Private_Dirty"]) / 1024

    def screenshot(self, path):
        subprocess.run(["import", "-window", self.window, path], check=True)

    def close(self):
        self.process.terminate()
        try:
            self.process.wait(20)
        except subprocess.TimeoutExpired:
            self.process.kill()
            self.process.wait()
        if self.saved is not None:
            with open(self.vault_settings, "w", encoding="utf-8") as file:
                file.write(self.saved)
        shutil.rmtree(self.home, ignore_errors=True)


def header(title):
    print(f"\n## {title}\n{'':<46}{'p50':>9}{'p95':>9}{'máx.':>9}")


def blocks(app, since=0):
    found = {}
    for _, text in app.events(since):
        if m := re.match(r"bloqueo (\d+) ms causa=(\S+(?: nombre)?)", text):
            found.setdefault(m[2], []).append(int(m[1]))
    return found


def print_blocks(found, top=12):
    print("Bloqueos de más de 50 ms, por causa:")
    for cause, values in sorted(found.items(), key=lambda item: -sum(item[1]))[:top]:
        print(f"  {cause:<44}{len(values):4} veces, máx. {max(values):6} ms, total {sum(values):7} ms")


def startup():
    marks, memory = {}, []
    for _ in range(REPEATS):
        app = App()
        try:
            app.ready()
            for name, value in app.startup().items():
                marks.setdefault(name, []).append(value)
            memory.append(app.memory()[0])
        finally:
            app.close()
    header("Arranque (ms desde el inicio del proceso)")
    for name, values in marks.items():
        row(name, values)
    row("Pss al retirar la cortina", memory, "MB")


def sections(prepared=False):
    """Visita todas las secciones dos veces; prepared espera antes a que termine la precarga."""
    order = list(SECTIONS.items())[1:] + list(SECTIONS.items())[:1]
    first, again, stalls = {}, {}, {}
    for _ in range(REPEATS):
        app = App()
        try:
            app.ready()
            if prepared and not app.wait_log("precarga terminada", 300):
                print("La precarga no terminó")
            for name, key in order:
                first.setdefault(name, []).append(app.act("key", key))
            if not app.wait_log("precarga terminada", 300):
                print("La precarga no terminó: la segunda visita la incluye")
            for name, key in order:
                again.setdefault(name, []).append(app.act("key", key))
            for cause, values in blocks(app).items():
                stalls.setdefault(cause, []).extend(values)
        finally:
            app.close()
    title = "Primera visita, con la precarga terminada" if prepared else "Primera visita, nada más arrancar"
    for title, data in ((title, first), ("Segunda visita", again)):
        for part, index in (("hasta el primer fotograma", 0), ("mayor bloqueo", 2)):
            header(f"{title}: {part}")
            for name, values in data.items():
                row(name, [v[index] for v in values])
    print_blocks(stalls)


def memory():
    app = App()
    try:
        app.ready()
        done = app.wait_log("precarga terminada", 300)
        time.sleep(5)
        print(f"Precarga {'terminada' if done else 'SIN TERMINAR'}; Pss {app.memory()[0]:.0f} MB, Private_Dirty {app.memory()[1]:.0f} MB")
        ticks = lambda: sum(map(int, open(f"/proc/{app.process.pid}/stat").read().rsplit(")", 1)[1].split()[11:13]))
        before = ticks()
        time.sleep(10)
        print(f"CPU en reposo en Inicio: {(ticks() - before) / os.sysconf('SC_CLK_TCK') * 10:.1f} % de un núcleo")
        for cycle in range(1, REPEATS + 1):
            for key in SECTIONS.values():
                app.act("key", key)
            if cycle in (1, 5, 10, 20, 30):
                time.sleep(2)
                print("Ciclo {:>2}: Pss {:.0f} MB, Private_Dirty {:.0f} MB".format(cycle, *app.memory()))
        print_blocks(blocks(app))
    finally:
        app.close()


def find_notes(minimum, maximum, count=REPEATS):
    """Ruta y número de las notas de la carpeta plana con ese tamaño: una distinta por repetición."""
    folder = os.path.join(VAULT_DIR, "vault/Bandeja plana")
    found = []
    for name in sorted(os.listdir(folder)):
        number = re.search(r"(\d{5})\.md$", name)
        if number and minimum <= os.path.getsize(os.path.join(folder, name)) <= maximum:
            found.append((os.path.join(folder, name), number[1]))
    return found[:count]


def key_latencies(app, sent, since):
    """Empareja cada pulsación enviada con su respuesta, en orden: incluye lo que esperó en la cola."""
    frames = [t for t, text in app.events(since) if text.startswith("respuesta tecla")]
    return [frame - start for start, frame in zip(sent, frames)] if len(frames) >= len(sent) else []


def open_by_number(app, number):
    """Abre una nota con el selector rápido. Devuelve (abrir el selector, peor tecla, bloqueo al buscar, abrir la nota)."""
    opened = app.act("key", "ctrl+p")
    # El diseño predeterminado no lleva el foco al cuadro al abrirlo: hace falta un clic para poder escribir.
    app.act("mousemove", "--window", app.window, "760", "78", "click", "1")
    start, sent = time.monotonic_ns() // 1_000_000, []
    for digit in number:
        sent.append(time.monotonic_ns() // 1_000_000)
        xdo("key", digit)
        time.sleep(0.12)
    app.settle(start, len(sent))
    keys = key_latencies(app, sent, start)
    stall = max((v for values in blocks(app, start).values() for v in values), default=0)
    return opened, max(keys, default=0), stall, app.act("key", "Return")


def editor():
    """Selector rápido, abrir notas de 10 KB y de 128 KB, escribir, autoguardar y desplazarse."""
    data, causes = {}, {"autoguardar": {}, "desplazar": {}, "abrir y buscar": {}}
    add = lambda name, value: data.setdefault(name, []).append(value)

    def stall(name, since, group):
        found = blocks(app, since)
        for cause, values in found.items():
            causes[group].setdefault(cause, []).extend(values)
        add(name, max((value for values in found.values() for value in values), default=0))

    notes = [("10 KB", note) for note in find_notes(9_000, 12_000)] + [("128 KB", note) for note in find_notes(125_000, 140_000)]
    notes = notes[:int(os.environ.get("ENKI_BANCO_NOTAS", len(notes)))]
    backups = {path: open(path, "rb").read() for _, (path, _) in notes}
    app = App()
    try:
        app.ready()
        if not app.wait_log("precarga terminada", 300):
            print("La precarga no terminó: se mezcla con lo que sigue")
        app.act("key", "ctrl+2")
        for label, (path, number) in notes:
            start = time.monotonic_ns() // 1_000_000
            opened, worst, longest, note = open_by_number(app, number)
            add("Selector rápido: abrir, fotograma", opened[0])
            add("Selector rápido: peor tecla", worst)
            add("Selector rápido: mayor bloqueo al teclear", longest)
            add(f"Abrir nota de {label}: fotograma", note[0])
            add(f"Abrir nota de {label}: reposo", note[1])
            app.act("mousemove", "--window", app.window, "600", "520", "click", "1")
            stall(f"Abrir nota de {label}: mayor bloqueo", start, "abrir y buscar")
            start, sent = time.monotonic_ns() // 1_000_000, []
            for letter in "prueba de escritura":
                sent.append(time.monotonic_ns() // 1_000_000)
                xdo("key", "space" if letter == " " else letter)
                time.sleep(0.08)
            # Dos clics separados: guardar dispara otros temporizadores, y solo una entrada nueva prueba que acabaron.
            for _ in range(2):
                time.sleep(2)
                app.act("click", "1")
            for value in key_latencies(app, sent, start):
                add(f"Escribir en {label}: por tecla", value)
            add(f"Escribir en {label}: guardada (1 = sí)", int(open(path, "rb").read() != backups[path]))
            stall(f"Escribir y autoguardar {label}: mayor bloqueo", start, "autoguardar")
            start = time.monotonic_ns() // 1_000_000
            xdo("click", "--repeat", "30", "--delay", "16", "5")
            app.act("click", "1")
            stall(f"Desplazar {label}: mayor bloqueo", start, "desplazar")
            app.act("key", "ctrl+w")
        app.screenshot(f"{VAULT_DIR}/captura-editor.png")
    finally:
        app.close()
        for path, content in backups.items():
            with open(path, "wb") as file:
                file.write(content)
    header("Editor, con la precarga terminada")
    for name, values in data.items():
        row(name, values, "")
    for name, found in causes.items():
        print(f"\n{name}:")
        print_blocks(found, 6)


def tabs():
    """Arranque con diez pestañas de notas de 10 KB por restaurar."""
    paths = [path for path, _ in sorted(find_notes(5_000, 15_000, 10))]
    marks, stalls = {}, {}
    for _ in range(REPEATS):
        app = App(OpenNotePaths=paths, ActiveNotePath=paths[0])
        try:
            app.ready()
            for name in ("ventana visible", "cortina retirada"):
                marks.setdefault(name, []).append(app.startup()[name])
            marks.setdefault("abrir Notas después, fotograma", []).append(app.act("key", "ctrl+2")[0])
            for cause, values in blocks(app).items():
                stalls.setdefault(cause, []).extend(values)
        finally:
            app.close()
    header(f"Arranque con {len(paths)} pestañas restauradas")
    for name, values in marks.items():
        row(name, values)
    print_blocks(stalls, 6)


def flat_folder_row():
    """Altura de la carpeta plana en el árbol de Notas: filas de 34 px, en orden alfabético sin tildes."""
    plain = lambda name: unicodedata.normalize("NFD", name).encode("ascii", "ignore").lower()
    folders = sorted((e.name for e in os.scandir(os.path.join(VAULT_DIR, "vault")) if e.is_dir() and e.name[0] != "."), key=plain)
    return str(472 + 34 * folders.index("Bandeja plana"))


def scroll():
    """Rueda sobre la cuadrícula de notas de la carpeta plana y sobre Archivos, 60 pasos a 60 Hz."""
    data, causes = {}, {}
    app = App()
    try:
        app.ready()
        app.wait_log("precarga terminada", 300)
        for name, key, folder in (("Notas, carpeta plana", "ctrl+2", ("368", flat_folder_row())), ("Archivos", "ctrl+5", None)):
            app.act("key", key)
            if folder:
                print(f"Entrar en la carpeta plana: {app.act('mousemove', '--window', app.window, *folder, 'click', '1')} ms (fotograma, reposo, bloqueo)")
            print("Pss {:.0f} MB, Private_Dirty {:.0f} MB".format(*app.memory()))
            app.screenshot(f"{VAULT_DIR}/captura-rueda-{key[-1]}.png")
            xdo("mousemove", "--window", app.window, "800", "600")
            for _ in range(REPEATS):
                start = time.monotonic_ns() // 1_000_000
                xdo("click", "--repeat", "60", "--delay", "16", "5")
                app.act("click", "4")
                found = blocks(app, start)
                for cause, values in found.items():
                    causes.setdefault(cause, []).extend(values)
                data.setdefault(f"{name}: mayor bloqueo", []).append(max((v for vs in found.values() for v in vs), default=0))
                data.setdefault(f"{name}: peor fotograma", []).append(
                    max(float(m[1]) for _, text in app.events(start) if (m := re.search(r"rueda fotograma=([\d.]+)", text))))
    finally:
        app.close()
    header("Desplazamiento")
    for name, values in data.items():
        row(name, values)
    print_blocks(causes, 6)


def idle():
    """CPU en reposo con la traza apagada: su vigilante despierta al hilo de interfaz cien veces por segundo."""
    data = {}
    for _ in range(REPEATS):
        app = App(trace=False)
        try:
            app.ready()
            app.wait_log("precarga terminada", 300)
            time.sleep(10)
            ticks = lambda: sum(map(int, open(f"/proc/{app.process.pid}/stat").read().rsplit(")", 1)[1].split()[11:13]))
            before, start = ticks(), time.monotonic()
            time.sleep(30)
            data.setdefault("CPU en reposo en Inicio, % de un núcleo × 100", []).append(
                (ticks() - before) / os.sysconf("SC_CLK_TCK") / (time.monotonic() - start) * 10_000)
            pss, dirty = app.memory()
            data.setdefault("Pss en reposo, MB", []).append(pss)
            data.setdefault("Private_Dirty en reposo, MB", []).append(dirty)
        finally:
            app.close()
    header("Reposo, sin traza")
    for name, values in data.items():
        row(name, values, "")


def heap():
    """Cuánto añade cada vista. ENKI_BANCO_TOOLS es la carpeta con dotnet-counters y dotnet-gcdump."""
    tools = os.environ["ENKI_BANCO_TOOLS"]
    app = App()

    def stage(name):
        time.sleep(1)
        pid = str(app.process.pid)
        out = os.path.join(app.home, "contadores.json")
        subprocess.run([f"{tools}/dotnet-counters", "collect", "-p", pid, "--format", "json", "-o", out, "--duration", "00:00:03",
                        "--counters", "System.Runtime"], check=True, capture_output=True, timeout=60)
        counters = {}
        for event in json.load(open(out))["Events"]:
            counters[event["name"] + event.get("tags", "")] = event["value"]
        dump = os.path.join(app.home, "monton.gcdump")
        subprocess.run([f"{tools}/dotnet-gcdump", "collect", "-p", pid, "-o", dump, "-t", "120"], check=True, capture_output=True, timeout=150)
        report = subprocess.run([f"{tools}/dotnet-gcdump", "report", dump], capture_output=True, text=True, timeout=60).stdout.split("\n")
        os.remove(dump)
        live = int(re.sub(r"\D", "", report[0])) / 1e6
        pss, dirty = app.memory()
        print(f"{name:<28} vivo {live:6.0f} MB   Pss {pss:6.0f}   Private_Dirty {dirty:6.0f}")
        return counters, report

    try:
        app.ready()
        app.wait_log("precarga terminada", 300)
        counters, _ = stage("Tras la precarga")
        print("Contadores:", json.dumps(counters, ensure_ascii=False)[:2500])
        for name, key in list(SECTIONS.items())[1:]:
            app.act("key", key)
            counters, report = stage(name)
        print("Contadores:", json.dumps(counters, ensure_ascii=False)[:2500])
        print("\n".join(report[:30]))
    finally:
        app.close()


def capture():
    app = App()
    try:
        app.ready()
        for name, key in SECTIONS.items():
            print(name, app.act("key", key))
            time.sleep(0.5)
            app.screenshot(f"{VAULT_DIR}/captura-{name}.png")
        print("\n".join(app.lines()))
    finally:
        app.close()


if __name__ == "__main__":
    {"arranque": startup, "secciones": sections, "preparadas": lambda: sections(True), "memoria": memory, "editor": editor, "reposo": idle, "pestañas": tabs, "rueda": scroll, "monton": heap, "captura": capture}[SCENARIO]()
