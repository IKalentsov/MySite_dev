# Product

## What MySite is

MySite is the personal site of Илья Каленцов, a .NET developer with more than eight years of
experience and this project's author. It is his first React project, built to learn the stack.
The first version is one public page: an «about me» block, a list of the owner's projects, and
contacts. Russian is the primary language; English sits behind a switch.

The site is built to grow into a personal product. That is why the content model, the API and the
frontend are separated and why the page can gain an administration panel and more material later.
Today it runs locally only: a domain, hosting and deployment are not chosen.

## What the first version includes

- A public site with no sign-in. Every public page is open to visitors. The owner has a private
  Russian-language admin panel at `/admin` with a password sign-in and server-side sessions
  ([ADR-0008](adr/0008-owner-admin-panel-and-sessions.md)); only the owner signs in.
- One page at `/[lang]` with a profile, published projects and contact links. `/` redirects to
  `/ru`. An unsupported locale is a 404; a missing translation falls back to Russian.
- A project is a title, a short description, its technology stack, a link to its repository or
  demo, and a year. The owner decides which projects are shown.
- Content lives in PostgreSQL and is served by the public API. The owner edits the profile and
  portfolio projects through the admin panel, including drafts, publication, the ordered stack and
  deletion, in Russian and optionally in English. The versioned content file and the seed command
  remain for initial fill, fixtures and an explicit reset (ADR-0007, ADR-0008).
- The page implements the four mandatory states — loading, empty, error, success — and shows a
  partial result inline together with the missing part. It uses the design tokens and reflows at
  320 and 360 px. WCAG 2.2 AA is a requirement.
- The public and admin headers offer System (default), Light and Dark. System follows changes
  to the browser preference. A manual choice stays in effect until changed. The browser stores
  the choice in localStorage for that origin, shared across languages and sign-in sessions.
- The site's text is written, not transcribed. The owner's own words are the source; the copy is
  edited to read well, and the English version is approved separately, never machine-translated.

## What works now

- The backend serves the public content API with locale fallback and keyset pagination, and the
  owner-only admin API under `/api/v1/admin`: sign-in, sign-out, session check, full profile
  replacement and project create/read/replace/delete. Passwords are set by the `password` command
  and stored only as a salted PBKDF2 hash; sessions are opaque, hashed in the database, last 12
  hours absolutely and are revoked by sign-out or a password change. Admin writes are atomic and
  validated with the same rules as seed.
- The frontend has the admin area at `/admin` — sign-in, the project list with statuses, the
  profile editor and the project editor — in Russian, with explicit missing-English state, stack
  ordering, field errors, saving/saved/failed statuses, confirmation before deletion, and no-store
  responses. The token lives in an HttpOnly SameSite=Lax cookie scoped to `/admin` and is never
  available to page JavaScript; the browser reaches the API through Next.js Server Components and Server Actions.
- Profile and project editors ask before discarding changes via the admin links, sign-out or
  «Отменить редактирование». Cancelling the prompt keeps the draft. The last successful save
  sets the comparison point, including translations and stack order. There is no autosave.
  Reloading or closing a tab uses the browser's own `beforeunload` prompt, which requires user
  interaction and may be skipped on mobile. Back and Forward within the same document can bypass
  both the link check and `beforeunload`.
- The frontend renders the public page from the generated API client: header, «about me», project
  list, contacts, locale switch, loading skeleton and error boundary. Unit/component tests and
  Playwright cover the states and the data path, and CI runs the data path against PostgreSQL and
  the API.
- The backend has unit, architecture and PostgreSQL integration tests, including the content read
  contract; both CI workflows and the generated API contract are in place. `WORKFLOW.md` is the
  command reference.
- The shipped content is deliberately placeholder content. The contact links are placeholders too.

## Deferred: the owner's texts

Writing the real texts is deliberately postponed (owner's decision, 2026-12-15). It does not block
development: the page uses the seeded placeholder profile and projects, and the placeholder contact
links stay until real ones arrive.

When this work is resumed, it needs:

- a profile: `headline` and `about`, in Russian and separately in English;
- the owner's chosen projects: title, short description, stack, repository or demo link, year;
- the contact links: Telegram and email.

The owner gives the raw answers; the agent interviews, edits them into copy fit for the page and
shows every change for approval. An untranslated English text is allowed to fall back to Russian.
The owner saves approved profile and project texts through `/admin`. Seed requires `--confirm` to overwrite
these edits. Contact links still live in `frontend/apps/web/src/shared/config/contact-links.ts`.

The first pass covers only the profile (`headline` and `about` in both locales), approved and saved. The project list and the contact links are later passes of the same work.
Tests that pin the current placeholder content — the seed fixture shape and the e2e copy — will
need a deliberate update; a failure caused only by the new text is not a regression by itself.

## Next directions

These are directions, not accepted tasks or commitments. Each becomes work only when the owner
decides to pick it up.

- **Visual design.** The owner brings references later; until then the page keeps minimal typography
  and the existing tokens. The reference-driven visual language is a separate polish step.
- **Portal.** Articles, tutorials, best practices or games: what comes first, whether a shared
  material model with Markdown is needed, and whether materials have dates, tags and slugs.
- **Contact form.** The current block is a pair of links. A form raises storage, anti-spam and
  notification questions, and is a separate feature rather than a permanent substitute for links.
- **Publishing.** Domain, hosting for Next.js, the API and PostgreSQL, HTTPS, cost and deployment
  are a separate decision; the current scope is local only.
- **A real English version.** Who translates, and what a visitor sees where a translation is missing.
  The fallback rule is already implemented.
- **Analytics.** Whether it is wanted at all, and in what form.

Technical findings live in `ARCHITECTURE.md` (§ Known problems); current stack, paths and
environment facts live in `docs/standards/facts.md`.
