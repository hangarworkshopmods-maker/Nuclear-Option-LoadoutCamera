[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string] $GamePath
)

$ErrorActionPreference = 'Stop'
$plugin = 'LoadoutCamera'
$version = '1.5.0'
$game = (Resolve-Path -LiteralPath $GamePath).Path
$managed = Join-Path $game 'NuclearOption_Data\Managed'
$core = Join-Path $game 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot "src\$plugin.cs"
$build = Join-Path $PSScriptRoot 'build'
$dll = Join-Path $build "$plugin.dll"

# Compile against the player's local installation. Never copy those assemblies.
$assemblies = @(
    'mscorlib', 'System', 'System.Core', 'netstandard', 'Assembly-CSharp',
    'Mirage', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.UI', 'Unity.TextMeshPro', 'UnityEngine.ParticleSystemModule',
    'UnityEngine.UIModule', 'UnityEngine.UIElementsModule', 'UnityEngine.TextRenderingModule', 'UnityEngine.InputLegacyModule'
)
$refs = @($assemblies | ForEach-Object { Join-Path $managed "$_.dll" })
$refs += @( (Join-Path $core 'BepInEx.dll'), (Join-Path $core '0Harmony.dll') )
foreach ($file in @($source, $csc) + $refs) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file missing at $file" }
}
if (!(Get-Content -LiteralPath $source -Raw).Contains('"' + $version + '"')) {
    throw 'The version in the plugin source must match the build script.'
}
[void][IO.Directory]::CreateDirectory($build)
$compilerRefs = @($refs | ForEach-Object { "/reference:$_" })
& $csc /noconfig /nologo /target:library /nostdlib+ /optimize+ "/out:$dll" @compilerRefs $source
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

Write-Output "Built $dll"
Write-Output "DLL SHA256 $((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)"
