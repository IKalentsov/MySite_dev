# Product

Last updated: 2026-12-15.

## What MySite is

MySite is the personal site of Илья Каленцов, a .NET developer with more than eight years of
experience and this project's author. It is his first React project, built to learn the stack.
The first version is one public page: an «about me» block, a list of the owner's projects, and
contacts. Russian is the primary language; English sits behind a switch.

The site is built to grow into a personal product. That is why the content model, the API and the
frontend are separated and why the page can gain an administration panel and more material later.
Today it runs locally only: a domain, hosting and deployment are not chosen.

## What the first version includes

- A public site with no sign-in. Every public page is open; authentication will be written from
  scratch when the administration panel needs its first write scenario (ADR-0006).
- One page at `/[lang]` with a profile, published projects and contact links. `/` redirects to
  `/ru`. An unsupported locale is a 404; a missing translation falls back to Russian.
- A project is a title, a short description, its technology stack, a link to its repository or
  demo, and a year. The owner decides which projects are shown.
- Content lives in PostgreSQL and is served by the public API. Until the administration panel
  exists it is edited in the versioned content file and written by the idempotent seed command
  (ADR-0007).
- The page implements the four mandatory states — loading, empty, error, success — and shows a
  partial result inline together with the missing part. It follows the design tokens, follows the
  system light/dark preference and reflows at 320 and 360 px; WCAG 2.2 AA is a requirement, not a
  later polish.
- The site's text is written, not transcribed. The owner's own words are the source; the copy is
  edited to read well, and the English version is approved separately, never machine-translated.

## What works now

- The backend serves the combined home response and the separate profile and projects endpoints,
  with locale fallback and keyset pagination. The schema is created by generated migrations; content
  is loaded by the seed command.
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
Approved texts go into `backend/content/site-content.json` and are written to the database by the
seed command described in `WORKFLOW.md`.

When it resumes, the first pass is the profile only: `headline` and `about` in both locales,
approved and seeded. The project list and the contact links are later passes of the same work.
Tests that pin the current placeholder content — the seed fixture shape and the e2e copy — will
need a deliberate update; a failure caused only by the new text is not a regression by itself.

## Next directions

These are directions, not accepted tasks or commitments. Each becomes work only when the owner
decides to pick it up.

- **Visual design.** The owner brings references later; until then the page keeps minimal typography
  and the existing tokens. The reference-driven visual language is a separate polish step.
- **Administration panel.** Screens, the content model and what it may change are not designed yet.
  Sign-in is written from scratch with its first write scenario; no identity code is kept dormant.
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
