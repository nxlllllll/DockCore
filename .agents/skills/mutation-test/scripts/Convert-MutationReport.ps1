#requires -Version 7.5
# Convert one engine run to JSON. Call only from a trusted copy of the skill.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $RunDirectory,
    [Parameter(Mandatory)][string] $SourceRoot
)

$ErrorActionPreference = 'Stop'
$utf8 = [Text.UTF8Encoding]::new($false, $true)

function Read-Artifact([string] $Name) {
    $file = Get-Item -LiteralPath (Join-Path $RunDirectory $Name) -Force
    if ($file -isnot [IO.FileInfo] -or $file.LinkType) { throw "Expected a regular file: $Name" }
    return ,([IO.File]::ReadAllBytes($file.FullName))
}

function Read-Json([byte[]] $Bytes) {
    $text = $utf8.GetString($Bytes).TrimStart([char]0xFEFF)
    $value = ConvertFrom-Json -InputObject $text -AsHashtable -DateKind String -NoEnumerate
    if ($value -isnot [Collections.IDictionary]) { throw 'Expected a JSON object.' }
    return $value
}

function Get-Status([string] $Raw) {
    switch -CaseSensitive ($Raw) {
        { $_ -cin 'Killed', 'KILLED' }            { return 'Killed' }
        { $_ -cin 'Survived', 'SURVIVED' }        { return 'Survived' }
        { $_ -cin 'NoCoverage', 'NO_COVERAGE' }   { return 'NoCoverage' }
        { $_ -cin 'CompileError', 'NON_VIABLE' }  { return 'Invalid' }
        { $_ -cin 'Ignored', 'Skipped', 'IGNORED', 'SKIPPED' } { return 'Skipped' }
        default { return 'Inconclusive' }
    }
}

function New-Mutation([string] $Status, [string] $Operator, [string] $Description) {
    if (!$Status -or !$Operator) { throw 'Missing mutation status or operator.' }
    $normalized = Get-Status $Status
    $result.counts[$normalized]++
    return [ordered]@{
        status = $normalized
        rawStatus = $Status
        operator = $Operator
        description = $Description
        location = $null
        engineId = $null
        replacement = $null
        reason = $null
        coveredBy = $null
        killedBy = $null
        testsRun = $null
        bytecode = $null
    }
}

function Read-Source([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($inventory[$Path])
    return [ordered]@{
        sha256 = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
        text = $utf8.GetString($bytes).TrimStart([char]0xFEFF).ReplaceLineEndings("`n")
    }
}

function Read-Mutato([byte[]] $Bytes) {
    $data = Read-Json $Bytes
    if ($data.schemaVersion -cne '1' -or $data.files -isnot [Collections.IDictionary]) {
        throw 'Unsupported Mutato report.'
    }
    $result.report.schemaVersion = $data.schemaVersion
    foreach ($suite in $data.testFiles.psbase.Values) {
        foreach ($test in $suite.tests) {
            if (!$test.id -or !$test.name -or $result.tests.Contains($test.id)) {
                throw 'Invalid or duplicate test ID.'
            }
            $result.tests[$test.id] = $test.name
        }
    }
    foreach ($entry in $data.files.GetEnumerator()) {
        # An absolute CI path is a label, never a path to open on the local machine.
        $name = $entry.Key.Replace('\', '/')
        if ($name -match '(^|/)\.\.?(/|$)' -or $name -cnotmatch '(?:^|/)(sdk/DockCore\.Sdk/.+\.cs)$') {
            throw "Unexpected SDK path: $name"
        }
        $path = $Matches[1]
        if (!$inventory.ContainsKey($path) -or $result.sources.Contains($path)) {
            throw "Missing or duplicate SDK file: $path"
        }
        $file = $entry.Value
        $result.sources[$path] = Read-Source $path
        $text = $result.sources[$path].text
        if ($file.source -isnot [string] -or $file.source.ReplaceLineEndings("`n") -cne $text) {
            throw "Source mismatch: $path"
        }
        if ($file.mutants -isnot [array]) { throw "Invalid mutant list: $path" }
        $lines = $text.Split("`n")
        foreach ($item in $file.mutants) {
            $start = $item.location.start
            $end = $item.location.end
            foreach ($point in $start, $end) {
                if ($point.line -isnot [long] -or $point.column -isnot [long] -or
                    $point.line -lt 1 -or $point.line -gt $lines.Count -or
                    $point.column -lt 1 -or $point.column -gt $lines[$point.line - 1].Length + 1) {
                    throw "Invalid source position: $path"
                }
            }
            if ($end.line -lt $start.line -or ($end.line -eq $start.line -and $end.column -lt $start.column)) {
                throw "Reversed source span: $path"
            }
            $row = New-Mutation $item.status $item.mutatorName $item.description
            $row.location = [ordered]@{ path = $path; start = $start; end = $end; mapping = 'Span' }
            $row.engineId = $item.id
            $row.reason = $item.statusReason
            $row.replacement = $item.replacement
            foreach ($field in 'killedBy', 'coveredBy') {
                if ($null -ne $item[$field] -and $item[$field] -isnot [array]) { throw "Invalid $field list." }
                $row[$field] = $item[$field]
            }
            $row
        }
    }
}

function Read-Number([string] $Text) {
    if ($Text -cnotmatch '^[0-9]+\z') { throw 'Invalid PIT numeric field.' }
    return [int] $Text
}

function Get-PitLocation([string] $File, [string] $Class, [int] $Line) {
    $package = $Class.Substring(0, [Math]::Max(0, $Class.LastIndexOf('.')))
    $key = "$package/$File"
    if (!$resolved.ContainsKey($key)) {
        $candidates = @(foreach ($path in $filesByName[$File]) {
            $source = Read-Source $path
            if ($source.text -cmatch '(?m)^\s*package\s+([\w.]+)' -and $Matches[1] -ceq $package) {
                @{ path = $path; source = $source }
            }
        })
        $resolved[$key] = $null
        if ($candidates.Count -eq 1) {
            $match = $candidates[0]
            $result.sources[$match.path] = $match.source
            $resolved[$key] = @{ path = $match.path; lines = $match.source.text.TrimEnd("`n").Split("`n").Count }
        }
    }

    $fileInfo = $resolved[$key]
    $location = [ordered]@{
        path = $fileInfo.path; start = $null; end = $null; mapping = 'UnresolvedFile'
        reportedFile = $File; reportedLine = $Line
    }
    if ($fileInfo) {
        # Inline Kotlin can report a generated line. Never clamp it to the last source line.
        $location.mapping = 'UnresolvedLine'
        if ($Line -gt 0 -and $Line -le $fileInfo.lines) {
            $location.start = [ordered]@{ line = $Line; column = $null }
            $location.mapping = 'ReportedLine'
        }
    }
    return $location
}

function Read-Pit([byte[]] $Bytes) {
    $settings = [Xml.XmlReaderSettings]@{ DtdProcessing = 'Prohibit'; XmlResolver = $null }
    $stream = [IO.MemoryStream]::new($Bytes, $false)
    $reader = [Xml.XmlReader]::Create($stream, $settings)
    $doc = [Xml.XmlDocument]::new()
    $doc.XmlResolver = $null
    try { $doc.Load($reader) }
    finally { $reader.Dispose(); $stream.Dispose() }
    if (!$doc.SelectSingleNode('/mutations') -or $doc.SelectSingleNode('/mutations/*[not(self::mutation)]')) {
        throw 'Unsupported PIT report.'
    }
    if ($doc.DocumentElement.HasAttribute('partial')) {
        $result.report.partial = [Xml.XmlConvert]::ToBoolean($doc.DocumentElement.GetAttribute('partial'))
    }
    $filesByName = $inventory.Keys | Group-Object { [IO.Path]::GetFileName($_) } -AsHashTable -CaseSensitive
    $filesByName ??= @{}
    $resolved = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($item in $doc.SelectNodes('/mutations/mutation')) {
        $file = [string] $item.sourceFile
        $class = [string] $item.mutatedClass
        if ($file -cnotmatch '^[^/\\:]+\.(kt|java)\z' -or !$class -or
            !$item.mutatedMethod -or !$item.methodDescription) {
            throw 'Invalid PIT source or method.'
        }
        $line = if ($item.lineNumber -ceq '-1') { -1 } else { Read-Number $item.lineNumber }
        $row = New-Mutation $item.status $item.mutator $item.description
        $row.location = Get-PitLocation $file $class $line
        $row.testsRun = Read-Number $item.numberOfTestsRun
        $row.killedBy = @(foreach ($test in $item.SelectNodes('killingTest')) {
            if (!$test.InnerText) { continue }
            $result.tests[$test.InnerText] = $test.InnerText
            $test.InnerText
        })
        $row.bytecode = [ordered]@{
            class = $class
            method = $item.mutatedMethod
            descriptor = $item.methodDescription
            indexes = @(foreach ($i in $item.SelectNodes('indexes/index')) { Read-Number $i.InnerText })
            blocks = @(foreach ($b in $item.SelectNodes('blocks/block')) { Read-Number $b.InnerText })
            detected = [Xml.XmlConvert]::ToBoolean($item.GetAttribute('detected'))
        }
        if (!$row.bytecode.indexes.Count) { throw 'Missing PIT instruction index.' }
        $row
    }
}

$run = Read-Json (Read-Artifact 'run.json')
foreach ($key in 'engine', 'module', 'scope', 'status') {
    if ($run[$key] -isnot [string] -or !$run[$key]) { throw "Missing or invalid run field: $key" }
}
$mutato = $run.engine -ceq 'Mutato'
if ($mutato -and $run.module -ceq 'DockCore.Sdk') {
    $prefix = 'sdk/DockCore.Sdk'
    $report = 'mutation.json'
} elseif ($run.engine -ceq 'PIT' -and $run.module -cin ':core-common', ':core-sdui', ':app') {
    $prefix = "android/$($run.module.Substring(1))/src/main"
    $report = 'mutations.xml'
} else { throw 'Unsupported mutation engine or module.' }

$result = [ordered]@{
    schemaVersion = 1
    run = $run
    report = [ordered]@{}
    counts = $null
    sources = [Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    tests = [Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    mutations = @()
}
if ($run.status -cin 'Complete', 'Empty') {
    if ($run.version -isnot [string] -or !$run.version) { throw 'Missing engine version.' }
    $bytes = Read-Artifact $report
    $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if ($run.sha256 -isnot [string] -or $run.sha256 -ine $digest) { throw 'Report digest mismatch.' }
    $inventory = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $root = (Get-Item -LiteralPath $SourceRoot).FullName
    $folder = $root
    foreach ($part in $prefix.Split('/')) {
        $folder = Join-Path $folder $part
        if ((Get-Item -LiteralPath $folder).LinkType) { throw 'Linked source directory.' }
    }
    foreach ($source in Get-ChildItem -LiteralPath $folder -File -Recurse -Attributes !ReparsePoint) {
        $relative = [IO.Path]::GetRelativePath($root, $source.FullName).Replace('\', '/')
        if ($relative -cmatch '/(bin|obj|build)/') { continue }
        $inventory.Add($relative, $source.FullName)
    }
    $result.counts = [ordered]@{ Killed = 0; Survived = 0; NoCoverage = 0; Invalid = 0; Skipped = 0; Inconclusive = 0 }
    $result.mutations = @(if ($mutato) { Read-Mutato $bytes } else { Read-Pit $bytes })
    if ($run['count'] -isnot [long] -or $run['count'] -ne $result.mutations.Count -or
        (($run.status -ceq 'Empty') -ne ($result.mutations.Count -eq 0))) {
        throw 'Mutation count or run status mismatch.'
    }
} elseif ($run.status -cnotin 'NoSelection', 'Failed', 'Partial', 'Incompatible') {
    throw 'Unknown run status.'
}
$result | ConvertTo-Json -Depth 30 -Compress -EscapeHandling EscapeHtml -WarningAction Stop
