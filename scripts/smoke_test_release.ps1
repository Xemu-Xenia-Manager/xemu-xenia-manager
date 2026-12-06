param(
    [Parameter(Mandatory = $true)]
    [string[]]$ArchivePaths
)

$ErrorActionPreference = "Stop"
$testRoot = Join-Path ([System.IO.Path]::GetTempPath()) "xemu-release-smoke-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $testRoot | Out-Null

function Get-ProcessesForPath {
    param([string]$Path)

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    return @(
        Get-Process -ErrorAction SilentlyContinue | Where-Object {
            $_.Path -and [string]::Equals($_.Path, $fullPath, [System.StringComparison]::OrdinalIgnoreCase)
        }
    )
}

function Test-ExecutableLaunch {
    param(
        [string]$Directory,
        [string]$LaunchName,
        [string]$TargetName,
        [string]$PackageName
    )

    $launchPath = Join-Path $Directory $LaunchName
    $targetPath = Join-Path $Directory $TargetName
    if (-not (Test-Path -LiteralPath $launchPath) -or -not (Test-Path -LiteralPath $targetPath)) {
        throw "Missing $LaunchName or $TargetName in $Directory."
    }

    $priorTargetIds = @(Get-ProcessesForPath -Path $targetPath | ForEach-Object { $_.Id })
    $trackedProcesses = [System.Collections.Generic.List[object]]::new()

    try {
        $launcher = Start-Process -FilePath $launchPath -WorkingDirectory $Directory -PassThru
        $trackedProcesses.Add([PSCustomObject]@{ Id = $launcher.Id; Path = $launchPath })

        if ($LaunchName -in @("XeniaManager.exe", "XeniaManager.BigScreen.exe")) {
            if (-not $launcher.WaitForExit(15000)) {
                throw "$LaunchName did not exit after forwarding to $TargetName."
            }

            $launcher.Refresh()
            if ($launcher.ExitCode -ne 0) {
                throw "$LaunchName exited with code $($launcher.ExitCode)."
            }
        }

        $deadline = (Get-Date).AddSeconds(20)
        $targetProcesses = @()
        do {
            $targetProcesses = @(
                Get-ProcessesForPath -Path $targetPath | Where-Object {
                    $priorTargetIds -notcontains $_.Id
                }
            )
            if ($targetProcesses.Count -eq 0) {
                Start-Sleep -Milliseconds 500
            }
        } while ($targetProcesses.Count -eq 0 -and (Get-Date) -lt $deadline)

        if ($targetProcesses.Count -eq 0) {
            throw "$LaunchName did not start $TargetName from $PackageName."
        }

        $targetProcess = $targetProcesses[0]
        $trackedProcesses.Add([PSCustomObject]@{ Id = $targetProcess.Id; Path = $targetPath })
        Start-Sleep -Seconds 3
        if ($null -eq (Get-Process -Id $targetProcess.Id -ErrorAction SilentlyContinue)) {
            throw "$TargetName exited during its startup smoke test in $PackageName."
        }

        Write-Host "Passed: $LaunchName started $TargetName from $PackageName."
    }
    finally {
        $newTargetProcesses = @(
            Get-ProcessesForPath -Path $targetPath | Where-Object {
                $priorTargetIds -notcontains $_.Id
            }
        )
        foreach ($process in $newTargetProcesses) {
            $trackedProcesses.Add([PSCustomObject]@{ Id = $process.Id; Path = $targetPath })
        }

        $stoppedIds = [System.Collections.Generic.HashSet[int]]::new()
        foreach ($trackedProcess in $trackedProcesses) {
            if (-not $stoppedIds.Add([int]$trackedProcess.Id)) {
                continue
            }

            $process = Get-Process -Id $trackedProcess.Id -ErrorAction SilentlyContinue
            if ($process -and $process.Path -and
                [string]::Equals($process.Path, $trackedProcess.Path, [System.StringComparison]::OrdinalIgnoreCase)) {
                Stop-Process -Id $trackedProcess.Id -Force -ErrorAction SilentlyContinue
                if (-not $process.WaitForExit(10000)) {
                    throw "Smoke-test process $($trackedProcess.Id) did not exit during cleanup."
                }
            }
        }
    }
}

try {
    foreach ($archivePath in $ArchivePaths) {
        $archive = (Resolve-Path -LiteralPath $archivePath).Path
        $packageName = [System.IO.Path]::GetFileNameWithoutExtension($archive)
        $directory = Join-Path $testRoot $packageName
        Expand-Archive -LiteralPath $archive -DestinationPath $directory

        foreach ($requiredFile in @(
            "LICENSE",
            "xboxd_final.json",
            "LICENSES\xemu-project\LICENSE",
            "LICENSES\xemu-project\COPYING",
            "LICENSES\xemu-project\COPYING.LIB"
        )) {
            if (-not (Test-Path -LiteralPath (Join-Path $directory $requiredFile) -PathType Leaf)) {
                throw "Missing $requiredFile in $packageName."
            }
        }

        $launchCases = @(
            @{ LaunchName = "xemu-xenia-manager.exe"; TargetName = "xemu-xenia-manager.exe" },
            @{ LaunchName = "xemu-xenia-manager-bigscreen.exe"; TargetName = "xemu-xenia-manager-bigscreen.exe" },
            @{ LaunchName = "XeniaManager.exe"; TargetName = "xemu-xenia-manager.exe" },
            @{ LaunchName = "XeniaManager.BigScreen.exe"; TargetName = "xemu-xenia-manager-bigscreen.exe" }
        )

        foreach ($launchCase in $launchCases) {
            Test-ExecutableLaunch `
                -Directory $directory `
                -LaunchName $launchCase.LaunchName `
                -TargetName $launchCase.TargetName `
                -PackageName $packageName
        }
    }
}
finally {
    if (Test-Path -LiteralPath $testRoot) {
        Remove-Item -LiteralPath $testRoot -Recurse -Force
    }
}
