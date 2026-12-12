param(
    [Parameter(Mandatory)][string]$WixBin,
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$wix = (Resolve-Path -LiteralPath $WixBin).Path
$publish = (Resolve-Path -LiteralPath $PublishDirectory).Path
$version = ([xml](Get-Content -LiteralPath "$PSScriptRoot/PanelDeck.Desktop/PanelDeck.Desktop.csproj" -Raw)).Project.PropertyGroup.Version
# Resolve against the caller's PowerShell location, even after Set-Location.
$out = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)).FullName
$work = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ("PanelDeck-msi-" + [guid]::NewGuid()))).FullName
try {
    $files = Join-Path $work 'files.wxs'
    & "$wix/heat.exe" dir $publish -nologo -cg PublishedFiles -dr INSTALLFOLDER -ag -sreg -scom -sfrag -srd -var var.PublishDir -out $files
    if ($LASTEXITCODE) { throw '生成 MSI 文件清单失败' }
    $xml = [xml](Get-Content -LiteralPath $files -Raw -Encoding UTF8)
    $launcher = $xml.SelectNodes("//*[local-name()='File']") | Where-Object { $_.GetAttribute('Source') -eq '$(var.PublishDir)\PanelDeck.Launcher.exe' }
    if (!$launcher) { throw '发行目录缺少 PanelDeck.Launcher.exe' }
    $shortcut = $xml.CreateElement('Shortcut', $xml.DocumentElement.NamespaceURI)
    foreach ($pair in @{Id='StartMenuShortcut'; Name='PanelDeck 曜屏'; Directory='ProgramMenuFolder'; WorkingDirectory='INSTALLFOLDER'; Advertise='yes'}.GetEnumerator()) {
        $shortcut.SetAttribute($pair.Key, $pair.Value)
    }
    [void]$launcher.AppendChild($shortcut)
    $xml.Save($files)
    $icon = Join-Path $PSScriptRoot 'PanelDeck.Desktop/Assets/paneldeck.ico'
    & "$wix/candle.exe" -nologo -arch x64 "-dPublishDir=$publish" "-dProductVersion=$version" "-dAppIcon=$icon" -out "$work\" "$PSScriptRoot/installer/PanelDeck.wxs" $files
    if ($LASTEXITCODE) { throw '编译 MSI 失败' }
    $msi = Join-Path $out "PanelDeck-PC-$version-x64.msi"
    & "$wix/light.exe" -nologo -ext WixUIExtension -cultures:zh-cn -spdb -out $msi "$work/PanelDeck.wixobj" "$work/files.wixobj"
    if ($LASTEXITCODE) { throw '生成 MSI 安装包失败' }
    Write-Output $msi
} finally {
    if ([IO.Path]::GetDirectoryName($work) -eq [IO.Path]::GetTempPath().TrimEnd('\') -and [IO.Path]::GetFileName($work) -match '^PanelDeck-msi-[0-9a-f-]{36}$') {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
