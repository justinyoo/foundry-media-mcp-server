#!/usr/bin/env bash
# Runs the test suite against a Linux executable in a container without libicu, because the CI runners have it.
# Needs Docker on Linux. Build the test project first.
#
#   bash tests/without-libicu.sh <executable>
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
executable="$(realpath "$1")"
image=ubuntu:22.04
temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT

libraries="$(docker run --rm "$image" ldconfig -p)"
if [[ "$libraries" == *libicu* ]]; then
    printf '%s contains libicu, so it cannot test a system without it.\n' "$image" >&2
    exit 1
fi

# The tests start this command as the server. The container shares their environment, temporary files, and network.
cat > "$temporary_directory/server" <<EOF
#!/usr/bin/env bash
mapfile -t names < <(compgen -e)
exec docker run --rm -i --init --network host --user "\$(id -u):\$(id -g)" "\${names[@]/#/--env=}" \\
    -v "\${TMPDIR:-/tmp}:\${TMPDIR:-/tmp}" -v "$executable:$executable:ro" "$image" "$executable" "\$@"
EOF
chmod +x "$temporary_directory/server"

cd "$repository_root"
FOUNDRY_MEDIA_TEST_EXECUTABLE="$temporary_directory/server" \
    dotnet test --project tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj --no-build
