$ErrorActionPreference = 'Stop'
$TestDir = $PSScriptRoot
$Root = Split-Path -Parent $TestDir
$OutDir = Join-Path $TestDir 'bin'
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

$Csc = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'
if (-not (Test-Path -LiteralPath $Csc)) {
    # Fallback: try to find csc.exe via dotnet
    $Csc = (Get-Command csc.exe -ErrorAction SilentlyContinue).Source
    if (-not $Csc) {
        throw "Cannot find csc.exe. Install Visual Studio 2022 or ensure csc.exe is on PATH."
    }
}

$Refs = @(
    "$Root\packages\BepInEx.BaseLib.5.4.20\lib\net35\BepInEx.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.Assembly-CSharp.2021.9.17\lib\net46\Assembly-CSharp.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.CoreModule.2019.4.9\lib\net46\UnityEngine.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.CoreModule.2019.4.9\lib\net46\UnityEngine.CoreModule.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.IMGUIModule.2019.4.9\lib\net46\UnityEngine.IMGUIModule.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.ImageConversionModule.2019.4.9\lib\net46\UnityEngine.ImageConversionModule.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.InputLegacyModule.2019.4.9\lib\net46\UnityEngine.InputLegacyModule.dll",
    "$Root\packages\IllusionLibs.KoikatsuSunshine.UnityEngine.UIModule.2019.4.9\lib\net46\UnityEngine.UIModule.dll"
)

foreach ($Ref in $Refs) {
    if (-not (Test-Path -LiteralPath $Ref)) {
        throw "Missing reference: $Ref`nRun: nuget install packages.config -OutputDirectory packages (from project root)"
    }
}

# BitBlt test sources: local modified files + shared unchanged files from parent
$Sources = @(
    # Modified for BitBlt test
    "$TestDir\KKS_TransparentBackground.cs",
    "$TestDir\WindowController.cs",
    "$TestDir\DwmApi.cs",
    # Shared unchanged from parent project
    "$Root\TransparentUI.cs",
    "$Root\ConfigurationManagerAttributes.cs",
    "$Root\Kirurobo\UniWinApi.cs",
    "$Root\Kirurobo\WinApi.cs",
    "$Root\Kirurobo\BoolPropertyAttribute.cs",
    "$Root\Kirurobo\ReadOnlyAttribute.cs"
)

foreach ($Src in $Sources) {
    if (-not (Test-Path -LiteralPath $Src)) {
        throw "Missing source: $Src"
    }
}

$RefArgs = $Refs | ForEach-Object { "/reference:$_" }
$Out = Join-Path $OutDir 'KKS_TransparentBackground.dll'
Write-Output "Building BitBlt test version..."
Write-Output "Output: $Out"
& $Csc /nologo /target:library /platform:x64 /optimize+ /debug:portable /langversion:latest /out:$Out @RefArgs @Sources
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}
Write-Output ""
Write-Output "=== BUILD SUCCESS ==="
Write-Output "DLL: $Out"
Write-Output ""
Write-Output "Next steps:"
Write-Output "1. Copy '$Out' to your KKS install: BepInEx\plugins\"
Write-Output "2. Edit CharaStudio_Data\boot.config, add: force-d3d11-bitblt-model=1"
Write-Output "3. Launch CharaStudio.exe"
Write-Output "4. Click 'Transparent BG' button (bottom-right)"
Write-Output "5. Check BepInEx\LogOutput.log for diagnostics"
