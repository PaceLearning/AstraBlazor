# Plan

Proposals for the core, written before the code so each one can be read, argued and decided. A proposal that is
accepted becomes a decision note in `docs/` with the reason, and the lesson that lands the step records the choice.
Nothing in this folder is built.

| File | Question | Step it affects |
|---|---|---|
| `dispatch.md` | Does the bus deliver an event to handlers of its base types and interfaces, or to the exact type only? | 1.1 |
| `redraw.md` | Can a handler say whether it changed anything, so the component redraws only then? | 1.5, 3.1 |
| `queries.md` | Do cached, event-invalidated reads belong in the core, beside operations? | after phase 4 |
| `rendering.md` | Can one text node change without Blazor rendering the component, and what does the source allow? | 2, later |

The examples come from Pace as it is today, with file paths, so each proposal can be checked against the code that
would use it.
