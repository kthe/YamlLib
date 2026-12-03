# Exact quick-run measurements

Run `quick-20261203-203831-776` · source `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7` · branch `perf/typed-yaml-throughput`

The full working-tree status, source/binary/input hashes, runtime environment and unrounded measurements are in [results.json](results.json). A dirty tree is recorded explicitly; the commit alone does not identify every input.

| Task | Library | Runtime | Mean (µs/op) | 99.9% interval half-width (µs) | Allocated bytes/op |
| --- | --- | --- | ---: | ---: | ---: |
| Read small | YamlDotNet | .NET 10 | 59.461 | 8.224 | 36,232 |
| Write small | YamlDotNet | .NET 10 | 54.737 | 9.925 | 24,614 |
| Read small | YamlDotNet | .NET 11 | 58.749 | 6.991 | 35,496 |
| Write small | YamlDotNet | .NET 11 | 55.334 | 8.677 | 24,464 |
| Read small | YamlLib | .NET 10 | 3.339 | 0.326 | 1,440 |
| Write small | YamlLib | .NET 10 | 2.500 | 0.381 | 1,672 |
| Read small | YamlLib | .NET 11 | 3.263 | 0.423 | 1,440 |
| Write small | YamlLib | .NET 11 | 2.429 | 0.167 | 1,672 |
| Read small | System.Text.Json | .NET 10 | 3.512 | 0.535 | 1,912 |
| Write small | System.Text.Json | .NET 10 | 2.545 | 0.272 | 1,880 |
| Read small | System.Text.Json | .NET 11 | 3.553 | 0.439 | 1,912 |
| Write small | System.Text.Json | .NET 11 | 3.429 | 0.508 | 1,880 |
| Read medium | YamlDotNet | .NET 10 | 351.156 | 50.455 | 179,760 |
| Write medium | YamlDotNet | .NET 10 | 289.450 | 44.580 | 98,470 |
| Read medium | YamlDotNet | .NET 11 | 337.419 | 27.767 | 175,382 |
| Write medium | YamlDotNet | .NET 11 | 295.967 | 26.880 | 98,048 |
| Read medium | YamlLib | .NET 10 | 19.097 | 1.775 | 7,128 |
| Write medium | YamlLib | .NET 10 | 13.608 | 1.248 | 8,816 |
| Read medium | YamlLib | .NET 11 | 19.185 | 1.934 | 7,128 |
| Write medium | YamlLib | .NET 11 | 13.503 | 0.885 | 8,816 |
| Read medium | System.Text.Json | .NET 10 | 19.545 | 2.668 | 7,600 |
| Write medium | System.Text.Json | .NET 10 | 14.403 | 1.840 | 8,360 |
| Read medium | System.Text.Json | .NET 11 | 20.050 | 2.696 | 7,600 |
| Write medium | System.Text.Json | .NET 11 | 17.837 | 1.514 | 8,360 |
| Read large | YamlDotNet | .NET 10 | 21,891.480 | 1,883.477 | 10,565,902 |
| Write large | YamlDotNet | .NET 10 | 17,386.545 | 1,531.188 | 4,970,241 |
| Read large | YamlDotNet | .NET 11 | 22,012.877 | 5,933.841 | 10,295,358 |
| Write large | YamlDotNet | .NET 11 | 17,773.700 | 688.182 | 4,955,170 |
| Read large | YamlLib | .NET 10 | 1,338.670 | 591.480 | 440,456 |
| Write large | YamlLib | .NET 10 | 888.837 | 163.279 | 561,498 |
| Read large | YamlLib | .NET 11 | 1,205.812 | 213.969 | 440,456 |
| Write large | YamlLib | .NET 11 | 901.195 | 159.227 | 561,540 |
| Read large | System.Text.Json | .NET 10 | 1,172.257 | 191.833 | 440,928 |
| Write large | System.Text.Json | .NET 10 | 940.730 | 74.572 | 512,326 |
| Read large | System.Text.Json | .NET 11 | 1,190.535 | 71.971 | 440,928 |
| Write large | System.Text.Json | .NET 11 | 1,183.285 | 114.493 | 512,368 |

## Previous run

Previous source: `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. Current source: `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`.

Inputs, runtime or configuration differ. No change ranking is presented.
