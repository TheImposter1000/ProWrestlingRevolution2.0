# Repair the local Worker Contracts XAML Designer after a malformed or stale
# local file. Run while Visual Studio is closed, from any working directory.
# Every replaced file is backed up outside the Git working tree first.
[CmdletBinding()]
param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$repository = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$backupBase = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "PWR-RepairBackups"
$backupPath = Join-Path $backupBase ("Contracts-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
$files = @(
    "PWR/Views/WorkerContractEditorView.xaml",
    "PWR/Views/WorkerContractEditorView.xaml.cs",
    "PWR/Views/WorkerContractSelectionView.xaml",
    "PWR/Views/WorkerContractSelectionView.xaml.cs"
)

Push-Location $repository
try {
    $gitRoot = (& git rev-parse --show-toplevel 2>&1)
    if ($LASTEXITCODE -ne 0) {
        throw "Git is unavailable or the script is not inside a Git checkout."
    }
    $expectedRoot = [IO.Path]::GetFullPath($repository).TrimEnd('\', '/')
    $actualRoot = [IO.Path]::GetFullPath([string]$gitRoot).TrimEnd('\', '/')
    if (-not [string]::Equals($expectedRoot, $actualRoot,
        [StringComparison]::OrdinalIgnoreCase)) {
        throw "Unexpected Git root: $actualRoot"
    }

    New-Item -ItemType Directory -Path $backupPath -Force | Out-Null
    foreach ($file in $files) {
        $source = Join-Path $repository $file
        if (Test-Path -LiteralPath $source) {
            $destination = Join-Path $backupPath $file
            New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
            Copy-Item -LiteralPath $source -Destination $destination -Force
        }
    }
    Write-Host "Backed up local Contracts files to: $backupPath"

    & git fetch origin main
    if ($LASTEXITCODE -ne 0) {
        throw "Could not fetch origin/main. Your existing files and backups are preserved."
    }

    & git restore --source=origin/main --worktree -- $files
    if ($LASTEXITCODE -ne 0) {
        throw "Could not restore the Contracts files. Backups are in $backupPath"
    }

    foreach ($file in $files | Where-Object { $_.EndsWith(".xaml") }) {
        $source = Join-Path $repository $file
        try {
            [xml]$document = Get-Content -LiteralPath $source -Raw
        }
        catch {
            throw "The restored XAML is malformed: $file. $($_.Exception.Message)"
        }
    }
    Write-Host "Both Contracts XAML files have valid XML structure."

    foreach ($folder in @("PWR/obj", "PWR/bin", "Tests/obj", "Tests/bin")) {
        $buildFolder = Join-Path $repository $folder
        if (Test-Path -LiteralPath $buildFolder) {
            Remove-Item -LiteralPath $buildFolder -Recurse -Force
        }
    }
    Write-Host "Cleared old .NET build and XAML-generated files."

    if (-not $SkipBuild) {
        & dotnet build "PWR/PWR.csproj" --configuration Debug
        if ($LASTEXITCODE -ne 0) {
            throw "The local build still failed. Inspect the first compiler error above."
        }
    }

    Write-Host "Contracts repair complete. Reopen Visual Studio and the XAML Designer."
    Write-Host "Your original local Contracts files are preserved at: $backupPath"
}
finally {
    Pop-Location
}
