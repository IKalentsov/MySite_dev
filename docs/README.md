# Documentation

This is the durable reference for MySite. The documents below describe the product, how it is
built, and how work is done here. A completed planning ticket is not a document to consult: its
durable outcome belongs in one of these files.

## Where to look

| You need to know | Read |
|---|---|
| What the site is, what is in scope, what works now, and what comes next | [product.md](product.md) |
| How the system is built: layers, contracts, data flow, tests, known problems | [ARCHITECTURE.md](../ARCHITECTURE.md) |
| Why a significant decision was made, and what was rejected | [docs/adr/](adr/) |
| What a term means here | [GLOSSARY.md](../GLOSSARY.md) |
| How code is written in this repository | [CODING_STANDARDS.md](../CODING_STANDARDS.md) |
| Exact commands to build, test, seed, run, and the definition of done | [WORKFLOW.md](../WORKFLOW.md) |
| How to run the site locally, step by step | [run-locally.md](run-locally.md) — in Russian, for the owner |
| How work is done: git protocol, skills, engineering discipline | [standards/process.md](standards/process.md) |
| Project facts: paths, versions, environment, open technical questions | [standards/facts.md](standards/facts.md) |
| What each agent skill does and how it is reached | [SKILLS.md](../SKILLS.md) |
| How the engineering skills read this repository's issues, triage labels and domain docs | [agents/](agents/) |

## Evidence and history

[research/](research/) holds dated investigations with their primary sources. They are the evidence
behind choices already made, not living instructions: when a research note disagrees with an ADR,
`ARCHITECTURE.md` or the code, the current decision and the repository win.

The completed `site-development` planning effort — its map, tickets and run journal — was absorbed
into these documents and removed from the working tree. Git history keeps it for provenance.

## Keeping it true

- A durable decision goes to an ADR when it is expensive to reverse; the description of the
  resulting structure goes to `ARCHITECTURE.md`.
- A product scope, state or direction change goes to [product.md](product.md).
- A command or a gate goes to `WORKFLOW.md`; a coding rule goes to `CODING_STANDARDS.md`.
- `standards/facts.md` holds values looked up on demand, not a second copy of these documents.
- Active work may still be tracked as local Markdown tickets under `.scratch/<effort>/`; see
  [agents/issue-tracker.md](agents/issue-tracker.md). Such tickets are temporary working material,
  and their accepted outcomes are folded back into this documentation.
