```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 18,05 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=.NET 11.0  Runtime=.NET 11.0  Toolchain=CsProjCore  
IterationCount=3  LaunchCount=1  WarmupCount=3  

```
| Method          | Categories | Mean       | Error     | StdDev    | Ratio | Gen0    | Gen1   | Allocated | Alloc Ratio |
|---------------- |----------- |-----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| ParseYamlDotNet | Parse      | 194.779 μs | 26.119 μs | 1.4317 μs |  1.00 | 14.8926 | 4.1504 | 246.45 KB |        1.00 |
| ParseYamlLib1   | Parse      |  26.500 μs | 13.297 μs | 0.7289 μs |  0.14 |  1.3733 | 0.0916 |  22.68 KB |        0.09 |
|                 |            |            |           |           |       |         |        |           |             |
| WriteYamlDotNet | Write      |  95.066 μs | 32.109 μs | 1.7600 μs |  1.00 |  4.6387 | 0.2441 |  77.22 KB |        1.00 |
| WriteYamlLib1   | Write      |   6.341 μs |  1.559 μs | 0.0854 μs |  0.07 |  0.5493 |      - |   9.04 KB |        0.12 |
