```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.69GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 15,54 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

IterationCount=8  IterationTime=250ms  WarmupCount=3  

```
| Method      | Job       | Runtime   | Categories | Shape   | Mean        | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------ |---------- |---------- |----------- |-------- |------------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Records** | **23,614.6 ns** | **430.40 ns** | **225.11 ns** |  **1.00** |    **0.00** | **0.4699** |    **8616 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Records | 20,387.9 ns | 359.09 ns | 187.81 ns |  0.86 |    0.01 | 0.2445 |    4296 B |        0.50 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Records | 22,225.7 ns | 518.41 ns | 230.18 ns |  0.94 |    0.01 | 0.4433 |    8616 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Records | 18,659.5 ns | 696.89 ns | 364.49 ns |  0.79 |    0.02 | 0.2201 |    4296 B |        0.50 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Small**   |  **1,139.8 ns** |  **15.46 ns** |   **8.09 ns** |  **1.00** |    **0.00** | **0.0369** |     **656 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Small   |    978.3 ns |  48.81 ns |  21.67 ns |  0.86 |    0.02 | 0.0157 |     304 B |        0.46 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Small   |  1,164.1 ns |  34.84 ns |  15.47 ns |  1.02 |    0.01 | 0.0362 |     656 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Small   |    938.7 ns |  14.94 ns |   7.81 ns |  0.82 |    0.01 | 0.0150 |     304 B |        0.46 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeRead**  | **.NET 10.0** | **.NET 10.0** | **Read**       | **Text**    |  **3,929.0 ns** | **136.50 ns** |  **60.61 ns** |  **1.00** |    **0.00** | **0.4032** |    **6880 B** |        **1.00** |
| AfterRead   | .NET 10.0 | .NET 10.0 | Read       | Text    |  3,947.4 ns |  63.46 ns |  33.19 ns |  1.00 |    0.02 | 0.3793 |    6528 B |        0.95 |
| BeforeRead  | .NET 11.0 | .NET 11.0 | Read       | Text    |  3,941.5 ns | 165.00 ns |  86.30 ns |  1.00 |    0.03 | 0.3996 |    6880 B |        1.00 |
| AfterRead   | .NET 11.0 | .NET 11.0 | Read       | Text    |  4,076.4 ns | 312.16 ns | 163.27 ns |  1.04 |    0.04 | 0.3790 |    6528 B |        0.95 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Records** |  **9,767.8 ns** | **241.46 ns** | **126.29 ns** |  **1.00** |    **0.00** | **0.6207** |   **10856 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Records |  7,763.6 ns | 251.15 ns | 131.36 ns |  0.79 |    0.02 | 0.3646 |    6264 B |        0.58 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Records |  9,947.8 ns | 409.59 ns | 214.23 ns |  1.02 |    0.02 | 0.6231 |   10856 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Records |  7,682.1 ns | 208.33 ns | 108.96 ns |  0.79 |    0.01 | 0.3641 |    6264 B |        0.58 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Small**   |    **500.5 ns** |  **14.08 ns** |   **7.36 ns** |  **1.00** |    **0.00** | **0.0469** |     **816 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Small   |    399.2 ns |   7.83 ns |   4.10 ns |  0.80 |    0.01 | 0.0188 |     336 B |        0.41 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Small   |    517.9 ns |   9.19 ns |   4.08 ns |  1.03 |    0.02 | 0.0481 |     816 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Small   |    403.4 ns |  13.52 ns |   7.07 ns |  0.81 |    0.02 | 0.0190 |     336 B |        0.41 |
|             |           |           |            |         |             |           |           |       |         |        |           |             |
| **BeforeWrite** | **.NET 10.0** | **.NET 10.0** | **Write**      | **Text**    |  **5,064.3 ns** | **106.37 ns** |  **47.23 ns** |  **1.00** |    **0.00** | **0.5437** |    **9104 B** |        **1.00** |
| AfterWrite  | .NET 10.0 | .NET 10.0 | Write      | Text    |  4,934.2 ns |  87.36 ns |  45.69 ns |  0.97 |    0.01 | 0.4886 |    8480 B |        0.93 |
| BeforeWrite | .NET 11.0 | .NET 11.0 | Write      | Text    |  5,190.1 ns | 192.24 ns |  85.35 ns |  1.02 |    0.02 | 0.5374 |    9104 B |        1.00 |
| AfterWrite  | .NET 11.0 | .NET 11.0 | Write      | Text    |  5,093.4 ns |  90.12 ns |  40.01 ns |  1.01 |    0.01 | 0.4939 |    8480 B |        0.93 |
