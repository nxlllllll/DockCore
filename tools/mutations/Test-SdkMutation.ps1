# Standalone offline checks in a fresh pwsh process. Substitute only dotnet and Mutato.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
function Assert-Result([bool] $Condition, [string] $Message) {
    if (!$Condition) { throw $Message }
}

function dotnet {
    Assert-Result ($env:DOTNET_ROLL_FORWARD -ceq $expectedRollForward) 'Mutato policy leaked into dotnet.'
    if ($args[0] -eq '--version') {
        if (Test-Path 'different-sdk') { return '11.0.101' }
        return '11.0.100'
    }
    if ($args[0] -ne 'tool' -or $args[1] -ne 'install' -or $args[2] -ne 'mutato' -or $args[-1] -ne '0.9.8') {
        throw 'Unexpected dotnet invocation.'
    }
    Assert-Result ($args -ccontains '--allow-roll-forward') 'Mutato must start with only the CI runtime installed.'
    $tools = $args[4]
    New-Item -ItemType Directory -Path $tools | Out-Null
    $tool = if ($IsWindows) { "$tools/mutato.ps1" } else { "$tools/mutato" }
    $stub = @'
#!/usr/bin/env pwsh
$ErrorActionPreference = 'Stop'
if ($env:DOTNET_ROLL_FORWARD -cne 'Major') { throw 'Expected Major while running Mutato.' }
if ($args[0] -eq '--version') { return '0.9.8+fixture' }
if (Test-Path .git) { throw 'Expected an independent export.' }
if ($args -notcontains '--guard-removal' -or $args -notcontains '--no-history') { throw 'Wrong profile.' }
$side = Split-Path $PWD.Path -Leaf
$prefix = Split-Path $PWD.Path -Parent
if ($side -eq 'base') { Set-Content "$prefix/started" 'base' }
if ($side -eq 'head' -and !(Test-Path "$prefix/started") -and !(Test-Path 'added')) { throw 'Wrong scan order.' }
$files = @{}
foreach ($item in Get-ChildItem 'sdk/DockCore.Sdk' -Recurse -Filter '*.cs') {
    if ($args -contains '--files' -and $item.Name -cnotin $args) { continue }
    $files[$item.FullName] = @{ mutants = @(@{ status = 'Killed' }) }
}
if (Test-Path 'empty') { $files = @{} }
if (Test-Path 'bad') { throw 'Simulated engine failure.' }
if (Test-Path 'escape') { $files['../Other.cs'] = @{ mutants = @() } }
@{ files = $files } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $args[-2]
if ($side -eq 'head' -and $env:DOCKCORE_TEST_ADVANCE_ORIGIN) {
    git -C $env:DOCKCORE_TEST_ADVANCE_ORIGIN update-ref refs/heads/dev `
        $env:CI_COMMIT_SHA $env:CI_MERGE_REQUEST_DIFF_BASE_SHA
    if ($LASTEXITCODE) { throw 'Could not advance the fixture target.' }
}
'@
    $stub.ReplaceLineEndings() | Set-Content -LiteralPath $tool -Encoding utf8NoBOM
    if (!$IsWindows) { chmod +x $tool }
}

function Assert-FixtureRepository {
    $root = git rev-parse --show-toplevel
    Assert-Result ([IO.Path]::GetFullPath($root) -eq $PWD.Path) 'Unexpected Git working tree.'
    Assert-Result ((git rev-parse --git-dir) -ceq '.git') 'Unexpected Git directory.'
    Assert-Result ((git rev-parse --git-path index) -ceq '.git/index') 'Unexpected Git index.'
}

function New-Revision([string] $Branch) {
    git add --all
    $tree = git write-tree
    $parents = if ($Branch -ne 'dev') { @('-p', $env:CI_MERGE_REQUEST_DIFF_BASE_SHA) }
    $sha = git -c user.name=Fixture -c user.email=test@example.invalid commit-tree $tree @parents -m $Branch
    git update-ref "refs/heads/$Branch" $sha
    git symbolic-ref HEAD "refs/heads/$Branch"
    return $sha
}

function Test-IndirectSelection {
    $sdk = 'sdk/DockCore.Sdk'
    $tests = 'tests/DockCore.Tests'
    $root = Join-Path $sandbox 'scope'
    $serialization = @(
        "$sdk/Serialization/DockCoreJsonConfigurator.cs"
        "$sdk/Sdui/Serialization/SduiTypeInfoResolver.cs"
        "$sdk/Sdui/Serialization/SduiDerivedTypeDescriptor.cs"
    )
    $node = "$sdk/Sdui/Nodes/CardNode.cs"
    $route = "$sdk/Modules/Routing/ModuleRoute.cs"
    $manifest = "$sdk/Modules/Models/ModuleManifest.cs"
    foreach ($file in $serialization + $node + $route + $manifest) {
        New-Item -ItemType File -Path "$root/$file" -Force | Out-Null
    }
    New-Item -ItemType Directory -Path "$root/$tests" | Out-Null
    $planner = "$PSScriptRoot/Get-SdkMutationScope.ps1"
    foreach ($suite in 'DockCoreJsonConfiguratorTests', 'RenamedTests') {
        $path = "$tests/$suite.cs"
        Set-Content "$root/$path" 'DockCoreJsonConfigurator.CreateOptions();'
        $plan = & $planner -BaseRoot $root -HeadRoot $root -ChangedPaths @($path)
        Assert-Result (!(Compare-Object $serialization $plan.head)) "Lost indirect serialization targets in $suite."
    }
    Set-Content "$root/$path" 'SduiTypeRegistry.ResolveDerivedTypes<UiNode, SduiNodeAttribute>();'
    $plan = & $planner -BaseRoot $root -HeadRoot $root -ChangedPaths @($path)
    Assert-Result ($node -cin $plan.head -and $route -cnotin $plan.head) 'Incorrect SDUI registry scope.'
    Set-Content "$root/$path" 'ModuleRoute.Parse();'
    $plan = & $planner -BaseRoot $root -HeadRoot $root -ChangedPaths @($path)
    Assert-Result ($plan.head.Count -eq 1 -and $plan.head[0] -ceq $route) 'Routing pulled in unrelated targets.'
    Write-Host 'Verified suite rename, indirect serialization, registry and routing scope.'
}

function Test-Pair([string] $Scope, [string] $Expected, [string] $ErrorMatch = '', [switch] $AdvanceTarget) {
    $id = [guid]::NewGuid().ToString('N')
    $case = New-Item -ItemType Directory -Path "$sandbox/$id"
    $previousOrigin = $env:DOCKCORE_TEST_ADVANCE_ORIGIN
    $previousRollForward = $env:DOTNET_ROLL_FORWARD
    Push-Location $case.FullName
    try {
        # The Mutato stub runs in a separate process on Linux. Only pass this fixture's local origin.
        $env:DOCKCORE_TEST_ADVANCE_ORIGIN = if ($AdvanceTarget) { Join-Path $sandbox 'repo' }
        git clone --template= --quiet --local "$sandbox/repo" .
        Assert-FixtureRepository
        $env:DOTNET_ROLL_FORWARD = $null
        if ($Scope -eq 'Full' -or $ErrorMatch) { $env:DOTNET_ROLL_FORWARD = 'Minor' }
        $expectedRollForward = $env:DOTNET_ROLL_FORWARD
        $message = ''
        try { & "$PSScriptRoot/Invoke-SdkMutation.ps1" -Scope $Scope }
        catch { $message = $_.Exception.Message + $_.ScriptStackTrace }
        Assert-Result ($env:DOTNET_ROLL_FORWARD -ceq $expectedRollForward) 'Mutato policy leaked into the caller.'
        if ($ErrorMatch) { Assert-Result ($message -match $ErrorMatch) "Expected $ErrorMatch. Got $message" }
        elseif ($message) { throw $message }
        $dir = "artifacts/mutations/sdk-$($Scope.ToLowerInvariant())"
        $result = Get-Content "$dir/comparison.json" -Raw | ConvertFrom-Json
        Assert-Result ($result.status -eq $Expected) "Expected $Expected. Got $($result.status)"
        if (!$ErrorMatch -or $AdvanceTarget) {
            foreach ($side in 'base', 'head') {
                $run = Get-Content "$dir/$side/run.json" -Raw | ConvertFrom-Json
                Assert-Result ($run.revision -ceq $result.$side -and $null -ne $run.elapsedSeconds) 'Wrong run metadata.'
                if ($AdvanceTarget) {
                    Assert-Result ($run.status -ceq 'Complete' -and $run.count -gt 0) "Missing $side scan."
                }
                if ($run.status -eq 'NoSelection') {
                    Assert-Result (!(Test-Path "$dir/$side/mutation.json")) 'Empty scope must not run Mutato.'
                    continue
                }
                $hash = (Get-FileHash "$dir/$side/mutation.json").Hash
                Assert-Result ($hash -ceq $run.sha256) 'Digest mismatch.'
                Assert-Result (($run.options -contains '--files') -eq ($Scope -eq 'Changed')) 'Wrong scope.'
            }
        }
        Write-Host "Verified $Scope / $Expected $ErrorMatch"
        return $result
    }
    finally {
        $env:DOTNET_ROLL_FORWARD = $previousRollForward
        $env:DOCKCORE_TEST_ADVANCE_ORIGIN = $previousOrigin
        Pop-Location
    }
}

$sandbox = [IO.Directory]::CreateTempSubdirectory('dockcore-sdk-test-').FullName
$saved = @{}
Push-Location $sandbox
try {
    # Git hooks can point even a fresh checkout at the caller's index or refs.
    $names = @(git rev-parse --local-env-vars)
    Assert-Result ($names.Count -gt 0) 'Cannot determine Git repository environment.'
    foreach ($name in $names + @('GIT_CONFIG_NOSYSTEM', 'GIT_CONFIG_GLOBAL')) {
        $saved[$name] = [Environment]::GetEnvironmentVariable($name)
        Set-Item -LiteralPath "Env:$name" -Value $null
    }
    $env:GIT_CONFIG_NOSYSTEM = '1'
    $env:GIT_CONFIG_GLOBAL = Join-Path $sandbox 'empty.gitconfig'
    Test-IndirectSelection
    git init --template= --quiet -b dev repo
    Set-Location repo
    Assert-FixtureRepository
    $env:CI_PROJECT_ID = $env:CI_MERGE_REQUEST_PROJECT_ID = $env:CI_MERGE_REQUEST_SOURCE_PROJECT_ID = '123'
    $env:CI_MERGE_REQUEST_EVENT_TYPE = 'detached'
    $env:CI_MERGE_REQUEST_TARGET_BRANCH_NAME = 'dev'
    $env:CI_MERGE_REQUEST_SOURCE_BRANCH_NAME = 'topic'
    $sdk = 'sdk/DockCore.Sdk'
    $tests = 'tests/DockCore.Tests'
    New-Item -ItemType Directory -Path "$sdk/Modules/Routing", "$sdk/Sdui", $tests, '.config' | Out-Null
    Set-Content "$sdk/Modules/Routing/ModuleRoute.cs" 'class ModuleRoute {}'
    Set-Content "$sdk/Sdui/Node.cs" 'class Node {}'
    Set-Content "$tests/RouteTests.cs" 'Assert.False(ModuleRoute.IsInvalid());'
    $env:CI_MERGE_REQUEST_DIFF_BASE_SHA = New-Revision 'dev'
    Set-Content '.config/dotnet-tools.json' '{"tools":{"mutato":{"version":"0.9.8"}}}'
    Set-Content "$tests/RouteTests.cs" 'Assert.True(true);'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $pair = Test-Pair Changed Complete
    Assert-Result ($pair.selection.base.Count -eq 1 -and $pair.selection.head.Count -eq 1 -and
        $pair.selection.head[0] -ceq "$sdk/Modules/Routing/ModuleRoute.cs") 'Missed removed test reference.'
    $null = Test-Pair Full Complete
    git update-ref refs/heads/dev $env:CI_COMMIT_SHA
    $null = Test-Pair Changed Failed 'stale'
    git update-ref refs/heads/dev $env:CI_MERGE_REQUEST_DIFF_BASE_SHA
    $null = Test-Pair Changed Failed 'MR revisions are stale' -AdvanceTarget
    Assert-Result ((git rev-parse dev) -ceq $env:CI_COMMIT_SHA) 'Target did not advance during the head scan.'
    git update-ref refs/heads/dev $env:CI_MERGE_REQUEST_DIFF_BASE_SHA $env:CI_COMMIT_SHA
    $env:CI_MERGE_REQUEST_SOURCE_PROJECT_ID = '456'
    $null = Test-Pair Full Failed 'same-project'
    $env:CI_MERGE_REQUEST_SOURCE_PROJECT_ID = '123'

    Set-Content "$tests/RouteTests.cs" 'Assert.False(ModuleRoute.IsInvalid());'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $null = Test-Pair Changed NoSelection
    New-Item -ItemType Directory -Path 'contracts/sdui/v1' | Out-Null
    Set-Content 'contracts/sdui/v1/sample.json' '{}'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $pair = Test-Pair Changed Complete
    Assert-Result ($pair.selection.head.Count -eq 1 -and $pair.selection.head[0] -ceq "$sdk/Sdui/Node.cs") 'SDUI scope.'
    Remove-Item -LiteralPath 'contracts/sdui/v1/sample.json'
    Set-Content "$tests/OtherTests.cs" 'class OtherTests {}'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $null = Test-Pair Changed Partial
    Remove-Item -LiteralPath "$tests/OtherTests.cs"
    Set-Content "$sdk/Modules/Routing/ModuleRoute.cs" 'class ModuleRoute { public int Id; }'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $null = Test-Pair Changed Complete
    Set-Content 'different-sdk' 'fixture'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $null = Test-Pair Changed Incompatible
    Remove-Item -LiteralPath 'different-sdk'
    Set-Content "$sdk/Modules/Routing/ModuleRoute.cs" 'class ModuleRoute {}'
    Set-Content "$sdk/Node.cs" 'class Node {}'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $null = Test-Pair Changed Failed 'Ambiguous'
    Remove-Item -LiteralPath "$sdk/Node.cs"
    Set-Content "$sdk/Added.cs" 'class Added {}'
    Set-Content added 'fixture'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $pair = Test-Pair Changed Partial
    Assert-Result (!$pair.selection.base.Count -and $pair.selection.head.Count -eq 1) 'Added file leaked into base.'
    Remove-Item -LiteralPath "$sdk/Sdui/Node.cs", 'added'
    $env:CI_COMMIT_SHA = New-Revision 'topic'
    $pair = Test-Pair Changed Partial
    Assert-Result ($pair.selection.base[0] -ceq "$sdk/Sdui/Node.cs" -and
        $pair.selection.head[0] -ceq "$sdk/Added.cs") 'Unexpected old/new inventory.'
    foreach ($flag in 'empty','escape','bad') {
        Set-Content $flag 'fixture'
        $env:CI_COMMIT_SHA = New-Revision 'topic'
        switch ($flag) {
            'empty' { $null = Test-Pair Changed Partial }
            'escape' { $null = Test-Pair Changed Failed 'Unexpected source' }
            'bad' { $null = Test-Pair Changed Failed 'Simulated engine failure|exit code' }
        }
        Remove-Item -LiteralPath $flag
    }
}
finally {
    foreach ($name in $saved.Keys) {
        Set-Item -LiteralPath "Env:$name" -Value $saved[$name]
    }
    Pop-Location
    $temp = Get-Item -LiteralPath $sandbox
    if ($temp.LinkType -or $temp.Name -notlike 'dockcore-sdk-test-*' -or
        $temp.Parent.FullName -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        throw 'Unexpected test directory.'
    }
    Remove-Item -LiteralPath $temp.FullName -Recurse -Force
}
