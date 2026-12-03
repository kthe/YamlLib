# Exact quick-run measurements

Run `quick-20261203-203420-138` · source `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7` · branch `perf/typed-yaml-throughput`

The full working-tree status, source/binary/input hashes, runtime environment and unrounded measurements are in [results.json](results.json). A dirty tree is recorded explicitly; the commit alone does not identify every input.

| Task | Library | Runtime | Mean (µs/op) | 99.9% interval half-width (µs) | Allocated bytes/op |
| --- | --- | --- | ---: | ---: | ---: |
| Read small | YamlDotNet | .NET 10 | 63.230 | 15.371 | 36,232 |
| Write small | YamlDotNet | .NET 10 | 57.197 | 16.703 | 24,600 |
| Read small | YamlDotNet | .NET 11 | 77.200 | 178.420 | 35,496 |
| Write small | YamlDotNet | .NET 11 | 56.767 | 20.012 | 24,464 |
| Read small | YamlLib | .NET 10 | 25.180 | 185.222 | 1,440 |
| Write small | YamlLib | .NET 10 | 3.020 | 0.338 | 1,672 |
| Read small | YamlLib | .NET 11 | 3.495 | 1.842 | 1,440 |
| Write small | YamlLib | .NET 11 | 2.408 | 0.445 | 1,672 |
| Read small | System.Text.Json | .NET 10 | 3.888 | 1.885 | 1,912 |
| Write small | System.Text.Json | .NET 10 | 2.592 | 0.447 | 1,880 |
| Read small | System.Text.Json | .NET 11 | 3.435 | 0.311 | 1,912 |
| Write small | System.Text.Json | .NET 11 | 4.037 | 0.860 | 1,880 |
| Read medium | YamlDotNet | .NET 10 | 358.808 | 87.284 | 179,760 |
| Write medium | YamlDotNet | .NET 10 | 291.478 | 24.422 | 98,408 |
| Read medium | YamlDotNet | .NET 11 | 326.650 | 42.570 | 175,328 |
| Write medium | YamlDotNet | .NET 11 | 297.027 | 161.458 | 98,048 |
| Read medium | YamlLib | .NET 10 | 18.590 | 0.647 | 7,128 |
| Write medium | YamlLib | .NET 10 | 13.307 | 0.286 | 8,816 |
| Read medium | YamlLib | .NET 11 | 20.387 | 6.697 | 7,128 |
| Write medium | YamlLib | .NET 11 | 12.967 | 0.762 | 8,816 |
| Read medium | System.Text.Json | .NET 10 | 19.032 | 2.260 | 7,600 |
| Write medium | System.Text.Json | .NET 10 | 15.773 | 5.561 | 8,360 |
| Read medium | System.Text.Json | .NET 11 | 19.863 | 6.407 | 7,600 |
| Write medium | System.Text.Json | .NET 11 | 17.648 | 7.027 | 8,360 |
| Read large | YamlDotNet | .NET 10 | 21,340.885 | 960.307 | 10,565,902 |
| Write large | YamlDotNet | .NET 10 | 18,137.772 | 285.581 | 4,970,063 |
| Read large | YamlDotNet | .NET 11 | 21,070.857 | 4,437.327 | 10,295,358 |
| Write large | YamlDotNet | .NET 11 | 17,440.250 | 282.782 | 4,953,170 |
| Read large | YamlLib | .NET 10 | 1,280.875 | 105.396 | 440,456 |
| Write large | YamlLib | .NET 10 | 927.965 | 312.786 | 561,498 |
| Read large | YamlLib | .NET 11 | 1,252.310 | 284.776 | 440,456 |
| Write large | YamlLib | .NET 11 | 915.225 | 297.019 | 561,540 |
| Read large | System.Text.Json | .NET 10 | 1,234.562 | 239.385 | 440,928 |
| Write large | System.Text.Json | .NET 10 | 994.692 | 133.743 | 513,295 |
| Read large | System.Text.Json | .NET 11 | 1,320.678 | 260.425 | 440,928 |
| Write large | System.Text.Json | .NET 11 | 1,509.527 | 592.629 | 512,594 |
