# facts.md — the project's own facts

Facts, not rules: paths, versions, commands, decisions and the open questions. Reached from
`AGENTS.md` on demand, when a task needs a real value about this project.

## Project facts

**This section is the project's own memory.** A re-run of the harness deployment replaces the skills
and rewrites only the guidelines block in `AGENTS.md`; it never touches this file, so the facts below
survive.

| Fact | Value |
|---|---|
| Standards | `CODING_STANDARDS.md` states how code is written; this file states how work is done, and holds the project's facts |
| Skills installed | 48, flat in `.dsh/skills`. The four `sqlserver-*` skills were removed on the owner's decision — the database is PostgreSQL, not SQL Server — and `karpathy-guidelines` was dropped because its text is the guidelines block in `AGENTS.md` |
| The site | The personal site of Илья Каленцов — a .NET developer of more than eight years, with Angular on the frontend. This site is his first React project, built to learn the stack |
| First screen | One page: an "about me" block, then a list of the owner's projects |
| Content | Lives in PostgreSQL and is edited through the administration panel; the API is what serves it to the site |
| A project entry | Title, short description, technology stack, a link to the repository or a demo, and the year |
| Copy | The site's text is written, not transcribed. The owner's own words are the source; what appears on the site is a proper text |
| Visual design | Not started. The owner brings references later; until then the page has to read acceptably as plain text |
| Languages | Russian first, English behind a switch. Public routes are `/[lang]/...`; each text is stored per locale in translation tables ([ADR-0005](docs/adr/0005-bilingual-content-storage.md)) |
| Backend stack | .NET 10 (`net10.0`); ASP.NET Core Web API with controllers; EF Core + Npgsql (PostgreSQL); OpenAPI + Scalar |
| Frontend stack | Next.js with the App Router, TypeScript, Tailwind CSS, shadcn/ui, Feature-Sliced Design ([ADR-0004](docs/adr/0004-nextjs-app-router-and-fsd-frontend.md)) |
| Physical layout | `backend/src/MySite.{Domain,Application,Contracts,Infrastructure.Postgres,Web}`, `backend/tests/MySite.{UnitTests,IntegrationTests,ArchitectureTests}`, solution `backend/MySite.slnx`; `frontend/` is a pnpm monorepo: `apps/web` and `packages/{ui,api-client,shared,eslint-config,tsconfig}` |
| Package set and versions | Backend: `backend/Directory.Packages.props`, no `.csproj` carries a `Version`; frontend: the `catalog:` in `frontend/pnpm-workspace.yaml`, every `package.json` uses `"catalog:"` |
| Database | PostgreSQL in Docker via `backend/docker-compose.yml`, published on `localhost:5433`; credentials in the untracked `backend/.env`; the schema is one generated migration |
| Commands | `WORKFLOW.md` |
| Architecture | `ARCHITECTURE.md` |
| Vocabulary | `GLOSSARY.md` |
| Decisions | `docs/adr/` |
| Research | `docs/research/` |
| First phase | Public site: every page open, no sign-in. Authentication is deferred to the administration panel and will be written from scratch ([ADR-0006](docs/adr/0006-identity-stack-removed.md); [ADR-0003](docs/adr/0003-public-site-first-phase.md) is superseded) |
| Planned | The frontend test runner (ticket 20), the administration panel and the visual design |
| Environment | .NET SDK 10.0.401; Node 24.18.0; pnpm 12.9.1; Docker 29.7.2 with Compose v5.3.1 |
| **SSH to GitHub** | **`~/.ssh/my_ssh` is the only current key for IKalentsov's GitHub account**; `id_ed25519` and `work_ssh` are not authorized there, do not try them. `~/.ssh/config` pins `github.com` to it and the remote stays SSH (`git@github.com:IKalentsov/MySite_dev.git`) — never switch it to HTTPS and never shop for other keys. Verify with `ssh -T git@github.com`, which answers `Hi IKalentsov!` |
| Working on a ticket | The standing contract every executor reads first is `.dsh/AGENT-TASKS.md`: branch, environment, the exact build/test/docker/migration commands, the boundary of the executor's job and the definition of done. Ticket files in `.scratch/site-development/issues/` carry the task itself and point at that contract; the `prompts/` folder is gone |

## Open questions

Product and process decisions, not architecture findings — the live findings about the system
itself are in `ARCHITECTURE.md` (§ Known problems).

**Blocking the first page**

- The owner's texts are not written: the page shows the seed placeholders until ticket 07 replaces
  them. The endpoints and the seeded data exist (ticket 08).

**Frontend**

- The ADR-0004 questions are closed: data fetching (ticket 18), the design system (ticket 13), the
  `app/` collision (ticket 13) and the test runner (ticket 10). The runner itself is installed in
  ticket 20.

**Later**

- The administration panel: its screens, its content model, and what it may change.
- The visual design, which waits on the owner's references.
- Next.js-specific lint rules (`eslint-config-next`): its peer graph lags ESLint 10; revisit when
  React components arrive.
- The PostgreSQL credentials are out of the tracked files: they live in the ignored `backend/.env`
  and `appsettings.Development.json`.

## Build templates

`Directory.Build.props`, `Directory.Packages.props`, `.globalconfig`, `global.json` and
`.gitignore` in `backend/` came from the harness base and have been reconciled with this project:
the target framework, the package set and every version are this project's, and the build is
clean under `TreatWarningsAsErrors` with all four analysers.

`frontend/templates/` comes from the base and is not used here. The frontend configuration is
written: `frontend/pnpm-workspace.yaml` (catalog), `frontend/eslint.config.mjs`,
`packages/eslint-config`, `packages/tsconfig` and the per-package `tsconfig.json`/`package.json`
files.
