# Exact quick-run measurements

Run `quick-20261203-204133-821` · source `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7` · branch `perf/typed-yaml-throughput`

The full working-tree status, source/binary/input hashes, runtime environment and unrounded measurements are in [results.json](results.json). A dirty tree is recorded explicitly; the commit alone does not identify every input.

| Task | Library | Runtime | Mean (µs/op) | 99.9% interval half-width (µs) | Allocated bytes/op |
| --- | --- | --- | ---: | ---: | ---: |
| Read small | YamlDotNet | .NET 10 | 61.262 | 15.051 | 36,232 |
| Write small | YamlDotNet | .NET 10 | 53.832 | 8.181 | 24,613 |
| Read small | YamlDotNet | .NET 11 | 60.482 | 9.450 | 35,496 |
| Write small | YamlDotNet | .NET 11 | 53.855 | 5.184 | 24,464 |
| Read small | YamlLib | .NET 10 | 3.680 | 1.440 | 1,440 |
| Write small | YamlLib | .NET 10 | 2.504 | 0.246 | 1,672 |
| Read small | YamlLib | .NET 11 | 3.300 | 0.590 | 1,440 |
| Write small | YamlLib | .NET 11 | 2.462 | 0.304 | 1,672 |
| Read small | System.Text.Json | .NET 10 | 3.435 | 0.535 | 1,912 |
| Write small | System.Text.Json | .NET 10 | 2.529 | 0.220 | 1,880 |
| Read small | System.Text.Json | .NET 11 | 4.055 | 1.634 | 1,912 |
| Write small | System.Text.Json | .NET 11 | 3.439 | 0.595 | 1,880 |
| Read medium | YamlDotNet | .NET 10 | 339.295 | 30.963 | 179,760 |
| Write medium | YamlDotNet | .NET 10 | 286.258 | 49.869 | 98,408 |
| Read medium | YamlDotNet | .NET 11 | 338.459 | 30.415 | 175,382 |
| Write medium | YamlDotNet | .NET 11 | 297.253 | 59.033 | 98,048 |
| Read medium | YamlLib | .NET 10 | 19.048 | 1.477 | 7,128 |
| Write medium | YamlLib | .NET 10 | 13.488 | 1.318 | 8,816 |
| Read medium | YamlLib | .NET 11 | 19.236 | 3.503 | 7,128 |
| Write medium | YamlLib | .NET 11 | 13.409 | 1.663 | 8,816 |
| Read medium | System.Text.Json | .NET 10 | 19.592 | 1.573 | 7,600 |
| Write medium | System.Text.Json | .NET 10 | 16.966 | 20.963 | 8,360 |
| Read medium | System.Text.Json | .NET 11 | 26.575 | 26.462 | 7,600 |
| Write medium | System.Text.Json | .NET 11 | 19.439 | 1.457 | 8,360 |
| Read large | YamlDotNet | .NET 10 | 21,817.472 | 2,187.779 | 10,565,902 |
| Write large | YamlDotNet | .NET 10 | 17,183.592 | 361.015 | 4,970,205 |
| Read large | YamlDotNet | .NET 11 | 21,844.812 | 2,794.324 | 10,295,358 |
| Write large | YamlDotNet | .NET 11 | 18,156.792 | 1,289.200 | 4,954,176 |
| Read large | YamlLib | .NET 10 | 1,341.922 | 592.246 | 440,456 |
| Write large | YamlLib | .NET 10 | 873.987 | 78.519 | 561,498 |
| Read large | YamlLib | .NET 11 | 1,227.213 | 304.774 | 440,456 |
| Write large | YamlLib | .NET 11 | 896.045 | 82.127 | 561,540 |
| Read large | System.Text.Json | .NET 10 | 1,289.170 | 327.926 | 440,928 |
| Write large | System.Text.Json | .NET 10 | 988.180 | 279.934 | 512,326 |
| Read large | System.Text.Json | .NET 11 | 1,214.088 | 95.851 | 440,928 |
| Write large | System.Text.Json | .NET 11 | 1,178.960 | 140.241 | 512,368 |

## Previous run

Previous source: `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. Current source: `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`.

Negative changes mean less time or allocation. Overlapping intervals do not establish an improvement.

| YamlLib task | Runtime | Time change | Allocation change | Timing evidence |
| --- | --- | ---: | ---: | --- |
| Read Large | .NET 10 | +0.2% | +0.0% | Intervals overlap |
| Read Medium | .NET 10 | -0.3% | +0.0% | Intervals overlap |
| Read Small | .NET 10 | +10.2% | +0.0% | Intervals overlap |
| Write Large | .NET 10 | -1.7% | +0.0% | Intervals overlap |
| Write Medium | .NET 10 | -0.9% | +0.0% | Intervals overlap |
| Write Small | .NET 10 | +0.2% | +0.0% | Intervals overlap |
| Read Large | .NET 11 | +1.8% | +0.0% | Intervals overlap |
| Read Medium | .NET 11 | +0.3% | +0.0% | Intervals overlap |
| Read Small | .NET 11 | +1.1% | +0.0% | Intervals overlap |
| Write Large | .NET 11 | -0.6% | +0.0% | Intervals overlap |
| Write Medium | .NET 11 | -0.7% | +0.0% | Intervals overlap |
| Write Small | .NET 11 | +1.4% | +0.0% | Intervals overlap |
