# Repair invalid local WPF XAML without discarding unrelated valid edits.
# Run with Visual Studio closed from the same checkout opened in Visual Studio.
[CmdletBinding()]
param([switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$backup = Join-Path ([Environment]::GetFolderPath("MyDocuments")) ("PWR-RepairBackups\Xaml-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
$report = Join-Path $backup "repair-report.txt"
$buildLog = Join-Path $backup "build-output.txt"
New-Item -ItemType Directory -Path $backup -Force | Out-Null
Push-Location $repo
try {
    $gitRoot = (& git rev-parse --show-toplevel 2>&1)
    if ($LASTEXITCODE -ne 0) { throw "This folder is not a Git checkout: $repo" }
    $gitRoot = ([string]$gitRoot).Trim()
    if ([IO.Path]::GetFullPath($gitRoot).TrimEnd('\') -ne [IO.Path]::GetFullPath($repo).TrimEnd('\')) {
        throw "Script and active Git checkout differ. Script: $repo. Git: $gitRoot"
    }
    $project = Join-Path $repo "PWR/PWR.csproj"
    if (-not (Test-Path $project)) { throw "PWR.csproj not found in $repo" }
    "Working checkout: $repo" | Tee-Object -FilePath $report
    "Project: $project" | Tee-Object -FilePath $report -Append
    "HEAD: $(& git rev-parse HEAD)" | Tee-Object -FilePath $report -Append

    & git fetch origin main
    if ($LASTEXITCODE -ne 0) { throw "Could not fetch origin/main. No source files were changed." }

    # Detect broken XML across all game XAML, not just the two Contracts views.
    $broken = @()
    $allXaml = @(Get-ChildItem (Join-Path $repo "PWR") -Recurse -Filter "*.xaml" -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
    foreach ($file in $allXaml) {
        try {
            $settings = [System.Xml.XmlReaderSettings]::new()
            $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
            $reader = [System.Xml.XmlReader]::Create($file.FullName, $settings)
            try { while ($reader.Read()) {} } finally { $reader.Dispose() }
        } catch {
            $relative = $file.FullName.Substring($repo.Length + 1).Replace('\','/')
            $broken += $relative
            "INVALID XML: $relative : $($_.Exception.Message)" |
                Tee-Object -FilePath $report -Append
        }
    }

    foreach ($relative in $broken) {
        $local = Join-Path $repo $relative
        $destination = Join-Path $backup $relative
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath $local -Destination $destination -Force
        & git cat-file -e "origin/main:$relative" 2>$null
        if ($LASTEXITCODE -ne 0) {
            "Cannot restore $relative because it is not tracked on origin/main." |
                Tee-Object -FilePath $report -Append
            continue
        }
        & git restore --source=origin/main --worktree -- $relative
        if ($LASTEXITCODE -ne 0) { throw "Restore failed: $relative" }
        [xml]$parsed = Get-Content -LiteralPath $local -Raw
        "RESTORED: $relative" | Tee-Object -FilePath $report -Append
    }

    if ($broken.Count -eq 0) {
        "All $($allXaml.Count) local XAML files are structurally valid XML." |
            Tee-Object -FilePath $report -Append
    }

    # Remove only generated build state, never user source or Access databases.
    foreach ($folder in @("PWR/obj", "PWR/bin", "Tests/obj", "Tests/bin")) {
        $target = Join-Path $repo $folder
        if (Test-Path -LiteralPath $target) {
            Remove-Item -LiteralPath $target -Recurse -Force
        }
    }

    if (-not $SkipBuild) {
        & dotnet build $project --configuration Debug --nologo *> $buildLog
        $exitCode = $LASTEXITCODE
        Get-Content -LiteralPath $buildLog | Select-Object -Last 35 | ForEach-Object { Write-Host $_ }
        if ($exitCode -ne 0) {
            Write-Warning "Build failed. Diagnostic log: $buildLog"
            Get-Content -LiteralPath $buildLog |
                Select-String -Pattern 'error (CS|MC|XDG|XLS|MSB|NETSDK)[0-9]+|error :|error [A-Z]+[0-9]+' |
                Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
            exit $exitCode
        }
    }
    Write-Host "Repair completed. Backups and report: $backup"
    Write-Host "IMPORTANT: Verify that the project open in Visual Studio is $project"
} finally { Pop-Location }
