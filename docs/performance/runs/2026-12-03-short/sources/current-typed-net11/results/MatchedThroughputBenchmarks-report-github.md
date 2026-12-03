```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 18,35 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=.NET 11.0  Runtime=.NET 11.0  Toolchain=CsProjCore  
IterationCount=3  LaunchCount=1  WarmupCount=3  

```
| Method      | Categories | Shape   | Mean        | Error        | StdDev    | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|------------ |----------- |-------- |------------:|-------------:|----------:|------:|--------:|-------:|-------:|----------:|------------:|
| **BeforeRead**  | **Read**       | **Records** | **22,856.3 ns** |  **7,121.76 ns** | **390.37 ns** |  **1.00** |    **0.00** | **0.4883** |      **-** |    **8616 B** |        **1.00** |
| AfterRead   | Read       | Records | 19,833.4 ns | 17,492.38 ns | 958.82 ns |  0.87 |    0.04 | 0.2441 |      - |    4296 B |        0.50 |
|             |            |         |             |              |           |       |         |        |        |           |             |
| **BeforeRead**  | **Read**       | **Small**   |  **1,220.1 ns** |    **308.26 ns** |  **16.90 ns** |  **1.00** |    **0.00** | **0.0381** |      **-** |     **656 B** |        **1.00** |
| AfterRead   | Read       | Small   |    986.6 ns |    238.33 ns |  13.06 ns |  0.81 |    0.01 | 0.0181 |      - |     304 B |        0.46 |
|             |            |         |             |              |           |       |         |        |        |           |             |
| **BeforeRead**  | **Read**       | **Text**    |  **4,042.3 ns** |    **683.73 ns** |  **37.48 ns** |  **1.00** |    **0.00** | **0.4044** | **0.0076** |    **6880 B** |        **1.00** |
| AfterRead   | Read       | Text    |  4,106.5 ns |  1,826.16 ns | 100.10 ns |  1.02 |    0.02 | 0.3891 | 0.0076 |    6528 B |        0.95 |
|             |            |         |             |              |           |       |         |        |        |           |             |
| **BeforeWrite** | **Write**      | **Records** | **10,272.9 ns** |  **2,697.90 ns** | **147.88 ns** |  **1.00** |    **0.00** | **0.6409** |      **-** |   **10856 B** |        **1.00** |
| AfterWrite  | Write      | Records |  7,873.6 ns |    521.85 ns |  28.60 ns |  0.77 |    0.01 | 0.3662 |      - |    6264 B |        0.58 |
|             |            |         |             |              |           |       |         |        |        |           |             |
| **BeforeWrite** | **Write**      | **Small**   |    **537.4 ns** |      **7.00 ns** |   **0.38 ns** |  **1.00** |    **0.00** | **0.0486** |      **-** |     **816 B** |        **1.00** |
| AfterWrite  | Write      | Small   |    407.8 ns |    213.83 ns |  11.72 ns |  0.76 |    0.02 | 0.0200 |      - |     336 B |        0.41 |
|             |            |         |             |              |           |       |         |        |        |           |             |
| **BeforeWrite** | **Write**      | **Text**    |  **5,445.8 ns** |  **1,848.13 ns** | **101.30 ns** |  **1.00** |    **0.00** | **0.5417** |      **-** |    **9104 B** |        **1.00** |
| AfterWrite  | Write      | Text    |  5,249.6 ns |    782.63 ns |  42.90 ns |  0.96 |    0.02 | 0.5035 |      - |    8480 B |        0.93 |
