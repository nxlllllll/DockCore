<#
.SYNOPSIS
    Self-tests New-TestCatalog.ps1 with synthetic XML documentation and TRX fixtures.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Path $MyInvocation.MyCommand.Path -Parent
$generator = Join-Path $scriptDir 'New-TestCatalog.ps1'

function Assert-Equal {
    param($Actual, $Expected, [string]$Message)
    if ($Actual -ne $Expected) {
        throw "Assertion failed ($Message): expected '$Expected', got '$Actual'."
    }
}

function Assert-Contains {
    param([string]$Text, [string]$Substring, [string]$Message)
    if (-not $Text.Contains($Substring, [System.StringComparison]::Ordinal)) {
        throw "Assertion failed ($Message): expected text to contain '$Substring'."
    }
}

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ("dockcore-catalog-test-" + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $temp -Force

try {
    $xmlPath = Join-Path $temp 'Sample.Tests.xml'
    $trxPath = Join-Path $temp 'Sample.trx'
    $outDir = Join-Path $temp 'out'
    $htmlPath = Join-Path $outDir 'test-catalog.html'
    $jsonPath = Join-Path $outDir 'test-catalog.json'

    @'
<?xml version="1.0"?>
<doc>
  <assembly><name>DockCore.Tests</name></assembly>
  <members>
    <member name="T:DockCore.Tests.Api.Hubs.SampleHubTests">
      <summary>Проверяет <see cref="T:DockCore.ControlPlane.Api.AgentHub"/> и &lt;теги&gt;.</summary>
    </member>
    <member name="M:DockCore.Tests.Api.Hubs.SampleHubTests.Connect_ShouldSucceed(System.Int32)">
      <summary>Подключение с параметрами проходит успешно.</summary>
    </member>
    <member name="M:DockCore.Tests.Api.Hubs.SampleHubTests.Disconnect_ShouldReportError">
      <summary>Обрыв связи возвращает ошибку.</summary>
    </member>
    <member name="T:DockCore.Tests.Quality.SampleQualityTests">
      <summary>Проверяет правила качества.</summary>
    </member>
    <member name="M:DockCore.Tests.Quality.SampleQualityTests.Skipped_Check">
      <summary>Пропущенная проверка.</summary>
    </member>
  </members>
</doc>
'@ | Set-Content -LiteralPath $xmlPath -Encoding utf8NoBOM

    @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun id="11111111-1111-1111-1111-111111111111" name="sample" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult executionId="1" testId="t1" testName="Connect_ShouldSucceed(1)" duration="00:00:00.0150000" outcome="Passed" />
    <UnitTestResult executionId="2" testId="t2" testName="Connect_ShouldSucceed(2)" duration="00:00:00.0250000" outcome="Passed" />
    <UnitTestResult executionId="3" testId="t3" testName="Disconnect_ShouldReportError" duration="00:00:00.1000000" outcome="Failed">
      <Output>
        <ErrorInfo>
          <Message>Expected &lt;ok&gt; but got error</Message>
        </ErrorInfo>
      </Output>
    </UnitTestResult>
    <UnitTestResult executionId="4" testId="t4" testName="Skipped_Check" duration="00:00:00.0000000" outcome="NotExecuted" />
  </Results>
  <TestDefinitions>
    <UnitTest name="Connect_ShouldSucceed(1)" id="t1">
      <TestMethod className="DockCore.Tests.Api.Hubs.SampleHubTests" name="Connect_ShouldSucceed" />
    </UnitTest>
    <UnitTest name="Connect_ShouldSucceed(2)" id="t2">
      <TestMethod className="DockCore.Tests.Api.Hubs.SampleHubTests" name="Connect_ShouldSucceed" />
    </UnitTest>
    <UnitTest name="Disconnect_ShouldReportError" id="t3">
      <TestMethod className="DockCore.Tests.Api.Hubs.SampleHubTests" name="Disconnect_ShouldReportError" />
    </UnitTest>
    <UnitTest name="Skipped_Check" id="t4">
      <TestMethod className="DockCore.Tests.Quality.SampleQualityTests" name="Skipped_Check" />
    </UnitTest>
  </TestDefinitions>
</TestRun>
'@ | Set-Content -LiteralPath $trxPath -Encoding utf8NoBOM

    & $generator -XmlDocPath $xmlPath -TrxPath $trxPath -HtmlOutputPath $htmlPath -JsonOutputPath $jsonPath | Out-Null

    $json = Get-Content -LiteralPath $jsonPath -Raw -Encoding utf8 | ConvertFrom-Json
    Assert-Equal $json.summary.areas 2 'areas'
    Assert-Equal $json.summary.suites 2 'suites'
    Assert-Equal $json.summary.methods 3 'methods'
    Assert-Equal $json.summary.cases 4 'cases'
    Assert-Equal $json.summary.passed 2 'passed'
    Assert-Equal $json.summary.failed 1 'failed'
    Assert-Equal $json.summary.skipped 1 'skipped'

    $apiArea = $json.areas | Where-Object { $_.name -eq 'Api/Hubs' }
    Assert-Equal $apiArea.status 'failed' 'api area status'
    $suite = $apiArea.suites[0]
    Assert-Equal $suite.summary 'Проверяет AgentHub и <теги>.' 'suite summary with see cref'
    $connect = $suite.methods | Where-Object { $_.name -eq 'Connect_ShouldSucceed' }
    Assert-Equal $connect.caseCount 2 'parameterized case count'
    Assert-Equal $connect.status 'passed' 'parameterized status'
    Assert-Equal $connect.summary 'Подключение с параметрами проходит успешно.' 'connect method summary'
    $disconnect = $suite.methods | Where-Object { $_.name -eq 'Disconnect_ShouldReportError' }
    Assert-Equal $disconnect.status 'failed' 'failed status'
    Assert-Equal $disconnect.summary 'Обрыв связи возвращает ошибку.' 'disconnect method summary'
    Assert-Equal $disconnect.cases[0].error 'Expected <ok> but got error' 'error message'

    $html = Get-Content -LiteralPath $htmlPath -Raw -Encoding utf8
    Assert-Contains $html 'DockCore — Каталог тестов' 'html title'
    Assert-Contains $html 'Проверяет AgentHub и &lt;теги&gt;.' 'html escaped summary'
    Assert-Contains $html 'Подключение с параметрами проходит успешно.' 'html connect method summary'
    Assert-Contains $html 'Обрыв связи возвращает ошибку.' 'html disconnect method summary'
    Assert-Contains $html 'Expected &lt;ok&gt; but got error' 'html escaped error'
    Assert-Contains $html 'Connect_ShouldSucceed(1)' 'parameterized case in html'

    # Single-test TRX + relative output paths resolved against $PWD (regression for F2 and F3).
    $singleTrxPath = Join-Path $temp 'Single.trx'
    @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun id="22222222-2222-2222-2222-222222222222" name="single" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult executionId="1" testId="t1" testName="Disconnect_ShouldReportError" duration="00:00:00.0100000" outcome="Passed" />
  </Results>
  <TestDefinitions>
    <UnitTest name="Disconnect_ShouldReportError" id="t1">
      <TestMethod className="DockCore.Tests.Api.Hubs.SampleHubTests" name="Disconnect_ShouldReportError" />
    </UnitTest>
  </TestDefinitions>
</TestRun>
'@ | Set-Content -LiteralPath $singleTrxPath -Encoding utf8NoBOM

    Push-Location -LiteralPath $temp
    try {
        & $generator -XmlDocPath $xmlPath -TrxPath $singleTrxPath -HtmlOutputPath 'rel-out/single.html' -JsonOutputPath 'rel-out/single.json' | Out-Null
    }
    finally {
        Pop-Location
    }

    $singleJsonPath = Join-Path (Join-Path $temp 'rel-out') 'single.json'
    $singleHtmlPath = Join-Path (Join-Path $temp 'rel-out') 'single.html'
    Assert-Equal (Test-Path -LiteralPath $singleJsonPath) $true 'relative json exists in $PWD'
    Assert-Equal (Test-Path -LiteralPath $singleHtmlPath) $true 'relative html exists in $PWD'
    $singleJson = Get-Content -LiteralPath $singleJsonPath -Raw -Encoding utf8 | ConvertFrom-Json
    Assert-Equal $singleJson.summary.cases 1 'single-test case count'
    Assert-Equal $singleJson.summary.passed 1 'single-test passed count'

    Write-Output 'Verified test catalog generator (JSON + HTML, parameterized, failed, skipped, single-case, relative paths, escaping).'
}
finally {
    if (Test-Path -LiteralPath $temp) {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
