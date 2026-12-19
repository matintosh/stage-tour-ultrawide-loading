# Builds the mod the way people download it and packs it for Thunderstore into dist\thunderstore. Doesn't touch the game's folder.
# Needs a .NET SDK (6 or newer) on the PATH, and the game with BepInEx started at least once (see README.md).
$ErrorActionPreference = 'Stop'
$project = 'src\UltrawideLoading.csproj'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem, System.Drawing
Set-Location $PSScriptRoot
$manifest = Get-Content -Raw package\manifest.json | ConvertFrom-Json
$name = $manifest.name; $version = $manifest.version_number
$out = "$PSScriptRoot\dist\build"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet build $project -t:Rebuild -c Release -p:Deploy=false "-p:OutDir=$out\" --disable-build-servers -nologo -v q
if ($LASTEXITCODE) { throw 'The build failed' }

# What must not be in a download: test switches, paths from this PC, another version number.
$text = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes("$out\$name.dll")).Replace("`0", '')
foreach ($bad in 'ultrawide-preview', '\[preview\]', '[A-Z]:\\(dev|Users)\\') { if ($text -match $bad) { throw "$name.dll holds '$($Matches[0])'" } }
if (-not $text.Contains($version)) { throw "$name.dll isn't version $version, as package\manifest.json says" }

# The parts of README.md between these marks are for GitHub only: pictures and how to build.
$readme = [regex]::Replace([IO.File]::ReadAllText("$PSScriptRoot\README.md"), '(?s)<!-- github -->.*?<!-- /github -->\r?\n(\r?\n)?', '').TrimEnd() + "`n"
[IO.File]::WriteAllText("$out\README.md", $readme, (New-Object Text.UTF8Encoding $false))
$icon = [Drawing.Image]::FromFile("$PSScriptRoot\package\icon.png"); $size = "$($icon.Width)x$($icon.Height)"; $icon.Dispose()
if ($size -ne '256x256') { throw "icon.png is $size" }
if ($manifest.description.Length -gt 250) { throw 'The description is longer than 250 characters' }

$files = [ordered]@{
  'manifest.json' = 'package\manifest.json'; 'icon.png' = 'package\icon.png'
  'README.md' = 'dist\build\README.md'; 'CHANGELOG.md' = 'CHANGELOG.md'; 'LICENSE' = 'LICENSE'
  "BepInEx/plugins/$name/$name.dll" = "dist\build\$name.dll"
}
$zip = "$PSScriptRoot\dist\thunderstore\$name-$version.zip"
New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
if (Test-Path $zip) { Remove-Item $zip }
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
foreach ($entry in $files.Keys) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, "$PSScriptRoot\$($files[$entry])", $entry) }
$archive.Dispose()
"$zip ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"
$files.Keys | ForEach-Object { "   $_" }
