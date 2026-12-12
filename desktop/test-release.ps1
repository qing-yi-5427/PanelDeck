#requires -Version 7.0
# Inspect locally built packages without installing on Windows or contacting a phone.
param(
    [Parameter(Mandatory)][string]$Apk,
    [Parameter(Mandatory)][string]$PreviousApk,
    [Parameter(Mandatory)][string]$BuildTools,
    [Parameter(Mandatory)][string]$Msi,
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'MSI extraction and hidden-window checks require Windows.' }
$Apk = (Resolve-Path -LiteralPath $Apk).ProviderPath
$PreviousApk = (Resolve-Path -LiteralPath $PreviousApk).ProviderPath
$BuildTools = (Resolve-Path -LiteralPath $BuildTools).ProviderPath
$Msi = (Resolve-Path -LiteralPath $Msi).ProviderPath
$PublishDirectory = (Resolve-Path -LiteralPath $PublishDirectory).ProviderPath
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw 'Choose a new output directory for isolated verification.' }
if ($out.StartsWith($PublishDirectory.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The verification directory must be outside the publish directory.'
}
foreach ($file in @($Apk, $PreviousApk, $Msi, "$BuildTools/apksigner.bat", "$BuildTools/aapt2.exe", "$BuildTools/zipalign.exe")) {
    if (![IO.File]::Exists($file)) { throw "Missing package or Android SDK tool: $file" }
}
$version = ([xml](Get-Content -LiteralPath "$PSScriptRoot/PanelDeck.Desktop/PanelDeck.Desktop.csproj" -Raw)).Project.PropertyGroup.Version

function Read-PanelApk([string]$Path) {
    $cert = & "$BuildTools/apksigner.bat" verify --print-certs $Path
    if ($LASTEXITCODE) { throw "APK signature verification failed: $Path" }
    $signers = @($cert | ForEach-Object {
        if ($_ -match '^Signer #\d+ certificate SHA-256 digest:\s+([a-f0-9]{64})\s*$') { $Matches[1] }
    } | Sort-Object)
    if (!$signers.Count) { throw 'Unable to determine APK signers' }
    $info = @(& "$BuildTools/aapt2.exe" dump badging $Path)
    $package = @($info -cmatch '^package: ')
    if ($LASTEXITCODE -or $package.Count -ne 1 -or $package[0] -cnotmatch "^package: name='com\.paneldeck\.aida' versionCode='(\d+)' versionName='([^']+)'") {
        throw 'Unexpected Android application ID or version metadata'
    }
    [pscustomobject]@{ Signers = $signers -join ','; Code = [long]$Matches[1]; Version = $Matches[2]
        Debug = [bool]($info -match '^application-debuggable') }
}

# Relative names are case sensitive on Android. Keep that constraint on Windows too.
function Get-PanelFileHashes([string]$Root, [switch]$Source) {
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($file in Get-ChildItem -LiteralPath $Root -File -Recurse -Force) {
        # The only source exclusion is the documentation ignored by app/build.gradle.
        if ($Source -and $file.Extension -eq '.md') { continue }
        $name = [IO.Path]::GetRelativePath($Root, $file.FullName).Replace('\', '/')
        $hashes.Add($name, (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)
    }
    if (!$hashes.Count) { throw "No files found under $Root" }
    return $hashes
}

function Assert-PanelHashes([string]$Label, $Expected, $Actual) {
    $differences = @(
        foreach ($name in $Expected.Keys) {
            if (!$Actual.ContainsKey($name)) { "missing $name" }
            elseif ($Expected[$name] -cne $Actual[$name]) { "SHA-256 differs $name" }
        }
        foreach ($name in $Actual.Keys) {
            if (!$Expected.ContainsKey($name)) { "unexpected $name" }
        }
    )
    if ($differences.Count) { throw "$Label inventory mismatch: $($differences -join ', ')" }
}

function Get-PanelApkAssets([string]$Path) {
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -notmatch '^assets[/\\]' -or !$entry.Name) { continue }
            if (!$entry.FullName.StartsWith('assets/', [StringComparison]::Ordinal)) {
                throw "Invalid APK asset path: $($entry.FullName)"
            }
            # Strip exactly one prefix. themes/assets/x is stored as assets/assets/x.
            $name = $entry.FullName.Substring('assets/'.Length)
            if ($hashes.ContainsKey($name)) { throw "Duplicate APK asset: $name" }
            $stream = $entry.Open()
            try { $hashes.Add($name, (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash) }
            finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    return $hashes
}

function Get-PanelEmbeddedThumbnails([string]$Path) {
    # Read the managed resources from the PE without loading or executing app code.
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $stream = [IO.File]::OpenRead($Path)
    try {
        $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $resources = $pe.GetSectionData($pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress)
            $prefix = 'PanelDeck.Themes.'
            foreach ($handle in $metadata.ManifestResources) {
                $resource = $metadata.GetManifestResource($handle)
                $name = $metadata.GetString($resource.Name)
                if (!$name.StartsWith($prefix, [StringComparison]::Ordinal)) { continue }
                if (!$resource.Implementation.IsNil) { throw "Expected embedded thumbnail: $name" }
                # Each embedded resource begins with a four-byte length.
                $reader = $resources.GetReader($resource.Offset, $resources.Length - $resource.Offset)
                $size = $reader.ReadInt32()
                $image = [IO.MemoryStream]::new($reader.ReadBytes($size))
                try { $hashes.Add($name.Substring($prefix.Length), (Get-FileHash -InputStream $image -Algorithm SHA256).Hash) }
                finally { $image.Dispose() }
            }
        } finally { $pe.Dispose() }
    } finally { $stream.Dispose() }
    return $hashes
}

function Assert-PanelAssets([string]$Desktop, [string]$Payload, [string]$ApkPath) {
    $shared = Get-PanelFileHashes (Join-Path $Desktop '../themes') -Source
    $thumbs = Get-PanelFileHashes (Join-Path $Desktop 'PanelDeck.Desktop/Assets/Themes') -Source
    $catalog = Get-Content -LiteralPath (Join-Path $Desktop 'theme-catalog.json') -Raw | ConvertFrom-Json
    $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($theme in $catalog) {
        $name = $theme.id + '.png'
        if (!$names.Add($name) -or !$thumbs.ContainsKey($name)) { throw "Missing or duplicate catalog thumbnail: $name" }
    }
    if ($names.Count -ne $thumbs.Count) { throw 'Unexpected thumbnail file outside the theme catalog' }

    Assert-PanelHashes 'MSI panel/' $shared (Get-PanelFileHashes (Join-Path $Payload 'panel'))
    Assert-PanelHashes 'MSI embedded thumbnails' $thumbs (Get-PanelEmbeddedThumbnails (Join-Path $Payload 'PanelDeck.dll'))
    $apkFiles = Get-PanelApkAssets $ApkPath
    $apkThumbs = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($name in $thumbs.Keys) {
        if ($shared.ContainsKey($name)) { throw "Source asset collides with Android thumbnail: $name" }
        if ($apkFiles.ContainsKey($name)) {
            $apkThumbs.Add($name, $apkFiles[$name])
            [void]$apkFiles.Remove($name)
        }
    }
    Assert-PanelHashes 'APK thumbnails' $thumbs $apkThumbs
    Assert-PanelHashes 'APK assets/' $shared $apkFiles
    "PASS $($shared.Count) shared files and $($thumbs.Count) thumbnails match source, MSI and APK by path and SHA-256"
}

$old = Read-PanelApk $PreviousApk
$new = Read-PanelApk $Apk
if ($new.Signers -ne $old.Signers) { throw 'APK signer changed. Investigate the upgrade path before delivery.' }
if ($new.Code -le $old.Code) { throw 'APK versionCode must be higher than the previous release' }
if ($new.Debug -or $new.Version -ne $version) { throw 'Debuggable APK or Android/Windows version mismatch' }
& "$BuildTools/zipalign.exe" -c 4 $Apk
if ($LASTEXITCODE) { throw 'APK alignment failed' }
"PASS release APK $($old.Version) ($($old.Code)) -> $version ($($new.Code)), application ID, signer continuity and alignment"

$target = Join-Path $out 'admin'
$log = Join-Path $out 'extract.log'
[void][IO.Directory]::CreateDirectory($out)
$proc = Start-Process -WindowStyle Hidden -FilePath "$env:SystemRoot/System32/msiexec.exe" -ArgumentList @(
    '/a', ('"{0}"' -f $Msi), ('TARGETDIR="{0}"' -f $target), '/qn', '/norestart', '/log', ('"{0}"' -f $log)
) -PassThru -Wait
if ($proc.ExitCode) { throw "MSI extraction failed ($($proc.ExitCode)), see $log" }
$payload = Join-Path $target 'PanelDeck'
$files = Get-PanelFileHashes $PublishDirectory
$extracted = Get-PanelFileHashes $target
# Administrative extraction adds the MSI database beside the application directory.
[void]$extracted.Remove([IO.Path]::GetFileName($Msi))
$expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($name in $files.Keys) { $expected.Add("PanelDeck/$name", $files[$name]) }
Assert-PanelHashes 'MSI vs publish' $expected $extracted
$exe = Get-Item -LiteralPath (Join-Path $payload 'PanelDeck.exe')
if ($exe.VersionInfo.ProductVersion.Split('+')[0] -ne $version) { throw 'Packaged PC version mismatch' }
"PASS MSI $version, $($files.Count) files and SHA-256 digests match publish directory"

Assert-PanelAssets $PSScriptRoot $payload $Apk

$ui = Join-Path $out 'ui'
$render = Start-Process -WindowStyle Hidden -FilePath $exe.FullName -ArgumentList '--render-ui', ('"{0}"' -f $ui) -PassThru
if (!$render.WaitForExit(60000)) {
    $render.Kill()
    throw 'Hidden-window check timed out'
}
$check = Join-Path $ui 'runtime-checks.txt'
if ($render.ExitCode -or !(Select-String -LiteralPath $check -Pattern '^PASS ' -Quiet)) { throw 'Hidden-window check failed' }
Get-Content -LiteralPath $check
@($Apk,$Msi) | ForEach-Object { '{0}  {1}' -f (Get-FileHash -LiteralPath $_).Hash,[IO.Path]::GetFileName($_) } |
    Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding utf8NoBOM
