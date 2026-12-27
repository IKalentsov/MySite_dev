# MySite

The personal site of Илья Каленцов: a page about him as a developer, and the projects he has
built. Russian by default, English behind a switch.

It is built to grow. It starts as one public page, laid out so that the administration panel and
more content can follow without being rebuilt from scratch.

## Where things are

| Path | What |
|---|---|
| `backend/` | The .NET 11 API — `src/MySite.{Domain,Application,Contracts,Infrastructure.Postgres,Web}` plus `tests/` |
| `frontend/` | The Next.js app — a pnpm monorepo: `apps/web` and `packages/{ui,api-client,shared,eslint-config,tsconfig}` |
| `.agents/` | The skills the project's agents use, and the standing contract for ticket executors (`AGENT-TASKS.md`) |
| `AGENTS.md` | Agent instructions: the guidelines block, the pointers to the standards documents and the `## Agent skills` block |
| `CODING_STANDARDS.md` | How code is written here: architecture, backend, frontend, toolchain, quality |
| `SKILLS.md` | What every skill in the project does, split by how it is reached |
| `ARCHITECTURE.md` | The stack, the projects and the direction dependencies may point |
| `WORKFLOW.md` | The exact commands: build, test, database, seed, the frontend, the generated client — plus the definition of done and the journal of deviations |
| [`docs/README.md`](docs/README.md) | The map of the documentation: which file answers which question |
| [`docs/product.md`](docs/product.md) | What the site is, its first-version scope, current state, deferred texts and next directions |
| [`docs/run-locally.md`](docs/run-locally.md) | The order to run it locally — Docker, the schema, the seed, Visual Studio, the page — with the file map and the usual failures; in Russian, for the owner |
| `docs/standards/process.md` | How work is done: the git protocol, how skills are reached, engineering discipline |
| `docs/standards/facts.md` | The project's own facts: stack, paths, versions, decisions, open questions |
| `docs/agents/` | The per-repo configuration the engineering skills read: issue tracker, triage labels, domain docs |
| `GLOSSARY.md` | The project's vocabulary |
| `docs/adr/` | Decisions that are hard to reverse, and why |
| `docs/research/` | Dated evidence behind decisions already made; not living instructions |

## Running it locally

[`docs/run-locally.md`](docs/run-locally.md) (in Russian) is the order of operations: Docker Desktop
and the PostgreSQL container, the migration and the seed, the API in Visual Studio (startup project
`MySite.Web`, launch profile `http`), then `pnpm dev` in `frontend/` for the page on `:3000`. It
also lists the two untracked files a fresh clone needs, the map of what lives where, and the fixes
for the failures that actually happen.

The API builds clean and `dotnet test MySite.slnx` is green: the unit project covers the domain
rules, the seed pipeline and the locale fallback; the architecture project enforces the dependency
direction and applies every rule to a deliberately broken fixture assembly; the integration project
runs the seed command against a real PostgreSQL container. The database schema is created by a
single migration, so the API can run against a fresh database once the connection string is set.
The full command reference is in [`WORKFLOW.md`](WORKFLOW.md).
