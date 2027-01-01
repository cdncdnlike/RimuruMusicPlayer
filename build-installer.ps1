param(
    [string] $OutputDirectory = "artifacts\publish-win-x64"
)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $project = [xml](Get-Content -LiteralPath 'RimuruMusicPlayer\RimuruMusicPlayer.csproj' -Raw)
    $version = $project.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1 -ExpandProperty Version
    if (!$version) { throw 'Could not read <Version> from RimuruMusicPlayer.csproj.' }

    $publishDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    & (Join-Path $PSScriptRoot 'build-exe.ps1') -OutputDirectory $publishDir
    if ($LASTEXITCODE) { throw 'Application publish failed.' }

    $iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    if (!$iscc) {
        $candidates = @(
            "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
        )
        $iscc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
    if (!$iscc) { throw 'Inno Setup 7 is required. Install it from https://jrsoftware.org/isinfo.php.' }

    $script = Join-Path $PSScriptRoot 'installer\RimuruMusicPlayer.iss'
    $outputDir = Join-Path $PSScriptRoot 'artifacts'
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
    & $iscc "/DAppVersion=$version" "/DPublishDir=$publishDir" "/O$outputDir" $script
    if ($LASTEXITCODE) { throw 'Inno Setup compilation failed.' }

    $setup = Join-Path $outputDir "RimuruMusicPlayer-Setup-$version-win-x64.exe"
    if (!(Test-Path -LiteralPath $setup)) { throw "Setup executable was not created: $setup" }
    Write-Host "Ready: $setup"
} finally {
    Pop-Location
}
