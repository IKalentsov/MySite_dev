#requires -Version 7.4
param([string]$Run, [string[]]$Assemblies)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$covered = [Collections.Generic.HashSet[string]]::new()
$reports = foreach ($suite in 'UnitTests', 'IntegrationTests') {
    $files = @(Get-ChildItem "$Run/$suite" -Filter 'coverage.cobertura*.xml' -File)
    if ($files.Count -ne 1) { throw "Expected one Cobertura report for $suite." }
    $xml = [xml](Get-Content $files[0].FullName -Raw)
    $packages = $xml.coverage.packages.package
    Write-Host "${suite} assemblies: $($packages.name -join ', ')"
    if (!$packages -or (Compare-Object $Assemblies $packages.name)) {
        throw "Expected $($Assemblies -join ', ') in $suite."
    }

    $lines = [Collections.Generic.HashSet[string]]::new()
    $hits = 0
    foreach ($package in $packages) {
        if (!$package.classes.class.lines.line) { throw "Empty package in $suite." }
        foreach ($class in $package.classes.class) {
            foreach ($line in $class.lines.line) {
                $key = "$($class.filename):$($line.number)"
                [void]$lines.Add($key)
                if ([int]$line.hits -gt 0) {
                    [void]$covered.Add($key)
                    $hits++
                }
            }
        }
    }
    if (!$hits -or $hits -ne $xml.coverage.'lines-covered' -or $lines.Count -ne $xml.coverage.'lines-valid') {
        throw "Empty or inconsistent coverage in $suite."
    }
    if ($suite -eq 'UnitTests') { $expected = $lines }
    elseif (!$lines.SetEquals($expected)) { throw 'Test suites report different executable lines.' }
    $files[0].FullName
}

$target = "$Run/report"
dotnet reportgenerator "-reports:$($reports -join ';')" "-targetdir:$target" '-reporttypes:Html;Cobertura'
$result = [xml](Get-Content "$target/Cobertura.xml" -Raw)
$total = $expected.Count
$count = $covered.Count
if ($total -ne $result.coverage.'lines-valid' -or $count -ne $result.coverage.'lines-covered' -or
    !(Get-Item "$target/index.html").Length) {
    throw 'Incomplete merged coverage report.'
}

$minimum = 70
$passed = 100 * $count -ge $minimum * $total
$status = if ($passed) { 'PASS' } else { 'FAIL' }
$percent = [Math]::Floor(10000 * $count / $total) / 100
$summary = 'Backend line coverage **{0:F2}%** ({1}/{2} lines). Required {3}%: **{4}**.' -f $percent, $count, $total, $minimum, $status
Write-Host $summary
Write-Host "$target/index.html"
if ($env:GITHUB_STEP_SUMMARY) { Add-Content $env:GITHUB_STEP_SUMMARY $summary }
if (!$passed) { throw "Backend line coverage is below $minimum%." }
