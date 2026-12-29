$ErrorActionPreference = "Stop"

$repository = "justinyoo/foundry-media-mcp-server"
$archiveName = "foundry-media-win-x64.zip"
$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$installDirectory = Join-Path $HOME ".foundry-media/bin"

New-Item -ItemType Directory -Path $temporaryDirectory | Out-Null

try {
    # An x64 PowerShell on Windows ARM64 reports x64 for itself, so this reads the architecture of the operating system.
    if ([Environment]::GetEnvironmentVariable("PROCESSOR_ARCHITECTURE", "Machine") -eq "ARM64") {
        $assets = gh release view --repo $repository --json assets --jq ".assets[].name"
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to read the latest release."
        }

        # Earlier releases have only the x64 archive, which Windows ARM64 can also run.
        if ($assets -contains "foundry-media-win-arm64.zip") {
            $archiveName = "foundry-media-win-arm64.zip"
        }
    }

    gh release download --repo $repository --pattern $archiveName --dir $temporaryDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to download $archiveName from the latest release."
    }

    New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
    Expand-Archive -Path (Join-Path $temporaryDirectory $archiveName) -DestinationPath $installDirectory -Force
    Write-Output "Installed to $installDirectory"
    Write-Output "To configure it, run: & `"$installDirectory/foundry-media.exe`" init"
}
finally {
    Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
}
