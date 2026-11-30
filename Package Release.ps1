$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Build Desktop.ps1') -Stage

$desktop = Join-Path $PSScriptRoot 'desktop'
$build = Join-Path $desktop 'build'
$executable = Join-Path $build 'Still Calendar.exe'
$testData = Join-Path $build 'test-data'
New-Item -ItemType Directory -Path $testData -Force | Out-Null
& (Join-Path $desktop 'StillCalendar.Tests.exe') --self-test --data-dir $testData
if ($LASTEXITCODE -ne 0) { throw 'Release verification failed.' }

$version = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+\.0$') { throw "Unexpected build version: $version" }
$version = $version.Substring(0, $version.Length - 2)
$release = Join-Path $PSScriptRoot 'release'
New-Item -ItemType Directory -Path $release -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-Archive($destination, $entries) {
    $temporary = $destination + '.tmp'
    $stream = [IO.File]::Open($temporary, [IO.FileMode]::Create)
    try {
        $archive = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entry in $entries) {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $entry.Path, $entry.Name) | Out-Null
            }
        }
        finally { $archive.Dispose() }
    }
    finally { $stream.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $destination -Force
}

$distribution = @(
    @{Path=$executable; Name='Still Calendar.exe'}
    @{Path=(Join-Path $build 'Still Calendar.exe.config'); Name='Still Calendar.exe.config'}
    @{Path=(Join-Path $PSScriptRoot 'README.md'); Name='README.md'}
)
$source = @(
    foreach ($name in @('README.md', 'Build Desktop.ps1', 'Package Release.ps1', 'Still Calendar.exe.config', '.gitignore')) {
        @{Path=(Join-Path $PSScriptRoot $name); Name=$name}
    }
    foreach ($file in (Get-ChildItem -LiteralPath $desktop -File | Where-Object {
        $_.Extension -eq '.cs' -or $_.Name -in @('app.ico', 'app.manifest')
    } | Sort-Object Name)) {
        @{Path=$file.FullName; Name=('desktop/' + $file.Name)}
    }
)
$portableZip = Join-Path $release "Still-Calendar-$version-windows.zip"
$sourceZip = Join-Path $release "Still-Calendar-$version-source.zip"
Write-Archive $portableZip $distribution
Write-Archive $sourceZip $source
Get-FileHash -LiteralPath $portableZip, $sourceZip -Algorithm SHA256 | ForEach-Object {
    $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)
} | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
Write-Output "Release files: $release"
