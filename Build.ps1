#Requires -Version 5.1
<#
.SYNOPSIS
    Compile CI-22B Cricket using the assemblies in a local Nuclear Option installation.
.DESCRIPTION
    No downloads, game launch or installation. Only the bin folder in this
    checkout receives output. Run on 64-bit Windows with BepInEx 5 installed.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$GameDir)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$game = (Get-Item -LiteralPath $GameDir).FullName
$managed = Join-Path $game 'NuclearOption_Data\Managed'
$core = Join-Path $game 'BepInEx\core'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler is required.'
}
$gameReferences = @(
    'mscorlib'
    'netstandard'
    'System'
    'System.Core'
    'Assembly-CSharp'
    'UnityEngine'
    'UnityEngine.CoreModule'
    'UnityEngine.ScreenCaptureModule'
    'UnityEngine.ImageConversionModule'
    'UnityEngine.PhysicsModule'
    'UnityEngine.UI'
    'UnityEngine.UIModule'
    'UnityEngine.IMGUIModule'
    'Unity.TextMeshPro'
    'Mirage'
    'Rewired_Core'
    'UniTask'
    'com.rlabrecque.steamworks.net'
    'UnityEngine.AudioModule'
    'UnityEngine.TextRenderingModule'
    'UnityEngine.InputLegacyModule'
    'UnityEngine.AssetBundleModule'
)
$loaderReferences = @('BepInEx', '0Harmony')
$references = @(
    foreach ($name in $gameReferences) { Join-Path $managed "$name.dll" }
    foreach ($name in $loaderReferences) { Join-Path $core "$name.dll" }
)
$referenceArgs = foreach ($path in $references) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing reference $path. Check the game folder, game version and BepInEx installation."
    }
    "/reference:$path"
}
$resourceArgs = @()
$assets = @(
    @('Finishes.cfb', 'CI-22B.Finishes', '6c9c810576ae31086267e1f2a2d27787042be66f6018fa279d21ae3eb7d77c83'),
    @('Surfaces.cim', 'CI-22B.Surfaces', 'd3cf58f581ba07ae54aebd0156bb006a6e3c6f3a3c52f0e5a3f8cee2d4c8a555')
)
foreach ($entry in $assets) {
    $path = Join-Path $PSScriptRoot ('resources\' + $entry[0])
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($path)
    try {
        $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
    } finally {
        $stream.Dispose()
        $sha.Dispose()
    }
    if ($hash -ne $entry[2]) {
        throw "Unexpected resource data for $($entry[0]). Check the checkout or update the resource hash."
    }
    $resourceArgs += "/resource:$path,$($entry[1])"
}

$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | ForEach-Object FullName)
if ($sources.Count -eq 0) { throw 'Missing C# sources.' }
$bin = Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($bin)
$output = Join-Path $bin 'CI-22B.dll'
& $compiler /nologo /noconfig /nostdlib+ /optimize+ /warnaserror+ /target:library "/out:$output" @referenceArgs @resourceArgs @sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
Write-Output "Built $output"
