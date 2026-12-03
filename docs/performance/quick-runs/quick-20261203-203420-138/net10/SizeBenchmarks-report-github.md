```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,66 GB Available
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  Quick  : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=Quick  EvaluateOverhead=False  Force=False  
Runtime=.NET 10.0  Toolchain=InProcessNoEmitToolchain  InvocationCount=1  
IterationCount=5  LaunchCount=1  RunStrategy=Monitoring  
UnrollFactor=1  WarmupCount=2  

```
| Method          | Categories | Size   | Mean          | Error       | StdDev      | Median        | Gen0     | Gen1     | Gen2     | Allocated   |
|---------------- |----------- |------- |--------------:|------------:|------------:|--------------:|---------:|---------:|---------:|------------:|
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,280.875 μs** | **105.3956 μs** |  **27.3709 μs** |  **1,282.662 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 21,340.885 μs | 960.3071 μs | 249.3887 μs | 21,242.588 μs | 625.0000 |        - |        - | 10318.26 KB |
| ReadJson        | Read       | Large  |  1,234.562 μs | 239.3846 μs |  62.1674 μs |  1,215.325 μs | 125.0000 |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **18.590 μs** |   **0.6470 μs** |   **0.1680 μs** |     **18.613 μs** |        **-** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    358.808 μs |  87.2843 μs |  22.6675 μs |    347.288 μs |        - |        - |        - |   175.55 KB |
| ReadJson        | Read       | Medium |     19.032 μs |   2.2601 μs |   0.5869 μs |     18.788 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |     **25.180 μs** | **185.2220 μs** |  **48.1016 μs** |      **3.625 μs** |        **-** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     63.230 μs |  15.3714 μs |   3.9919 μs |     62.350 μs |        - |        - |        - |    35.38 KB |
| ReadJson        | Read       | Small  |      3.888 μs |   1.8849 μs |   0.4895 μs |      4.188 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |             |             |               |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **927.965 μs** | **312.7857 μs** |  **81.2294 μs** |    **881.587 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.34 KB** |
| WriteYamlDotNet | Write      | Large  | 18,137.772 μs | 285.5810 μs |  74.1645 μs | 18,098.775 μs | 375.0000 | 125.0000 | 125.0000 |  4853.58 KB |
| WriteJson       | Write      | Large  |    994.692 μs | 133.7430 μs |  34.7326 μs |    970.625 μs | 125.0000 | 125.0000 | 125.0000 |   501.26 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **13.307 μs** |   **0.2860 μs** |   **0.0743 μs** |     **13.312 μs** |        **-** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    291.478 μs |  24.4223 μs |   6.3424 μs |    288.325 μs |        - |        - |        - |     96.1 KB |
| WriteJson       | Write      | Medium |     15.773 μs |   5.5605 μs |   1.4440 μs |     15.238 μs |        - |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **3.020 μs** |   **0.3380 μs** |   **0.0878 μs** |      **2.987 μs** |        **-** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     57.197 μs |  16.7035 μs |   4.3378 μs |     55.350 μs |        - |        - |        - |    24.02 KB |
| WriteJson       | Write      | Small  |      2.592 μs |   0.4471 μs |   0.1161 μs |      2.538 μs |        - |        - |        - |     1.84 KB |
