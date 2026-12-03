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
| Method | Mean     | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------- |---------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| Before | 2.824 ms | 0.3845 ms | 0.0211 ms |  1.00 |    0.00 | 3.9063 | 126.25 KB |        1.00 |
| After  | 3.095 ms | 3.6320 ms | 0.1991 ms |  1.10 |    0.06 | 3.9063 |  77.33 KB |        0.61 |
