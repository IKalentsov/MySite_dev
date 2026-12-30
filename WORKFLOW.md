# WORKFLOW.md

Build, test and run commands for this repository, and what "done" means here. Every command below
was run in this environment.

## Build

Run from `backend/`:

```powershell
dotnet build MySite.slnx
```

Inside an agent sandbox add `-m:1`: a multi-process build opens named pipes, which the sandbox
blocks. Without network access the NuGet audit turns into an error, so restore runs with it disabled
(`-p:NuGetAudit=false`) or from the local cache; packages missing from the cache are restored by the
user, and the agent then builds without restore.

The solution file is `MySite.slnx` — the XML solution format, not `.sln`. Build the net11.0 projects
with the .NET 11 SDK. Both workflows use 11.0.101.

The build is clean by construction. `Directory.Build.props` sets `TreatWarningsAsErrors` with
`AnalysisMode=All` and four analyser packs (Roslynator, Meziantou, AsyncFixer, SonarAnalyzer), so
any finding is an error and there is no "builds with warnings" state.

## Test

Run from `backend/` **only**. `backend/global.json` is what selects the test runner
(`Microsoft.Testing.Platform`); running `dotnet test` from the repository root finds no
`global.json` and fails with "Testing with VSTest target is no longer supported by
Microsoft.Testing.Platform on .NET 10 SDK and later".

```powershell
dotnet test MySite.slnx
```

There is a second, faster way to run the same tests: invoke the built test assembly directly.

```powershell
dotnet tests\MySite.UnitTests\bin\Debug\net11.0\MySite.UnitTests.dll
dotnet tests\MySite.ArchitectureTests\bin\Debug\net11.0\MySite.ArchitectureTests.dll
dotnet tests\MySite.IntegrationTests\bin\Debug\net11.0\MySite.IntegrationTests.dll
```

| Way | Who uses it | What it prints |
|---|---|---|
| `dotnet test MySite.slnx` | the owner and CI | one summary for the whole solution |
| direct assembly run | the agent, while working | per-assembly numbers (`Total`, `Failed`, `Succeeded`) and exit code 0 |

Both are correct; the direct run is what an executor uses because it gives exact numbers per project
and does not depend on the solution-wide runner.

**All three test projects hold tests, and a run is green.** `dotnet test MySite.slnx` exits with code
0 when every test passes: the unit project covers the domain rules, the seed pipeline and the locale
fallback; the architecture project checks the dependency direction and the naming conventions, and
runs each rule against a deliberately broken fixture assembly that must fail it; the integration
project starts its own PostgreSQL container through Testcontainers, so Docker has to be running for
the solution-wide run.

## Local Compose stack

Run from the repository root. Copy `.env.example` to `.env` and replace the temporary password.
For existing data, follow the [backup and transition steps](docs/run-locally.md) first.
Compose keeps the original project and volume (`backend_postgres-data`).

```powershell
docker compose up --build -d
docker compose ps -a
docker compose logs --tail 50 migrate api web
docker compose run --rm --no-deps api seed --file content/site-content.json --preview
docker compose run --rm --no-deps api seed --file content/site-content.json
docker compose run --rm --no-deps api password
docker compose down
```

PostgreSQL readiness gates EF migrations, then API readiness gates Next.js. Visit localhost:3000
and localhost:5054/health/ready. Import and password setup are optional. Adding `--confirm`
to the import can overwrite edits. Rebuild after source changes (no hot reload).
Only `down -v` removes the volume.

To reproduce the PR smoke test, install the frontend dependencies and Chromium as in
[End-to-end tests](#end-to-end-tests), then run `node frontend/apps/web/e2e/compose.mjs`
from the root. It uses a unique project, temporary credentials and dynamic loopback ports,
checks the public page and owner edits across recreation and removes its own volume.

## Database

For native development run `docker compose up -d --wait postgres` from the root, then switch to
`backend/` for the migration and API commands below.

**It listens on `localhost:5433`, not 5432.** A native PostgreSQL service is installed on this
machine and owns port 5432, and Windows resolves `localhost` to `::1` first — a container published
on 5432 is never reached, and the application silently talks to the local server instead. That is
also why the template picks its own port.

The schema lives in generated migrations. Apply them with:

```powershell
dotnet ef database update -p src/MySite.Infrastructure.Postgres -s src/MySite.Web
```

The connection string lives in `src/MySite.Web/appsettings.Development.json`, which git ignores, so
no credential is committed. `dotnet ef` reads the launch profile, which sets the Development
environment, so it finds the same file.

`MySite.Web` carries `Microsoft.EntityFrameworkCore.Design` because `dotnet ef` needs it in the
startup project; in the infrastructure project the same package is `PrivateAssets="all"`, so it
does not flow onward. Migration files are declared as generated code by the `.editorconfig` beside
them, which keeps the analysers off code nobody wrote instead of silencing rules one by one.

## Seed content

The site's texts live in `backend/content/site-content.json` and reach the database through a
command — not through an endpoint and not through a migration
([ADR-0007](docs/adr/0007-content-seeding-through-a-command.md)). Run it from `backend/`:

```powershell
dotnet run --project src/MySite.Web -- seed --file ../../content/site-content.json
```

The path is resolved against the process's current directory, never against the Web project's
content root. `dotnet run` starts the application with `src/MySite.Web` as its working directory, so
from `backend/` the file is `../../content/site-content.json`; an absolute path works as well. The
command is logged with the path it actually read, so a wrong path is visible before anything is
written. A rerun converges: the profile is created once and updated in place on later runs, projects
are matched by `link`, each project's translation rows and stack become exactly what the file says,
and a project missing from the file is reported but never deleted. Exit codes: `0` seeded, `1`
invalid input (the messages go to stderr), `2` database failure. The file's shape and rules are
documented in `backend/content/README.md`; the shipped texts are placeholders, and writing the
owner's real texts is deliberately deferred ([`docs/product.md`](docs/product.md)).

## Set or replace the owner password

After migration, run `dotnet run --project src/MySite.Web -- password` from `backend/`.
Enter the password at the prompt. Changing it revokes existing sessions. Open `/admin` on the site.

## Run the API

```powershell
dotnet run --project src/MySite.Web
```

It listens on `http://localhost:5054`. `src/MySite.Web/Content.http` holds a request for every
endpoint and for both health probes. In Development the OpenAPI document is at
`/openapi/v1.json` and Scalar renders it at `/scalar/v1`.

The same sequence with Visual Studio — which file to open, which launch profile, and when the
migration and the seed run — is in [`docs/run-locally.md`](docs/run-locally.md) (in Russian).

The connection string placeholder in `appsettings.json` (`ConnectionStrings:DefaultConnection` set
to `""`) causes a startup exception if no real value is provided — see the infrastructure layer's
`AddInfrastructure` extension for the check.

## Frontend

Run from `frontend/`:

```powershell
pnpm install --frozen-lockfile
pnpm lint
pnpm typecheck
pnpm build
```

The workspace is a pnpm monorepo: `apps/web` (Next.js App Router) and the packages
`ui`, `api-client`, `shared`, `eslint-config`, `tsconfig`. Versions are stated once, in the
`catalog:` of `frontend/pnpm-workspace.yaml`; every `package.json` references `catalog:` and never
repeats a range. Node 24 or newer and pnpm 12.9.1 are expected (`engines.node`,
`devEngines.packageManager`), and the lockfile is `frontend/pnpm-lock.yaml`.

| Command | What it checks |
|---|---|
| `pnpm lint` | ESLint 10 flat config: typed linting (`parserOptions.projectService`), FSD layer and slice boundaries (`eslint-plugin-boundaries` plus `import/no-restricted-paths`), deep `@mysite/ui/*` imports, and no conflict with Prettier (`eslint-config-prettier/flat`). Runs without `--cache` |
| `pnpm typecheck` | `next typegen` and `tsc --noEmit` in `apps/web`, plus `tsc --noEmit` in the typed workspace packages (root `pnpm --recursive --if-present run typecheck`) |
| `pnpm build` | `next build` for `apps/web`; it also type-checks the routes and writes the production bundle |
| `pnpm --filter @mysite/api-client generate` | regenerates the client types from `backend/docs/openapi.json`; see "Generated API client" below |
| `pnpm test` | Vitest followed by [isolated Playwright](#end-to-end-tests). |
| `pnpm --filter @mysite/web test:e2e` | Playwright and its configuration test. See [prerequisites](#end-to-end-tests). |

`pnpm format` rewrites files with Prettier 3.9.9 and `pnpm format:check` reports instead of writing.
Formatting is not a gate of its own: ESLint only turns off the rules Prettier owns.

The Git hook is installed by `pnpm install`: `frontend/scripts/setup-git-hooks.mjs` points
`core.hooksPath` at `frontend/.githooks`, and its `pre-commit` runs lefthook with
`frontend/lefthook.yml`. Lint runs on the staged files; `tsc --noEmit` runs over the whole project
whenever a `.ts`/`.tsx` file is staged. The project-wide type check is deliberate — TypeScript
ignores `tsconfig.json` when files are passed on the command line — and `--cache` is deliberately
absent so typed and boundary rules do not reuse stale results. Lefthook looks for its
config at the Git root, which is the repository root, not `frontend/`; the committed hook therefore
passes `LEFTHOOK_CONFIG` explicitly instead of relying on `lefthook install`.

### GitHub Actions

- [Backend](.github/workflows/backend.yml) builds and tests the solution and checks the committed OpenAPI document.
- [Frontend](.github/workflows/frontend.yml) checks the generated client, lint, types, build and Vitest, then runs Playwright against Next.js, the API and PostgreSQL. API behaviour, migrations and seed data can change even when the schema stays the same.
- [Compose smoke](.github/workflows/compose.yml) runs the [Compose smoke test](#local-compose-stack) on pull requests only.

The PR columns use the target branch and the full PR diff. For a mixed change, combine the
workflows from all matching rows. A push to any other branch triggers no push workflow, but
updating an open PR can still trigger its PR checks.

| Changed files | PR to `develop` or `master` | PR to another branch | Push to `develop` or `master` |
|---|---|---|---|
| `backend/**` except `*.md`, including API code, migrations, seed, tests, build settings and `backend/docs/openapi.json` | Backend, Frontend, Compose | Frontend, Compose | Backend, Frontend |
| `frontend/**` except `*.md`, including workspace settings and Playwright tests | Frontend, Compose | Frontend, Compose | Frontend |
| `compose.yaml` or `.env.example` at the root | Compose | Compose | — |
| `.github/workflows/backend.yml` | Backend | — | Backend |
| `.github/workflows/frontend.yml` | Frontend | Frontend | Frontend |
| `.github/workflows/compose.yml` | Compose | Compose | — |
| `*.md` inside `backend/` or `frontend/` | Compose | Compose | — |
| Other paths, including root Markdown, `docs/`, `.scratch/` and root `.dockerignore` | — | — | — |

For example, editing a frontend README alongside API code runs all three workflows on a PR
to `develop`. Editing that README alone runs only Compose. The Compose build contexts are
`./backend` and `./frontend`, each with its own `.dockerignore`.

Once `workflow_dispatch` is on the default branch (`master`), open **Actions**, select
**Backend** or **Frontend**, choose **Run workflow** and select the branch to check.
Manual runs bypass path filters. Start each workflow separately to run both.
For the same workflow and branch, a new manual run cancels an earlier manual run
and leaves automatic checks running.

In `.github/workflows/frontend.yml`, with pnpm 12.31.0, Node 24.18.0 and .NET SDK 11.0.101
pinned, the job runs
`pnpm install --frozen-lockfile` → `pnpm --filter @mysite/api-client generate` → `git diff
--exit-code -- frontend/packages/api-client` → `pnpm lint` → `pnpm typecheck` → `pnpm build` →
install Chromium → `pnpm --filter @mysite/web test`.

The job builds the backend, installs dotnet-ef 11.0.1 and runs the same E2E command as local
development. Docker must be available. The backend workflow keeps its own Testcontainers setup.

## End-to-end tests

With dependencies installed, Docker running and dotnet-ef 11.0.1 on PATH, build once after
changing application code. Existing development servers can stay running. No Compose, development
settings, manual migration, password or seed step is needed for E2E.

```powershell
# from backend/
dotnet build MySite.slnx -m:1
Set-Location ../frontend
pnpm --filter @mysite/web exec playwright install chromium
pnpm build
pnpm --filter @mysite/web test:e2e
```

Use `pnpm test` from frontend for Vitest plus E2E, or `pnpm --filter @mysite/web test` for Vitest
alone. Run E2E through the package script so that `apps/web/e2e/run.mjs` owns the entire lifecycle.
It prints the run ID, Docker ID and loopback addresses. Each run starts PostgreSQL 18.6 on a
dynamic port, applies migrations to two fresh databases and imports the versioned site content.
Only the public database receives the 19 extra pagination projects. Only the admin database gets
an owner with a random password. The admin scenarios run one at a time. Both suites start
their own API and Next processes with separate copies of the production build.

| Spec | What it checks |
|---|---|
| `e2e/home.spec.ts` | Redirect from `/` to `/ru` and the document language |
| `e2e/page.spec.ts` | Profile, publication visibility, translation fallback, locale switch, cursor pagination, reflow at 320 and 360 px and system theme |
| `e2e/admin.spec.ts` | Sign-in, project publication with a long URL, profile edits, unsaved changes, database isolation and sign-out |
| `e2e/theme-admin.spec.ts` | System and manual themes, persistence across locales and admin on one origin, keyboard, contrast and narrow screens |

The screen's four states are component-level facts and live in Vitest: `_pages/home/ui/home-page-view.test.tsx`
covers empty, success and both partial results, `src/__tests__/loading.test.tsx` the loading skeleton and
`src/__tests__/error-boundary.test.tsx` the error boundary with its retry. Playwright checks the data path
those components receive from the real API.

For a local smoke, layout and theme check without Docker or the backend, use the built frontend:

```powershell
$env:E2E_SKIP_DATA_PATH = "1"
try { pnpm --filter @mysite/web test:e2e } finally { Remove-Item Env:E2E_SKIP_DATA_PATH }
```

CI rejects this flag. A failed Docker command or failed preparation fails the full suite.

Under `frontend/apps/web`, reports stay in `playwright-report/<id>` and test output in
`test-results/output-<id>`. Success, error and cancellation stop the child processes, remove
the container and its anonymous volume by container ID and remove `test-results/<id>`
and the printed `mysite-<id>` directory under the system temp root.
After a hard kill, use `docker ps -a --no-trunc --filter "label=mysite.e2e=<id>"` with the exact
printed run ID. Verify the name and ID before running `docker rm -fv <container-id>`. Check
the printed ports and process command lines before stopping any surviving children. Remove
only the matching temporary directories once those processes have stopped. Never clean by prefix.

## Generated API client

The frontend does not call the API with `fetch` and a hand-written URL: it imports
`@mysite/api-client`, a workspace package whose endpoint functions are typed from the backend's
OpenAPI document. Two artefacts are generated, both committed, and neither is edited by hand:

| Artefact | Generated by | Command |
|---|---|---|
| `backend/docs/openapi.json` | the backend build (`Microsoft.Extensions.ApiDescription.Server`) | below, from `backend/` |
| `frontend/packages/api-client/src/generated/openapi.d.ts` | `openapi-typescript` 7.13.0 | below, from `frontend/` |

`MySite.Web.csproj` keeps `OpenApiGenerateDocumentsOnBuild` **false**, so an ordinary build never
runs the app; the schema is taken by an explicit step:

```powershell
# Only has to be non-empty: the generator runs the app's entrypoint, and the
# infrastructure layer rejects an empty connection string. Nothing connects to a database.
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=5433;Database=MySite;Username=build;Password=build"
dotnet build src/MySite.Web/MySite.Web.csproj -m:1 -p:OpenApiGenerateDocumentsOnBuild=true
```

The file lands in `backend/docs/openapi.json` and is deterministic for a fixed backend: two runs
over the same code produce the same bytes. It is also the same bytes on Linux and on Windows: the
compiler writes its XML documentation file with CRLF on Windows, those line breaks reach the
descriptions as `\r\n`, and Linux produces `\n` for the same text — so a target in `MySite.Web.csproj`
normalizes the generated document to `\n`. Without it the CI diff would fail on every platform except
the one that committed the file. Then, from `frontend/`:

```powershell
pnpm --filter @mysite/api-client generate
```

When the API contract moves, both artefacts are regenerated in the same change:

1. change the backend (controller, DTO, route) and build normally;
2. take the new schema with the command above and commit `backend/docs/openapi.json`;
3. regenerate the types and commit `frontend/packages/api-client/src/generated/openapi.d.ts`.

The package's public API is `src/index.ts` only — `createApiClient`, `getHome`, `ApiError` and
public and admin contract types. The exports map and ESLint restrict deep imports.
Only the pages layer imports the package. Public reads use `_pages/home/api/get-home-content.ts`
and admin requests use `_pages/admin/api/admin-api.ts`. The base URL comes from
`API_BASE_URL` and defaults to `http://localhost:5054`; requests go out with `cache: "no-store"`.

`src/generated/openapi.d.ts` is not linted: the root flat config ignores it in `globalIgnores`,
because it is generated rather than authored and cannot be fixed here. `tsc --noEmit` still compiles
it, and the CI regeneration diff keeps it current — the ignore takes nothing away from the gate.

CI keeps the two artefacts honest, and the two checks catch different mistakes:

| Check | Job | Catches |
|---|---|---|
| `pnpm --filter @mysite/api-client generate` then `git diff --exit-code -- frontend/packages/api-client` | `.github/workflows/frontend.yml` | the schema moved, the types were not regenerated |
| the schema step above, then `git diff --exit-code -- docs/openapi.json` from `backend/` | `.github/workflows/backend.yml` | the backend moved, the committed schema was not regenerated |

Neither check needs a database or a running API: the first reads the committed schema, the second
only needs a non-empty connection string.

## Definition of done

1. For backend work, `dotnet build MySite.slnx` (inside the agent sandbox `dotnet build MySite.slnx
   -m:1`) is clean: no errors and no warnings.
2. `dotnet test MySite.slnx` is green — exit code 0 with tests actually passing — including the
   pre-existing tests. The architecture rules are checked against their negative fixture assembly,
   and the integration tests run against a real PostgreSQL container rather than an in-memory fake.
3. New behaviour is covered at the matching level: unit, integration, architecture.
4. No analyser is silenced to make the build pass. The finding is fixed, or the user decides on
   the suppression and it is recorded in the registry below.
5. Documentation reflects the change: `ARCHITECTURE.md` when the structure, a contract or the
   stack moved; `docs/product.md` when scope, current state or next direction changed;
   `CODING_STANDARDS.md` when a code rule changed; `docs/standards/process.md` or
   `docs/standards/facts.md` when a process rule or a project fact changed.
6. For frontend work, `pnpm lint`, `pnpm typecheck`, `pnpm build` and `pnpm test` from `frontend/`
   pass with no errors and no warnings; the Playwright data path runs on its isolated stack
   (`pnpm --filter @mysite/web test:e2e`). The build stays inside the bundle budget; a screen
   implements the four mandatory states and passes the accessibility checklist; and state that must
   be shareable through a link is reproducible from the URL.
7. Generated artefacts follow the contract in the same change: `backend/docs/openapi.json` and the
   client types are regenerated, not edited by hand, and the two CI diff checks pass.

The executor's side of this list — including the docker and migration commands and the exact
report format — is `.agents/AGENT-TASKS.md`.

## Disabled-rule registry

Suppressions inherited from the harness base's `.globalconfig` (`backend/.globalconfig`) carry
their reason in that file. Project-specific suppressions are added here, one row each: rule,
reason, date, who decided.

| Rule | Reason | Date | Decided by |
|---|---|---|---|
| — | none added yet | — | — |

## Deviations from the general rules

A deliberate departure from a project rule is not kept quiet: it is written down here with a date,
the requirement that does not apply, the reason, the scope and the **condition for coming back**.
A departure without an entry here is not a decision. The executor's copy of this journal is in
`.agents/AGENT-TASKS.md`, § 11.

| Date | Requirement that does not apply | Reason | Scope | Condition for coming back |
|---|---|---|---|---|
| 2026-10-07 | `dotnet format --verify-no-changes` is not available | The command opens the workspace through MSBuild and needs restore, which the agent sandbox does not run | Every task that would check style | Does not come back: style is checked by the build (`EnforceCodeStyleInBuild=true`) |
| 2026-12-02 | The expanded guides of `composition-patterns`, `react-best-practices` and `react-view-transitions` ship upstream as `AGENTS.md` | DSH loads any `AGENTS.md` inside a skill directory as directory instructions, so 196 KB of guide would enter every session that touches those folders. The file is renamed `GUIDE.md` and the one-line reference in each `SKILL.md` follows it | Those three verbs only; no other skill ships such a file | A DSH release that stops reading `AGENTS.md` inside a skill directory, or an upstream that names the guide something else |

Resolved departures were removed; their history stays in git.
