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
| Method          | Shape   | Mean         | Error        | StdDev      | Gen0    | Gen1   | Allocated |
|---------------- |-------- |-------------:|-------------:|------------:|--------:|-------:|----------:|
| **ReadYamlLib**     | **Records** |  **21,294.1 ns** |  **6,992.83 ns** |   **383.30 ns** |  **0.2441** |      **-** |    **4296 B** |
| ReadYamlDotNet  | Records | 320,421.8 ns | 55,003.69 ns | 3,014.94 ns | 15.6250 | 1.4648 |  267524 B |
| ReadJson        | Records |  11,542.6 ns |  8,081.55 ns |   442.98 ns |  0.2747 |      - |    4768 B |
| WriteYamlLib    | Records |   7,701.3 ns |  1,993.76 ns |   109.28 ns |  0.3662 |      - |    6264 B |
| WriteYamlDotNet | Records | 253,732.9 ns | 49,895.14 ns | 2,734.92 ns |  9.2773 | 0.4883 |  156104 B |
| WriteJson       | Records |   7,929.3 ns |    537.73 ns |    29.47 ns |  0.3357 |      - |    5664 B |
| **ReadYamlLib**     | **Small**   |   **1,020.3 ns** |  **1,045.73 ns** |    **57.32 ns** |  **0.0172** |      **-** |     **304 B** |
| ReadYamlDotNet  | Small   |  16,857.2 ns |  9,525.17 ns |   522.11 ns |  1.2817 | 0.0305 |   21522 B |
| ReadJson        | Small   |     700.6 ns |    265.65 ns |    14.56 ns |  0.0458 |      - |     776 B |
| WriteYamlLib    | Small   |     411.9 ns |     46.36 ns |     2.54 ns |  0.0200 |      - |     336 B |
| WriteYamlDotNet | Small   |  16,252.0 ns |    751.28 ns |    41.18 ns |  1.2512 | 0.0305 |   21155 B |
| WriteJson       | Small   |     483.9 ns |    240.60 ns |    13.19 ns |  0.0362 |      - |     608 B |
| **ReadYamlLib**     | **Text**    |   **4,079.6 ns** |  **1,150.72 ns** |    **63.07 ns** |  **0.3891** | **0.0076** |    **6528 B** |
| ReadYamlDotNet  | Text    |  45,341.1 ns |  5,788.54 ns |   317.29 ns |  2.1362 | 0.3052 |   36108 B |
| ReadJson        | Text    |  12,903.4 ns |    970.89 ns |    53.22 ns |  0.4120 |      - |    7000 B |
| WriteYamlLib    | Text    |   5,108.0 ns |  1,121.40 ns |    61.47 ns |  0.5035 |      - |    8480 B |
| WriteYamlDotNet | Text    |  77,009.3 ns |  9,732.66 ns |   533.48 ns |  2.6855 | 0.1221 |   45775 B |
| WriteJson       | Text    |   8,078.4 ns |    357.87 ns |    19.62 ns |  0.7324 |      - |   12272 B |
