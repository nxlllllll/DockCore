# Run from a detached GitLab MR checkout. Keep both checkouts outside the runner's source tree.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Changed', 'Full')][string] $Scope)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = $env:CI_MERGE_REQUEST_DIFF_BASE_SHA
$head = $env:CI_COMMIT_SHA
$target = $env:CI_MERGE_REQUEST_TARGET_BRANCH_NAME
$source = $env:CI_MERGE_REQUEST_SOURCE_BRANCH_NAME
$directory = Join-Path $PWD.Path "artifacts/mutations/sdk-$($Scope.ToLowerInvariant())"
New-Item -ItemType Directory -Path $directory | Out-Null
$timer = [Diagnostics.Stopwatch]::StartNew()
$comparison = [ordered]@{
    module = 'DockCore.Sdk'
    engine = 'Mutato'
    scope = $Scope
    base = $base
    head = $head
    target = $target
    source = $source
    pipeline = $env:CI_PIPELINE_ID
    job = $env:CI_JOB_ID
    status = 'Failed'
}

function Assert-CurrentPair {
    $refs = @(git ls-remote --exit-code origin "refs/heads/$target" "refs/heads/$source")
    if ($refs -cnotcontains "$base`trefs/heads/$target" -or $refs -cnotcontains "$head`trefs/heads/$source") {
        throw 'MR revisions are stale. Update the branch and use a pipeline for the current pair.'
    }
}

function Export-Revision([string] $Revision, [string] $Destination) {
    $links = git ls-tree -r $Revision | Where-Object { $_ -match '^(120000|160000) ' }
    if ($links) { throw 'Cannot reproduce symlinks or submodules in an isolated ZIP export.' }
    $zip = "$Destination.zip"
    git archive --format=zip "--output=$zip" $Revision
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $Destination)
}

function Invoke-Mutato {
    # The .NET 10 apphost must also start on runners with only .NET 11.
    $previousRollForward = $env:DOTNET_ROLL_FORWARD
    try {
        $env:DOTNET_ROLL_FORWARD = 'Major'
        & $engine @args
    }
    finally {
        $env:DOTNET_ROLL_FORWARD = $previousRollForward
    }
}

function Invoke-Scan([string] $Side, [string] $Revision, [string[]] $Files) {
    $output = Join-Path $directory $Side
    New-Item -ItemType Directory -Path $output | Out-Null
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $run = [ordered]@{
        module = 'DockCore.Sdk'
        engine = 'Mutato'
        version = $version
        scope = $Scope
        revision = $Revision
        pipeline = $env:CI_PIPELINE_ID
        job = $env:CI_JOB_ID
        status = 'Failed'
        files = $Files
    }
    Push-Location -LiteralPath (Join-Path $workspace $Side)
    try {
        if ($Scope -eq 'Changed' -and !$Files.Count) {
            $run.status = 'NoSelection'
            return $run
        }

        $run.sdk = dotnet --version
        $options = @(
            '--project', 'sdk/DockCore.Sdk/DockCore.Sdk.csproj'
            '--test-project', 'tests/DockCore.Tests/DockCore.Tests.csproj'
            '--configuration', 'Release', '--workers', '1'
            '--guard-removal', '--no-precompile', '--recheck', '--no-history', '--plain'
        )
        if ($Scope -eq 'Changed') {
            # Mutato treats --files as globs, with commas and colons carrying extra meaning.
            $names = @(Get-ChildItem -LiteralPath 'sdk/DockCore.Sdk' -Recurse -File -Filter '*.cs' -Name |
                ForEach-Object { [IO.Path]::GetFileName($_) })
            foreach ($file in $Files) {
                $name = [IO.Path]::GetFileName($file)
                if ($name -cnotmatch '^[A-Za-z0-9_.-]+\.cs\z' -or @($names -eq $name).Count -ne 1) {
                    throw "Ambiguous or unsupported Mutato selector: $file"
                }
                $options += @('--files', $name)
            }
        }
        $run.options = $options
        $report = Join-Path $output 'mutation.json'
        Invoke-Mutato @options --json $report --no-html | Out-Host
        $data = Get-Content -Raw -LiteralPath $report | ConvertFrom-Json -AsHashtable
        if ($data.files -isnot [Collections.IDictionary]) { throw 'Invalid Mutato report.' }

        $run.count = 0
        foreach ($entry in $data.files.GetEnumerator()) {
            if ($entry.Value.mutants -isnot [array]) { throw 'Missing mutant list.' }
            $absolute = [IO.Path]::GetFullPath($entry.Key, $PWD.Path)
            $path = [IO.Path]::GetRelativePath($PWD.Path, $absolute).Replace('\', '/')
            if ($path -cnotlike 'sdk/DockCore.Sdk/*.cs' -or !(Test-Path -LiteralPath $absolute -PathType Leaf) -or
                ($Scope -eq 'Changed' -and $path -cnotin $Files)) {
                throw "Unexpected source in Mutato report: $path"
            }
            $run.count += $entry.Value.mutants.Count
        }
        $run.sha256 = (Get-FileHash -LiteralPath $report).Hash
        $run.status = if ($run.count) { 'Complete' } else { 'Empty' }
        Write-Host "SDK $Scope $Side - $($run.status), $($run.count) mutants"
        return $run
    }
    finally {
        Pop-Location
        $run.elapsedSeconds = [Math]::Round($clock.Elapsed.TotalSeconds, 2)
        $run | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$output/run.json" -Encoding utf8NoBOM
    }
}

$workspace = $null
try {
    if ($env:CI_MERGE_REQUEST_EVENT_TYPE -cne 'detached' -or !$env:CI_PROJECT_ID -or
        $env:CI_MERGE_REQUEST_PROJECT_ID -cne $env:CI_PROJECT_ID -or
        $env:CI_MERGE_REQUEST_SOURCE_PROJECT_ID -cne $env:CI_PROJECT_ID -or
        $head -cnotmatch '^[0-9a-f]{40}$' -or $base -cnotmatch '^[0-9a-f]{40}$' -or
        $head -cne (git rev-parse --verify HEAD) -or (git merge-base $base $head) -cne $base) {
        throw 'Expected an up-to-date detached same-project MR pipeline.'
    }
    git check-ref-format "refs/heads/$target"
    git check-ref-format "refs/heads/$source"
    Assert-CurrentPair

    $workspace = [IO.Directory]::CreateTempSubdirectory('dockcore-sdk-').FullName
    Export-Revision $base "$workspace/base"
    Export-Revision $head "$workspace/head"
    $plan = @{ base = @(); head = @(); unmapped = @() }
    if ($Scope -eq 'Changed') {
        $roots = @('sdk/DockCore.Sdk', 'tests/DockCore.Tests', 'contracts/sdui')
        $paths = @(git diff --no-renames --name-only $base $head -- @roots)
        if ($paths -like '"*') { throw 'Unsupported quoted path in mutation scope.' }
        $selection = @{
            BaseRoot = "$workspace/base"
            HeadRoot = "$workspace/head"
            ChangedPaths = $paths
        }
        $plan = & "$PSScriptRoot/Get-SdkMutationScope.ps1" @selection
        $comparison.changedPaths = $paths
    }
    $comparison.selection = $plan

    if ($Scope -eq 'Full' -or $plan.base.Count -or $plan.head.Count) {
        # The target may predate the tool. Install the MR pin once without editing either manifest.
        $manifest = Get-Content -Raw -LiteralPath "$workspace/head/.config/dotnet-tools.json" | ConvertFrom-Json
        $expected = $manifest.tools.mutato.version
        if ($expected -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a pinned Mutato version.' }
        dotnet tool install mutato --tool-path "$workspace/tools" --allow-roll-forward --version $expected
        $engine = Join-Path $workspace 'tools/mutato'
        $version = Invoke-Mutato --version
        if (($version -split '\+')[0] -cne $expected) { throw 'Mutato version mismatch.' }
    }

    $left = Invoke-Scan 'base' $base $plan.base
    $right = Invoke-Scan 'head' $head $plan.head
    Assert-CurrentPair
    $differentFiles = Compare-Object -ReferenceObject $plan.base -DifferenceObject $plan.head -CaseSensitive
    $comparison.status = if ($left.sdk -and $right.sdk -and $left.sdk -cne $right.sdk) {
        'Incompatible'
    } elseif ($plan.unmapped.Count -or $differentFiles -or $left.status -ne $right.status) {
        'Partial'
    } else {
        $left.status
    }
    Write-Host "SDK $Scope comparison - $($comparison.status), $($plan.unmapped.Count) unmapped inputs"
}
finally {
    $comparison.elapsedSeconds = [Math]::Round($timer.Elapsed.TotalSeconds, 2)
    $comparison | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$directory/comparison.json" -Encoding utf8NoBOM
    if ($workspace) {
        $temp = Get-Item -LiteralPath $workspace -Force
        if ($temp.LinkType -or $temp.Name -notlike 'dockcore-sdk-*' -or
            $temp.Parent.FullName -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
            throw 'Cannot verify temporary directory ownership.'
        }
        Remove-Item -LiteralPath $temp.FullName -Recurse -Force
    }
}
