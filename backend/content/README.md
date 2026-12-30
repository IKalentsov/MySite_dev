# `backend/content/` — the site's texts

`site-content.json` holds the starter content: the owner's profile and the projects shown on the
page. It is versioned next to the code and written to the database by the seed command.

**Since the admin panel exists, the admin panel at `/admin` is the routine editor of live content
and writes PostgreSQL directly ([ADR-0008](../../docs/adr/0008-owner-admin-panel-and-sessions.md)).
This file and the seed command remain for initial fill of an empty database, test fixtures and an
explicit reset from the file. The seed command does not synchronize edits made in the admin panel
back into this file, and rerunning it with `--confirm` can overwrite the profile and projects with the same link
that the owner changed in the panel (and restore translations removed there). The file is not a
backup or a mirror of the database.**

## Writing the file into the database

From the repository root for native development:

```powershell
docker compose up -d --wait postgres
Set-Location backend
dotnet ef database update -p src/MySite.Infrastructure.Postgres -s src/MySite.Web
dotnet run --project src/MySite.Web -- seed --file ../../content/site-content.json --preview
dotnet run --project src/MySite.Web -- seed --file ../../content/site-content.json
```

The preview shows the plan without writing. The second command adds missing records only if
no existing record needs an update. Otherwise the entire import stops. Review the changes
and append `--confirm` to the second command to apply them without a prompt. This recomputes
the plan against current data and can overwrite admin edits. Local and CI E2E runs use
`--confirm` on disposable databases.

The path is resolved against the process's current directory. `dotnet run` starts the application
with `src/MySite.Web` as its working directory, so from `backend/` the file is
`../../content/site-content.json`; an absolute path works too. It is not resolved against the Web
project's content root. The command is not an endpoint and not a migration: it needs the same DI
composition as the application, and it runs before the web host starts serving. It prints what it
did and exits with `0` (previewed or seeded), `1` (invalid input or missing confirmation) or `2` (database
failure).

## Shape

```json
{
  "profile": {
    "translations": {
      "ru": { "headline": "…", "about": "…" },
      "en": { "headline": "…", "about": "…" }
    }
  },
  "projects": [
    {
      "link": "https://github.com/IKalentsov/MySite_dev",
      "year": 2026,
      "sortOrder": 2,
      "isPublished": true,
      "stack": [".NET 10", "PostgreSQL"],
      "translations": {
        "ru": { "title": "…", "summary": "…" },
        "en": { "title": "…", "summary": "…" }
      }
    }
  ]
}
```

| Field | Required | Rules |
|---|---|---|
| `profile` | yes | the profile is a singleton: the file cannot express two |
| `profile.translations` | yes | an object keyed by locale; at least one entry |
| `profile.translations.<locale>.headline` | yes | non-empty, at most 200 characters |
| `profile.translations.<locale>.about` | yes | non-empty |
| `projects` | no | the list of projects. A missing or empty list is accepted: the profile is still seeded and no project is touched |
| `projects[].link` | yes | the project's identity for seed imports. Use a unique absolute HTTP or HTTPS URL for the repository or demo. The application sets no length limit. URL parser and transport limits still apply. |
| `projects[].year` | yes | the year the list is ordered by: newest first |
| `projects[].sortOrder` | yes | the position inside a year: projects of one year are shown in ascending order, so the smaller value comes first |
| `projects[].isPublished` | yes | `false` keeps the project out of the public list |
| `projects[].stack` | no | technology names in display order; each non-empty and at most 100 characters |
| `projects[].translations` | yes | an object keyed by locale; `title` at most 200 characters and `summary` at most 500, both non-empty |

An unknown top-level field is ignored; an unknown locale, a duplicate `link`, a missing `ru` text,
an empty required field, a value longer than its limit, a `link` that is not an absolute `http` or
`https` URI, a `null` project, translation or stack item are validation errors and nothing is
written. The exit code is `1` for these errors.

## Locales

Only `ru` and `en` exist. `ru` is the default language and is required for the profile and for every
project. `en` is optional: a project without an `en` key gets no English row, and the API answers
with the Russian text ([ADR-0005](../../docs/adr/0005-bilingual-content-storage.md)) — that is the
deliberate "this project is untranslated" state, and the seed report lists it as a translation gap.

Two texts for one locale cannot be expressed: the translations are a JSON object keyed by locale, so
a duplicated key is a parse error rather than a silent overwrite.

## A confirmed rerun converges

The command is idempotent, inside one transaction:

- the profile is created when the table is empty and updated in place on later runs — including a
  profile edited in the admin panel, which the file overwrites;
- a project is identified by its `link`: present in the database — updated (even if edited in the
  admin panel), absent — inserted; a project created or edited in the panel with a link that is not
  in the file is only reported and is not touched;
- a project's translation rows become exactly the locales present in the file, so removing `en`
  deletes the English row;
- a project's stack becomes exactly the list in the file;
- a project present in the database but missing from the file is reported and left alone, never
  deleted.

A second run over an unchanged file therefore changes no rows, and the report says
`Projects: created 0, updated 0, unchanged N`.

## The current texts are placeholders

Every text in `site-content.json` today starts with `Заглушка:` (Russian) or `Placeholder:`
(English), so it cannot be mistaken for the final copy. They exist so the page is not empty and the
frontend can be built against live data. Replacing them with the owner's own texts is deliberately
deferred (owner's decision, 2026-12-15; see [`docs/product.md`](../../docs/product.md)). Two
projects are deliberately unusual and must stay that way while the placeholders live:

- **Harness** has no `en` translation — it is the live check of the fallback to Russian;
- **Keycloak_Learn** has `isPublished: false` — it is the live check that an unpublished project
  does not appear in the list.
