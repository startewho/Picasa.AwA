#!/usr/bin/env bash
set -euo pipefail

version="${1:?version}"
app_path="${2:?app_path}"
out_dir="${3:?out_dir}"

if [ ! -d "$app_path" ]; then
  echo "Missing iOS app bundle: $app_path" >&2
  exit 1
fi
display_version="${version%%-*}"
if [ -z "$display_version" ]; then display_version="1.0"; fi

# Update the display version inside the built bundle when PlistBuddy is available.
if [ -x /usr/libexec/PlistBuddy ] && [ -f "$app_path/Info.plist" ]; then
  /usr/libexec/PlistBuddy -c "Set :CFBundleShortVersionString ${display_version}" "$app_path/Info.plist" >/dev/null 2>&1 || true
fi

out_dir="$(mkdir -p "$out_dir" && cd "$out_dir" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/Payload"
ditto "$app_path" "$work/Payload/$(basename "$app_path")"
archive="$out_dir/Picasa.AwA-${version}-ios-arm64-unsigned.ipa"
rm -f "$archive"
(cd "$work" && zip -qry "$archive" Payload)
ls -lh "$archive"
