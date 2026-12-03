```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,73 GB Available
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  Quick  : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=Quick  EvaluateOverhead=False  MinInvokeCount=1  
MinIterationTime=1ms  OutlierMode=DontRemove  Force=False  
Runtime=.NET 11.0  Toolchain=InProcessNoEmitToolchain  IterationCount=5  
IterationTime=10ms  LaunchCount=1  RunStrategy=Throughput  
UnrollFactor=1  WarmupCount=2  

```
| Method          | Categories | Size   | Mean          | Error         | StdDev      | Gen0     | Gen1     | Gen2     | Allocated   |
|---------------- |----------- |------- |--------------:|--------------:|------------:|---------:|---------:|---------:|------------:|
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,227.213 μs** |   **304.7741 μs** |  **79.1489 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 21,844.812 μs | 2,794.3244 μs | 725.6772 μs | 625.0000 |        - |        - | 10054.06 KB |
| ReadJson        | Read       | Large  |  1,214.088 μs |    95.8505 μs |  24.8921 μs |        - |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **19.236 μs** |     **3.5029 μs** |   **0.9097 μs** |        **-** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    338.459 μs |    30.4147 μs |   7.8986 μs |  31.2500 |        - |        - |   171.27 KB |
| ReadJson        | Read       | Medium |     26.575 μs |    26.4617 μs |   6.8720 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |      **3.300 μs** |     **0.5904 μs** |   **0.1533 μs** |        **-** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     60.482 μs |     9.4501 μs |   2.4542 μs |        - |        - |        - |    34.66 KB |
| ReadJson        | Read       | Small  |      4.055 μs |     1.6343 μs |   0.4244 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |               |             |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **896.045 μs** |    **82.1274 μs** |  **21.3282 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.38 KB** |
| WriteYamlDotNet | Write      | Large  | 18,156.792 μs | 1,289.1996 μs | 334.8010 μs | 375.0000 | 125.0000 | 125.0000 |  4838.06 KB |
| WriteJson       | Write      | Large  |  1,178.960 μs |   140.2414 μs |  36.4202 μs | 125.0000 | 125.0000 | 125.0000 |   500.36 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **13.409 μs** |     **1.6625 μs** |   **0.4318 μs** |   **1.3158** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    297.253 μs |    59.0331 μs |  15.3307 μs |        - |        - |        - |    95.75 KB |
| WriteJson       | Write      | Medium |     19.439 μs |     1.4571 μs |   0.3784 μs |   1.7857 |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **2.462 μs** |     **0.3040 μs** |   **0.0789 μs** |   **0.2315** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     53.855 μs |     5.1838 μs |   1.3462 μs |        - |        - |        - |    23.89 KB |
| WriteJson       | Write      | Small  |      3.439 μs |     0.5947 μs |   0.1544 μs |        - |        - |        - |     1.84 KB |
