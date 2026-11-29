#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT

awk '
    { sub(/\r$/, "") }
    /^      - name: Create GitHub release$/ { in_step = 1; next }
    in_step && !in_script && /^      - / { exit 1 }
    in_step && /^        run: \|$/ { in_script = 1; next }
    in_script && /^          / { sub(/^          /, ""); print; next }
    in_script && /^[[:space:]]*$/ { print; next }
    in_script { exit }
    END { if (!in_script) exit 1 }
' "$repository_root/.github/workflows/ci.yml" > "$temporary_directory/release.sh"

mkdir -p "$temporary_directory/bin" "$temporary_directory/artifacts/release"
for archive in foundry-media-mcp-win-x64.zip foundry-media-mcp-osx-arm64.tar.gz foundry-media-mcp-linux-x64.tar.gz; do
    printf 'test\n' > "$temporary_directory/artifacts/release/$archive"
done

cat > "$temporary_directory/bin/gh" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$GH_CALL_LOG"
EOF
chmod +x "$temporary_directory/bin/gh"

check_release() {
    local tag="$1" expected_prerelease="$2" expected_latest="$3"
    local calls=() actual_prerelease=false actual_latest=false
    : > "$temporary_directory/calls"
    (
        cd "$temporary_directory"
        RELEASE_TAG="$tag" GH_CALL_LOG="$temporary_directory/calls" PATH="$temporary_directory/bin:$PATH" \
            bash --noprofile --norc -e -o pipefail "$temporary_directory/release.sh"
    )
    mapfile -t calls < "$temporary_directory/calls"
    if [[ ${#calls[@]} -ne 2 || "${calls[0]}" != "release create $tag "* || "${calls[1]}" != "release edit $tag --draft=false"* ]]; then
        printf 'Unexpected release commands for %s\n' "$tag" >&2
        printf '%s\n' "${calls[@]}" >&2
        return 1
    fi
    if [[ " ${calls[0]} " == *" --prerelease "* ]]; then actual_prerelease=true; fi
    if [[ " ${calls[1]} " == *" --latest "* ]]; then actual_latest=true; fi
    if [[ "$actual_prerelease" != "$expected_prerelease" || "$actual_latest" != "$expected_latest" ]]; then
        printf 'Unexpected release flags for %s: prerelease=%s latest=%s\n' \
            "$tag" "$actual_prerelease" "$actual_latest" >&2
        return 1
    fi
}

check_release v1.0.0-preview false true
check_release v1.0.0-preview.20261130-01 false true
check_release v1.0.0-preview+build-1 false true
check_release v1.0.0-beta.1 true false
check_release v1.0.0-beta.1-preview true false
check_release v1.0.0-preview2 true false
check_release v1.0.0 false false
check_release v1.0.0+build-1 false false

printf 'Release workflow cases passed.\n'
