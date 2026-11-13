```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.69GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 16,07 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

IterationCount=8  IterationTime=250ms  WarmupCount=3  

```
| Method      | Job       | Runtime   | Categories | Shape   | Mean        | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------ |---------- |---------- |----------- |-------- |------------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Records** | **23,924.1 ns** | **503.24 ns** | **223.44 ns** |  **1.00** |    **0.00** | **0.4749** |    **8616 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Records | 21,083.0 ns | 889.82 ns | 465.39 ns |  0.88 |    0.02 | 0.2454 |    4296 B |        0.50 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Records | 22,026.5 ns | 514.88 ns | 269.29 ns |  0.92 |    0.01 | 0.4458 |    8616 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Records | 18,368.0 ns | 378.71 ns | 198.07 ns |  0.77 |    0.01 | 0.2178 |    4296 B |        0.50 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Small**   |  **1,163.2 ns** |  **24.83 ns** |  **12.98 ns** |  **1.00** |    **0.00** | **0.0385** |     **656 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Small   |  1,009.5 ns |  45.36 ns |  20.14 ns |  0.87 |    0.02 | 0.0162 |     304 B |        0.46 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Small   |  1,128.5 ns |  21.14 ns |  11.05 ns |  0.97 |    0.01 | 0.0370 |     656 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Small   |    941.1 ns |  12.16 ns |   6.36 ns |  0.81 |    0.01 | 0.0150 |     304 B |        0.46 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Text**    |  **3,847.7 ns** | **116.88 ns** |  **61.13 ns** |  **1.00** |    **0.00** | **0.4012** |    **6880 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Text    |  4,183.4 ns | 554.71 ns | 290.13 ns |  1.09 |    0.07 | 0.3803 |    6528 B |        0.95 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Text    |  3,848.7 ns | 182.11 ns |  95.24 ns |  1.00 |    0.03 | 0.4118 |    6880 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Text    |  4,198.8 ns | 591.97 ns | 309.61 ns |  1.09 |    0.08 | 0.3781 |    6528 B |        0.95 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Records** | **10,593.8 ns** | **550.70 ns** | **288.03 ns** |  **1.00** |    **0.00** | **0.6275** |   **10856 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Records |  7,747.1 ns |  92.87 ns |  41.23 ns |  0.73 |    0.02 | 0.3613 |    6264 B |        0.58 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Records | 10,075.9 ns | 153.75 ns |  68.26 ns |  0.95 |    0.02 | 0.6135 |   10856 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Records |  7,630.7 ns | 329.41 ns | 172.29 ns |  0.72 |    0.02 | 0.3568 |    6264 B |        0.58 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Small**   |    **500.6 ns** |  **11.76 ns** |   **6.15 ns** |  **1.00** |    **0.00** | **0.0475** |     **816 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Small   |    392.9 ns |  11.44 ns |   5.98 ns |  0.79 |    0.01 | 0.0187 |     336 B |        0.41 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Small   |    503.6 ns |  28.92 ns |  12.84 ns |  1.01 |    0.03 | 0.0477 |     816 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Small   |    414.7 ns |  11.41 ns |   5.97 ns |  0.83 |    0.01 | 0.0197 |     336 B |        0.41 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Text**    |  **5,646.0 ns** | **351.15 ns** | **155.91 ns** |  **1.00** |    **0.00** | **0.5250** |    **9104 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Text    |  4,947.0 ns | 225.56 ns | 100.15 ns |  0.88 |    0.03 | 0.4912 |    8480 B |        0.93 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Text    |  5,363.0 ns | 147.24 ns |  77.01 ns |  0.95 |    0.03 | 0.5338 |    9104 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Text    |  5,133.1 ns | 133.42 ns |  69.78 ns |  0.91 |    0.03 | 0.4913 |    8480 B |        0.93 |
