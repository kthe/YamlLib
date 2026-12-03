# YamlLib: simple performance comparison

Run `2026-12-03-short` · saved measurements · .NET 11 unless stated otherwise.

**Reference: YamlDotNet = 1.00 for each task.** A task has its own measured reference time and allocation; these are printed in the charts.

## Read the scores like hardware benchmarks

| Score | Speed — higher is better | Memory allocated — lower is better |
| --- | --- | --- |
| 1.00 | Same speed as the reference | Same allocation as the reference |
| 2.00 | Twice the throughput; half the time | Twice the allocation |
| 0.50 | Half the throughput; twice the time | Half the allocation |

Example: reading the small object, **1.00 = YamlDotNet taking 16.547 µs and allocating 21,242 B**. YamlLib takes 0.970 µs and allocates 304 B: a speed score of **17.06**, and a memory score of **0.014** (about 1.4% of the reference allocation).

## Same tasks, three libraries

**YamlDotNet is 1.00 in every column below.** These are ratios of measured means, not an overall library rating.

| Task | YamlLib speed ↑ | JSON speed ↑ | YamlLib memory ↓ | JSON memory ↓ |
| --- | --- | --- | --- | --- |
| Read: small object | 17.06 | 24.94 | 0.014 | 0.037 |
| Read: 32 records | 16.58 | 29.22 | 0.016 | 0.018 |
| Read: long text | 10.76 | 3.39 | 0.180 | 0.193 |
| Write: small object | 43.11* | 34.99* | 0.016 | 0.029 |
| Write: 32 records | 31.53* | 35.29* | 0.040 | 0.036 |
| Write: long text | 13.96* | 13.56* | 0.186 | 0.269 |

*The YamlLib/JSON write-time differences are too uncertain to declare a winner in this run.*

**Result:** YamlLib is clearly ahead of YamlDotNet in these typed tests. JSON reads the small and 32-record payloads faster; YamlLib reads the long-text payload faster. YamlLib allocates less than JSON in five of six tasks; JSON allocates less when writing 32 records.

JSON uses a different format and escaping rules, so it is a useful reference rather than a YAML implementation.

## Speed chart

![Relative speed: YamlDotNet equals 1.00; higher is better](relative-speed.svg)

## Allocation chart

![Relative allocation: YamlDotNet equals 1.00; lower is better](relative-allocation.svg)


## Large YAML files — .NET 10

**YamlDotNet = 1.00 for each task.** Speed above 1 is faster; allocation below 1 uses fewer bytes. Read/write excludes disk I/O. Saved results are .NET 10 only.

| Input size | YamlLib read speed ↑ | YamlLib write speed ↑ | Read allocation ↓ | Write allocation ↓ |
| --- | --- | --- | --- | --- |
| 16 MiB target | 7.78† | 32.85 | 0.162 | 0.260 |
| 64 MiB target | 7.97 | 30.86 | 0.166 | 0.260 |
| 128 MiB target | 7.65† | 29.81 | 0.166 | 0.260 |

† Especially wide timing uncertainty. [See the large-file charts and actual 128 MiB values](large-files.md).

## Kubernetes YAML files — .NET 10

**YamlDotNet = 1.00 for each task.** Speed above 1 is faster; allocation below 1 uses fewer bytes. Read/write excludes disk I/O. Saved results are .NET 10 only.

| Sample file | YamlLib read speed ↑ | YamlLib write speed ↑ | Read allocation ↓ | Write allocation ↓ |
| --- | --- | --- | --- | --- |
| [Kubernetes: ConfigMap](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-configmap.yml) | 9.30 | 12.96 | 0.076 | 0.066 |
| [Kubernetes: Deployment](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-deployment.yml) | 8.51 | 12.28† | 0.090 | 0.079 |
| [Kubernetes: scaled Deployment](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-deployment-scale.yml) | 8.24 | 12.98† | 0.090 | 0.079 |
| [Kubernetes: Service](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-service.yml) | 8.47† | 13.65 | 0.085 | 0.069 |

† Wide timing uncertainty. [See all 10 sample files and the Kubernetes charts](yaml-samples.md).

## Does .NET 11 help?

**Here the reference changes: each library on .NET 10 = 1.00.** The table shows its speed on .NET 11. YamlLib and JSON allocation is unchanged between these runtimes.

| Task | YamlLib speed on .NET 11 ↑ | JSON speed on .NET 11 ↑ |
| --- | --- | --- |
| Read: small object | 1.05* | 1.06* |
| Read: 32 records | 1.11* | 1.06* |
| Read: long text | 1.02* | 1.02* |
| Write: small object | 1.06* | 1.01* |
| Write: 32 records | 0.94* | 1.08* |
| Write: long text | 0.97* | 1.48 |

*Difference uncertain. This run does not establish a YamlLib speed improvement from .NET 11. JSON long-text writing has a clearer improvement.*

## Compared with our older package

**Reference: YamlLib 0.1.0-preview.4 = 1.00.** Current source: 0.1.0-preview.5; .NET 11.

| Task | Current speed ↑ | Current allocation ↓ |
| --- | --- | --- |
| Read: small object | 1.24* | 0.463 |
| Read: 32 records | 1.15* | 0.499 |
| Read: long text | 0.98* | 0.949 |
| Write: small object | 1.32* | 0.412 |
| Write: 32 records | 1.30* | 0.577 |
| Write: long text | 1.04* | 0.931 |

*Timing difference uncertain. Allocation is lower on every listed task; small/record tasks allocate about 42–59% less. First-use serialization allocates about 39% less, while its time difference is unresolved.*

## What these scores do not tell us

- They describe one machine and these workloads, not every YAML feature or workload.
- Memory means bytes allocated per operation. **CPU utilization, CPU time and peak RAM were not measured.**
- Scores come from a short run. Close timing differences need more measurements.

[Full values, uncertainty and source evidence](details.md) · [All 306 recorded measurements](runs/2026-12-03-short/measurements.md)

Regenerate this report without rerunning benchmarks:

```powershell
./tools/Write-PerformanceReport.ps1
```
