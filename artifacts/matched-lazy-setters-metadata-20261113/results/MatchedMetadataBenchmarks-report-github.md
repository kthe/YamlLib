```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.69GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 15,33 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 11.0 : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

IterationCount=8  IterationTime=250ms  WarmupCount=3  

```
| Method | Job       | Runtime   | Mean     | Error     | StdDev    | Ratio | RatioSD | Allocated | Alloc Ratio |
|------- |---------- |---------- |---------:|----------:|----------:|------:|--------:|----------:|------------:|
| Before | .NET 10.0 | .NET 10.0 | 2.670 ms | 0.0748 ms | 0.0391 ms |  1.00 |    0.00 | 126.13 KB |        1.00 |
| After  | .NET 10.0 | .NET 10.0 | 2.832 ms | 0.0980 ms | 0.0512 ms |  1.06 |    0.02 |  77.02 KB |        0.61 |
| Before | .NET 11.0 | .NET 11.0 | 2.562 ms | 0.0996 ms | 0.0521 ms |  0.96 |    0.02 |  126.1 KB |        1.00 |
| After  | .NET 11.0 | .NET 11.0 | 2.831 ms | 0.1192 ms | 0.0529 ms |  1.06 |    0.02 |  76.82 KB |        0.61 |
