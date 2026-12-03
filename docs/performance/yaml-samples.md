# YAML file samples: Kubernetes and more

**YamlDotNet = 1.00 for each task.** Speed above 1 is faster; allocation below 1 uses fewer bytes. Read/write excludes disk I/O. Saved results are .NET 10 only.

These benchmarks parse YAML into a document model and emit that model again. They are separate from typed-object serialization. Setup checks semantic round trips.

| Sample file | YamlLib read speed ↑ | YamlLib write speed ↑ | Read allocation ↓ | Write allocation ↓ |
| --- | --- | --- | --- | --- |
| [Kubernetes: ConfigMap](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-configmap.yml) | 9.30 | 12.96 | 0.076 | 0.066 |
| [Kubernetes: Deployment](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-deployment.yml) | 8.51 | 12.28† | 0.090 | 0.079 |
| [Kubernetes: scaled Deployment](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-deployment-scale.yml) | 8.24 | 12.98† | 0.090 | 0.079 |
| [Kubernetes: Service](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/k8s-service.yml) | 8.47† | 13.65 | 0.085 | 0.069 |
| [AppVeyor](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/appveyor-benchmark.yml) | 9.40 | 18.21 | 0.114 | 0.136 |
| [Azure Pipelines: .NET](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/azure-pipelines-dotnet.yml) | 8.18† | 13.36† | 0.109 | 0.110 |
| [Azure Pipelines: minimal](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/azure-pipelines-minimal.yml) | 9.27 | 17.55 | 0.074 | 0.068 |
| [Azure Pipelines: multistage](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/azure-pipelines-multistage.yml) | 8.40 | 14.24 | 0.113 | 0.127 |
| [Synthetic: nested sequences](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/benchmark-nested-sequences.yml) | 7.24 | 11.54 | 0.095 | 0.111 |
| [Synthetic: wide mapping](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/benchmark-wide-mapping.yml) | 7.87† | 18.72† | 0.126 | 0.124 |

† Wide timing uncertainty; the speed ratio is approximate. Synthetic stress files are labeled separately from adapted Kubernetes/pipeline examples.

The file names link to the YAML samples. [Sources and attribution](../../benchmarks/YamlLib.ExternalBenchmarks/Samples/README.md).

## Kubernetes charts

![Kubernetes samples relative speed](kubernetes-speed.svg)

![Kubernetes samples relative allocation](kubernetes-allocation.svg)

[Back to overview](latest.md) · [All sample values and timing uncertainty](runs/2026-12-03-short/measurements.md#real-world-yaml--net-10)
