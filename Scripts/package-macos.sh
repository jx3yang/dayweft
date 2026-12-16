#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
[[ "$(uname -s)" == Darwin ]] || { echo 'Requires macOS.' >&2; exit 1; }
swift build -c release --product Dayweft
bin=$(swift build -c release --show-bin-path)
stage=$(mktemp -d .build/preview.XXXXXXXX)
app="$stage/Dayweft.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$bin/Dayweft" "$app/Contents/MacOS/"
cp -R Evals/Fixtures "$app/Contents/Resources/"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
  <key>CFBundleIdentifier</key><string>com.jx3yang.dayweft</string>
  <key>CFBundleExecutable</key><string>Dayweft</string>
  <key>CFBundleName</key><string>Dayweft</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>0.1.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>LSUIElement</key><true/>
</dict></plist>
PLIST
plutil -lint "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
ditto -c -k --keepParent "$app" .build/Dayweft.zip
echo "Local preview: $app"
