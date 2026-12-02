[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot
$pluginProject = Join-Path $repoRoot "DynamicTouch.RecordsByOwner.XrmToolBox\DynamicTouch.RecordsByOwner.XrmToolBox.csproj"
$nuspecPath = Join-Path $repoRoot "DynamicTouch.RecordsByOwner.XrmToolBox\DynamicTouch.RecordsByOwner.XrmToolBox.nuspec"
$buildOutput = Join-Path $repoRoot "DynamicTouch.RecordsByOwner.XrmToolBox\bin\$Configuration\net48"
$artifactDirectory = Join-Path $repoRoot "artifacts"
$stageDirectory = Join-Path $artifactDirectory "xrmtoolbox-package"
$pluginDirectory = Join-Path $stageDirectory "Plugins"
$dependencyDirectory = Join-Path $pluginDirectory "DynamicTouch.RecordsByOwner.XrmToolBox"

dotnet restore $pluginProject
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

dotnet build $pluginProject --configuration $Configuration --framework net48 --no-restore
if ($LASTEXITCODE -ne 0) { throw "The XrmToolBox project did not build." }

$pluginAssembly = Join-Path $buildOutput "DynamicTouch.RecordsByOwner.XrmToolBox.dll"
if (-not (Test-Path $pluginAssembly)) { throw "Plugin assembly not found: $pluginAssembly" }
if (-not (Test-Path (Join-Path $repoRoot "assets\records-by-owner.png"))) { throw "Package icon not found." }
if (-not (Test-Path (Join-Path $repoRoot "LICENSE"))) { throw "License file not found." }

if (Test-Path $stageDirectory) { Remove-Item $stageDirectory -Recurse -Force }
New-Item $pluginDirectory -ItemType Directory -Force | Out-Null
Copy-Item $pluginAssembly $pluginDirectory
New-Item $dependencyDirectory -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $buildOutput "DynamicTouch.RecordsByOwner.dll") $dependencyDirectory
Copy-Item (Join-Path $repoRoot "assets\records-by-owner.png") (Join-Path $stageDirectory "icon.png")
Copy-Item (Join-Path $repoRoot "LICENSE") (Join-Path $stageDirectory "LICENSE")

New-Item $artifactDirectory -ItemType Directory -Force | Out-Null
dotnet pack $pluginProject --configuration $Configuration --no-build --output $artifactDirectory `
    "-p:NuspecFile=$nuspecPath" "-p:NuspecBasePath=$stageDirectory"
if ($LASTEXITCODE -ne 0) { throw "NuGet package creation failed." }

Write-Host "XrmToolBox package created in $artifactDirectory"
