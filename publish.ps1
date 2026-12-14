#Requires -Version 7.3
# (System.Formats.Tar, which packs the versions for Linux and macOS, needs PowerShell 7.3 or later)

# Builds the release versions of Beeline in the directory "publish":
#   win-x64 ... A self-contained single file for each platform. The .NET runtime is included in the file,
#               so nothing has to be installed to run it.
#   languages   The language file pack: a zip with the language files (lang) and a read-me, to be downloaded
#               on its own
# Each version is also packed for a release in "publish/release", named by the version of Beeline: a zip for
# Windows (Beeline-0.5.2-win-x64.zip), and a tar.gz for Linux and macOS
# (Beeline-0.5.2-linux-x64.tar.gz), where the program (Beeline, the AssemblyName of Beeline.csproj) is marked as
# one that can be run. Each has a folder
# "Beeline" with the files in it. The language pack is Beeline-languages-0.5.2.zip
# The user manual is made from the guides first (tools/manual.py, which needs Python, and Typst for the PDF): the
# Markdown version (Beeline-User-Manual.md) goes in every archive next to the program, and the PDF is a download of
# its own (Beeline-User-Manual-0.5.2.pdf)
# Last, Beeline-0.5.2-checksums.txt lists the SHA256 checksum of each file of the release, so a download can be
# checked: sha256sum -c (Linux), shasum -a 256 -c (macOS), or Get-FileHash (Windows)
# The tests are run first (nothing is published when one fails), and the version must be the same in all the
# places it is set: Version, AssemblyVersion and FileVersion in Beeline.csproj, and DialogText.ApplicationVersion.
# The archives of a version that is published again are replaced, also those of an earlier version of Beeline
# Usage:  ./publish.ps1                     (all versions)
#         ./publish.ps1 win-x64,languages   (one or more versions)
#         ./publish.ps1 -SkipTests          (without running the tests first, but for the test of the guide to
#                                            the commands, which is made from help)
param(
    [string[]]$Platforms = @("win-x64", "win-arm64", "linux-x64", "linux-arm64", "linux-arm", "osx-x64", "osx-arm64", "languages"),
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "Beeline/Beeline.csproj"
$output = Join-Path $PSScriptRoot "publish"
$release = Join-Path $output "release"
$known = @("win-x64", "win-arm64", "linux-x64", "linux-arm64", "linux-arm", "osx-x64", "osx-arm64", "languages")

# "win-x64,languages" as one argument (as when started with pwsh -File) is a list too
$Platforms = @($Platforms | ForEach-Object { $_ -split "," } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
foreach ($platform in $Platforms) {
    if ($known -notcontains $platform) { throw "Unknown version: '$platform' (known: $($known -join ', '))" }
}

# The version of Beeline (0.5.2), for the names of the archives: the same in all four places
[xml]$csproj = Get-Content $project
function Get-Property([string]$name) {
    $csproj.Project.PropertyGroup | ForEach-Object { $_.$name } | Where-Object { $_ } | Select-Object -First 1
}
$version = Get-Property "Version"
# (the name of the program file: marked as one that can be run in the archives for Linux and macOS)
$program = Get-Property "AssemblyName"
if (-not $program) { throw "Beeline.csproj has no AssemblyName" }
$shown = [regex]::Match((Get-Content (Join-Path $PSScriptRoot "Beeline/DialogText.cs") -Raw),
    'ApplicationVersion\s*=\s*"v([^"]+)"').Groups[1].Value
$versions = [ordered]@{
    "Version" = $version
    "AssemblyVersion" = (Get-Property "AssemblyVersion") -replace '\.0$', ''
    "FileVersion" = (Get-Property "FileVersion") -replace '\.0$', ''
    "DialogText.ApplicationVersion" = $shown
}
if (-not $version -or ($versions.Values | Where-Object { $_ -ne $version })) {
    throw "The version is not the same everywhere: $(($versions.GetEnumerator() | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ', ')"
}

if (-not $SkipTests) {
    Write-Host "Running the tests..."
    dotnet test (Join-Path $PSScriptRoot "Beeline.sln") --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "The tests failed: nothing was published" }
}
else {
    # The guide to the commands (Guide-to-commands.md) is made from help, and goes in the manual: its test is run also
    # when the other tests are left out, so a release never has a guide that differs from help. The test writes the
    # guide again when it differs, and fails
    Write-Host "Checking the guide to the commands..."
    dotnet test (Join-Path $PSScriptRoot "Beeline.sln") --nologo -v quiet --filter "FullyQualifiedName~Beeline.Tests.HelpGuideTests"
    if ($LASTEXITCODE -ne 0) { throw "The test of the guide to the commands failed: when Guide-to-commands.md differed from help, it is written again from help; look at it, commit it and publish again (nothing was published)" }
}

# The guide to the commands goes in the manual as it is in the commit: a guide written again by the test, or changed by
# hand, is committed first
if (Get-Command git -ErrorAction SilentlyContinue) {
    $guide = git -C $PSScriptRoot status --porcelain -- Guide-to-commands.md
    if ($guide) { throw "Guide-to-commands.md has changes not committed: look at them, commit them and publish again (nothing was published)" }
}

# Each folder is emptied first, so files left from earlier versions are not released. A data folder (made when a
# version was tried there) holds settings and lists: it is never deleted, nothing is published. All folders
# are checked before any is emptied, also the folder of the portable version, which is taken away below
foreach ($platform in @($Platforms) + @("portable")) {
    if (Test-Path (Join-Path $output $platform "data")) {
        throw "$(Join-Path $output $platform) contains a data folder: move it away first (nothing was deleted)"
    }
}

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# The user manual, made from the guides: the Markdown version for the archives, and the PDF for the release (the PDF
# of an earlier version is replaced)
$manual = Join-Path $output "manual"
if ($Platforms | Where-Object { $_ -ne "languages" }) {
    Write-Host "Making the user manual..."
    python (Join-Path $PSScriptRoot "tools/manual.py") --pdf --out $manual
    if ($LASTEXITCODE -ne 0) { throw "The user manual could not be made: nothing was published" }
    New-Item -ItemType Directory -Force $release | Out-Null
    Get-ChildItem $release -Filter "Beeline-User-Manual-*.pdf" -File | Remove-Item
    Copy-Item (Join-Path $manual "Beeline-User-Manual.pdf") (Join-Path $release "Beeline-User-Manual-$version.pdf")
}

# The compiler of Inno Setup 6, which makes the installers for Windows: $env:INNO_SETUP (the path of ISCC.exe), ISCC on
# the PATH, or where Inno Setup installs itself (for all users, or for the user: winget installs it there)
function Find-InnoSetup {
    $candidates = @($env:INNO_SETUP, (Get-Command ISCC.exe -ErrorAction SilentlyContinue)?.Source,
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"), (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"))
    $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

# The installer of a build for Windows (tools/installer.iss), beside the zip: Beeline-0.5.2-win-x64-setup.exe
function New-Installer([string]$platform, [string]$folder) {
    $iscc = Find-InnoSetup
    if (-not $iscc) { throw "Inno Setup 6 was not found (set INNO_SETUP to the path of ISCC.exe): no installer was made" }
    $arch = $platform.Substring("win-".Length)
    & $iscc /Q "/DAppVersion=$version" "/DArch=$arch" "/DSourceDir=$folder" "/DOutputDir=$release" `
        (Join-Path $PSScriptRoot "tools/installer.iss")
    if ($LASTEXITCODE -ne 0) { throw "The installer of $platform could not be made" }
}

# The icon of Beeline as a PNG (the largest picture of Beeline.ico, which is a PNG in it), for the menu of the desktop
# of Linux (install-desktop.sh)
function Save-IconPng([string]$target) {
    $ico = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot "Beeline/Beeline.ico"))
    $count = [BitConverter]::ToUInt16($ico, 4)
    $best = $null
    for ($i = 0; $i -lt $count; $i++) {
        $at = 6 + 16 * $i
        # (0 is 256 pixels)
        $width = if ($ico[$at] -eq 0) { 256 } else { $ico[$at] }
        $size = [BitConverter]::ToUInt32($ico, $at + 8)
        $offset = [BitConverter]::ToUInt32($ico, $at + 12)
        $png = $ico[$offset] -eq 0x89 -and $ico[$offset + 1] -eq 0x50
        if ($png -and (-not $best -or $width -gt $best.Width)) { $best = @{ Width = $width; Offset = $offset; Size = $size } }
    }
    if (-not $best) { throw "Beeline.ico has no picture stored as PNG: no icon for Linux" }
    [IO.File]::WriteAllBytes($target, $ico[$best.Offset..($best.Offset + $best.Size - 1)])
}

# Pack the files of a version for a release, in a folder "Beeline": a tar.gz for Linux and macOS (the program
# marked as one that can be run, which a zip made on Windows cannot tell), else a zip
function New-ReleaseArchive([string]$platform, [string]$folder) {
    New-Item -ItemType Directory -Force $release | Out-Null
    $files = Get-ChildItem $folder -Recurse -File
    if ($platform -like "linux-*" -or $platform -like "osx-*") {
        $archive = Join-Path $release "Beeline-$version-$platform.tar.gz"
        if (Test-Path $archive) { Remove-Item $archive }
        $stream = [System.IO.File]::Create($archive)
        try {
            $gzip = [System.IO.Compression.GZipStream]::new($stream, [System.IO.Compression.CompressionLevel]::Optimal)
            $tar = [System.Formats.Tar.TarWriter]::new($gzip, [System.Formats.Tar.TarEntryFormat]::Pax, $false)
            foreach ($file in $files) {
                $name = [System.IO.Path]::GetRelativePath($folder, $file.FullName).Replace('\', '/')
                $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, "Beeline/$name")
                # rwxr-xr-x for the program and install-desktop.sh, rw-r--r-- for the others
                $entry.Mode = [System.IO.UnixFileMode]$(if ($name -eq $program -or $name -eq "install-desktop.sh") { 493 } else { 420 })
                $entry.ModificationTime = [DateTimeOffset]$file.LastWriteTimeUtc
                $data = $file.OpenRead()
                try {
                    $entry.DataStream = $data
                    $tar.WriteEntry($entry)
                }
                finally { $data.Dispose() }
            }
            $tar.Dispose()
            $gzip.Dispose()
        }
        finally { $stream.Dispose() }
    }
    else {
        $archive = Join-Path $release "Beeline-$version-$platform.zip"
        if (Test-Path $archive) { Remove-Item $archive }
        $zip = [System.IO.Compression.ZipFile]::Open($archive, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                $name = [System.IO.Path]::GetRelativePath($folder, $file.FullName).Replace('\', '/')
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, "Beeline/$name",
                    [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        }
        finally { $zip.Dispose() }
    }
}

# (the portable version of Beeline 0.4.3 and before is no longer made: a folder or archive of it left from then is not
# released)
if (Test-Path (Join-Path $output "portable")) { Remove-Item -Recurse -Force (Join-Path $output "portable") }
if (Test-Path $release) { Get-ChildItem $release -Filter "Beeline-*-portable.zip" -File | Remove-Item }

# Everything is built anew: a library left from an ordinary Release build has the path of its debug symbols in it
dotnet clean $project -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "The Release build made before could not be cleaned: nothing was published" }

foreach ($platform in $Platforms) {
    Write-Host "Publishing $platform..."
    $folder = Join-Path $output $platform
    if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
    # The archives of this version made before (also of an earlier version of Beeline), so they are not released
    if (Test-Path $release) {
        $old = if ($platform -eq "languages") { "Beeline-languages-*.zip" } else { "Beeline-*-$platform.*" }
        Get-ChildItem $release -Filter $old -File | Remove-Item
        Get-ChildItem $release -Filter "Beeline-*-$platform-setup.exe" -File | Remove-Item
    }
    if ($platform -eq "languages") {
        # The zip is named by the version of Beeline (Beeline-languages-0.5.2.zip)
        $lang = Join-Path $PSScriptRoot "Beeline/Lang"
        $staging = Join-Path ([System.IO.Path]::GetTempPath()) ("beeline-languages-" + [guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Force (Join-Path $staging "lang") | Out-Null
        Copy-Item (Join-Path $lang "External/*.txt") (Join-Path $staging "lang")
        Copy-Item (Join-Path $lang "Pack/README.txt") $staging
        Copy-Item (Join-Path $PSScriptRoot "LICENSE") (Join-Path $staging "LICENSE.txt")
        New-Item -ItemType Directory -Force $folder | Out-Null
        $pack = Join-Path $folder "Beeline-languages-$version.zip"
        Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $pack
        Remove-Item -Recurse -Force $staging
        New-Item -ItemType Directory -Force $release | Out-Null
        Copy-Item $pack $release -Force
        continue
    }
    dotnet publish $project -c Release -r $platform --self-contained true `
        -p:PublishSingleFile=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -o (Join-Path $output $platform) --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Publishing $platform failed" }
    # The user manual next to the program, with the license and the notices of the software in the build
    Copy-Item (Join-Path $manual "Beeline-User-Manual.md") $folder
    Copy-Item (Join-Path $PSScriptRoot "LICENSE") (Join-Path $folder "LICENSE.txt")
    python (Join-Path $PSScriptRoot "tools/notices.py") (Join-Path $folder "THIRD-PARTY-NOTICES.txt")
    if ($LASTEXITCODE -ne 0) { throw "The notices could not be made: nothing was packed" }
    # Linux: the script that makes Beeline a program of the desktop, and its icon
    if ($platform -like "linux-*") {
        Copy-Item (Join-Path $PSScriptRoot "tools/install-desktop.sh") $folder
        Save-IconPng (Join-Path $folder "beeline.png")
    }
    # No path of this computer in the files, the manual too (a debug symbol path or a source path would name the
    # user): the folder of the project and the home folder are looked for, as UTF-8 and UTF-16, and nothing is packed
    # when one is found. (Each file is read once as Latin-1, where every byte is one character, so the bytes of a
    # path in either encoding are found as a text)
    $paths = @($PSScriptRoot.TrimEnd('\', '/'), ([Environment]::GetFolderPath("UserProfile")).TrimEnd('\', '/')) |
        Where-Object { $_.Length -gt 3 } | Select-Object -Unique
    $needles = foreach ($path in $paths) {
        foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
            [pscustomobject]@{ Path = $path; Text = [Text.Encoding]::Latin1.GetString($encoding.GetBytes($path)) }
        }
    }
    foreach ($file in Get-ChildItem $folder -Recurse -File) {
        $text = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($file.FullName))
        foreach ($needle in $needles) {
            if ($text.Contains($needle.Text, [StringComparison]::OrdinalIgnoreCase)) {
                throw "$($file.FullName) contains a path of this computer ($($needle.Path)): nothing was packed"
            }
        }
    }
    New-ReleaseArchive $platform $folder
    if ($platform -like "win-*") { New-Installer $platform $folder }
}

# The SHA256 checksums of the files of the release of this version, one line each in the form sha256sum reads
# ("<hash>  <name>", lowercase, LF), made again from the files there now (the file of an earlier version is removed)
if (Test-Path $release) {
    Get-ChildItem $release -Filter "Beeline-*-checksums.txt" -File | Remove-Item
    $released = Get-ChildItem $release -File | Where-Object {
        $_.Name -like "Beeline-$version-*" -or $_.Name -eq "Beeline-languages-$version.zip" -or
        $_.Name -eq "Beeline-User-Manual-$version.pdf"
    } | Sort-Object Name
    $lines = $released | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + "  " + $_.Name }
    if ($lines) {
        $sums = Join-Path $release "Beeline-$version-checksums.txt"
        [System.IO.File]::WriteAllText($sums, (($lines -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))
        Write-Host "Checksums: $sums"
    }
}

Get-ChildItem $output -Recurse -File |
    Select-Object @{ n = "File"; e = { $_.FullName.Substring($output.Length + 1) } },
                  @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } |
    Format-Table -AutoSize
