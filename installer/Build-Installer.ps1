param(
    [ValidatePattern('^\d{1,3}\.\d{1,3}\.\d{1,5}$')]
    [string]$Version = '1.0.0',
    [string]$DotNet = 'dotnet',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$versionParts = [version]$Version
if ($versionParts.Major -gt 255 -or $versionParts.Minor -gt 255 -or $versionParts.Build -gt 65535) {
    throw 'Windows Installer versions must be between 0.0.0 and 255.255.65535.'
}

$repository = Split-Path -Parent $PSScriptRoot
if (!$OutputDirectory) {
    $OutputDirectory = Join-Path $repository 'artifacts\installer-win-x64'
}

$workspace = Join-Path $env:TEMP 'LoomyNotesInstallerBuild'
$published = Join-Path $workspace 'publish'
$packageOutput = Join-Path $workspace 'package'
$appBuild = Join-Path $workspace 'app-build'
$licenseText = Join-Path $repository 'LICENSE'
$licenseRtf = Join-Path $workspace 'License.rtf'
$runtimeNotices = Join-Path $workspace 'DotNetNotices.txt'
New-Item -ItemType Directory -Path $workspace, $OutputDirectory -Force | Out-Null

$license = [IO.File]::ReadAllText($licenseText).TrimEnd().Replace('\', '\\').Replace('{', '\{').Replace('}', '\}')
$license = $license -replace '\r?\n', ('\par ' + [Environment]::NewLine)
$rtf = '{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs20 ' + $license + '}'
[IO.File]::WriteAllText($licenseRtf, $rtf, [Text.Encoding]::ASCII)

& $DotNet publish (Join-Path $repository 'LoomyNotes.csproj') -c Release -r win-x64 --self-contained true `
    --artifacts-path $appBuild -o $published "-p:Version=$Version" `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None
if ($LASTEXITCODE -ne 0) {
    throw "LoomyNotes publish failed with exit code $LASTEXITCODE."
}

$assets = Get-Content -LiteralPath (Join-Path $appBuild 'obj\LoomyNotes\project.assets.json') -Raw | ConvertFrom-Json
$runtimePacks = @($assets.project.frameworks.PSObject.Properties.Value.downloadDependencies | Where-Object {
    $_.name -in @('Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.WindowsDesktop.App.Runtime.win-x64')
})
if ($runtimePacks.Count -ne 2) {
    throw 'Could not find both .NET runtime packs in the publish assets.'
}
$notices = foreach ($pack in $runtimePacks) {
    $packageVersion = (($pack.version -replace '^\[', '').Split(',')[0]).Trim()
    $packagePath = "$($pack.name.ToLowerInvariant())\$packageVersion"
    $directory = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object {
        Join-Path $_ $packagePath
    } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    if (!$directory) { throw "Could not find the restored runtime pack $($pack.name)." }
    Get-ChildItem -LiteralPath $directory -File | Where-Object { $_.Name -match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$' } |
        ForEach-Object { "$($pack.name) $packageVersion $($_.Name)" + [Environment]::NewLine + [IO.File]::ReadAllText($_.FullName) }
}
[IO.File]::WriteAllText($runtimeNotices, ($notices -join ([Environment]::NewLine * 2)))

$app = Join-Path $published 'LoomyNotes.exe'
$icon = Join-Path $repository 'Assets\Sidebar.ico'
& $DotNet build (Join-Path $PSScriptRoot 'LoomyNotes.Installer.wixproj') -c Release -o $packageOutput `
    "-p:BaseIntermediateOutputPath=$workspace/wix-obj/" "-p:AppVersion=$Version" "-p:AppExecutable=$app" `
    "-p:AppIcon=$icon" "-p:LicenseText=$licenseText" "-p:LicenseRtf=$licenseRtf" "-p:RuntimeNotices=$runtimeNotices"
if ($LASTEXITCODE -ne 0) {
    throw "Installer build failed with exit code $LASTEXITCODE."
}

$packageName = "LoomyNotes-$Version-win-x64.msi"
$destination = Join-Path $OutputDirectory $packageName
Copy-Item -LiteralPath (Join-Path $packageOutput $packageName) -Destination $destination
Get-Item -LiteralPath $destination
