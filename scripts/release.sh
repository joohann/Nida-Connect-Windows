#!/usr/bin/env bash
# Builds the installers for x64 and ARM64 in the Windows VM, signs them on this Mac with the update key from the
# Keychain, and writes appcast.xml. Publishing (GitHub release, pushing the appcast) stays a separate, manual step.
#
#   NIDA_VM="<Parallels VM name>" scripts/release.sh            installers and appcast
#   NIDA_VM="<Parallels VM name>" scripts/release.sh --no-appcast   installers only (test builds)
#
# The repository is mirrored to a folder Windows can read: NIDA_SHARE_LOCAL on the Mac (default
# ~/Desktop/Nida-Connect-Windows) is NIDA_SHARE_UNC in Windows (default \\Mac\Home\Desktop\Nida-Connect-Windows);
# from there it is copied to NIDA_VM_DIR (default C:\dev\Nida-Connect-Windows), because the Windows build tools
# do not work on network paths.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/lib.sh

: "${NIDA_VM:?Set NIDA_VM to the name of the Parallels Windows VM}"
NIDA_SHARE_LOCAL=${NIDA_SHARE_LOCAL:-$HOME/Desktop/Nida-Connect-Windows}
NIDA_SHARE_UNC=${NIDA_SHARE_UNC:-'\\Mac\Home\Desktop\Nida-Connect-Windows'}
NIDA_VM_DIR=${NIDA_VM_DIR:-'C:\dev\Nida-Connect-Windows'}
ISCC=${ISCC:-'%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe'}

APP_NAME=$(cfg appName)
EXE=$(cfg executableName)
VERSION=$(cfg version)
APP_ID=$(cfg appId)
REPOSITORY=$(cfg repository)

echo "Mirroring the repository to the VM…"
git ls-files -co --exclude-standard > artifacts.files.tmp
mkdir -p "$NIDA_SHARE_LOCAL"
rsync -a --files-from=artifacts.files.tmp ./ "$NIDA_SHARE_LOCAL/"
rm -f artifacts.files.tmp
vm_run "robocopy \"$NIDA_SHARE_UNC\" \"$NIDA_VM_DIR\" /MIR /XD bin obj .vm artifacts /XF .DS_Store /NJH /NJS /NFL /NDL" >/dev/null || true

mkdir -p artifacts/installer
for ARCH in x64 arm64; do
  PLATFORM=$([[ $ARCH == arm64 ]] && echo ARM64 || echo x64)
  echo "Building $APP_NAME $VERSION for $ARCH…"
  OUT=$(vm_run "cd /d \"$NIDA_VM_DIR\" && dotnet publish src\\NidaConnect.App -c Release -p:Platform=$PLATFORM -r win-$ARCH --self-contained -o artifacts\\publish\\$ARCH -nologo -v:q")
  if grep -q " error " <<<"$OUT"; then echo "$OUT" | grep " error " | head -20; exit 1; fi
  OUT=$(vm_run "cd /d \"$NIDA_VM_DIR\" && \"$ISCC\" /Q /DAppName=\"$APP_NAME\" /DAppId=\"$APP_ID\" /DExeName=$EXE /DVersion=$VERSION /DArch=$ARCH /DRepository=$REPOSITORY /DSource=\"$NIDA_VM_DIR\\artifacts\\publish\\$ARCH\" /DOutputDir=\"$NIDA_SHARE_UNC\\artifacts\\installer\" /DIconFile=\"$NIDA_VM_DIR\\src\\NidaConnect.App\\Assets\\AppIcon.ico\" installer\\NidaConnect.iss")
  [[ -z "$OUT" ]] || echo "$OUT"
  INSTALLER="$EXE-$VERSION-setup-$ARCH.exe"
  [[ -f "$NIDA_SHARE_LOCAL/artifacts/installer/$INSTALLER" ]] || { echo "Installer missing: $INSTALLER" >&2; exit 1; }
  mv "$NIDA_SHARE_LOCAL/artifacts/installer/$INSTALLER" artifacts/installer/
  echo "Installer: artifacts/installer/$INSTALLER ($(du -h "artifacts/installer/$INSTALLER" | cut -f1))"
done

[[ "${1:-}" == "--no-appcast" ]] && exit 0

# Appcast for WinSparkle: each installer is signed with the EdDSA key in the Keychain.
SPARKLE=$(sparkle_dir)
ACCOUNT=$(cfg update.keyAccount)
NOTES=$(awk -v v="## $VERSION" '$0 == v {on=1; next} /^## / {on=0} on' CHANGELOG.md)
[[ -n "$NOTES" ]] || { echo "CHANGELOG.md has no section '## $VERSION'." >&2; exit 1; }
ENCLOSURES=""
for ARCH in x64 arm64; do
  FILE="artifacts/installer/$EXE-$VERSION-setup-$ARCH.exe"
  SIGNATURE=$("$SPARKLE/bin/sign_update" --account "$ACCOUNT" "$FILE")
  ENCLOSURES+="      <enclosure url=\"$(expand "$(cfg update.downloadUrl)" "$VERSION" "$ARCH")\" sparkle:os=\"windows-$ARCH\" type=\"application/octet-stream\" sparkle:installerArguments=\"/SILENT /SP- /NOICONS\" $SIGNATURE/>
"
done
cat > appcast.xml <<XML
<?xml version="1.0" encoding="utf-8"?>
<rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle">
  <channel>
    <title>$APP_NAME</title>
    <item>
      <title>$APP_NAME $VERSION</title>
      <pubDate>$(LC_ALL=C date -u "+%a, %d %b %Y %H:%M:%S +0000")</pubDate>
      <sparkle:version>$VERSION</sparkle:version>
      <sparkle:shortVersionString>$VERSION</sparkle:shortVersionString>
      <sparkle:minimumSystemVersion>$(cfg minimumWindows)</sparkle:minimumSystemVersion>
      <sparkle:releaseNotesLink>$(expand "$(cfg update.releaseNotesUrl)" "$VERSION")</sparkle:releaseNotesLink>
      <description><![CDATA[$NOTES
]]></description>
$ENCLOSURES    </item>
  </channel>
</rss>
XML
echo "Appcast: appcast.xml. Publish the GitHub release with both installers first, then push appcast.xml."
echo "Note: the installers are not code-signed; Windows SmartScreen warns once."
