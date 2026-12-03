# Large YAML files: 16, 64 and 128 MiB

**YamlDotNet = 1.00 for each task.** Speed above 1 is faster; allocation below 1 uses fewer bytes. Read/write excludes disk I/O. Saved results are .NET 10 only.

| Input size | YamlLib read speed ↑ | YamlLib write speed ↑ | Read allocation ↓ | Write allocation ↓ |
| --- | --- | --- | --- | --- |
| 16 MiB target | 7.78† | 32.85 | 0.162 | 0.260 |
| 64 MiB target | 7.97 | 30.86 | 0.166 | 0.260 |
| 128 MiB target | 7.65† | 29.81 | 0.166 | 0.260 |

† The timing range is wide; treat the speed score as a rough estimate. The 128 MiB read mean is 383.70 ms with reported Error ±559.778 ms.

The 128 MiB target is actually **134,999,224 bytes (128.7 MiB)** of generated YAML. This is a typed-object serialization test, not disk throughput.

## What 1.00 means for the 128 MiB file

| Task | YamlDotNet = 1.00 | YamlLib |
| --- | --- | --- |
| Read time | 2,935.59 ms | 383.70 ms |
| Write time | 3,331.76 ms | 111.77 ms |
| Read allocation | 1,769.53 MiB | 294.14 MiB |
| Write allocation | 1,133.87 MiB | 294.32 MiB |


![Large typed YAML relative speed](large-speed.svg)

![Large typed YAML relative allocation](large-allocation.svg)

[Back to overview](latest.md) · [Full values and uncertainty](details.md)
