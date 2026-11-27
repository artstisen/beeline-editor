# Clones AsciiCanvas (the window and the grid of characters Beeline writes on) into external/AsciiCanvas, where
# Beeline.csproj looks for it, or brings it up to date when it is there. AsciiCanvas is a repository of its own:
# external/ is not part of the source of Beeline (.gitignore).
#
#   ./tools/get-asciicanvas.ps1                  clone, or pull when it is there
#   ./tools/get-asciicanvas.ps1 -Ref v0.1.0      a branch, tag or commit of AsciiCanvas
param(
    [string]$Ref = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path $root "external/AsciiCanvas"
$url = "https://github.com/artstisen/AsciiCanvas.git"

if (Test-Path (Join-Path $target ".git")) {
    Write-Host "AsciiCanvas is in $target: fetching"
    git -C $target fetch --tags origin
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if ($Ref -eq "") {
        git -C $target pull --ff-only
    }
    else {
        git -C $target checkout $Ref
    }
}
else {
    Write-Host "Cloning AsciiCanvas into $target"
    git clone $url $target
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if ($Ref -ne "") { git -C $target checkout $Ref }
}

exit $LASTEXITCODE
