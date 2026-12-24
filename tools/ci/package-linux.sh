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

stage="$out_dir/Picasa.AwA-${version}-${rid}-nativeaot"
rm -rf "$stage"
mkdir -p "$stage"
cp "$exe" "$stage/Picasa.AwA"
chmod +x "$stage/Picasa.AwA"
cp README.md LICENSE "$stage/"
if [ -f assets/app-icon-512.png ]; then
  cp assets/app-icon-512.png "$stage/picasa-awa.png"
fi
cat > "$stage/picasa-awa.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=Picasa.AwA
Comment=Picasa-style image viewer
Exec=Picasa.AwA %f
Icon=picasa-awa
Terminal=false
Categories=Graphics;Viewer;
MimeType=image/jpeg;image/png;image/webp;image/gif;image/tiff;image/bmp;image/x-icon;image/heic;
EOF

archive="$out_dir/Picasa.AwA-${version}-${rid}-nativeaot.tar.gz"
rm -f "$archive"
tar -C "$out_dir" -czf "$archive" "$(basename "$stage")"
ls -lh "$archive"
