#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT
mkdir "$temporary_directory/bin" "$temporary_directory/home"

cat > "$temporary_directory/bin/uname" <<'EOF'
#!/usr/bin/env bash
if [[ "$1" == -s ]]; then echo "$TEST_SYSTEM"; else echo "$TEST_MACHINE"; fi
EOF
cat > "$temporary_directory/bin/sysctl" <<'EOF'
#!/usr/bin/env bash
if [[ -z "$TEST_APPLE_SILICON" ]]; then exit 1; fi
echo "$TEST_APPLE_SILICON"
EOF
cat > "$temporary_directory/bin/gh" <<'EOF'
#!/usr/bin/env bash
while [[ $# -gt 0 ]]; do
    case "$1" in
        --pattern) pattern="$2" ;;
        --dir) directory="$2" ;;
    esac
    shift
done
printf '%s' "$pattern" > "$TEST_REQUESTED"
tar -czf "$directory/$pattern" -T /dev/null
EOF
chmod +x "$temporary_directory"/bin/*

check_archive() {
    local system="$1" machine="$2" apple_silicon="$3" expected="$4" requested="$temporary_directory/requested"
    : > "$requested"
    TEST_SYSTEM="$system" TEST_MACHINE="$machine" TEST_APPLE_SILICON="$apple_silicon" TEST_REQUESTED="$requested" \
        HOME="$temporary_directory/home" PATH="$temporary_directory/bin:$PATH" \
        bash "$repository_root/scripts/install.sh" > /dev/null 2>&1 || true
    if [[ "$(< "$requested")" != "$expected" ]]; then
        printf 'Unexpected archive for %s %s: %s\n' "$system" "$machine" "$(< "$requested")" >&2
        return 1
    fi
}

check_archive Linux x86_64 "" foundry-media-linux-x64.tar.gz
check_archive Linux aarch64 "" foundry-media-linux-arm64.tar.gz
check_archive Darwin arm64 1 foundry-media-osx-arm64.tar.gz
check_archive Darwin x86_64 "" foundry-media-osx-x64.tar.gz
check_archive Darwin x86_64 1 foundry-media-osx-arm64.tar.gz
check_archive Linux riscv64 "" ""
check_archive FreeBSD amd64 "" ""

printf 'Install script cases passed.\n'
