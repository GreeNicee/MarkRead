param(
  [Parameter(Mandatory)][string]$Compiler,
  [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version = '0.3.0',
  [switch]$Verify
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/.."
$compiler = (Resolve-Path $Compiler).Path
Set-Location $root
$build = New-Item -ItemType Directory -Force "artifacts/packaging/$Version-$([Guid]::NewGuid().ToString('N'))"
$out = New-Item -ItemType Directory -Force "artifacts/releases/$Version"
$base = "MarkRead-$Version-win-x64"
$zip = Join-Path $out "$base-Portable.zip"
$setup = Join-Path $out "$base-Setup.exe"
if ((Test-Path $zip) -or (Test-Path $setup)) { throw 'Refusing to overwrite an existing release.' }
$payload = Join-Path $build.FullName 'payload'
dotnet publish src/MarkRead/MarkRead.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $payload --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE) { throw 'Self-contained publish failed' }
if (-not (Test-Path "$payload/coreclr.dll")) { throw 'Missing runtime' }
if ((Get-Item "$payload/MarkRead.exe").VersionInfo.ProductVersion -notmatch ("^" + [regex]::Escape($Version) + "(\+|$)")) { throw 'Executable and package versions differ' }
$runtime = (Get-Content "$payload/MarkRead.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks |
  Where-Object name -eq 'Microsoft.NETCore.App'
if (-not $runtime.version) { throw 'Missing bundled framework metadata' }
$packages = (dotnet nuget locals global-packages --list) -replace '^[^:]+:\s*',''
$runtimePackage = Join-Path $packages "microsoft.netcore.app.runtime.win-x64/$($runtime.version)"
foreach ($notice in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT') {
  Copy-Item -LiteralPath (Join-Path $runtimePackage $notice) -Destination (Join-Path "$payload/licenses" "DotNet-$notice")
}
$manifest = Join-Path $build.FullName 'uninstall.nsh'
$entries = foreach ($file in Get-ChildItem -LiteralPath $payload -Recurse -File) {
  $relative = $file.FullName.Substring($payload.Length+1)
  if ($relative -notmatch '^[A-Za-z0-9._\\-]+$') { throw "Unsupported manifest path: $relative" }
  'Delete "$INSTDIR\' + $relative + '"'
}
$entries += foreach ($folder in Get-ChildItem -LiteralPath $payload -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending) {
  'RMDir "$INSTDIR\' + $folder.FullName.Substring($payload.Length+1) + '"'
}
$entries | Set-Content -LiteralPath $manifest -Encoding ascii
function Check-Launch([string]$Directory,[switch]$Portable) {
  $oldProfile = $env:MARKREAD_CONFIG_HOME
  $profilePath = if ($Portable) { Join-Path $Directory 'Data' } else { Join-Path $build.FullName 'test-profile' }
  New-Item -ItemType Directory -Force $profilePath | Out-Null
  $env:MARKREAD_CONFIG_HOME = if ($Portable) { $null } else { $profilePath }
  $config = Join-Path $profilePath 'settings.json'
  '{"Theme":"Dark","Network":"Offline","FontSize":18}' | Set-Content $config
  $document = Join-Path $profilePath 'package-check.md'
  '# Local package verification' | Set-Content $document
  $p = Start-Process -FilePath "$Directory/MarkRead.exe" -ArgumentList @('--no-activate',('"' + $document + '"')) -WindowStyle Hidden -PassThru
  try {
    for ($i=0; $i -lt 65; $i++) {
      Start-Sleep -Milliseconds 100
      $p.Refresh()
      if ($p.HasExited -or $p.MainWindowTitle.StartsWith('package-check.md')) { break }
    }
    if ($p.HasExited -or -not $p.MainWindowTitle.StartsWith('package-check.md')) { throw 'Published executable did not open fixture' }
  } finally {
    $env:MARKREAD_CONFIG_HOME = $oldProfile
    if (-not $p.HasExited) { if (-not $p.CloseMainWindow() -or -not $p.WaitForExit(5000)) {throw 'Could not close the packaging test window'} }
  }
  if ($p.ExitCode) { throw 'Published executable exited unsuccessfully' }
  if (-not (Get-Content -LiteralPath $config -Raw | ConvertFrom-Json).Window) { throw 'Expected profile did not save window state' }
  "PASS executable opened Markdown: $Directory"
}
function Compile([string]$target,[string]$testDirectory='') {
  $defines = @("/DVERSION=$Version","/DOUTPUT=$target","/DPAYLOAD=$payload","/DUNINSTALL_MANIFEST=$manifest")
  if ($testDirectory) { $defines += "/DSMOKE_DIR=$testDirectory" }
  & $compiler /V2 @defines "$PSScriptRoot/MarkRead.nsi"
  if ($LASTEXITCODE -or -not (Test-Path -LiteralPath $target)) { throw 'NSIS compile failed' }
}
if ($Verify) {
  $testInstall = Join-Path $build.FullName 'test-install'
  $testSetup = Join-Path $build.FullName 'test-setup.exe'
  Compile $testSetup $testInstall
  $p = Start-Process -FilePath $testSetup -ArgumentList '/S' -WindowStyle Hidden -PassThru -Wait
  if ($p.ExitCode -or -not (Test-Path "$testInstall/MarkRead.exe") -or -not (Test-Path "$testInstall/coreclr.dll")) { throw 'Install smoke failed' }
  Check-Launch $testInstall
  'sentinel' | Set-Content "$testInstall/user-file.txt"
  $p = Start-Process -FilePath "$testInstall/Uninstall.exe" -ArgumentList '/S' -WindowStyle Hidden -PassThru -Wait
  if ($p.ExitCode -or (Test-Path "$testInstall/MarkRead.exe") -or -not (Test-Path "$testInstall/user-file.txt")) { throw 'Uninstall smoke failed' }
  'PASS no-registry NSIS install/uninstall and user-file preservation'
}
$stageSetup = Join-Path $build.FullName "$base-Setup.exe"
Compile $stageSetup
New-Item -ItemType File -Path "$payload/portable.flag" | Out-Null
$stageZip = Join-Path $build.FullName "$base-Portable.zip"
Compress-Archive -Path "$payload/*" -DestinationPath $stageZip -CompressionLevel Optimal
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($stageZip)
try {
  foreach ($required in 'MarkRead.exe','coreclr.dll','portable.flag') {
    if (-not $archive.GetEntry($required)) { throw "ZIP missing $required" }
  }
} finally { $archive.Dispose() }
if ($Verify) {
  $extracted = Join-Path $build.FullName 'extracted-portable'
  Expand-Archive -LiteralPath $stageZip -DestinationPath $extracted
  Check-Launch $extracted -Portable
}
Copy-Item -LiteralPath $stageZip,$stageSetup -Destination $out.FullName
Get-FileHash -LiteralPath $zip,$setup | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
  Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
$notes = "$PSScriptRoot/Release-$Version.md"
if (Test-Path -LiteralPath $notes) { Copy-Item -LiteralPath $notes -Destination (Join-Path $out 'RELEASE-NOTES.md') }
Get-Item -LiteralPath $zip,$setup | Select-Object Name,Length
