# Optimization handoff — 13 November 2026

Active repository: C:\Code\1003-yaml-publish
Branch: perf/typed-yaml-throughput. Changes remain uncommitted; preserve them.
The older C:\Code\yaml_lib2 directory is not the active Git worktree.

## Latest verified change

YamlTypeInfo now lazily compiles object writers, fused scalar setters, and fallback setters. Serialization no longer compiles setters it never invokes. The current source passed 188 tests each on .NET 10 and 11 and on .NET 8 using the netstandard2.0 asset, plus the .NET Framework 4.8 source smoke consumer.

The completed matched-lazy-setters-metadata-20261113 run compares fresh serializer instances against the unchanged local 0.1.0-preview.4 package. These are first-use costs in a warmed process, not full process startup measurements.

| Runtime | Baseline mean | Current mean | Baseline allocation | Current allocation |
| --- | ---: | ---: | ---: | ---: |
| .NET 10 | 2.670 ms | 2.832 ms | 126.13 KB | 77.02 KB |
| .NET 11 | 2.562 ms | 2.831 ms | 126.10 KB | 76.82 KB |

Current mean is about 6% slower on .NET 10 and 10.5% slower on .NET 11, with about 39% less allocation. Calculate comparisons within each runtime: the generated BDN Ratio column uses a cross-job baseline in this class. Inspect the CSV and error intervals before claiming significance.

## Earlier results and limits

matched-measured-20261113 measured the eager codec candidate. It shows 42–59% allocation reductions on small/record workloads, but predates both lazy compilation changes. Text read timings have high uncertainty. typed-baseline-20261113 and typed-optimized-20261113 ran separately and exhibit substantial noise; do not use their timing differences as proof. No claim of universal fastest YAML or full YamlDotNet feature parity is established.

## Next work

1. Rerun matched throughput on current source (.NET 10/11), then the YamlDotNet/System.Text.Json comparison. Preserve correctness checks and report runtime-resolved versions.
2. Investigate remaining first-use compiler cost without sacrificing steady-state performance. Consider measuring first deserialization too.
3. Review the security and conformance gaps and release-readiness checklist; throughput tests are not proof of secure input handling or complete YAML support.
4. Add the new benchmark and compatibility projects to the solution as appropriate; prepare accurate charts and documentation for final code.
5. Correct the old release-readiness-20261111 report's System.Text.Json version label: its .NET 11 job resolved the framework assembly, not the package-reference version. Reverify with the preserved runtime probe before editing historical provenance.
6. Review all diffs and new files, then prepare a reviewable commit/PR. No NuGet publication has occurred.

## Commands

Use C:\temp77\dotnet11\dotnet.exe. Set RestoreConfigFile to C:\Code\1003-yaml-publish\consumers\NuGet.Config to avoid the inaccessible machine-wide NuGet configuration. Source tests: tests\YamlLib.Tests; netstandard fallback tests: tests\YamlLib.FallbackTests; Framework smoke: tests\YamlLib.FrameworkSmoke.

Runner: benchmarks\YamlLib.TypedBenchmarks\Run-Benchmarks.ps1 accepts -DotnetExe, -Filter, -Runtimes, -OutputDirectory. Use '*MatchedThroughput*' or '*TypedThroughputBenchmarks*'. The runner takes the shared C:\temp77\perf\benchmark.lock. Do not run other CPU-intensive work during measurements. All benchmark processes launched by this chat have completed as of this note.

Prefer Luna for routine delegated checks. Keep complex implementation/security decisions with the main agent. Workspace permissions in the old chat covered yaml_lib2 only, so edits and builds in this repository required explicit tool escalation; a new chat should open this repository directly.
## Current-source throughput update

The matched-final-throughput-20261113 run completed all 24 cases after the lazy fallback-setter change. No benchmark remains running. Three warmups and eight measured iterations of 250 ms; same machine and paired baseline package. The table below gives current vs baseline for .NET 11. Timing reductions are computed within the runtime, not taken from BDN's cross-job Ratio column.

| Operation / shape | Baseline ns | Current ns | Time reduction | Baseline B/op | Current B/op |
| --- | ---: | ---: | ---: | ---: | ---: |
| Read records | 22225.7 | 18659.5 | 16.0% | 8616 | 4296 |
| Read small | 1164.1 | 938.7 | 19.4% | 656 | 304 |
| Read text | 3941.5 | 4076.4 | -3.4% | 6880 | 6528 |
| Write records | 9947.8 | 7682.1 | 22.8% | 10856 | 6264 |
| Write small | 517.9 | 403.4 | 22.1% | 816 | 336 |
| Write text | 5190.1 | 5093.4 | 1.9% | 9104 | 8480 |

Text timing intervals overlap; neither text read slowdown nor text write speedup is established. The .NET 10 small/record cases reduce elapsed time about 14–21%, with the same allocation reductions as .NET 11. Text is effectively unchanged in time on that runtime too. These results compare the candidate with our own prior package; they do not establish superiority over Lib1, YamlDotNet or System.Text.Json. Run the external-library matrix next, then generate the final graphs from raw CSVs.

The core package README now documents actual depth, buffering, alias-conversion, and first-use compilation limits. This documentation does not substitute for implementing and testing resource budgets.

External comparison completed: external-current-20261113/comparison.md and typed-comparison.png include all36 cases, YamlDotNet18.1.0 and runtime-resolved JSON10.0.15/11.0.0. Chart visually inspected. No benchmark processes remain. Runner build now acquires the shared lock. Next work: source review/security limits, solution integration, final packaging validation, and PR preparation.
