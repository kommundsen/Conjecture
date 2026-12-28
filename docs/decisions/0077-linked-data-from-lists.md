# 0077. Linked data from lists

**Date:** 2026-12-28
**Status:** Accepted

## Context

Tests need customers with orders that refer to them. This was possible with `Compose` and `ElementOf`, but every test had to solve the same problems: ids that are different, no orders when there are no customers, and optional links. fast-check 4.5 has `entityGraph` for this: one call with the entities, their relations and options.

## Decision

- **Small strategies for lists, used in `Compose`,** instead of one call that describes everything. `Lists` gets `distinctBy`. `ListsLinkedTo` makes items that belong to one or two parents, and `ListsLinkedToEarlier` makes items that refer to earlier ones. `ElementOfOrNull` is for optional links.
- **The user's function sets the link.** So it works for an id, a reference or both, and the compiler checks it. It works for immutable records as well.
- **No parents give an empty list,** so that the empty case is tested without extra code. Together with a `minSize` it throws, because nothing can be right then.
- **Half of the examples prefer a parent that already has an item.** One parent with all items was found in 59 of 100 runs without that, and in 92 with it.
- **Shrinking keeps links.** When `DeleteElementsPass` removes an element, it lowers later indexes that pointed behind it. The recorded choices don't say what is a link, so it takes every number with the limits of one, and also tries without the change. This helps `ElementOf(customers)` too.
- **`BlockSwappingPass` sorts the same number in neighbouring elements,** because different ids can't shrink one at a time to 1, 2, 3.

## Consequences

- Of 100 failures that need two customers of a certain kind, all shrink to two customers. It was 79 before.
- Circles need a second step that sets the links, which the docs show.
- Failure messages and reproductions had to handle objects that contain themselves.

## Alternatives Considered

- **One call like `entityGraph`.** In C# it needs names as strings or a builder with a type for each entity, and it has to set members after the object was made, which immutable records don't allow.
- **Overloads for three or more parents.** Rare, and `ElementOf` in the function does the same.
- **An option for "exactly one item without a link".** The function sees how many items there are, so it can decide that itself.
