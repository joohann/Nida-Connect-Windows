#!/usr/bin/env bash
# Shared helpers for the scripts. All values come from config.json.

cfg() { plutil -extract "$1" raw -o - config.json; }

# Fills {repository}, {version}, {executableName} and {arch} in a config template.
expand() {
  local s=$1 version=${2:-$(cfg version)} arch=${3:-}
  s=${s//\{appName\}/$(cfg appName)}
  s=${s//\{executableName\}/$(cfg executableName)}
  s=${s//\{repository\}/$(cfg repository)}
  s=${s//\{version\}/$version}
  s=${s//\{arch\}/$arch}
  printf '%s' "$s"
}

# Prints the CHANGELOG.md section for a version ("## [1.2.3] - date" or "## 1.2.3"), without its heading.
changelog_section() {
  awk -v v="$1" 'index($0, "## [" v "]") == 1 || $0 == "## " v {on=1; next} /^## / {on=0} on' CHANGELOG.md
}

# Downloads the pinned Sparkle release once (for its sign_update tool), checks its SHA-256 and prints the folder.
sparkle_dir() {
  local version sha dir archive
  version=$(cfg update.sparkleVersion)
  sha=$(cfg update.sparkleSha256)
  dir="artifacts/vendor/Sparkle-$version"
  if [[ ! -x "$dir/bin/sign_update" ]]; then
    mkdir -p "$dir"
    archive="$dir.tar.xz"
    curl -sSfL -o "$archive" "https://github.com/sparkle-project/Sparkle/releases/download/$version/Sparkle-$version.tar.xz"
    if [[ $(shasum -a 256 "$archive" | cut -d' ' -f1) != "$sha" ]]; then
      rm -rf "$dir" "$archive"
      echo "Sparkle $version: checksum does not match, stopped." >&2
      return 1
    fi
    tar -xJf "$archive" -C "$dir"
    rm -f "$archive"
  fi
  printf '%s' "$dir"
}

# Runs a command line in the Windows VM as the signed-in user, in a hidden window, and prints its output.
# Jobs go through a hidden .vm folder in the shared copy, so nothing appears on the Windows desktop.
vm_run() {
  local local_dir="$NIDA_SHARE_LOCAL/.vm" share="$NIDA_SHARE_UNC\\.vm"
  mkdir -p "$local_dir"
  rm -f "$local_dir/done.txt" "$local_dir/out.txt"
  printf '@echo off\r\n%s > "%s\\out.txt" 2>&1\r\necho done> "%s\\done.txt"\r\n' "$1" "$share" "$share" > "$local_dir/job.cmd"
  printf 'WScript.Quit CreateObject("WScript.Shell").Run("cmd /c ""%s\\job.cmd""", 0, False)\r\n' "$share" > "$local_dir/hidden.vbs"
  prlctl exec "$NIDA_VM" --current-user wscript.exe //B //Nologo "$share\\hidden.vbs" >/dev/null
  local t=0
  while [[ ! -f "$local_dir/done.txt" && $t -lt 6000 ]]; do sleep 0.2; t=$((t + 1)); done
  cat "$local_dir/out.txt" 2>/dev/null
}
