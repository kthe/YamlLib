```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,78 GB Available
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  Quick  : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=Quick  EvaluateOverhead=False  MinInvokeCount=1  
MinIterationTime=1ms  OutlierMode=DontRemove  Force=False  
Runtime=.NET 10.0  Toolchain=InProcessNoEmitToolchain  IterationCount=5  
IterationTime=10ms  LaunchCount=1  RunStrategy=Throughput  
UnrollFactor=1  WarmupCount=2  

```
| Method          | Categories | Size   | Mean          | Error         | StdDev      | Gen0     | Gen1     | Gen2     | Allocated   |
|---------------- |----------- |------- |--------------:|--------------:|------------:|---------:|---------:|---------:|------------:|
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,338.670 μs** |   **591.4803 μs** | **153.6056 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 21,891.480 μs | 1,883.4773 μs | 489.1331 μs | 625.0000 |        - |        - | 10318.26 KB |
| ReadJson        | Read       | Large  |  1,172.257 μs |   191.8327 μs |  49.8183 μs | 125.0000 |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **19.097 μs** |     **1.7754 μs** |   **0.4611 μs** |        **-** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    351.156 μs |    50.4550 μs |  13.1030 μs |        - |        - |        - |   175.55 KB |
| ReadJson        | Read       | Medium |     19.545 μs |     2.6680 μs |   0.6929 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |      **3.339 μs** |     **0.3260 μs** |   **0.0846 μs** |        **-** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     59.461 μs |     8.2244 μs |   2.1359 μs |        - |        - |        - |    35.38 KB |
| ReadJson        | Read       | Small  |      3.512 μs |     0.5346 μs |   0.1388 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |               |             |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **888.837 μs** |   **163.2787 μs** |  **42.4029 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.34 KB** |
| WriteYamlDotNet | Write      | Large  | 17,386.545 μs | 1,531.1878 μs | 397.6446 μs | 375.0000 | 125.0000 | 125.0000 |  4853.75 KB |
| WriteJson       | Write      | Large  |    940.730 μs |    74.5716 μs |  19.3660 μs | 125.0000 | 125.0000 | 125.0000 |   500.32 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **13.608 μs** |     **1.2482 μs** |   **0.3242 μs** |        **-** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    289.450 μs |    44.5803 μs |  11.5774 μs |  25.0000 |        - |        - |    96.16 KB |
| WriteJson       | Write      | Medium |     14.403 μs |     1.8395 μs |   0.4777 μs |   1.4045 |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **2.500 μs** |     **0.3808 μs** |   **0.0989 μs** |        **-** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     54.737 μs |     9.9252 μs |   2.5775 μs |   5.6818 |        - |        - |    24.04 KB |
| WriteJson       | Write      | Small  |      2.545 μs |     0.2724 μs |   0.0707 μs |        - |        - |        - |     1.84 KB |
