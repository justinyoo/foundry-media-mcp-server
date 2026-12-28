#!/usr/bin/env bash
set -euo pipefail

repository="justinyoo/foundry-media-mcp-server"

case "$(uname -s):$(uname -m)" in
    Linux:x86_64|Linux:amd64)
        archive_name="foundry-media-linux-x64.tar.gz"
        ;;
    Darwin:arm64|Darwin:aarch64)
        archive_name="foundry-media-osx-arm64.tar.gz"
        ;;
    *)
        printf 'Unsupported platform: %s %s\n' "$(uname -s)" "$(uname -m)" >&2
        exit 1
        ;;
esac

temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT

gh release download --repo "$repository" --pattern "$archive_name" --dir "$temporary_directory"
install_directory="$HOME/.foundry-media/bin"
mkdir -p "$install_directory"
tar -xzf "$temporary_directory/$archive_name" -C "$install_directory"
printf 'Installed to %s\nTo configure it, run: "%s/foundry-media" init\n' "$install_directory" "$install_directory"
