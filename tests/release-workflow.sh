#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT

extract_step() {
    awk -v name="$1" '
        { sub(/\r$/, "") }
        $0 == "      - name: " name { in_step = 1; next }
        in_step && !in_script && /^      - / { exit 1 }
        in_step && /^        run: \|$/ { in_script = 1; next }
        in_script && /^          / { sub(/^          /, ""); print; next }
        in_script && /^[[:space:]]*$/ { print; next }
        in_script { exit }
        END { if (!in_script) exit 1 }
    ' "$repository_root/.github/workflows/release.yml" > "$temporary_directory/$2"
}

extract_step "Create GitHub release" release.sh
extract_step "Read version from tag" version.sh
extract_step "Push NuGet packages" nuget.sh
extract_step "Register packages" registry.sh

mkdir -p "$temporary_directory/bin" "$temporary_directory/artifacts/packages/"{release,nuget}
for archive in foundry-media-{win-x64,win-arm64}.zip foundry-media-{osx-x64,osx-arm64,linux-x64,linux-arm64}.tar.gz; do
    printf 'test\n' > "$temporary_directory/artifacts/packages/release/$archive"
done
nuget_packages=(foundry-media.{win-x64,win-arm64,osx-x64,osx-arm64,linux-x64,linux-arm64}.1.0.0.nupkg foundry-media.1.0.0.nupkg)
for package in "${nuget_packages[@]}"; do
    printf 'test\n' > "$temporary_directory/artifacts/packages/nuget/$package"
done

cat > "$temporary_directory/bin/gh" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$GH_CALL_LOG"
EOF
cp "$temporary_directory/bin/gh" "$temporary_directory/bin/dotnet"
cp "$temporary_directory/bin/gh" "$temporary_directory/bin/curl"
cp "$temporary_directory/bin/gh" "$temporary_directory/mcp-publisher"
mkdir -p "$temporary_directory/src/FoundryMediaMcp/.mcp"
cp "$repository_root/src/FoundryMediaMcp/.mcp/server.json" "$temporary_directory/src/FoundryMediaMcp/.mcp/"
chmod +x "$temporary_directory/bin/"* "$temporary_directory/mcp-publisher"

run_step() {
    (
        cd "$temporary_directory"
        GH_CALL_LOG="$temporary_directory/calls" PATH="$temporary_directory/bin:$PATH" \
            bash --noprofile --norc -e -o pipefail "$temporary_directory/$1"
    )
}

check_release() {
    local tag="$1" expected_prerelease="$2" expected_latest="$3"
    local calls=() actual_prerelease=false actual_latest=false
    : > "$temporary_directory/calls"
    RELEASE_TAG="$tag" run_step release.sh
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

check_version() {
    local tag="$1" expected="$2" output="$temporary_directory/output"
    : > "$output"
    RELEASE_TAG="$tag" GITHUB_OUTPUT="$output" run_step version.sh > /dev/null || true
    if [[ "$(paste -sd ' ' "$output")" != "$expected" ]]; then
        printf 'Unexpected version for %s: %s\n' "$tag" "$(< "$output")" >&2
        return 1
    fi
}

check_version v1.0.0-preview.20261229-01 "version=1.0.0-preview.20261229-01 publish=true"
check_version v1.0.0 "version=1.0.0 publish=true"
check_version v1.0.0-preview+build-1 "version=1.0.0-preview publish=false"
check_version 1.0.0 ""
check_version v1.0 ""

: > "$temporary_directory/calls"
VERSION=1.0.0 NUGET_API_KEY=test run_step nuget.sh
mapfile -t pushes < "$temporary_directory/calls"
for index in "${!nuget_packages[@]}"; do
    if [[ "${pushes[$index]:-}" != "nuget push artifacts/packages/nuget/${nuget_packages[$index]} "*" --skip-duplicate" ]]; then
        printf 'Unexpected NuGet push %s: %s\n' "$index" "${pushes[$index]:-}" >&2
        exit 1
    fi
done

: > "$temporary_directory/calls"
rm "$temporary_directory/artifacts/packages/nuget/foundry-media.linux-arm64.1.0.0.nupkg"
if VERSION=1.0.0 NUGET_API_KEY=test run_step nuget.sh > /dev/null || [[ -s "$temporary_directory/calls" ]]; then
    printf 'NuGet packages must not be pushed when one is missing.\n' >&2
    exit 1
fi

: > "$temporary_directory/calls"
VERSION=1.0.0-Preview.1 run_step registry.sh
mapfile -t registrations < "$temporary_directory/calls"
expected=(
    "*https://api.nuget.org/v3-flatcontainer/foundry-media/1.0.0-preview.1/readme"
    "*https://registry.npmjs.org/foundry-media/1.0.0-Preview.1"
    "login github-oidc"
    "publish --skip-existing server.json"
)
for index in "${!expected[@]}"; do
    # shellcheck disable=SC2053 # The expected values are patterns.
    if [[ "${registrations[$index]:-}" != ${expected[$index]} ]]; then
        printf 'Unexpected registry command %s: %s\n' "$index" "${registrations[$index]:-}" >&2
        exit 1
    fi
done
if [[ "$(grep -c '"version": "1.0.0-Preview.1"' "$temporary_directory/server.json")" -ne 3 ]]; then
    printf 'server.json must have the version of the server and of both packages.\n' >&2
    exit 1
fi

printf 'Release workflow cases passed.\n'
