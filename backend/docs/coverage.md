# Backend line coverage

From `backend/` with PowerShell 7.4+, the project .NET SDK and Docker running, run

```powershell
pwsh -NoProfile -File tools/coverage.ps1
```

The Backend workflow runs the same script. It restores the local ReportGenerator tool,
builds the solution once in Debug and runs architecture, unit and integration tests
with `--no-build`. Integration tests use PostgreSQL through Testcontainers.

Coverlet on Microsoft.Testing.Platform measures unit and integration tests separately.
The script checks the filters in `tests/testconfig.json` against the solution projects
under `src/` (Application, Contracts,
Domain, Infrastructure.Postgres and Web). Test assemblies, the architecture fixture, generated source under `obj/` and
generated EF files under `MySite.Infrastructure.Postgres/Migrations/` are outside the metric.
Files with no hits still contribute their executable lines.

Both reports must contain the same executable lines. The script checks ReportGenerator's
merged totals against the union of covered file and line pairs. A line hit in both suites
counts once. Missing, empty or inconsistent reports and failed tests fail the command.

Both the local command and CI require **at least 70%** of executable lines across
the five production projects. The check compares the exact counts before formatting
the percentage. For example, 6,999 of 10,000 lines fail and 7,000 pass.

The command prints the path to `TestResults/coverage/<run>/report/index.html`.
The same directory contains `Cobertura.xml`. In GitHub Actions, open the Backend run
summary for counts, percentage, threshold and verdict. The **backend-coverage**
artifact remains available even when coverage falls below the threshold.
Extract it before opening the HTML.
