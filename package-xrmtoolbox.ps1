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
$pluginName = "DynamicTouch.RecordCounter"
$dependencyDirectory = Join-Path $pluginDirectory $pluginName

[xml]$manifest = Get-Content -LiteralPath $nuspecPath -Raw
$packageId = $manifest.package.metadata.id
$packageVersion = [version]$manifest.package.metadata.version
if ($packageId -ine $pluginName) { throw "Keep the existing XrmToolBox package ID: $pluginName." }

dotnet restore $pluginProject
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

dotnet build $pluginProject --configuration $Configuration --framework net48 --no-restore
if ($LASTEXITCODE -ne 0) { throw "The XrmToolBox project did not build." }

$pluginAssembly = Join-Path $buildOutput "$pluginName.dll"
if (-not (Test-Path $pluginAssembly)) { throw "Plugin assembly not found: $pluginAssembly" }
$assembly = [System.Reflection.AssemblyName]::GetAssemblyName($pluginAssembly)
$assemblyVersion = $assembly.Version
$revision = [Math]::Max(0, $packageVersion.Revision)
$expectedAssemblyVersion = [version]::new($packageVersion.Major, $packageVersion.Minor, $packageVersion.Build, $revision)
if ($assembly.Name -cne $pluginName -or $assemblyVersion -ne $expectedAssemblyVersion) {
    throw "Expected $pluginName assembly version $expectedAssemblyVersion, found $($assembly.FullName)."
}
$iconSource = Join-Path $repoRoot "assets\records-by-owner-v2.png"
if (-not (Test-Path $iconSource)) { throw "Package icon not found." }
if (-not (Test-Path (Join-Path $repoRoot "LICENSE"))) { throw "License file not found." }

if (Test-Path $stageDirectory) { Remove-Item $stageDirectory -Recurse -Force }
New-Item $pluginDirectory -ItemType Directory -Force | Out-Null
Copy-Item $pluginAssembly $pluginDirectory
New-Item $dependencyDirectory -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $buildOutput "DynamicTouch.RecordsByOwner.dll") $dependencyDirectory
Copy-Item $iconSource (Join-Path $stageDirectory "icon.png")
Copy-Item (Join-Path $repoRoot "README.md") (Join-Path $stageDirectory "README.md")
Copy-Item (Join-Path $repoRoot "LICENSE") (Join-Path $stageDirectory "LICENSE.txt")

New-Item $artifactDirectory -ItemType Directory -Force | Out-Null
dotnet pack $pluginProject --configuration $Configuration --no-build --output $artifactDirectory `
    "-p:NuspecFile=$nuspecPath" "-p:NuspecBasePath=$stageDirectory"
if ($LASTEXITCODE -ne 0) { throw "NuGet package creation failed." }

# NuGet omits a zero revision from the package filename.
$versionFields = if ($revision -eq 0) { 3 } else { 4 }
$packagePath = Join-Path $artifactDirectory "$packageId.$($expectedAssemblyVersion.ToString($versionFields)).nupkg"
$archive = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    $requiredEntries = @(
        "icon.png"
        "README.md"
        "LICENSE.txt"
        "lib/net48/Plugins/$pluginName.dll"
        "lib/net48/Plugins/$pluginName/DynamicTouch.RecordsByOwner.dll"
    )
    foreach ($entry in $requiredEntries) {
        if (-not $archive.GetEntry($entry)) { throw "Package is missing $entry." }
    }
}
finally {
    $archive.Dispose()
}

Write-Host "XrmToolBox package created and verified: $packagePath"
