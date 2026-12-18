#!/usr/bin/env sh
# Makes the release commit on the upm branch: the package folder at the root, as Unity and OpenUPM install it.
# semantic-release runs it (see .releaserc.json); it can also be run by hand to repair a release.
#
#   upm.sh prepare <version>   set the version, commit the package to upm and tag <version>, all locally
#   upm.sh publish <version>   push upm and the tag, and create the GitHub Release from the changelog
#
# The upm branch only ever grows: one commit per release on top of the previous one.
set -eu

command="$1"
version="$2"
root="$(cd "$(dirname "$0")/../.." && pwd)"
package="$root/Packages/com.gogzydev.assets-documentation"
work="${RUNNER_TEMP:-${TMPDIR:-/tmp}}/assets-documentation-upm"
remote="${UPM_REMOTE:-origin}"

prepare() {
    sed -i "s/\"version\": \"[^\"]*\"/\"version\": \"$version\"/" "$package/package.json"
    grep -q "\"version\": \"$version\"" "$package/package.json"

    git -C "$root" worktree remove --force "$work" 2>/dev/null || rm -rf "$work"
    if git -C "$root" ls-remote --exit-code --heads "$remote" upm >/dev/null 2>&1; then
        git -C "$root" fetch --quiet "$remote" upm
        git -C "$root" worktree add --quiet --detach "$work" FETCH_HEAD
    else
        git -C "$root" worktree add --quiet --detach "$work"
        git -C "$work" checkout --quiet --orphan upm-release
    fi

    # Replace everything with the package as released: samples hidden from the project (Samples~ keeps its .meta
    # files, so imported samples keep their GUIDs and find their documentation), and no tests, which need this repo's
    # fixtures.
    git -C "$work" rm -r -q --cached --ignore-unmatch .
    find "$work" -mindepth 1 -maxdepth 1 ! -name .git -exec rm -rf {} +
    cp -a "$package/." "$work/"
    mv "$work/Samples" "$work/Samples~"
    rm -rf "$work/Samples.meta" "$work/Tests" "$work/Tests.meta"
    test -f "$work/Samples~/GettingStarted/Pages~/7957dcb746fa10d778f8bbdf0357c40a/asset.md"

    git -C "$work" add --all .
    git -C "$work" commit --quiet -m "Release $version"
    git -C "$work" tag "$version"
}

publish() {
    git -C "$work" push --quiet "$remote" "HEAD:refs/heads/upm" "refs/tags/$version"

    # The release notes are the version's section of the changelog semantic-release just wrote.
    notes="$work/release-notes.md"
    awk 'NR > 1 && /^##? \[?[0-9]/ { if (found) exit; found = 1; next } found' "$package/CHANGELOG.md" > "$notes"
    gh release create "$version" --verify-tag --title "$version" --notes-file "$notes"
    rm -f "$notes"

    if [ -n "${GITHUB_OUTPUT:-}" ]; then
        echo "version=$version" >> "$GITHUB_OUTPUT"
    fi
}

case "$command" in
    prepare) prepare ;;
    publish) publish ;;
    *) echo "Usage: upm.sh prepare|publish <version>" >&2; exit 2 ;;
esac
