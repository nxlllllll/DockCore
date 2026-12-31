# Plan once from both clean exports. A file can exist on only one side of the diff.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $BaseRoot,
    [Parameter(Mandatory)][string] $HeadRoot,
    [Parameter(Mandatory)][AllowEmptyCollection()][string[]] $ChangedPaths
)

$ErrorActionPreference = 'Stop'
$sdk = 'sdk/DockCore.Sdk/'
$tests = 'tests/DockCore.Tests/'
$inventory = @{}
foreach ($side in 'base', 'head') {
    $source = if ($side -eq 'base') { $BaseRoot } else { $HeadRoot }
    $inventory[$side] = @(Get-ChildItem -LiteralPath (Join-Path $source $sdk) -File -Recurse -Filter '*.cs' |
        ForEach-Object { [IO.Path]::GetRelativePath($source, $_.FullName).Replace('\', '/') })
}

$all = @($inventory.base + $inventory.head | Sort-Object -CaseSensitive -Unique)
$selected = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$unmapped = @()
foreach ($path in $ChangedPaths) {
    if ($path -clike "$sdk*.cs") {
        if ($path -cnotin $all) { throw "SDK source missing from both exports: $path" }
        [void] $selected.Add($path)
        continue
    }

    $isTest = $path -clike "$tests*.cs"
    $isContract = $path -clike 'contracts/sdui/*.json'
    if (!$isTest -and !$isContract) { continue }

    $tokens = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $enumeratesRegistry = $false
    if ($isTest) {
        # Inspect the old test too: a removed assertion may contain the only reference.
        foreach ($source in $BaseRoot, $HeadRoot) {
            $test = Join-Path $source $path
            if (Test-Path -LiteralPath $test -PathType Leaf) {
                $text = [IO.File]::ReadAllText($test)
                if ($text -cmatch '\bResolveDerivedTypes\s*<\s*(UiNode|SduiAction)\b') {
                    $enumeratesRegistry = $true
                }
                foreach ($token in [regex]::Matches($text, '\w+')) {
                    [void] $tokens.Add($token.Value)
                }
            }
        }
        [void] $tokens.Add(([IO.Path]::GetFileNameWithoutExtension($path) -creplace 'Tests$', ''))
    }
    $direct = @($all | Where-Object { $tokens.Contains([IO.Path]::GetFileNameWithoutExtension($_)) })

    # Follow the SDK families behind indirect calls, regardless of the test suite's filename.
    $areas = @()
    # Registry enumeration can exercise types not mentioned anywhere in the test.
    if ($isContract -or $enumeratesRegistry) {
        $areas += 'Sdui/', 'Serialization/', 'SduiContract.cs'
    }
    if ($path -clike "${tests}Fixtures/Sdui/*.cs" -or $path -clike "${tests}Fixtures/Json/*.cs" -or
        $direct -clike "${sdk}Serialization/*" -or $direct -clike "${sdk}Sdui/Serialization/*") {
        $areas += 'Sdui/Serialization/', 'Serialization/'
    }
    if ($path -clike "${tests}Fixtures/Modules/*.cs" -or
        ($direct -clike "${sdk}Modules/*" -cnotlike "${sdk}Modules/Routing/*")) {
        $areas += 'Modules/', 'Errors/', 'Serialization/'
    }
    if ($direct -clike "${sdk}Modules/Routing/*") { $areas += 'Modules/Routing/' }
    $targets = $direct
    foreach ($area in $areas) { $targets += $all -clike "$sdk$area*" }
    if (!$targets.Count) { $unmapped += $path }
    $selected.UnionWith([string[]] $targets)
}

$plan = [ordered]@{ unmapped = $unmapped }
foreach ($side in 'base', 'head') {
    $plan[$side] = @($inventory[$side] | Where-Object { $selected.Contains($_) } | Sort-Object -CaseSensitive)
}
$plan
