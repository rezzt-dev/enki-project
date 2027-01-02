#!/usr/bin/env bash
# Ejecuta drive.py en una sesión gráfica virtual: ni ventanas en el escritorio ni contacto con la sesión del
# usuario. Necesita kwin_wayland, Xwayland, xdotool y dbus-run-session.
#   run-virtual.sh <enki publicado> <carpeta del generador> <escenario> [repeticiones]
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
runtime="$(mktemp -d)"
chmod 700 "$runtime"
trap 'cp "$runtime/salida" "${ENKI_BANCO_SALIDA:-/dev/null}" 2>/dev/null; rm -rf "$runtime"' EXIT
# Sin esto KWin pide permiso para la entrada de xdotool, y aquí nadie puede contestar. Solo vale para esta sesión.
mkdir -p "$runtime/config"
printf '[Xwayland]\nXwaylandEisNoPrompt=true\n' > "$runtime/config/kwinrc"
# kwin solo acepta un ejecutable sin argumentos: van fijados en el propio guion.
printf '#!/usr/bin/env bash\nexec python3 -u %q %q %q %q %q >%q 2>&1\n' "$here/drive.py" "$(realpath "$1")" "$(realpath "$2")" "$3" "${4:-10}" "$runtime/salida" > "$runtime/sesion"
chmod +x "$runtime/sesion"
env -u DISPLAY -u WAYLAND_DISPLAY -u XAUTHORITY XDG_RUNTIME_DIR="$runtime" XDG_CONFIG_HOME="$runtime/config" XDG_CACHE_HOME="$runtime/cache" \
    dbus-run-session -- kwin_wayland --virtual --width 1400 --height 900 --xwayland --no-lockscreen \
    --socket enki-banco --exit-with-session "$runtime/sesion" >"$runtime/kwin" 2>&1 || true
cat "$runtime/salida" 2>/dev/null || { echo "La sesión virtual no arrancó:" >&2; tail -n 20 "$runtime/kwin" >&2; exit 1; }
