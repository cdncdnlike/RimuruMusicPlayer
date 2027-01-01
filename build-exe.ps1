param([string] $OutputDirectory = "bin\win-x64")

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$oldTemp, $oldTmp = $env:TEMP, $env:TMP
try {
    $tools = Join-Path $PSScriptRoot '.vs\rimuru-build'
    $env:TEMP = $env:TMP = (New-Item -ItemType Directory -Force -Path "$PSScriptRoot\obj\temp").FullName
    if (Test-Path -LiteralPath "$tools\build-x64.ps1") {
        # This workstation has a project-local MSVC and Windows SDK.
        & (Get-Process -Id $PID).Path -NoProfile -File "$tools\build-x64.ps1"
    } else {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        $msbuild = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find 'MSBuild\Current\Bin\amd64\MSBuild.exe' | Select-Object -First 1
        if (!$msbuild) { throw 'MSVC and the Windows SDK are required to build BassAudioEngine.' }
        & $msbuild 'BassAudioEngine\BassAudioEngine.vcxproj' /nologo /p:Configuration=Release /p:Platform=x64 "/p:SolutionDir=$PSScriptRoot\" /v:minimal
    }
    if ($LASTEXITCODE) { throw 'Build failed.' }

    $out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    dotnet publish RimuruMusicPlayer\RimuruMusicPlayer.csproj -c Release -r win-x64 -p:Platform=x64 -p:LiquidGlassBuild=true -p:BaseOutputPath=obj/output/ -o $out
    if ($LASTEXITCODE) { throw 'EXE publish failed.' }
    foreach ($name in 'RimuruMusicPlayer.exe','RimuruMusicPlayer.pri','BassAudioEngine.dll','LiquidGlassWinUI.dll','CustomEffectRuntimeNative.dll','Microsoft.WindowsAppRuntime.Insights.Resource.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $out $name))) { throw "Missing runtime file: $name" }
    }
    Write-Host "Ready: $out\RimuruMusicPlayer.exe"
} finally {
    $env:TEMP, $env:TMP = $oldTemp, $oldTmp
    Pop-Location
}
