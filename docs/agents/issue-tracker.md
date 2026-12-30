# Issue tracker: Local Markdown

Issues and specs for this repo live as markdown files in `.scratch/`.

## Conventions

- One effort per directory: `.scratch/<effort>/`
- A spec, when one exists, is `.scratch/<effort>/spec.md`; a wayfinder effort keeps `map.md` instead
- Implementation issues are one file per ticket at `.scratch/<effort>/issues/<NN>-<slug>.md`, numbered from `01`, never a single combined tickets file
- Triage state is recorded as a `Status:` line near the top of each issue file (see `triage-labels.md` for the role strings)
- When planning, mark each ticket as parallel (name compatible tickets) or sequential (name predecessors and why). Check shared files, contracts, migrations and test environments. Record this in [ROADMAP.md](../../ROADMAP.md) and link the ticket to its row, or write it in the ticket if there is no roadmap. Recheck both sides when the plan changes. Keep readiness separate from execution order.
- Comments and conversation history append to the bottom of the file under a `## Comments` heading

## This repo

- Check the issue headers in each effort for current work. The completed `site-development` effort was absorbed into the durable
  documentation (start at [`docs/README.md`](../README.md)) and removed from the working tree; git
  history keeps it.
- A new effort gets its own `.scratch/<effort>/` with `issues/` and, when needed, `spec.md` or a wayfinder `map.md`. Do not put a new
  effort inside an old folder.
- The standing contract for an executor — branch, environment, commands, definition of done — is `.agents/AGENT-TASKS.md`.
- Who may write what inside `.scratch/` is set by `docs/standards/process.md`.

## When a skill says "publish to the issue tracker"

Create a new file under `.scratch/<effort>/` (creating the directory if needed).

## When a skill says "fetch the relevant ticket"

Read the file at the referenced path. The user will normally pass the path or the issue number directly.

## Wayfinding operations

Used by `/wayfinder`. The **map** is a file with one **child** file per ticket.

- **Map**: `.scratch/<effort>/map.md` (the Notes / Decisions-so-far / Fog body).
- **Child ticket**: `.scratch/<effort>/issues/NN-<slug>.md`, numbered from `01`, with the question in the body. A `Type:` line records the ticket type (`research`/`prototype`/`grilling`/`task`); a `Status:` line records the ticket's state.
- **Blocking**: a `Blocked by: NN, NN` line near the top. A ticket is unblocked when every file it lists is `resolved`.
- **Frontier**: scan `.scratch/<effort>/issues/` for files whose `Status:` is `open` and whose `Blocked by` tickets are all `resolved`; first by number wins.
- **Claim**: set `Status: claimed` and save before any work. In this repo the owner hands the ticket over by path (`.agents/AGENT-TASKS.md` §0), so the executor claims it as its first write.
- **Resolve**: append the answer under an `## Answer` heading, set `Status: resolved`, then append a context pointer (gist + link) to the map's Decisions-so-far in `map.md`.

The state values themselves are `.agents/AGENT-TASKS.md` §13: a ticket goes `open` → `claimed` → `resolved`, and the owner moves it back to `open` when a pull request draws a finding. A triage role can be the value before the executor picks the ticket up; `claimed` replaces it.
