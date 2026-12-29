#requires -Version 7.4
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

dotnet tool restore
dotnet build MySite.slnx -m:1 -c Debug
dotnet test tests/MySite.ArchitectureTests --no-build -c Debug

# Never pick up reports left by an earlier run.
$run = "$PWD/TestResults/coverage/$([guid]::NewGuid())"
$solution = [xml](Get-Content MySite.slnx -Raw)
$assemblies = $solution.Solution.Folder.Project.Path -like 'src/*' |
    ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) }
$filters = foreach ($assembly in $assemblies) {
    '--coverlet-include'
    "[$assembly]*"
}

foreach ($suite in 'UnitTests', 'IntegrationTests') {
    dotnet test "tests/MySite.$suite" --no-build -c Debug --results-directory "$run/$suite" `
        --coverlet --coverlet-output-format cobertura @filters `
        --coverlet-exclude-by-file '**/MySite.Infrastructure.Postgres/Migrations/*.cs'
}

& "$PSScriptRoot/merge-coverage.ps1" -Run $run -Assemblies $assemblies
