#!/usr/bin/env bash
# Uruchamia wszystkie testy headless (gdUnit4) i zwraca kod wyjścia.
#
# Użycie:
#   tools/run_tests.sh                      # wszystkie testy z res://tests
#   tools/run_tests.sh res://tests/unit     # wybrany katalog lub plik
#
# Silnik: zmienna GODOT_BIN albo automatycznie pobierany Godot w wersji
# z pliku .godot-version (Linux x86_64) do katalogu .godot-bin/.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

VERSION="$(tr -d '[:space:]' < .godot-version)"
TARGET="${1:-res://tests}"

if [ -z "${GODOT_BIN:-}" ]; then
	BIN_DIR="$ROOT/.godot-bin"
	GODOT_BIN="$BIN_DIR/Godot_v${VERSION}-stable_linux.x86_64"
	if [ ! -x "$GODOT_BIN" ]; then
		echo "Pobieram Godot ${VERSION}-stable..."
		mkdir -p "$BIN_DIR"
		URL="https://github.com/godotengine/godot/releases/download/${VERSION}-stable/Godot_v${VERSION}-stable_linux.x86_64.zip"
		curl -fsSL -o "$BIN_DIR/godot.zip" "$URL"
		unzip -oq "$BIN_DIR/godot.zip" -d "$BIN_DIR"
		rm -f "$BIN_DIR/godot.zip"
		chmod +x "$GODOT_BIN"
	fi
fi

echo "Godot: $("$GODOT_BIN" --version)"

# Import zasobów i rejestracja class_name (wymagane przy czystym checkoutcie).
"$GODOT_BIN" --headless --path . --import > /dev/null 2>&1 || true

mkdir -p reports
chmod +x addons/gdUnit4/runtest.sh
./addons/gdUnit4/runtest.sh --godot_binary "$GODOT_BIN" --headless \
	-a "$TARGET" --ignoreHeadlessMode -rd reports -rc 5
