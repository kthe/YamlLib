```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.69GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 15,35 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

IterationCount=8  IterationTime=250ms  WarmupCount=3  

```
| Method | Job       | Runtime   | Mean     | Error     | StdDev    | Ratio | RatioSD | Allocated | Alloc Ratio |
|------- |---------- |---------- |---------:|----------:|----------:|------:|--------:|----------:|------------:|
| Before | .NET 10.0 | .NET 10.0 | 2.974 ms | 0.3430 ms | 0.1794 ms |  1.00 |    0.00 |  126.1 KB |        1.00 |
| After  | .NET 10.0 | .NET 10.0 | 4.128 ms | 0.7181 ms | 0.3756 ms |  1.39 |    0.14 | 125.05 KB |        0.99 |
| Before | .NET 11.0 | .NET 11.0 | 2.755 ms | 0.4436 ms | 0.2320 ms |  0.93 |    0.09 | 126.07 KB |        1.00 |
| After  | .NET 11.0 | .NET 11.0 | 3.802 ms | 0.1559 ms | 0.0815 ms |  1.28 |    0.08 | 124.69 KB |        0.99 |
