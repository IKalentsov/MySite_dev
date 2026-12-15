# The frontend is Next.js with the App Router and Feature-Sliced Design

Accepted: 2026-10-07. Last updated: 2026-12-15.

The harness base's reference frontend is a Vite SPA in a pnpm monorepo. This project overrides
that. The site is built on Next.js with the App Router, TypeScript, Tailwind CSS and shadcn/ui,
with the code organised by Feature-Sliced Design. Owner's decision, 2026-10-07: the site is meant
to grow into a personal product, and for a content-facing site server rendering, file-based
routing and a component library that is accessible out of the box are worth more than the
simplicity of the SPA the base assumes.

## Considered options

- **Follow the base — Vite SPA, React Router, a design system written in the repository** —
  rejected by the owner. It is the smaller machine and it matches the base, but it means hand-
  building the components and shipping a client-rendered shell for pages that are mostly text.
- **Next.js App Router, Tailwind, shadcn/ui, Feature-Sliced Design** — chosen.

## Consequences

The base's frontend principles were written for an SPA, so they split in two. The stack-agnostic
half — the four mandatory screen states, WCAG 2.2 AA, the import direction between layers, the
quality gates, the test levels — keeps its force. The half that named Vite, React Router, a pnpm
`apps/` monorepo, nuqs and Zustand has been rewritten for the App Router and FSD in
`CODING_STANDARDS.md`.

## Choices settled during the first build

These questions were open when this ADR was written. They are now implemented; `ARCHITECTURE.md`
describes the resulting structure, and the dated evidence is in the linked research notes.

- **Data fetching and the test boundary.** The first screen is rendered on the server. A thin
  server-side function in the page slice (`_pages/home/api/get-home-content.ts`) is the only caller
  of the API client and returns the data for the screen; the synchronous view takes it as props and
  owns the screen states. There is no query library: the data is read-only and server-side, and a
  client cache or state layer would not earn its place. Responses are not cached. Vitest covers the
  synchronous view and the client; Playwright covers the server data path. No runner executes an
  `async` Server Component directly, which is why that path is tested end-to-end.
- **Components live in `packages/ui`.** shadcn/ui copies its components into the repository, so the
  design system owns the primitives, `cn`, the tokens and the styles; app-specific composition
  lives in the FSD layers of `apps/web`. `packages/ui` exposes only `src/index.ts` and
  `src/styles/globals.css`; deep imports are blocked by the package's `exports` map and by ESLint.
- **The App Router's `app/` directory is the composition root.** Routes live in
  `apps/web/src/app/`; the FSD layers live in
  `apps/web/src/{_pages,widgets,features,entities,shared}`. There is no separate FSD `app` layer,
  and the FSD `pages` layer is `_pages`, because `src/pages` is the Pages Router directory.
- **Tokens live in `packages/ui/src/styles/globals.css`** under Tailwind 4 `@theme`, with the
  semantic variables in `:root`/`.dark`; the dark theme is `@custom-variant dark` plus `next-themes`.
- **The API client is generated from the committed OpenAPI document.** `openapi-typescript` emits
  the types and `openapi-fetch` supplies the typed `fetch` wrapper; there is no generated runtime
  beyond that small wrapper. The backend schema and the generated types are committed and CI
  regenerates both to catch drift. Only the `pages` layer may import the client. The stack choice,
  rejected alternatives and the TypeScript 6 peer caveat are in
  [`docs/research/frontend-api-client.md`](../research/frontend-api-client.md).
- **Versions are pinned once, in the pnpm catalog.** The exact stack and versions are in
  `ARCHITECTURE.md`; the evidence, including why TypeScript is held at 6.0.3, is in
  [`docs/research/frontend-stack-versions.md`](../research/frontend-stack-versions.md). The test
  runner and quality contour are in
  [`docs/research/frontend-quality-contour.md`](../research/frontend-quality-contour.md).
