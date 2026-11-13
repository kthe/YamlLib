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
| Method | Job       | Runtime   | Mean     | Error     | StdDev    | Ratio | RatioSD | Allocated | Alloc Ratio |
|------- |---------- |---------- |---------:|----------:|----------:|------:|--------:|----------:|------------:|
| Before | .NET 10.0 | .NET 10.0 | 2.681 ms | 0.0489 ms | 0.0256 ms |  1.00 |    0.00 | 126.25 KB |        1.00 |
| After  | .NET 10.0 | .NET 10.0 | 5.560 ms | 0.1278 ms | 0.0668 ms |  2.07 |    0.03 | 188.37 KB |        1.49 |
| Before | .NET 11.0 | .NET 11.0 | 2.539 ms | 0.0449 ms | 0.0199 ms |  0.95 |    0.01 | 126.01 KB |        1.00 |
| After  | .NET 11.0 | .NET 11.0 | 5.351 ms | 0.1180 ms | 0.0617 ms |  2.00 |    0.03 | 188.07 KB |        1.49 |
