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
| Method          | Shape   | Mean         | Error        | StdDev      | Gen0    | Gen1   | Allocated |
|---------------- |-------- |-------------:|-------------:|------------:|--------:|-------:|----------:|
| **ReadYamlLib**     | **Records** |  **19,136.6 ns** |  **3,392.84 ns** |   **185.97 ns** |  **0.2441** |      **-** |    **4296 B** |
| ReadYamlDotNet  | Records | 317,333.5 ns | 44,962.38 ns | 2,464.54 ns | 15.6250 | 1.4648 |  262284 B |
| ReadJson        | Records |  10,861.9 ns |    813.91 ns |    44.61 ns |  0.2747 |      - |    4768 B |
| WriteYamlLib    | Records |   8,215.4 ns |  1,783.51 ns |    97.76 ns |  0.3662 |      - |    6264 B |
| WriteYamlDotNet | Records | 259,058.2 ns | 42,893.84 ns | 2,351.16 ns |  9.2773 | 0.4883 |  155944 B |
| WriteJson       | Records |   7,339.8 ns |    284.93 ns |    15.62 ns |  0.3357 |      - |    5664 B |
| **ReadYamlLib**     | **Small**   |     **969.9 ns** |    **116.24 ns** |     **6.37 ns** |  **0.0181** |      **-** |     **304 B** |
| ReadYamlDotNet  | Small   |  16,547.2 ns |  1,283.67 ns |    70.36 ns |  1.2512 | 0.0305 |   21242 B |
| ReadJson        | Small   |     663.6 ns |    141.45 ns |     7.75 ns |  0.0458 |      - |     776 B |
| WriteYamlLib    | Small   |     388.7 ns |     31.09 ns |     1.70 ns |  0.0200 |      - |     336 B |
| WriteYamlDotNet | Small   |  16,757.0 ns |  8,638.08 ns |   473.48 ns |  1.2512 | 0.0305 |   20995 B |
| WriteJson       | Small   |     478.9 ns |    114.57 ns |     6.28 ns |  0.0362 |      - |     608 B |
| **ReadYamlLib**     | **Text**    |   **3,996.4 ns** |  **1,514.11 ns** |    **82.99 ns** |  **0.3891** | **0.0076** |    **6528 B** |
| ReadYamlDotNet  | Text    |  43,014.7 ns | 12,340.90 ns |   676.45 ns |  2.1362 | 0.2441 |   36308 B |
| ReadJson        | Text    |  12,684.5 ns |  4,180.04 ns |   229.12 ns |  0.4120 |      - |    7000 B |
| WriteYamlLib    | Text    |   5,293.0 ns |  2,088.42 ns |   114.47 ns |  0.5035 |      - |    8480 B |
| WriteYamlDotNet | Text    |  73,883.6 ns | 29,365.35 ns | 1,609.61 ns |  2.6855 | 0.1221 |   45695 B |
| WriteJson       | Text    |   5,448.3 ns |    975.77 ns |    53.49 ns |  0.7324 |      - |   12272 B |
