```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 18,6 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=CsProjCore  
IterationCount=3  LaunchCount=1  WarmupCount=3  

```
| Method      | Categories | Shape   | Mean        | Error       | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|------------ |----------- |-------- |------------:|------------:|----------:|------:|-------:|-------:|----------:|------------:|
| **BeforeRead**  | **Read**       | **Records** | **25,116.7 ns** | **5,540.91 ns** | **303.72 ns** |  **1.00** | **0.4883** |      **-** |    **8616 B** |        **1.00** |
| AfterRead   | Read       | Records | 20,897.8 ns | 1,935.38 ns | 106.08 ns |  0.83 | 0.2441 |      - |    4296 B |        0.50 |
|             |            |         |             |             |           |       |        |        |           |             |
| **BeforeRead**  | **Read**       | **Small**   |  **1,175.8 ns** |   **169.02 ns** |   **9.26 ns** |  **1.00** | **0.0381** |      **-** |     **656 B** |        **1.00** |
| AfterRead   | Read       | Small   |  1,005.8 ns |    91.90 ns |   5.04 ns |  0.86 | 0.0172 |      - |     304 B |        0.46 |
|             |            |         |             |             |           |       |        |        |           |             |
| **BeforeRead**  | **Read**       | **Text**    |  **3,825.9 ns** |   **526.42 ns** |  **28.85 ns** |  **1.00** | **0.4082** | **0.0076** |    **6880 B** |        **1.00** |
| AfterRead   | Read       | Text    |  3,928.8 ns | 1,025.54 ns |  56.21 ns |  1.03 | 0.3891 | 0.0076 |    6528 B |        0.95 |
|             |            |         |             |             |           |       |        |        |           |             |
| **BeforeWrite** | **Write**      | **Records** |  **9,819.7 ns** |   **233.55 ns** |  **12.80 ns** |  **1.00** | **0.6409** |      **-** |   **10856 B** |        **1.00** |
| AfterWrite  | Write      | Records |  8,138.5 ns | 1,265.47 ns |  69.36 ns |  0.83 | 0.3662 |      - |    6264 B |        0.58 |
|             |            |         |             |             |           |       |        |        |           |             |
| **BeforeWrite** | **Write**      | **Small**   |    **522.6 ns** |    **42.49 ns** |   **2.33 ns** |  **1.00** | **0.0486** |      **-** |     **816 B** |        **1.00** |
| AfterWrite  | Write      | Small   |    411.3 ns |   158.05 ns |   8.66 ns |  0.79 | 0.0200 |      - |     336 B |        0.41 |
|             |            |         |             |             |           |       |        |        |           |             |
| **BeforeWrite** | **Write**      | **Text**    |  **5,288.2 ns** |   **618.03 ns** |  **33.88 ns** |  **1.00** | **0.5417** |      **-** |    **9104 B** |        **1.00** |
| AfterWrite  | Write      | Text    |  5,156.6 ns |   719.40 ns |  39.43 ns |  0.98 | 0.5035 |      - |    8480 B |        0.93 |
