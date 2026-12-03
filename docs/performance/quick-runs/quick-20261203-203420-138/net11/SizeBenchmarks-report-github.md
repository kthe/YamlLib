```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,66 GB Available
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Quick  : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=Quick  EvaluateOverhead=False  Force=False  
Runtime=.NET 11.0  Toolchain=InProcessNoEmitToolchain  InvocationCount=1  
IterationCount=5  LaunchCount=1  RunStrategy=Monitoring  
UnrollFactor=1  WarmupCount=2  

```
| Method          | Categories | Size   | Mean          | Error         | StdDev        | Median        | Gen0     | Gen1     | Gen2     | Allocated   |
|---------------- |----------- |------- |--------------:|--------------:|--------------:|--------------:|---------:|---------:|---------:|------------:|
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,252.310 μs** |   **284.7765 μs** |    **73.9555 μs** |  **1,279.638 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 21,070.857 μs | 4,437.3270 μs | 1,152.3597 μs | 20,712.450 μs | 625.0000 |        - |        - | 10054.06 KB |
| ReadJson        | Read       | Large  |  1,320.678 μs |   260.4251 μs |    67.6316 μs |  1,298.000 μs | 125.0000 |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **20.387 μs** |     **6.6972 μs** |     **1.7392 μs** |     **19.438 μs** |        **-** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    326.650 μs |    42.5696 μs |    11.0552 μs |    321.925 μs |        - |        - |        - |   171.22 KB |
| ReadJson        | Read       | Medium |     19.863 μs |     6.4075 μs |     1.6640 μs |     19.113 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |      **3.495 μs** |     **1.8422 μs** |     **0.4784 μs** |      **3.288 μs** |        **-** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     77.200 μs |   178.4202 μs |    46.3352 μs |     56.062 μs |        - |        - |        - |    34.66 KB |
| ReadJson        | Read       | Small  |      3.435 μs |     0.3108 μs |     0.0807 μs |      3.413 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |               |               |               |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **915.225 μs** |   **297.0192 μs** |    **77.1350 μs** |    **871.550 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.38 KB** |
| WriteYamlDotNet | Write      | Large  | 17,440.250 μs |   282.7821 μs |    73.4376 μs | 17,445.162 μs | 375.0000 | 125.0000 | 125.0000 |  4837.08 KB |
| WriteJson       | Write      | Large  |  1,509.527 μs |   592.6289 μs |   153.9039 μs |  1,434.787 μs | 250.0000 | 125.0000 | 125.0000 |   500.58 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **12.967 μs** |     **0.7615 μs** |     **0.1978 μs** |     **12.887 μs** |        **-** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    297.027 μs |   161.4581 μs |    41.9302 μs |    273.613 μs |        - |        - |        - |    95.75 KB |
| WriteJson       | Write      | Medium |     17.648 μs |     7.0266 μs |     1.8248 μs |     16.837 μs |        - |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **2.408 μs** |     **0.4445 μs** |     **0.1154 μs** |      **2.362 μs** |        **-** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     56.767 μs |    20.0116 μs |     5.1970 μs |     55.075 μs |        - |        - |        - |    23.89 KB |
| WriteJson       | Write      | Small  |      4.037 μs |     0.8604 μs |     0.2234 μs |      4.075 μs |        - |        - |        - |     1.84 KB |
