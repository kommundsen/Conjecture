# 0083. Damage valid files, and limit the memory of an example

**Date:** 2026-12-28
**Status:** Accepted

## Context

Readers of files and messages often trust the sizes in them. A damaged file can then take gigabytes of memory or never end, which is a security problem for a server. Random bytes don't get past the first check of a reader. In a trial they found no endless loop, and damaged files did. A test also had no way to fail for the memory that it used.

## Decision

Add `Strategy.DamagedFiles`, which makes 1 to 3 changes to a valid file, and the setting `MemoryLimitMegabytes`.

- **The result is a `byte[]`,** so it fits any reader. What was changed is remembered next to the array, and a failure shows that. Nobody finds one wrong byte in a list of 3,000.
- **Changes know numbers.** They write the limits of 1, 2, 4 and 8 bytes in both byte orders, because sizes and offsets cause most of these bugs.
- **Half of the changes are close to the start or the end.** A large file has its sizes and offsets there, and evenly spread changes would nearly all hit the content.
- **The result always differs from the valid file.** So the strategy can also test signatures and checksums.
- **The changes are a collection for the shrinker,** so it removes the ones that a failure doesn't need.
- **Too much memory is a failure like any other,** and is shrunk and saved. A missed deadline isn't, because each try could start another endless loop.
- **All allocated memory counts, not what is in use.** .NET counts allocations exactly and at once. What is in use depends on when the garbage collector runs.
- **Only the threads of the example count.** An `AsyncLocal` tells when a thread enters and leaves the context of an example. A count for the whole process would include other tests.

## Consequences

- A limit must allow for memory that is allocated several times.
- Memory outside of .NET doesn't count, such as that of an image library in C.
- The memory is measured after the example. One that allocates in an endless loop only fails with a deadline. If the process ends first, the next run shows the input (ADR 0081).
- `Property.ForAllParallel` ignores the limit, because it runs an example many times.
- Readers that check a checksum first need one that is turned off or calculated again.

## Alternatives Considered

- **A type of its own for a damaged file,** with the bytes and the changes. Each test would have to unpack it, and it says nothing more than the message.
- **Finding new paths in the code, as fuzzers do.** It needs changed assemblies and runs for hours. SharpFuzz does that for .NET.
- **Damaging text by its characters.** The bytes of a text file work too. Strategies for text and `Property.ForAllSizes` cover more.
