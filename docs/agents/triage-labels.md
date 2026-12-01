# Triage Labels

The skills speak in terms of five canonical triage roles. This file maps those roles to the actual label strings used in this repo's issue tracker.

| Label in mattpocock/skills | Label in our tracker | Meaning                                  |
| -------------------------- | -------------------- | ---------------------------------------- |
| `needs-triage`             | `needs-triage`       | Maintainer needs to evaluate this issue  |
| `needs-info`               | `needs-info`         | Waiting on reporter for more information |
| `ready-for-agent`          | `ready-for-agent`    | Fully specified, ready for an AFK agent  |
| `ready-for-human`          | `ready-for-human`    | Requires human implementation            |
| `wontfix`                  | `wontfix`            | Will not be actioned                     |

When a skill mentions a role (e.g. "apply the AFK-ready triage label"), use the corresponding label string from this table.

## Where the string goes

This repo's tracker is local markdown, so a role is the value of a `Status:` line near the top of the ticket file — the field the effort's own tickets already carry.

## The shared `Status:` field

`Status:` holds one value at a time, and the value names the flow the file is in:

- `open`, `claimed`, `resolved` — the executor lifecycle of the `site-development` effort, defined in `.dsh/AGENT-TASKS.md` §13;
- one of the five roles above — a ticket that has not been picked up yet.

Read the value to know which flow you are in. A file that only ever shows `open`, `claimed` or `resolved` has not entered triage, and nothing in this repo requires that it does. `triage` does not scan `.scratch/` for work on its own: it is invoked with a ticket path or number.

`ready-for-agent` is the ordinary opening value when `to-tickets` or `to-spec` publishes a ticket, and `.dsh/AGENT-TASKS.md` §13 accepts it as such. The executor's first write replaces it with `claimed`; the close is the same either way: `resolved`.

The status line is written plain, without markdown emphasis — no `**` — because the contract's self-check greps `^Status:`.
