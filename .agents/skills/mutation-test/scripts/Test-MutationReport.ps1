#requires -Version 7.5
# Run with pwsh -NoProfile -File Test-MutationReport.ps1. No SDK, Gradle or network.
$ErrorActionPreference = 'Stop'
$entry = Join-Path $PSScriptRoot 'Convert-MutationReport.ps1'

function Assert-Result([bool] $Condition, [string] $Message) {
    if (!$Condition) { throw $Message }
}

function Assert-Rejected([scriptblock] $Action, [string] $Pattern) {
    try { & $Action | Out-Null }
    catch {
        if ($_.Exception.Message -match $Pattern) { return }
        throw
    }
    throw "Accepted an invalid input. Expected: $Pattern"
}

function Convert-Fixture {
    $metadata | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath "$scratch/run.json"
    $json = & $entry -RunDirectory $scratch -SourceRoot $scratch
    return ConvertFrom-Json -InputObject $json -AsHashtable -DateKind String
}

function Write-Report([string] $Text) {
    $file = if ($metadata.engine -eq 'PIT') { 'mutations.xml' } else { 'mutation.json' }
    [IO.File]::WriteAllText("$scratch/$file", $Text)
    $metadata.sha256 = (Get-FileHash -LiteralPath "$scratch/$file").Hash.ToLowerInvariant()
}

function Test-Mutato {
    $metadata = [ordered]@{
        module = 'DockCore.Sdk'; engine = 'Mutato'; version = '0.9.8'; status = 'Complete'; count = 1
        revision = 'a' * 40; job = '42'; pipeline = '23'; scope = 'Changed'; options = @('--guard-removal')
    }
    $path = 'sdk/DockCore.Sdk/Route.cs'
    New-Item -ItemType Directory -Path "$scratch/sdk/DockCore.Sdk" | Out-Null
    [IO.File]::WriteAllText("$scratch/$path", "return`ntrue;`n")
    $item = @{
        id = '7'; mutatorName = 'Boolean'; status = 'Killed'; statusReason = 'failed'; replacement = 'false'
        description = 'true -> false'; killedBy = @('k'); coveredBy = @('k', 'unknown')
        location = @{ start = @{ line = 2; column = 1 }; end = @{ line = 2; column = 5 } }
    }
    $label = 'C:\runner\build\sdk\DockCore.Sdk\Route.cs'
    $file = @{ source = "return`r`ntrue;`r`n"; mutants = @($item) }
    $report = @{
        schemaVersion = '1'; files = @{ $label = $file }
        testFiles = @{ Suite = @{ tests = @(@{ id = 'k'; name = 'RouteTests.Check' }) } }
    }
    Write-Report ($report | ConvertTo-Json -Depth 12)
    $model = Convert-Fixture
    $row = $model.mutations[0]
    Assert-Result ($model.schemaVersion -eq 1 -and $model.run.job -ceq '42' -and
        $model.run.options[0] -ceq '--guard-removal') 'Lost provenance.'
    Assert-Result ($model.mutations -is [array] -and $model.mutations.Count -eq 1 -and
        $row.engineId -ceq '7' -and $row.status -ceq 'Killed' -and $model.counts.Killed -eq 1) 'Wrong Mutato count.'
    Assert-Result ($row.location.path -ceq $path -and $row.location.start.line -eq 2 -and
        $row.location.end.column -eq 5 -and $model.sources[$path].text -ceq "return`ntrue;`n") 'Invalid source span.'
    Assert-Result ($row.replacement -ceq 'false' -and $row.reason -ceq 'failed' -and
        $model.tests[$row.killedBy[0]] -ceq 'RouteTests.Check' -and $row.coveredBy[1] -ceq 'unknown' -and
        $null -eq $row.testsRun -and $null -eq $row.bytecode) 'Lost Mutato evidence.'

    $metadata.count = 2
    Assert-Rejected { Convert-Fixture } 'count'
    $metadata.count = 1
    $metadata.sha256 = '0' * 64
    Assert-Rejected { Convert-Fixture } 'digest'
    $item.location.end.column = 99
    Write-Report ($report | ConvertTo-Json -Depth 12)
    Assert-Rejected { Convert-Fixture } 'source position'
    $item.location.end.column = 5
    $report.files = @{ '../sdk/DockCore.Sdk/Route.cs' = $file }
    Write-Report ($report | ConvertTo-Json -Depth 12)
    Assert-Rejected { Convert-Fixture } 'Unexpected SDK path'
    $report.files = @{ $path = $file }
    $file.source = 'old'
    Write-Report ($report | ConvertTo-Json -Depth 12)
    Assert-Rejected { Convert-Fixture } 'Source mismatch'

    # These states must not consume even an existing mutation.json.
    foreach ($state in 'NoSelection', 'Failed', 'Partial', 'Incompatible') {
        $metadata.status = $state
        $model = Convert-Fixture
        Assert-Result ($null -eq $model.counts -and !$model.mutations.Count -and $model.run.status -ceq $state) $state
    }
    $metadata.status = 'Empty'
    $metadata.count = 0
    Write-Report '{"schemaVersion":"1","files":{}}'
    $model = Convert-Fixture
    Assert-Result ($null -ne $model.counts -and !$model.mutations.Count) 'Empty is distinct from missing evidence.'
    $metadata.status = 'Complete'
    Assert-Rejected { Convert-Fixture } 'count'
    Write-Host 'Mutato: metadata, paths, spans, tests, integrity and run states passed.'
}

function Test-Pit {
    $metadata = @{
        engine = 'PIT'; module = ':app'; version = '1.31.0'; status = 'Complete'; count = 2; scope = 'Targeted'
    }
    $prefix = 'android/app/src/main/java'
    $path = "$prefix/example/Route.kt"
    New-Item -ItemType Directory -Path "$scratch/$prefix/example" | Out-Null
    $xml = @'
<mutations partial="true">
  <mutation status="KILLED" detected="true" numberOfTestsRun="2">
    <sourceFile>Route.kt</sourceFile><mutatedClass>example.RouteKt$lambda$1</mutatedClass>
    <mutatedMethod>&lt;init&gt;</mutatedMethod><methodDescription>(I)V</methodDescription>
    <lineNumber>2</lineNumber><mutator>Boundary</mutator>
    <indexes><index>1</index><index>2</index></indexes><blocks><block>0</block></blocks>
    <killingTest>RouteTests.test(RouteTests)</killingTest><description>x &lt; 1</description>
  </mutation>
  <mutation status="TIMED_OUT" detected="true" numberOfTestsRun="1">
    <sourceFile>Route.kt</sourceFile><mutatedClass>example.RouteKt$lambda$1</mutatedClass>
    <mutatedMethod>&lt;init&gt;</mutatedMethod><methodDescription>(I)V</methodDescription>
    <lineNumber>2</lineNumber><mutator>Negation</mutator>
    <indexes><index>1</index></indexes><blocks><block>0</block></blocks>
    <killingTest/><description>negate</description>
  </mutation>
</mutations>
'@
    Write-Report $xml
    $model = Convert-Fixture
    Assert-Result ($model.mutations[0].location.mapping -ceq 'UnresolvedFile' -and
        $model.sources.Count -eq 0) 'Empty source inventory produced an invalid match.'
    [IO.File]::WriteAllText("$scratch/$path", "package example`nfun route() = true`n")
    $model = Convert-Fixture
    $row = $model.mutations[0]
    Assert-Result ($model.run.status -ceq 'Complete' -and $model.report.partial -is [bool] -and
        $model.report.partial -and
        $model.mutations.Count -eq 2 -and $model.counts.Killed -eq 1 -and $model.counts.Inconclusive -eq 1 -and
        $model.mutations[1].rawStatus -ceq 'TIMED_OUT') 'PIT detection, partial flag or status conflated.'
    Assert-Result ($row.location.path -ceq $path -and $row.location.start.line -eq 2 -and
        $null -eq $row.location.start.column -and $null -eq $row.replacement -and $null -eq $row.coveredBy -and
        $row.testsRun -eq 2 -and $row.killedBy[0] -ceq 'RouteTests.test(RouteTests)') 'Invented or missing PIT fields.'
    Assert-Result ($row.bytecode.class -ceq 'example.RouteKt$lambda$1' -and $row.bytecode.method -ceq '<init>' -and
        $row.bytecode.descriptor -ceq '(I)V' -and $row.bytecode.indexes[1] -eq 2 -and $row.bytecode.blocks[0] -eq 0 -and
        $row.description -ceq 'x < 1') 'Lost bytecode detail or XML text.'
    $expected = @{ SURVIVED = 'Survived'; NO_COVERAGE = 'NoCoverage'; NON_VIABLE = 'Invalid'
        RUN_ERROR = 'Inconclusive'; MEMORY_ERROR = 'Inconclusive'; NEW_STATUS = 'Inconclusive'; IGNORED = 'Skipped' }
    foreach ($status in $expected.Keys) {
        Write-Report ($xml.Replace('TIMED_OUT', $status))
        $model = Convert-Fixture
        Assert-Result ($model.mutations[1].status -ceq $expected[$status]) "Incorrect PIT status: $status"
    }

    Write-Report ($xml.Replace('<lineNumber>2', '<lineNumber>12'))
    $model = Convert-Fixture
    $loc = $model.mutations[0].location
    Assert-Result ($loc.mapping -ceq 'UnresolvedLine' -and $loc.reportedLine -eq 12 -and
        $null -eq $loc.start -and $loc.path -ceq $path) 'Generated line attached to the wrong source.'
    Write-Report ($xml.Replace('partial="true"', 'partial="false"').Replace('<lineNumber>2', '<lineNumber>-1'))
    $model = Convert-Fixture
    Assert-Result ($model.report.partial -is [bool] -and !$model.report.partial -and
        $model.mutations[0].location.reportedLine -eq -1 -and $null -eq $model.mutations[0].location.start) 'No line.'
    New-Item -ItemType Directory -Path "$scratch/$prefix/other" | Out-Null
    [IO.File]::WriteAllText("$scratch/$prefix/other/Route.kt", "package other`nfun route() = false`n")
    Write-Report $xml
    $model = Convert-Fixture
    Assert-Result ($model.mutations[0].location.path -ceq $path -and
        $model.sources.Count -eq 1) 'Selected a same-named file in another package.'
    Copy-Item -LiteralPath "$scratch/$path" -Destination "$scratch/$prefix/other/Route.kt"
    $model = Convert-Fixture
    Assert-Result ($model.mutations[0].location.mapping -ceq 'UnresolvedFile' -and
        $null -eq $model.mutations[0].location.path) 'Guessed between duplicate filenames.'
    Write-Report ($xml.Replace('Route.kt', '../Route.kt'))
    Assert-Rejected { Convert-Fixture } 'Invalid PIT source'
    Write-Report ('<!DOCTYPE mutations [<!ENTITY x "x">]>' + $xml)
    Assert-Rejected { Convert-Fixture } 'DTD'
    Write-Host 'PIT: statuses, bytecode, ambiguous sources, inline lines and prohibited DTDs passed.'
}

$scratch = [IO.Directory]::CreateTempSubdirectory('dc-normalize-test-').FullName
try {
    Test-Mutato
    Test-Pit
}
finally {
    $temp = Get-Item -LiteralPath $scratch
    if ($temp.LinkType -or $temp.Name -notlike 'dc-normalize-test-*' -or
        $temp.Parent.FullName -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        throw 'Unexpected test directory.'
    }
    Remove-Item -LiteralPath $temp.FullName -Recurse -Force
}
