<#
.SYNOPSIS
    Generates HTML and JSON test catalog reports from DockCore.Tests XML documentation and a TUnit TRX report.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$XmlDocPath,

    [Parameter(Mandatory)]
    [string]$TrxPath,

    [Parameter(Mandatory)]
    [string]$HtmlOutputPath,

    [Parameter(Mandatory)]
    [string]$JsonOutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-NormalizedText {
    param([string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) {
        return ''
    }
    return ([regex]::Replace($Text.Trim(), '\s+', ' '))
}

function Get-XmlSummary {
    param([System.Xml.Linq.XElement]$MemberElement)
    $summary = $MemberElement.Element('summary')
    if ($null -eq $summary) {
        return ''
    }

    $parts = [System.Collections.Generic.List[string]]::new()
    foreach ($node in $summary.Nodes()) {
        if ($node -is [System.Xml.Linq.XText]) {
            $parts.Add($node.Value)
        }
        elseif ($node -is [System.Xml.Linq.XElement]) {
            if ($node.Name.LocalName -eq 'see' -or $node.Name.LocalName -eq 'seealso') {
                $cref = [string]$node.Attribute('cref')?.Value
                if (-not [string]::IsNullOrWhiteSpace($cref)) {
                    $clean = $cref -replace '^[A-Z]:', ''
                    $lastDot = $clean.LastIndexOf('.')
                    if ($lastDot -ge 0) {
                        $clean = $clean.Substring($lastDot + 1)
                    }
                    $parts.Add($clean)
                }
                else {
                    $parts.Add($node.Value)
                }
            }
            else {
                $parts.Add($node.Value)
            }
        }
    }

    return Get-NormalizedText ([string]::Concat($parts))
}

function Read-XmlDocumentation {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "XML documentation file not found: $Path"
    }

    $doc = [System.Xml.Linq.XDocument]::Load((Resolve-Path -LiteralPath $Path).Path)
    $types = @{}
    $methods = @{}

    foreach ($member in $doc.Root.Element('members').Elements('member')) {
        $name = [string]$member.Attribute('name')?.Value
        if ([string]::IsNullOrWhiteSpace($name)) {
            continue
        }

        $summary = Get-XmlSummary -MemberElement $member
        if ($name.StartsWith('T:', [System.StringComparison]::Ordinal)) {
            $typeName = $name.Substring(2)
            $types[$typeName] = $summary
        }
        elseif ($name.StartsWith('M:', [System.StringComparison]::Ordinal)) {
            $raw = $name.Substring(2)
            $parenIndex = $raw.IndexOf('(')
            if ($parenIndex -ge 0) {
                $raw = $raw.Substring(0, $parenIndex)
            }
            $methods[$raw] = $summary
        }
    }

    return @{
        Types   = $types
        Methods = $methods
    }
}

function Parse-DurationMs {
    param([string]$DurationText)
    if ([string]::IsNullOrWhiteSpace($DurationText)) {
        return 0.0
    }
    $span = [TimeSpan]::Zero
    if ([TimeSpan]::TryParse($DurationText, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$span)) {
        return [Math]::Round($span.TotalMilliseconds, 2)
    }
    return 0.0
}

function Format-Duration {
    param([double]$Ms)
    if ($Ms -ge 1000.0) {
        return ('{0:0.00} s' -f ($Ms / 1000.0))
    }
    return ('{0:0.#} ms' -f $Ms)
}

function Get-AreaFromClassName {
    param([string]$FullClassName)
    $prefix = 'DockCore.Tests.'
    $relative = $FullClassName
    if ($relative.StartsWith($prefix, [System.StringComparison]::Ordinal)) {
        $relative = $relative.Substring($prefix.Length)
    }
    $lastDot = $relative.LastIndexOf('.')
    if ($lastDot -lt 0) {
        return 'General'
    }
    return ($relative.Substring(0, $lastDot) -replace '\.', '/')
}

function Get-SimpleName {
    param([string]$FullName)
    $lastDot = $FullName.LastIndexOf('.')
    if ($lastDot -lt 0) {
        return $FullName
    }
    return $FullName.Substring($lastDot + 1)
}

function Get-MethodNameFromTrx {
    param(
        [string]$RawMethodName,
        [string]$DisplayName
    )
    $candidate = $RawMethodName
    if ([string]::IsNullOrWhiteSpace($candidate)) {
        $candidate = $DisplayName
    }
    $paren = $candidate.IndexOf('(')
    if ($paren -ge 0) {
        $candidate = $candidate.Substring(0, $paren)
    }
    return $candidate.Trim()
}

function Read-TrxResults {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "TRX report file not found: $Path"
    }

    $doc = [System.Xml.Linq.XDocument]::Load((Resolve-Path -LiteralPath $Path).Path)
    $ns = $doc.Root.Name.Namespace

    $definitions = @{}
    $defsElement = $doc.Root.Element($ns + 'TestDefinitions')
    if ($null -ne $defsElement) {
        foreach ($unitTest in $defsElement.Elements($ns + 'UnitTest')) {
            $id = [string]$unitTest.Attribute('id')?.Value
            $method = $unitTest.Element($ns + 'TestMethod')
            if ([string]::IsNullOrWhiteSpace($id) -or $null -eq $method) {
                continue
            }
            $className = ([string]$method.Attribute('className')?.Value).Split(',')[0].Trim()
            $methodName = [string]$method.Attribute('name')?.Value
            $definitions[$id] = @{
                ClassName  = $className
                MethodName = $methodName
            }
        }
    }

    $cases = [System.Collections.Generic.List[hashtable]]::new()
    $resultsElement = $doc.Root.Element($ns + 'Results')
    if ($null -ne $resultsElement) {
        foreach ($result in $resultsElement.Elements($ns + 'UnitTestResult')) {
            $testId = [string]$result.Attribute('testId')?.Value
            $displayName = [string]$result.Attribute('testName')?.Value
            $outcomeRaw = [string]$result.Attribute('outcome')?.Value
            $durationMs = Parse-DurationMs ([string]$result.Attribute('duration')?.Value)

            $def = $definitions[$testId]
            if ($null -eq $def) {
                continue
            }

            $outcome = switch -Wildcard ($outcomeRaw) {
                'Passed' { 'passed' }
                'Failed' { 'failed' }
                'NotExecuted' { 'skipped' }
                'Skipped' { 'skipped' }
                default { 'failed' }
            }

            $errorMessage = ''
            $output = $result.Element($ns + 'Output')
            if ($null -ne $output) {
                $errorInfo = $output.Element($ns + 'ErrorInfo')
                if ($null -ne $errorInfo) {
                    $errorMessage = Get-NormalizedText ([string]$errorInfo.Element($ns + 'Message')?.Value)
                }
            }

            $methodName = Get-MethodNameFromTrx -RawMethodName $def.MethodName -DisplayName $displayName
            $cases.Add(@{
                ClassName    = $def.ClassName
                MethodName   = $methodName
                DisplayName  = $displayName
                Outcome      = $outcome
                DurationMs   = $durationMs
                ErrorMessage = $errorMessage
            })
        }
    }

    return ,$cases
}

function Encode-Html {
    param([string]$Text)
    if ($null -eq $Text) {
        return ''
    }
    return [System.Net.WebUtility]::HtmlEncode($Text)
}

function Build-Catalog {
    param(
        [hashtable]$Docs,
        [AllowEmptyCollection()]
        [System.Collections.Generic.List[hashtable]]$Cases
    )

    $suiteMap = @{}
    foreach ($case in $Cases) {
        $className = $case.ClassName
        if (-not $suiteMap.ContainsKey($className)) {
            $suiteMap[$className] = @{
                Area      = Get-AreaFromClassName $className
                ClassName = $className
                Name      = Get-SimpleName $className
                Summary   = [string]($Docs.Types[$className] ?? '')
                Methods   = @{}
            }
        }

        $suite = $suiteMap[$className]
        $methodName = $case.MethodName
        if (-not $suite.Methods.ContainsKey($methodName)) {
            $docKey = "$className.$methodName"
            $suite.Methods[$methodName] = @{
                Name    = $methodName
                Summary = [string]($Docs.Methods[$docKey] ?? '')
                Cases   = [System.Collections.Generic.List[hashtable]]::new()
            }
        }

        $suite.Methods[$methodName].Cases.Add($case)
    }

    $areaMap = @{}
    $totalSuites = 0
    $totalMethods = 0
    $totalCases = 0
    $totalPassed = 0
    $totalFailed = 0
    $totalSkipped = 0
    $totalDurationMs = 0.0

    foreach ($suiteKey in ($suiteMap.Keys | Sort-Object)) {
        $suiteRaw = $suiteMap[$suiteKey]
        $methodsOut = [System.Collections.Generic.List[ordered]]::new()
        $suitePassed = 0
        $suiteFailed = 0
        $suiteSkipped = 0
        $suiteDurationMs = 0.0

        foreach ($methodKey in ($suiteRaw.Methods.Keys | Sort-Object)) {
            $methodRaw = $suiteRaw.Methods[$methodKey]
            $sortedCases = @($methodRaw.Cases | Sort-Object -Property { $_.DisplayName })
            $mPassed = 0
            $mFailed = 0
            $mSkipped = 0
            $mDuration = 0.0
            $casesOut = [System.Collections.Generic.List[ordered]]::new()

            foreach ($c in $sortedCases) {
                if ($c.Outcome -eq 'passed') { $mPassed++ }
                elseif ($c.Outcome -eq 'skipped') { $mSkipped++ }
                else { $mFailed++ }
                $mDuration += $c.DurationMs

                $caseEntry = [ordered]@{
                    displayName = $c.DisplayName
                    outcome     = $c.Outcome
                    durationMs  = [Math]::Round($c.DurationMs, 2)
                }
                if (-not [string]::IsNullOrWhiteSpace($c.ErrorMessage)) {
                    $caseEntry['error'] = $c.ErrorMessage
                }
                $casesOut.Add($caseEntry)
            }

            $methodStatus = 'passed'
            if ($mFailed -gt 0) {
                $methodStatus = 'failed'
            }
            elseif ($mPassed -eq 0 -and $mSkipped -gt 0) {
                $methodStatus = 'skipped'
            }

            $methodsOut.Add([ordered]@{
                name       = $methodRaw.Name
                summary    = $methodRaw.Summary
                status     = $methodStatus
                caseCount  = $casesOut.Count
                passed     = $mPassed
                failed     = $mFailed
                skipped    = $mSkipped
                durationMs = [Math]::Round($mDuration, 2)
                cases      = @($casesOut)
            })

            $suitePassed += $mPassed
            $suiteFailed += $mFailed
            $suiteSkipped += $mSkipped
            $suiteDurationMs += $mDuration
            $totalMethods++
        }

        $suiteStatus = 'passed'
        if ($suiteFailed -gt 0) {
            $suiteStatus = 'failed'
        }
        elseif ($suitePassed -eq 0 -and $suiteSkipped -gt 0) {
            $suiteStatus = 'skipped'
        }

        $suiteOut = [ordered]@{
            name        = $suiteRaw.Name
            fullName    = $suiteRaw.ClassName
            summary     = $suiteRaw.Summary
            status      = $suiteStatus
            methodCount = $methodsOut.Count
            caseCount   = $suitePassed + $suiteFailed + $suiteSkipped
            passed      = $suitePassed
            failed      = $suiteFailed
            skipped     = $suiteSkipped
            durationMs  = [Math]::Round($suiteDurationMs, 2)
            methods     = @($methodsOut)
        }

        $areaName = $suiteRaw.Area
        if (-not $areaMap.ContainsKey($areaName)) {
            $areaMap[$areaName] = [System.Collections.Generic.List[ordered]]::new()
        }
        $areaMap[$areaName].Add($suiteOut)

        $totalSuites++
        $totalCases += ($suitePassed + $suiteFailed + $suiteSkipped)
        $totalPassed += $suitePassed
        $totalFailed += $suiteFailed
        $totalSkipped += $suiteSkipped
        $totalDurationMs += $suiteDurationMs
    }

    $areasOut = [System.Collections.Generic.List[ordered]]::new()
    foreach ($areaKey in ($areaMap.Keys | Sort-Object)) {
        $suites = @($areaMap[$areaKey])
        $aPassed = 0
        $aFailed = 0
        $aSkipped = 0
        $aMethods = 0
        $aDuration = 0.0
        foreach ($st in $suites) {
            $aPassed += [int]$st['passed']
            $aFailed += [int]$st['failed']
            $aSkipped += [int]$st['skipped']
            $aMethods += [int]$st['methodCount']
            $aDuration += [double]$st['durationMs']
        }
        $aStatus = 'passed'
        if ($aFailed -gt 0) { $aStatus = 'failed' }
        elseif ($aPassed -eq 0 -and $aSkipped -gt 0) { $aStatus = 'skipped' }

        $areasOut.Add([ordered]@{
            name        = $areaKey
            status      = $aStatus
            suiteCount  = $suites.Count
            methodCount = $aMethods
            caseCount   = $aPassed + $aFailed + $aSkipped
            passed      = $aPassed
            failed      = $aFailed
            skipped     = $aSkipped
            durationMs  = [Math]::Round($aDuration, 2)
            suites      = $suites
        })
    }

    return [ordered]@{
        generatedAt = [DateTimeOffset]::UtcNow.ToString('o')
        summary     = [ordered]@{
            areas      = $areasOut.Count
            suites     = $totalSuites
            methods    = $totalMethods
            cases      = $totalCases
            passed     = $totalPassed
            failed     = $totalFailed
            skipped    = $totalSkipped
            durationMs = [Math]::Round($totalDurationMs, 2)
        }
        areas       = @($areasOut)
    }
}

function Render-Html {
    param([System.Collections.Specialized.OrderedDictionary]$Catalog)

    $s = $Catalog.summary
    $sb = [System.Text.StringBuilder]::new()
    $null = $sb.AppendLine('<!DOCTYPE html>')
    $null = $sb.AppendLine('<html lang="ru">')
    $null = $sb.AppendLine('<head>')
    $null = $sb.AppendLine('  <meta charset="utf-8" />')
    $null = $sb.AppendLine('  <meta name="viewport" content="width=device-width, initial-scale=1" />')
    $null = $sb.AppendLine('  <title>DockCore — Каталог тестов</title>')
    $null = $sb.AppendLine('  <style>')
    $null = $sb.AppendLine('    :root { --bg: #0f172a; --card: #1e293b; --border: #334155; --text: #f1f5f9; --muted: #94a3b8; --ok: #22c55e; --fail: #ef4444; --skip: #eab308; --accent: #38bdf8; }')
    $null = $sb.AppendLine('    * { box-sizing: border-box; }')
    $null = $sb.AppendLine('    body { margin: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; background: var(--bg); color: var(--text); line-height: 1.5; }')
    $null = $sb.AppendLine('    .wrap { max-width: 1200px; margin: 0 auto; padding: 24px 20px 64px; }')
    $null = $sb.AppendLine('    header { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: baseline; gap: 12px; margin-bottom: 20px; }')
    $null = $sb.AppendLine('    h1 { margin: 0; font-size: 24px; }')
    $null = $sb.AppendLine('    .meta { color: var(--muted); font-size: 13px; }')
    $null = $sb.AppendLine('    .stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(140px, 1fr)); gap: 12px; margin-bottom: 20px; }')
    $null = $sb.AppendLine('    .stat { background: var(--card); border: 1px solid var(--border); border-radius: 10px; padding: 12px 14px; }')
    $null = $sb.AppendLine('    .stat-label { font-size: 12px; color: var(--muted); text-transform: uppercase; letter-spacing: .04em; }')
    $null = $sb.AppendLine('    .stat-val { font-size: 22px; font-weight: 700; margin-top: 2px; }')
    $null = $sb.AppendLine('    .c-ok { color: var(--ok); } .c-fail { color: var(--fail); } .c-skip { color: var(--skip); }')
    $null = $sb.AppendLine('    .toolbar { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; margin-bottom: 20px; }')
    $null = $sb.AppendLine('    .search { flex: 1 1 280px; padding: 9px 12px; border-radius: 8px; border: 1px solid var(--border); background: var(--card); color: var(--text); font-size: 14px; }')
    $null = $sb.AppendLine('    .filters { display: flex; gap: 6px; flex-wrap: wrap; }')
    $null = $sb.AppendLine('    .btn { padding: 7px 12px; border-radius: 8px; border: 1px solid var(--border); background: var(--card); color: var(--text); cursor: pointer; font-size: 13px; }')
    $null = $sb.AppendLine('    .btn.active { border-color: var(--accent); color: var(--accent); }')
    $null = $sb.AppendLine('    details.area { background: var(--card); border: 1px solid var(--border); border-radius: 10px; margin-bottom: 12px; overflow: hidden; }')
    $null = $sb.AppendLine('    details.area > summary { list-style: none; cursor: pointer; padding: 12px 16px; display: flex; justify-content: space-between; align-items: center; gap: 12px; font-weight: 600; }')
    $null = $sb.AppendLine('    details.area > summary::-webkit-details-marker { display: none; }')
    $null = $sb.AppendLine('    .area-body { padding: 0 16px 14px; border-top: 1px solid var(--border); }')
    $null = $sb.AppendLine('    .suite { margin-top: 14px; padding-top: 12px; border-top: 1px dashed var(--border); }')
    $null = $sb.AppendLine('    .suite:first-child { margin-top: 10px; padding-top: 0; border-top: none; }')
    $null = $sb.AppendLine('    .suite-head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 8px; align-items: baseline; }')
    $null = $sb.AppendLine('    .suite-name { font-weight: 600; font-size: 15px; color: var(--accent); }')
    $null = $sb.AppendLine('    .suite-summary { color: var(--muted); font-size: 13px; margin: 2px 0 8px; }')
    $null = $sb.AppendLine('    table { width: 100%; border-collapse: collapse; font-size: 13px; }')
    $null = $sb.AppendLine('    th, td { text-align: left; padding: 7px 8px; border-bottom: 1px solid rgba(51,65,85,.6); vertical-align: top; }')
    $null = $sb.AppendLine('    th { color: var(--muted); font-weight: 500; font-size: 12px; }')
    $null = $sb.AppendLine('    .badge { display: inline-block; padding: 2px 7px; border-radius: 999px; font-size: 11px; font-weight: 600; text-transform: uppercase; }')
    $null = $sb.AppendLine('    .b-passed { background: rgba(34,197,94,.16); color: var(--ok); }')
    $null = $sb.AppendLine('    .b-failed { background: rgba(239,68,68,.18); color: var(--fail); }')
    $null = $sb.AppendLine('    .b-skipped { background: rgba(234,179,8,.18); color: var(--skip); }')
    $null = $sb.AppendLine('    .mono { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 12.5px; }')
    $null = $sb.AppendLine('    .cases { margin-top: 6px; padding-left: 14px; color: var(--muted); font-size: 12px; }')
    $null = $sb.AppendLine('    .err { color: var(--fail); margin-top: 4px; white-space: pre-wrap; word-break: break-word; }')
    $null = $sb.AppendLine('    .hidden { display: none !important; }')
    $null = $sb.AppendLine('  </style>')
    $null = $sb.AppendLine('</head>')
    $null = $sb.AppendLine('<body>')
    $null = $sb.AppendLine('<div class="wrap">')
    $null = $sb.AppendLine('  <header>')
    $null = $sb.AppendLine('    <h1>DockCore — Каталог тестов</h1>')
    $null = $sb.AppendLine("    <div class=`"meta`">Сгенерировано: $(Encode-Html $Catalog.generatedAt)</div>")
    $null = $sb.AppendLine('  </header>')
    $null = $sb.AppendLine('  <section class="stats">')
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Области</div><div class=`"stat-val`">$($s.areas)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Наборы</div><div class=`"stat-val`">$($s.suites)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Методы</div><div class=`"stat-val`">$($s.methods)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Кейсы</div><div class=`"stat-val`">$($s.cases)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Пройдены</div><div class=`"stat-val c-ok`">$($s.passed)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Сбои</div><div class=`"stat-val c-fail`">$($s.failed)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Пропущены</div><div class=`"stat-val c-skip`">$($s.skipped)</div></div>")
    $null = $sb.AppendLine("    <div class=`"stat`"><div class=`"stat-label`">Время</div><div class=`"stat-val`">$(Encode-Html (Format-Duration $s.durationMs))</div></div>")
    $null = $sb.AppendLine('  </section>')
    $null = $sb.AppendLine('  <div class="toolbar">')
    $null = $sb.AppendLine('    <input id="search" class="search" type="search" placeholder="Поиск по области, классу, методу или описанию..." />')
    $null = $sb.AppendLine('    <div class="filters">')
    $null = $sb.AppendLine('      <button class="btn active" data-status="all">Все</button>')
    $null = $sb.AppendLine('      <button class="btn" data-status="passed">Пройдены</button>')
    $null = $sb.AppendLine('      <button class="btn" data-status="failed">Сбои</button>')
    $null = $sb.AppendLine('      <button class="btn" data-status="skipped">Пропущены</button>')
    $null = $sb.AppendLine('    </div>')
    $null = $sb.AppendLine('  </div>')

    foreach ($area in $Catalog.areas) {
        $openAttr = if ($area.failed -gt 0) { ' open' } else { '' }
        $null = $sb.AppendLine("  <details class=`"area`" data-area=`"$(Encode-Html $area.name)`"$openAttr>")
        $null = $sb.AppendLine('    <summary>')
        $null = $sb.AppendLine("      <span>$(Encode-Html $area.name)</span>")
        $null = $sb.AppendLine("      <span class=`"meta`">$($area.suiteCount) наб. · $($area.methodCount) мет. · $($area.caseCount) кейс. · <span class=`"badge b-$($area.status)`">$($area.status)</span></span>")
        $null = $sb.AppendLine('    </summary>')
        $null = $sb.AppendLine('    <div class="area-body">')

        foreach ($suite in $area.suites) {
            $null = $sb.AppendLine("      <div class=`"suite`" data-suite=`"$(Encode-Html $suite.name)`">")
            $null = $sb.AppendLine('        <div class="suite-head">')
            $null = $sb.AppendLine("          <span class=`"suite-name mono`">$(Encode-Html $suite.name)</span>")
            $null = $sb.AppendLine("          <span class=`"meta`">$($suite.methodCount) мет. · $($suite.caseCount) кейс. · $(Encode-Html (Format-Duration $suite.durationMs))</span>")
            $null = $sb.AppendLine('        </div>')
            $null = $sb.AppendLine("        <div class=`"suite-summary`">$(Encode-Html $suite.summary)</div>")
            $null = $sb.AppendLine('        <table>')
            $null = $sb.AppendLine('          <thead><tr><th style="width:32%">Тест</th><th>Что проверяет</th><th style="width:110px">Статус</th><th style="width:90px">Время</th></tr></thead>')
            $null = $sb.AppendLine('          <tbody>')

            foreach ($method in $suite.methods) {
                $searchBlob = ($area.name + ' ' + $suite.name + ' ' + $suite.summary + ' ' + $method.name + ' ' + $method.summary).ToLowerInvariant()
                $null = $sb.AppendLine("            <tr class=`"test-row`" data-status=`"$($method.status)`" data-search=`"$(Encode-Html $searchBlob)`">")
                $caseSuffix = if ($method.caseCount -gt 1) { " <span class=`"meta`">($($method.caseCount))</span>" } else { '' }
                $null = $sb.AppendLine("              <td class=`"mono`">$(Encode-Html $method.name)$caseSuffix</td>")
                $null = $sb.Append('              <td>' + (Encode-Html $method.summary))
                if ($method.caseCount -gt 1 -or $method.failed -gt 0) {
                    $null = $sb.Append('<details class="cases"><summary>Кейсы (' + $method.caseCount + ')</summary>')
                    foreach ($c in $method.cases) {
                        $null = $sb.Append("<div><span class=`"badge b-$($c.outcome)`">$($c.outcome)</span> <span class=`"mono`">$(Encode-Html $c.displayName)</span> ($(Encode-Html (Format-Duration $c.durationMs)))")
                        if ($c.Contains('error')) {
                            $null = $sb.Append("<div class=`"err`">$(Encode-Html $c['error'])</div>")
                        }
                        $null = $sb.Append('</div>')
                    }
                    $null = $sb.Append('</details>')
                }
                $null = $sb.AppendLine('</td>')
                $null = $sb.AppendLine("              <td><span class=`"badge b-$($method.status)`">$($method.status)</span></td>")
                $null = $sb.AppendLine("              <td class=`"meta`">$(Encode-Html (Format-Duration $method.durationMs))</td>")
                $null = $sb.AppendLine('            </tr>')
            }

            $null = $sb.AppendLine('          </tbody>')
            $null = $sb.AppendLine('        </table>')
            $null = $sb.AppendLine('      </div>')
        }

        $null = $sb.AppendLine('    </div>')
        $null = $sb.AppendLine('  </details>')
    }

    $null = $sb.AppendLine('</div>')
    $null = $sb.AppendLine('<script>')
    $null = $sb.AppendLine('  (function () {')
    $null = $sb.AppendLine('    const search = document.getElementById("search");')
    $null = $sb.AppendLine('    const buttons = Array.from(document.querySelectorAll(".btn[data-status]"));')
    $null = $sb.AppendLine('    let activeStatus = "all";')
    $null = $sb.AppendLine('    function applyFilter() {')
    $null = $sb.AppendLine('      const q = search.value.trim().toLowerCase();')
    $null = $sb.AppendLine('      document.querySelectorAll("details.area").forEach(area => {')
    $null = $sb.AppendLine('        let areaVisible = 0;')
    $null = $sb.AppendLine('        area.querySelectorAll(".suite").forEach(suite => {')
    $null = $sb.AppendLine('          let suiteVisible = 0;')
    $null = $sb.AppendLine('          suite.querySelectorAll("tr.test-row").forEach(row => {')
    $null = $sb.AppendLine('            const statusOk = activeStatus === "all" || row.dataset.status === activeStatus;')
    $null = $sb.AppendLine('            const queryOk = !q || row.dataset.search.includes(q);')
    $null = $sb.AppendLine('            const show = statusOk && queryOk;')
    $null = $sb.AppendLine('            row.classList.toggle("hidden", !show);')
    $null = $sb.AppendLine('            if (show) suiteVisible++;')
    $null = $sb.AppendLine('          });')
    $null = $sb.AppendLine('          suite.classList.toggle("hidden", suiteVisible === 0);')
    $null = $sb.AppendLine('          areaVisible += suiteVisible;')
    $null = $sb.AppendLine('        });')
    $null = $sb.AppendLine('        area.classList.toggle("hidden", areaVisible === 0);')
    $null = $sb.AppendLine('        if ((q || activeStatus !== "all") && areaVisible > 0) area.open = true;')
    $null = $sb.AppendLine('      });')
    $null = $sb.AppendLine('    }')
    $null = $sb.AppendLine('    search.addEventListener("input", applyFilter);')
    $null = $sb.AppendLine('    buttons.forEach(btn => btn.addEventListener("click", () => {')
    $null = $sb.AppendLine('      buttons.forEach(b => b.classList.remove("active"));')
    $null = $sb.AppendLine('      btn.classList.add("active");')
    $null = $sb.AppendLine('      activeStatus = btn.dataset.status;')
    $null = $sb.AppendLine('      applyFilter();')
    $null = $sb.AppendLine('    }));')
    $null = $sb.AppendLine('  })();')
    $null = $sb.AppendLine('</script>')
    $null = $sb.AppendLine('</body>')
    $null = $sb.AppendLine('</html>')
    return $sb.ToString()
}

$docs = Read-XmlDocumentation -Path $XmlDocPath
$cases = Read-TrxResults -Path $TrxPath
$catalog = Build-Catalog -Docs $docs -Cases $cases

$resolvedHtmlPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($HtmlOutputPath)
$resolvedJsonPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($JsonOutputPath)

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
foreach ($outPath in @($resolvedHtmlPath, $resolvedJsonPath)) {
    $dir = Split-Path -Path $outPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($dir)) {
        $null = New-Item -ItemType Directory -Path $dir -Force
    }
}

$json = $catalog | ConvertTo-Json -Depth 10
[System.IO.File]::WriteAllText($resolvedJsonPath, $json, $utf8NoBom)
[System.IO.File]::WriteAllText($resolvedHtmlPath, (Render-Html -Catalog $catalog), $utf8NoBom)

Write-Output ("Generated test catalog: {0} areas, {1} suites, {2} methods, {3} cases ({4} passed, {5} failed, {6} skipped)." -f `
    $catalog.summary.areas, $catalog.summary.suites, $catalog.summary.methods, $catalog.summary.cases, `
    $catalog.summary.passed, $catalog.summary.failed, $catalog.summary.skipped)
