# YAML read and write performance

The bars show relative throughput. The right column shows the measured average time for one operation. Read converts YAML/JSON text to objects; write converts objects to text. File I/O is excluded.

**Reference:** YamlDotNet .NET 10 = 1 for the same operation and input size. A longer bar means more operations per second. The displayed time is the measured mean, not a speed multiplier.

![Read/write comparison: relative speed bars and measured time per operation](performance/serialization-speed-395b85b6ea39e89e.svg)

**Allocated memory:** bar length is a percentage of the same YamlDotNet .NET 10 reference; the right column is the actual managed allocation per operation. Lower is better.

![Read/write memory allocation with actual allocated amounts](performance/serialization-allocation-c39edb6d6021ccfd.svg)

## Inputs

| Size | YAML bytes | Equivalent JSON bytes | Mixed records |
| --- | ---: | ---: | ---: |
| Small | 768 | 770 | 2 |
| Medium | 4,096 | 4,010 | 16 |
| Large | 262,144 | 255,674 | 1,024 |

Each record has integers, decimal and fraction values, a boolean, text and optional text. All three inputs use the same structure; padding text is spread across records. Sizes are exact UTF-8 bytes. JSON encodes the equivalent object; its byte count differs.

## Exact values for comparing runs

Run `quick-20261203-204133-821` · source commit `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. The table values below and CSV are the values used to draw both charts. Mean/error are in nanoseconds per operation; allocation is exact bytes per operation. The error is the BenchmarkDotNet 99.9% confidence interval half-width.

| Operation | Size | Library | Runtime | Mean (ns/op) | 99.9% interval ± (ns/op) | Allocated (B/op) |
| --- | --- | --- | --- | ---: | ---: | ---: |
| Read | Small | YamlDotNet | .NET 10 | 61261.667 | 15050.526 | 36232 |
| Read | Small | YamlDotNet | .NET 11 | 60482.381 | 9450.062 | 35496 |
| Read | Small | YamlLib | .NET 10 | 3679.539 | 1439.704 | 1440 |
| Read | Small | YamlLib | .NET 11 | 3300.257 | 590.368 | 1440 |
| Read | Small | System.Text.Json | .NET 10 | 3435.013 | 534.631 | 1912 |
| Read | Small | System.Text.Json | .NET 11 | 4055.107 | 1634.288 | 1912 |
| Read | Medium | YamlDotNet | .NET 10 | 339295.000 | 30962.903 | 179760 |
| Read | Medium | YamlDotNet | .NET 11 | 338459.375 | 30414.680 | 175382 |
| Read | Medium | YamlLib | .NET 10 | 19048.154 | 1476.606 | 7128 |
| Read | Medium | YamlLib | .NET 11 | 19236.213 | 3502.909 | 7128 |
| Read | Medium | System.Text.Json | .NET 10 | 19591.706 | 1573.328 | 7600 |
| Read | Medium | System.Text.Json | .NET 11 | 26575.197 | 26461.655 | 7600 |
| Read | Large | YamlDotNet | .NET 10 | 21817472.500 | 2187779.289 | 10565902 |
| Read | Large | YamlDotNet | .NET 11 | 21844812.500 | 2794324.379 | 10295358 |
| Read | Large | YamlLib | .NET 10 | 1341922.500 | 592246.194 | 440456 |
| Read | Large | YamlLib | .NET 11 | 1227212.500 | 304774.149 | 440456 |
| Read | Large | System.Text.Json | .NET 10 | 1289170.000 | 327925.614 | 440928 |
| Read | Large | System.Text.Json | .NET 11 | 1214087.500 | 95850.523 | 440928 |
| Write | Small | YamlDotNet | .NET 10 | 53831.848 | 8181.071 | 24613 |
| Write | Small | YamlDotNet | .NET 11 | 53855.217 | 5183.772 | 24464 |
| Write | Small | YamlLib | .NET 10 | 2504.049 | 245.592 | 1672 |
| Write | Small | YamlLib | .NET 11 | 2461.958 | 303.976 | 1672 |
| Write | Small | System.Text.Json | .NET 10 | 2529.044 | 220.239 | 1880 |
| Write | Small | System.Text.Json | .NET 11 | 3438.787 | 594.710 | 1880 |
| Write | Medium | YamlDotNet | .NET 10 | 286258.125 | 49868.964 | 98408 |
| Write | Medium | YamlDotNet | .NET 11 | 297253.125 | 59033.125 | 98048 |
| Write | Medium | YamlLib | .NET 10 | 13487.952 | 1318.143 | 8816 |
| Write | Medium | YamlLib | .NET 11 | 13409.474 | 1662.523 | 8816 |
| Write | Medium | System.Text.Json | .NET 10 | 16965.718 | 20963.459 | 8360 |
| Write | Medium | System.Text.Json | .NET 11 | 19438.857 | 1457.081 | 8360 |
| Write | Large | YamlDotNet | .NET 10 | 17183592.500 | 361015.414 | 4970205 |
| Write | Large | YamlDotNet | .NET 11 | 18156792.500 | 1289199.583 | 4954176 |
| Write | Large | YamlLib | .NET 10 | 873987.500 | 78519.093 | 561498 |
| Write | Large | YamlLib | .NET 11 | 896045.000 | 82127.399 | 561540 |
| Write | Large | System.Text.Json | .NET 10 | 988180.000 | 279934.002 | 512326 |
| Write | Large | System.Text.Json | .NET 11 | 1178960.000 | 140241.379 | 512368 |

The saved preview used BenchmarkDotNet 0.16 preview 2, an in-process throughput job, two warmups and five 10 ms measurement iterations, with tiered compilation disabled. Use the 99.9% intervals above when interpreting close results.

Machine-readable values: [CSV](../artifacts/performance-size-comparison-20261203.csv). Join future measurements by operation, size, library and runtime; Compare later runs only when they use the same generated input data and runtime/benchmark setup.

**Measurement age:** this saved preview run was collected on Dec 3, 2026 from YamlLib source commit `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. The benchmark working tree was dirty. GitHub `main` has changed since then, including serializer/parser updates, so these numbers describe that recorded preview run and are not a fresh measurement of current `main` or the 1.0.0 package.
