```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,7 GB Available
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
| **ReadYamlLib**     | **Read**       | **Large**  |  **1,341.922 μs** |   **592.2462 μs** | **153.8045 μs** |        **-** |        **-** |        **-** |   **430.13 KB** |
| ReadYamlDotNet  | Read       | Large  | 21,817.472 μs | 2,187.7793 μs | 568.1593 μs | 625.0000 |        - |        - | 10318.26 KB |
| ReadJson        | Read       | Large  |  1,289.170 μs |   327.9256 μs |  85.1612 μs | 125.0000 |        - |        - |   430.59 KB |
| **ReadYamlLib**     | **Read**       | **Medium** |     **19.048 μs** |     **1.4766 μs** |   **0.3835 μs** |        **-** |        **-** |        **-** |     **6.96 KB** |
| ReadYamlDotNet  | Read       | Medium |    339.295 μs |    30.9629 μs |   8.0410 μs |        - |        - |        - |   175.55 KB |
| ReadJson        | Read       | Medium |     19.592 μs |     1.5733 μs |   0.4086 μs |        - |        - |        - |     7.42 KB |
| **ReadYamlLib**     | **Read**       | **Small**  |      **3.680 μs** |     **1.4397 μs** |   **0.3739 μs** |        **-** |        **-** |        **-** |     **1.41 KB** |
| ReadYamlDotNet  | Read       | Small  |     61.262 μs |    15.0505 μs |   3.9086 μs |        - |        - |        - |    35.38 KB |
| ReadJson        | Read       | Small  |      3.435 μs |     0.5346 μs |   0.1388 μs |        - |        - |        - |     1.87 KB |
|                 |            |        |               |               |             |          |          |          |             |
| **WriteYamlLib**    | **Write**      | **Large**  |    **873.987 μs** |    **78.5191 μs** |  **20.3912 μs** | **125.0000** | **125.0000** | **125.0000** |   **548.34 KB** |
| WriteYamlDotNet | Write      | Large  | 17,183.592 μs |   361.0154 μs |  93.7546 μs | 375.0000 | 125.0000 | 125.0000 |  4853.72 KB |
| WriteJson       | Write      | Large  |    988.180 μs |   279.9340 μs |  72.6980 μs | 125.0000 | 125.0000 | 125.0000 |   500.32 KB |
| **WriteYamlLib**    | **Write**      | **Medium** |     **13.488 μs** |     **1.3181 μs** |   **0.3423 μs** |        **-** |        **-** |        **-** |     **8.61 KB** |
| WriteYamlDotNet | Write      | Medium |    286.258 μs |    49.8690 μs |  12.9508 μs |        - |        - |        - |     96.1 KB |
| WriteJson       | Write      | Medium |     16.966 μs |    20.9635 μs |   5.4441 μs |        - |        - |        - |     8.16 KB |
| **WriteYamlLib**    | **Write**      | **Small**  |      **2.504 μs** |     **0.2456 μs** |   **0.0638 μs** |   **0.2413** |        **-** |        **-** |     **1.63 KB** |
| WriteYamlDotNet | Write      | Small  |     53.832 μs |     8.1811 μs |   2.1246 μs |   5.4348 |        - |        - |    24.04 KB |
| WriteJson       | Write      | Small  |      2.529 μs |     0.2202 μs |   0.0572 μs |        - |        - |        - |     1.84 KB |
