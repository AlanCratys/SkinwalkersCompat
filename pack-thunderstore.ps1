param(
    [string]$GameDir = "D:\STEAM\steamapps\common\Lethal Company",
    [string]$BepInExCoreDir = "$env:APPDATA\com.kesomannen.gale\lethal-company\profiles\PURE\BepInEx\core"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$manifestPath = Join-Path $root "thunderstore\manifest.json"
$iconPath = Join-Path $root "thunderstore\icon.png"
$readmePath = Join-Path $root "README.md"
$changelogPath = Join-Path $root "CHANGELOG.md"
$licensePath = Join-Path $root "LICENSE"

# 1. Validate manifest.json
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
if ($manifest.name -notmatch '^[a-zA-Z0-9_]+$') {
    throw "Invalid Thunderstore package name '$($manifest.name)': only letters, digits, and underscores are allowed."
}
if ($manifest.version_number -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid SemVer version_number '$($manifest.version_number)'."
}
if ($manifest.description.Length -gt 250) {
    throw "Description exceeds 250 characters ($($manifest.description.Length))."
}

# 2. Validate icon.png (must be exactly 256x256 PNG)
if (-not (Test-Path $iconPath)) {
    throw "Missing thunderstore\icon.png"
}
Add-Type -AssemblyName System.Drawing
$img = [System.Drawing.Image]::FromFile($iconPath)
try {
    if ($img.Width -ne 256 -or $img.Height -ne 256) {
        throw "icon.png must be exactly 256x256 pixels, got $($img.Width)x$($img.Height)."
    }
} finally {
    $img.Dispose()
}

# 3. Build Release DLL
dotnet build (Join-Path $root "OptimizedSkinwalkers.csproj") -c Release "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed."
}

$dllPath = Join-Path $root "bin\Release\netstandard2.1\ALAN_TEAM.SkinwalkersCompat.dll"
if (-not (Test-Path $dllPath)) {
    throw "Built DLL not found at $dllPath"
}

# 4. Stage Thunderstore package directory
$distDir = Join-Path $root "dist"
$stageDir = Join-Path $distDir "stage"
$pluginDir = Join-Path $stageDir "BepInEx\plugins\$($manifest.name)"

if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null

Copy-Item $manifestPath (Join-Path $stageDir "manifest.json")
Copy-Item $iconPath (Join-Path $stageDir "icon.png")
Copy-Item $readmePath (Join-Path $stageDir "README.md")
Copy-Item $changelogPath (Join-Path $stageDir "CHANGELOG.md")
Copy-Item $licensePath (Join-Path $stageDir "LICENSE")
Copy-Item $dllPath (Join-Path $pluginDir "ALAN_TEAM.SkinwalkersCompat.dll")
Copy-Item (Join-Path $root 'NOTICE.md') $stageDir
$source = Join-Path $stageDir 'Source'
New-Item -ItemType Directory -Path (Join-Path $source 'scripts') -Force | Out-Null
Get-ChildItem (Join-Path $root 'scripts') -File -Filter '*.cs' | Copy-Item -Destination (Join-Path $source 'scripts')
foreach ($file in 'OptimizedSkinwalkersPlugin.cs','OptimizedSkinwalkers.csproj','NuGet.Config','thunderstore.toml','pack-thunderstore.ps1','NOTICE.md','LICENSE','README.md','CHANGELOG.md') {
    Copy-Item (Join-Path $root $file) $source
}
New-Item -ItemType Directory -Path (Join-Path $source 'thunderstore') -Force | Out-Null
Copy-Item $manifestPath,$iconPath (Join-Path $source 'thunderstore')

# 5. Create Zip archive with POSIX forward slashes (required by Thunderstore Linux validator)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipName = "$($manifest.name)-$($manifest.version_number).zip"
$zipPath = Join-Path $distDir $zipName
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

$zipArchive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $stageRootLen = $stageDir.TrimEnd('\').Length + 1
    Get-ChildItem -Path $stageDir -Recurse -File | ForEach-Object {
        $entryName = $_.FullName.Substring($stageRootLen).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zipArchive, $_.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $zipArchive.Dispose()
}
Remove-Item -Recurse -Force $stageDir

Write-Host "Thunderstore package created: $zipPath" -ForegroundColor Green
