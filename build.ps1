[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$buildDir = Join-Path $root '.build'
$distDir = Join-Path $root 'dist'
$assetDir = Join-Path $root 'assets'

if (-not (Test-Path $buildDir)) { New-Item -ItemType Directory -Path $buildDir -Force | Out-Null }
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir -Force | Out-Null }

$cscCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw '未找到 .NET Framework 4.x 自带的 csc.exe。请在 Windows 10/11 上运行本脚本。' }

$common = @('/nologo', '/platform:anycpu32bitpreferred', '/optimize+', '/debug-', '/warn:4', '/codepage:65001', '/utf8output')
$coreSources = @(Get-ChildItem (Join-Path $root 'src\FuCi.Core') -Filter '*.cs' | ForEach-Object { $_.FullName })
$nounDictionary = Join-Path $assetDir 'noun-dictionary.tsv.gz'
if (-not (Test-Path $nounDictionary)) { throw 'Missing assets/noun-dictionary.tsv.gz. Run tools/make-noun-dictionary.py first.' }
$nounDictionaryResource = "/resource:$nounDictionary,FuCi.Core.NounLexicon.tsv.gz"
$coreReferences = @('/r:System.dll', '/r:System.Core.dll', '/r:System.IO.Compression.dll', '/r:System.Xml.dll')

if (-not $SkipTests) {
    Write-Output '== Building core tests =='
    $testSources = $coreSources + @(Join-Path $root 'src\FuCi.Tests\Program.cs')
    $testExe = Join-Path $buildDir 'FuCi.Tests.exe'
    & $csc @common '/target:exe' @coreReferences $nounDictionaryResource "/out:$testExe" @testSources
    if ($LASTEXITCODE -ne 0) { throw "Core test build failed ($LASTEXITCODE)." }
    $fixtureSource = Join-Path $root 'src\FuCi.Tests\Fixtures'
    $fixtureTarget = Join-Path $buildDir 'Fixtures'
    if (Test-Path $fixtureTarget) { Remove-Item -Recurse -Force $fixtureTarget }
    if (Test-Path $fixtureSource) { Copy-Item -Recurse -Force $fixtureSource $fixtureTarget }
    Write-Output '== Running core tests (a couple of minutes) =='
    & $testExe all
    if ($LASTEXITCODE -ne 0) { throw "Core tests failed ($LASTEXITCODE)." }

    Write-Output '== Building and running poster rendering tests =='
    $posterSources = $coreSources + @(Join-Path $root 'src\FuCi.Desktop\Theme.cs') `
        + @(Get-ChildItem (Join-Path $root 'src\FuCi.Desktop\Posters') -Filter '*.cs' | ForEach-Object { $_.FullName }) `
        + @(Join-Path $root 'src\FuCi.PosterTests\Program.cs')
    $posterExe = Join-Path $buildDir 'FuCi.PosterTests.exe'
    & $csc @common '/target:exe' @coreReferences '/r:System.Drawing.dll' '/r:System.Windows.Forms.dll' `
        $nounDictionaryResource "/out:$posterExe" @posterSources
    if ($LASTEXITCODE -ne 0) { throw "Poster test build failed ($LASTEXITCODE)." }
    & $posterExe
    if ($LASTEXITCODE -ne 0) { throw "Poster tests failed ($LASTEXITCODE)." }
}

Write-Output '== Building desktop executable =='
$desktopSources = @(Get-ChildItem (Join-Path $root 'src\FuCi.Desktop') -Recurse -Filter '*.cs' | ForEach-Object { $_.FullName })
$allDesktopSources = $coreSources + $desktopSources
$icon = Join-Path $assetDir 'fuchi.ico'
$manifest = Join-Path $root 'src\FuCi.Desktop\app.manifest'
$outputName = '浮辞-现代诗生成器.exe'
$output = Join-Path $distDir $outputName

& $csc @common '/target:winexe' @coreReferences '/r:System.Drawing.dll' '/r:System.Windows.Forms.dll' `
    "/win32icon:$icon" "/win32manifest:$manifest" "/resource:$icon,FuCi.Desktop.fuchi.ico" $nounDictionaryResource "/out:$output" @allDesktopSources
if ($LASTEXITCODE -ne 0) { throw "Desktop build failed ($LASTEXITCODE)." }

$file = Get-Item $output
$hash = (Get-FileHash -Algorithm SHA256 $output).Hash
# ASCII-only checksum file avoids any ANSI/UTF-8 confusion on older PowerShell/Notepad.
[System.IO.File]::WriteAllText((Join-Path $distDir 'SHA256SUMS.txt'), $hash + "`r`n", [System.Text.Encoding]::ASCII)
Write-Output ("Built: {0}" -f $file.FullName)
Write-Output ("Size: {0:N0} bytes" -f $file.Length)
Write-Output ("SHA-256: {0}" -f $hash)
