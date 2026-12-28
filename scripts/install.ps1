$ErrorActionPreference = "Stop"

$repository = "justinyoo/foundry-media-mcp-server"
$archiveName = "foundry-media-win-x64.zip"
$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$installDirectory = Join-Path $HOME ".foundry-media/bin"

New-Item -ItemType Directory -Path $temporaryDirectory | Out-Null

try {
    gh release download --repo $repository --pattern $archiveName --dir $temporaryDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to download the latest Windows x64 release."
    }

    New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
    Expand-Archive -Path (Join-Path $temporaryDirectory $archiveName) -DestinationPath $installDirectory -Force
    Write-Output "Installed to $installDirectory"
    Write-Output "To configure it, run: & `"$installDirectory/foundry-media.exe`" init"
}
finally {
    Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
}
