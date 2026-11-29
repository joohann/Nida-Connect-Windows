#!/usr/bin/env bash
# Publishes a release that scripts/release.sh signed: publishes the draft GitHub release v<version> (or, for a VM
# build without a draft, creates it with the installers) with the notes from CHANGELOG.md, checks that the downloads
# are there, and then commits and pushes appcast.xml, so the app only learns about the update once the files can be
# downloaded.
#
#   scripts/publish.sh
#
# Stops before changing anything when the installers or the appcast for this version are missing, the draft's
# installers differ from the signed ones, the working tree has other changes, main is not in step with GitHub, or
# the release is already published.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/lib.sh

APP_NAME=$(cfg appName)
EXE=$(cfg executableName)
VERSION=$(cfg version)
REPOSITORY=$(cfg repository)
TAG="v$VERSION"
FILES=("artifacts/installer/$EXE-$VERSION-setup-x64.exe" "artifacts/installer/$EXE-$VERSION-setup-arm64.exe")

for FILE in "${FILES[@]}"; do
  [[ -f "$FILE" ]] || { echo "Missing $FILE: run scripts/release.sh first." >&2; exit 1; }
done
grep -q "<sparkle:version>$VERSION</sparkle:version>" appcast.xml 2>/dev/null \
  || { echo "appcast.xml is not for $VERSION: run scripts/release.sh first." >&2; exit 1; }
[[ $(git branch --show-current) == main ]] || { echo "Publish from main." >&2; exit 1; }
[[ -z $(git status --porcelain | grep -v ' appcast.xml$' || true) ]] || { echo "Commit or set aside other changes first." >&2; exit 1; }
git fetch -q origin main
[[ $(git rev-parse HEAD) == $(git rev-parse origin/main) ]] || { echo "main differs from origin/main: push or pull first." >&2; exit 1; }
DRAFT=$(gh release view "$TAG" --repo "$REPOSITORY" --json isDraft --jq .isDraft 2>/dev/null || echo none)
[[ $DRAFT != false ]] || { echo "Release $TAG is already published." >&2; exit 1; }

NOTES=$(mktemp)
CHECK=$(mktemp -d)
trap 'rm -rf "$NOTES" "$CHECK"' EXIT
changelog_section "$VERSION" > "$NOTES"
[[ -s "$NOTES" ]] || { echo "CHANGELOG.md has no section for $VERSION." >&2; exit 1; }

if [[ $DRAFT == true ]]; then
  # The appcast's signatures are for the local files: the draft must hold exactly those.
  gh release download "$TAG" --repo "$REPOSITORY" --pattern "$EXE-$VERSION-setup-*.exe" --dir "$CHECK"
  for FILE in "${FILES[@]}"; do
    cmp -s "$FILE" "$CHECK/$(basename "$FILE")" || { echo "$(basename "$FILE") in the draft differs from the signed one: run scripts/release.sh again." >&2; exit 1; }
  done
  echo "Publishing release $TAG…"
  gh release edit "$TAG" --repo "$REPOSITORY" --draft=false --title "$APP_NAME $VERSION" --notes-file "$NOTES"
else
  echo "Creating release $TAG…"
  gh release create "$TAG" "${FILES[@]}" --repo "$REPOSITORY" --target main --title "$APP_NAME $VERSION" --notes-file "$NOTES"
fi

for ARCH in x64 arm64; do
  URL=$(expand "$(cfg update.downloadUrl)" "$VERSION" "$ARCH")
  STATUS=$(curl -sSIL -o /dev/null -w '%{http_code}' "$URL")
  [[ $STATUS == 200 ]] || { echo "Download not reachable ($STATUS): $URL. appcast.xml not pushed." >&2; exit 1; }
done

git add appcast.xml
git commit -q -m "Publish the appcast for $VERSION"
git push -q origin main
echo "Published $APP_NAME $VERSION: $(expand "$(cfg update.releaseNotesUrl)" "$VERSION")"
