[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string] $GamePath
)

$ErrorActionPreference = 'Stop'
$plugin = 'LoadoutCamera'
$version = '1.3.1'
$game = (Resolve-Path -LiteralPath $GamePath).Path
$managed = Join-Path $game 'NuclearOption_Data\Managed'
$core = Join-Path $game 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot "src\$plugin.cs"
$instructions = Join-Path $PSScriptRoot 'package\README.txt'
$build = Join-Path $PSScriptRoot 'build'
$dll = Join-Path $build "$plugin.dll"
$package = Join-Path $build "Nuclear-Option-$plugin-$version.zip"
$entryName = "BepInEx/plugins/$plugin/$plugin.dll"

# Compile against the player's local installation. Never copy those assemblies.
$assemblies = @(
    'mscorlib', 'System', 'System.Core', 'netstandard', 'Assembly-CSharp',
    'Mirage', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.UI', 'Unity.TextMeshPro', 'UnityEngine.ParticleSystemModule',
    'UnityEngine.UIModule', 'UnityEngine.UIElementsModule', 'UnityEngine.TextRenderingModule', 'UnityEngine.InputLegacyModule'
)
$refs = @($assemblies | ForEach-Object { Join-Path $managed "$_.dll" })
$refs += @( (Join-Path $core 'BepInEx.dll'), (Join-Path $core '0Harmony.dll') )
foreach ($file in @($source, $instructions, $csc) + $refs) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file missing at $file" }
}
if (!(Get-Content -LiteralPath $source -Raw).Contains('"' + $version + '"')) {
    throw 'The version in the plugin source must match the build script.'
}
[void][IO.Directory]::CreateDirectory($build)
$compilerRefs = @($refs | ForEach-Object { "/reference:$_" })
& $csc /noconfig /nologo /target:library /nostdlib+ /optimize+ "/out:$dll" @compilerRefs $source
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stream = [IO.File]::Open($package, [IO.FileMode]::Create)
try {
    $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $dll, $entryName)
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $instructions, 'README.txt')
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }

$check = [IO.Compression.ZipFile]::OpenRead($package)
try {
    if ($check.Entries.Count -ne 2 -or !$check.GetEntry('README.txt')) { throw 'Unexpected ZIP contents' }
    $entry = $check.GetEntry($entryName).Open()
    try { $actual = (Get-FileHash -InputStream $entry -Algorithm SHA256).Hash }
    finally { $entry.Dispose() }
    if ($actual -ne (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash) {
        throw 'Packaged DLL did not match the compiled DLL.'
    }
} finally { $check.Dispose() }
Write-Output "Built $package"
Write-Output "DLL SHA256 $actual"
