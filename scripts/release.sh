#!/usr/bin/env bash
# Signs a release for updates and writes appcast.xml, on this Mac, with the EdDSA key that stays in the Keychain.
# The installers come from the draft GitHub release v<version>, which the release workflow builds when the tag is
# pushed (.github/workflows/release.yml); with --local, from artifacts/installer (scripts/build-vm.sh).
# Publish afterwards with scripts/publish.sh.
#
#   scripts/release.sh            installers from the draft release
#   scripts/release.sh --local    installers built in the VM
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/lib.sh

APP_NAME=$(cfg appName)
EXE=$(cfg executableName)
VERSION=$(cfg version)
REPOSITORY=$(cfg repository)
TAG="v$VERSION"

mkdir -p artifacts/installer
if [[ "${1:-}" != "--local" ]]; then
  DRAFT=$(gh release view "$TAG" --repo "$REPOSITORY" --json isDraft --jq .isDraft 2>/dev/null) \
    || { echo "No release $TAG yet: push the tag $TAG and wait for the release workflow." >&2; exit 1; }
  [[ $DRAFT == true ]] || { echo "Release $TAG is already published." >&2; exit 1; }
  rm -f artifacts/installer/"$EXE-$VERSION"-setup-*.exe
  echo "Downloading the installers of $TAG…"
  gh release download "$TAG" --repo "$REPOSITORY" --pattern "$EXE-$VERSION-setup-*.exe" --dir artifacts/installer
fi
for ARCH in x64 arm64; do
  FILE="artifacts/installer/$EXE-$VERSION-setup-$ARCH.exe"
  [[ -f "$FILE" ]] || { echo "Missing $FILE." >&2; exit 1; }
  echo "Installer: $FILE ($(du -h "$FILE" | cut -f1))"
done

# Appcast for WinSparkle: each installer is signed with the EdDSA key in the Keychain.
SPARKLE=$(sparkle_dir)
ACCOUNT=$(cfg update.keyAccount)
NOTES=$(changelog_section "$VERSION")
[[ -n "$NOTES" ]] || { echo "CHANGELOG.md has no section '## [$VERSION]'." >&2; exit 1; }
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
echo "Appcast: appcast.xml. Check it, then publish with scripts/publish.sh."
