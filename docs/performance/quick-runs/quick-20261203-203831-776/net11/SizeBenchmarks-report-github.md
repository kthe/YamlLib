```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,8 GB Available
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Quick  : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=Quick  EvaluateOverhead=False  MinInvokeCount=1  
MinIterationTime=1ms  OutlierMode=DontRemove  Force=False  
Runtime=.NET 11.0  Toolchain=InProcessNoEmitToolchain  IterationCount=5  
IterationTime=10ms  LaunchCount=1  RunStrategy=Throughput  
UnrollFactor=1  WarmupCount=2  

```
| Method          | Categories | Size   | Mean          | Error         | StdDev        | Gen0     | Gen1     | Gen2     | Allocated   |
|---------------- |----------- |------- |--------------:|--------------:|--------------:|---------:|---------:|---------:|------------:|
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,205.812 μs** |   **213.9695 μs** |    **55.5672 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 22,012.877 μs | 5,933.8412 μs | 1,540.9997 μs | 625.0000 |        - |        - | 10054.06 KB |
| ReadJson        | Read       | Large  |  1,190.535 μs |    71.9708 μs |    18.6906 μs |        - |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **19.185 μs** |     **1.9340 μs** |     **0.5022 μs** |   **2.0161** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    337.419 μs |    27.7670 μs |     7.2110 μs |  31.2500 |        - |        - |   171.27 KB |
| ReadJson        | Read       | Medium |     20.050 μs |     2.6959 μs |     0.7001 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |      **3.263 μs** |     **0.4233 μs** |     **0.1099 μs** |   **0.3213** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     58.749 μs |     6.9911 μs |     1.8156 μs |        - |        - |        - |    34.66 KB |
| ReadJson        | Read       | Small  |      3.553 μs |     0.4392 μs |     0.1141 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |               |               |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **901.195 μs** |   **159.2272 μs** |    **41.3508 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.38 KB** |
| WriteYamlDotNet | Write      | Large  | 17,773.700 μs |   688.1825 μs |   178.7188 μs | 375.0000 | 125.0000 | 125.0000 |  4839.03 KB |
| WriteJson       | Write      | Large  |  1,183.285 μs |   114.4935 μs |    29.7336 μs | 125.0000 | 125.0000 | 125.0000 |   500.36 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **13.503 μs** |     **0.8846 μs** |     **0.2297 μs** |        **-** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    295.967 μs |    26.8796 μs |     6.9805 μs |        - |        - |        - |    95.75 KB |
| WriteJson       | Write      | Medium |     17.837 μs |     1.5140 μs |     0.3932 μs |        - |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **2.429 μs** |     **0.1671 μs** |     **0.0434 μs** |        **-** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     55.334 μs |     8.6768 μs |     2.2533 μs |        - |        - |        - |    23.89 KB |
| WriteJson       | Write      | Small  |      3.429 μs |     0.5078 μs |     0.1319 μs |   0.3289 |        - |        - |     1.84 KB |
