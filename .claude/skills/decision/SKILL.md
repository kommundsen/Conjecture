---
name: decision
description: >
  Record an architecture decision (ADR) in `docs/decisions/`. Use when a design choice constrains later work
  or had real alternatives, or when the user says "record this decision" or "document why we chose X".
---

# Record a decision

1. Search `docs/decisions/` for decisions on the same subject. The new one may replace or extend an old one.
2. Take the next number after the highest one there. Check open pull requests too, so that two don't get the same number.
3. Write `docs/decisions/NNNN-<title-in-kebab-case>.md`:

   ```markdown
   # NNNN. <Title, as an instruction>

   **Date:** <today>
   **Status:** Accepted

   ## Context

   <The problem, with measurements if there are any>

   ## Decision

   <What was chosen, and the reason for each part>

   ## Consequences

   <What gets harder, limits, and behavior that surprises>

   ## Alternatives Considered

   <Each option that was tried or weighed, and why it lost>
   ```

4. If it replaces an old decision, set the old **Status** to `Superseded by NNNN`. Don't change the old text otherwise.

Write plainly and briefly, and use the terms in `CONTEXT.md`. If you don't know the reason for a choice, ask. Don't make one up.
