```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 18,1 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=CsProjCore  
IterationCount=3  LaunchCount=1  WarmupCount=3  

```
| Method          | Categories | Mean       | Error      | StdDev    | Ratio | Gen0    | Gen1   | Allocated | Alloc Ratio |
|---------------- |----------- |-----------:|-----------:|----------:|------:|--------:|-------:|----------:|------------:|
| ParseYamlDotNet | Parse      | 192.248 μs | 46.3854 μs | 2.5425 μs |  1.00 | 14.8926 | 4.1504 | 246.45 KB |        1.00 |
| ParseYamlLib1   | Parse      |  25.968 μs | 12.7005 μs | 0.6962 μs |  0.14 |  1.3733 | 0.0916 |  22.68 KB |        0.09 |
|                 |            |            |            |           |       |         |        |           |             |
| WriteYamlDotNet | Write      |  86.226 μs | 12.6569 μs | 0.6938 μs |  1.00 |  4.6387 | 0.2441 |  77.25 KB |        1.00 |
| WriteYamlLib1   | Write      |   6.441 μs |  0.7930 μs | 0.0435 μs |  0.07 |  0.5493 |      - |   9.04 KB |        0.12 |
