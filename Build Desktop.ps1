param([switch]$Stage)
$ErrorActionPreference = 'Stop'
$projectFolder = $PSScriptRoot
$frameworkFolder = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
if (-not (Test-Path -LiteralPath (Join-Path $frameworkFolder 'PresentationFramework.dll'))) {
    throw 'Install the .NET Framework 4.8 Developer Pack to build Still Calendar.'
}
$sdkLine = (& dotnet --list-sdks | Select-Object -Last 1)
if (-not $sdkLine) { throw 'Install a .NET SDK to rebuild the application. Running the built EXE does not require the SDK.' }
$sdkVersion = $sdkLine.Split(' ')[0]
$sdkBase = $sdkLine.Substring($sdkLine.IndexOf('[') + 1).TrimEnd(']')
$compiler = Join-Path $sdkBase "$sdkVersion/Roslyn/bincore/csc.dll"
$buildFolder = Join-Path $projectFolder 'desktop'
$iconPath = Join-Path $buildFolder 'app.ico'
if (-not (Test-Path -LiteralPath $iconPath)) {
    Add-Type -AssemblyName System.Drawing
    $bitmap = New-Object System.Drawing.Bitmap 64, 64
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::FromArgb(40, 92, 73))
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(245, 248, 239)), 5
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.DrawLine($pen, 20, 26, 20, 46)
    $graphics.DrawLine($pen, 32, 17, 32, 46)
    $graphics.DrawLine($pen, 44, 33, 44, 46)
    $icon = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $output = [System.IO.File]::Create($iconPath)
    $icon.Save($output)
    $output.Dispose(); $icon.Dispose(); $pen.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
$references = @(
    'mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Xaml.dll',
    'System.Runtime.Serialization.dll', 'System.Security.dll',
    'PresentationFramework.dll', 'PresentationCore.dll', 'WindowsBase.dll'
) | ForEach-Object { '/reference:' + (Join-Path $frameworkFolder $_) }
$sourceFiles = Get-ChildItem -LiteralPath $buildFolder -File -Filter '*.cs' | Sort-Object Name
$appSources = @($sourceFiles | Where-Object Name -NotLike '*Tests.cs' | Select-Object -ExpandProperty FullName)
$testSources = @($sourceFiles | Select-Object -ExpandProperty FullName)
$common = @('/nologo', '/noconfig', '/nostdlib+', '/optimize+', '/deterministic+', '/platform:anycpu', '/langversion:latest', '/codepage:65001') + $references
$resources = @("/win32manifest:$(Join-Path $buildFolder 'app.manifest')", "/win32icon:$iconPath", "/resource:$iconPath,StillCalendar.app.ico")
$outputFolder = if ($Stage) { Join-Path $buildFolder 'build' } else { $projectFolder }
New-Item -ItemType Directory -Path $outputFolder -Force | Out-Null
$appOutput = Join-Path $outputFolder 'Still Calendar.exe'
& dotnet $compiler @common @resources @appSources '/target:winexe' "/out:$appOutput"
if ($LASTEXITCODE -ne 0) { throw 'Desktop compilation failed.' }
$testOutput = Join-Path $buildFolder 'StillCalendar.Tests.exe'
& dotnet $compiler @common @resources @testSources '/define:CALENDAR_DEVELOPMENT' '/target:exe' "/out:$testOutput"
if ($LASTEXITCODE -ne 0) { throw 'Test runner compilation failed.' }
if ($Stage) {
    Copy-Item -LiteralPath (Join-Path $projectFolder 'Still Calendar.exe.config') -Destination $outputFolder -Force
}
Write-Output "Built: $appOutput"
