#!/usr/bin/env bash
# ==============================================================================
#  Enki · ejecutar en modo de prueba
#
#  Compila en Debug y arranca Enki desde el código fuente con datos aislados en
#  enki/src/enki/.devdata/, sin tocar la configuración de la instalación real
#  (~/.config/Enki).
#
#  Uso: scripts/run-test.sh [opciones] [-- argumentos para Enki]
#    --reset       Borra .devdata/ y arranca como la primera vez
#    -h, --help    Muestra esta ayuda
# ==============================================================================

set -Eeuo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT_DIR="$REPO_ROOT/enki/src/enki"
DEVDATA="$PROJECT_DIR/.devdata"

die() { printf 'Error: %s\n' "$*" >&2; exit 1; }

reset=0
while (($#)); do
    case "$1" in
        --reset) reset=1 ;;
        -h | --help) sed -n '/^#  Enki/,/^# ===/{/^# ===/d;s/^# \{0,2\}//;p}' "${BASH_SOURCE[0]}"; exit 0 ;;
        --) shift; break ;;
        *) die "opción desconocida: $1 (usa --help)" ;;
    esac
    shift
done

command -v dotnet >/dev/null 2>&1 || die "no se encuentra «dotnet»; instala el SDK de .NET 8 o posterior"

# Enki solo admite una instancia por usuario: con otra abierta, esta se limitaría a mostrarla.
if pgrep -u "$(id -u)" -x enki >/dev/null 2>&1; then
    die "Enki ya está abierto. Ciérralo (también desde la bandeja) y vuelve a ejecutar el script"
fi

if ((reset)); then
    rm -rf -- "$DEVDATA"
    echo "Datos de prueba borrados."
fi
mkdir -p "$DEVDATA"

echo "Modo de prueba · datos en $DEVDATA"
echo "Usa una carpeta de prueba como vault, no tus notas reales."
exec dotnet run --project "$PROJECT_DIR/enki.csproj" --configuration Debug -- "$@"
