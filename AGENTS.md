# Agent instructions

<!-- harness-init:begin
source: multica-ai/andrej-karpathy-skills@2c606141936f
date: 2026-12-02
-->
# Karpathy Guidelines

Behavioral guidelines to reduce common LLM coding mistakes, derived from [Andrej Karpathy's observations](https://x.com/karpathy/status/2015883857489522876) on LLM coding pitfalls.

**Tradeoff:** These guidelines bias toward caution over speed. For trivial tasks, use judgment.

## 1. Think Before Coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

Before implementing:
- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them - don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

## 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

## 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:
- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it - don't delete it.

When your changes create orphans:
- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.

The test: Every changed line should trace directly to the user's request.

## 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:
- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multi-step tasks, state a brief plan:
```
1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]
```

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.
<!-- harness-init:end -->

<!-- harness-init:standards-process:begin
source: docs/standards/process.md
date: 2026-12-02
-->
## Process

Read `docs/standards/process.md` before starting any task. What wins when documents disagree, how
skills are reached, the git protocol, the environment.
<!-- harness-init:standards-process:end -->

<!-- harness-init:standards-code:begin
source: CODING_STANDARDS.md
date: 2026-12-02
-->
## Code standards

Read `CODING_STANDARDS.md` before changing code — `## Backend` for anything under `backend/`,
`## Frontend` for anything under `frontend/`. Work that changes no code does not need it.
<!-- harness-init:standards-code:end -->

<!-- harness-init:standards-commands:begin
source: WORKFLOW.md
date: 2026-12-02
-->
## Commands

Read the section of `WORKFLOW.md` that matches the command you are about to run, and
`## Definition of done` before you claim the work is finished.
<!-- harness-init:standards-commands:end -->

<!-- harness-init:standards-facts:begin
source: docs/standards/facts.md
date: 2026-12-02
-->
## Project facts

Read `docs/standards/facts.md` for a real path, version, stack, environment limit, decision or open
question about this project.
<!-- harness-init:standards-facts:end -->

## Agent skills

Codex and DeepSeek Harness share `.agents/skills/`. If a skill is missing from the session
catalog, consult `SKILLS.md` and read the matching `.agents/skills/<directory>/SKILL.md`.

Before executing a ticket, read `.agents/AGENT-TASKS.md`. Older tickets refer to this file
as `.dsh/AGENT-TASKS.md`.

### Issue tracker

Issues are markdown files under `.scratch/<effort>/issues/` in this repo. See `docs/agents/issue-tracker.md`.

### Triage labels

Triage roles are the five canonical strings, written to the `Status:` line. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

