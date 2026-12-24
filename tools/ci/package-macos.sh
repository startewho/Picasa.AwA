#!/usr/bin/env bash
set -euo pipefail

version="${1:?version}"
rid="${2:?rid}"
publish_dir="${3:?publish_dir}"
out_dir="${4:?out_dir}"

exe="$publish_dir/Picasa.AwA"
if [ ! -x "$exe" ]; then
  echo "Missing executable: $exe" >&2
  exit 1
fi
display_version="${version%%-*}"
if [ -z "$display_version" ]; then display_version="1.0"; fi

stage="$out_dir/Picasa.AwA-${version}-${rid}-nativeaot"
app="$stage/Picasa.AwA.app"
rm -rf "$stage"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$exe" "$app/Contents/MacOS/Picasa.AwA"
chmod +x "$app/Contents/MacOS/Picasa.AwA"

icon_src="assets/app-icon-1024.png"
if [ -f "$icon_src" ]; then
  iconset_root="$(mktemp -d)"
  trap 'rm -rf "$iconset_root"' EXIT
  iconset="$iconset_root/AppIcon.iconset"
  mkdir -p "$iconset"
  sips -z 16 16 "$icon_src" --out "$iconset/icon_16x16.png" >/dev/null
  sips -z 32 32 "$icon_src" --out "$iconset/icon_16x16@2x.png" >/dev/null
  sips -z 32 32 "$icon_src" --out "$iconset/icon_32x32.png" >/dev/null
  sips -z 64 64 "$icon_src" --out "$iconset/icon_32x32@2x.png" >/dev/null
  sips -z 128 128 "$icon_src" --out "$iconset/icon_128x128.png" >/dev/null
  sips -z 256 256 "$icon_src" --out "$iconset/icon_128x128@2x.png" >/dev/null
  sips -z 256 256 "$icon_src" --out "$iconset/icon_256x256.png" >/dev/null
  sips -z 512 512 "$icon_src" --out "$iconset/icon_256x256@2x.png" >/dev/null
  sips -z 512 512 "$icon_src" --out "$iconset/icon_512x512.png" >/dev/null
  cp "$icon_src" "$iconset/icon_512x512@2x.png"
  iconutil -c icns "$iconset" -o "$app/Contents/Resources/AppIcon.icns"
fi

cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>zh_CN</string>
  <key>CFBundleDisplayName</key>
  <string>Picasa.AwA</string>
  <key>CFBundleExecutable</key>
  <string>Picasa.AwA</string>
  <key>CFBundleIconFile</key>
  <string>AppIcon</string>
  <key>CFBundleIdentifier</key>
  <string>com.picasaawa.viewer</string>
  <key>CFBundleInfoDictionaryVersion</key>
  <string>6.0</string>
  <key>CFBundleName</key>
  <string>Picasa.AwA</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>${display_version}</string>
  <key>CFBundleVersion</key>
  <string>1</string>
  <key>LSApplicationCategoryType</key>
  <string>public.app-category.photography</string>
  <key>LSMinimumSystemVersion</key>
  <string>12.0</string>
  <key>NSHighResolutionCapable</key>
  <true/>
  <key>NSPrincipalClass</key>
  <string>NSApplication</string>
</dict>
</plist>
EOF

# Ad-hoc sign the bundle so Apple Silicon can launch the unsigned download locally.
codesign --force --deep --sign - --timestamp=none "$app"

cp README.md LICENSE "$stage/"
archive="$out_dir/Picasa.AwA-${version}-${rid}-nativeaot.zip"
rm -f "$archive"
ditto -c -k --sequesterRsrc --keepParent "$stage" "$archive"
ls -lh "$archive"
