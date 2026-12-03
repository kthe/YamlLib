```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 18,74 GB Available
.NET SDK 11.0.100
  [Host]   : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method                | Categories  | TargetMiB | Mean        | Error      | StdDev    | Ratio | Gen0        | Gen1       | Gen2      | Allocated  | Alloc Ratio |
|---------------------- |------------ |---------- |------------:|-----------:|----------:|------:|------------:|-----------:|----------:|-----------:|------------:|
| **DeserializeYamlDotNet** | **Deserialize** | **16**        |   **371.74 ms** | **186.257 ms** | **10.209 ms** |  **1.00** |  **15000.0000** |  **6000.0000** | **1000.0000** |  **227.61 MB** |        **1.00** |
| DeserializeYamlLib    | Deserialize | 16        |    47.80 ms |  19.405 ms |  1.064 ms |  0.13 |   3187.5000 |  3125.0000 |  937.5000 |   36.77 MB |        0.16 |
|                       |             |           |             |            |           |       |             |            |           |            |             |
| **DeserializeYamlDotNet** | **Deserialize** | **64**        | **1,495.27 ms** | **433.244 ms** | **23.748 ms** |  **1.00** |  **57000.0000** | **20000.0000** | **2000.0000** |  **884.72 MB** |        **1.00** |
| DeserializeYamlLib    | Deserialize | 64        |   187.72 ms |  34.926 ms |  1.914 ms |  0.13 |  10666.6667 | 10333.3333 | 1666.6667 |  147.07 MB |        0.17 |
|                       |             |           |             |            |           |       |             |            |           |            |             |
| **DeserializeYamlDotNet** | **Deserialize** | **128**       | **2,935.59 ms** | **728.706 ms** | **39.943 ms** |  **1.00** | **113000.0000** | **40000.0000** | **3000.0000** | **1769.53 MB** |        **1.00** |
| DeserializeYamlLib    | Deserialize | 128       |   383.70 ms | 559.778 ms | 30.683 ms |  0.13 |  20000.0000 | 19000.0000 | 2000.0000 |  294.14 MB |        0.17 |
|                       |             |           |             |            |           |       |             |            |           |            |             |
| **SerializeYamlDotNet**   | **Serialize**   | **16**        |   **409.33 ms** |  **84.845 ms** |  **4.651 ms** |  **1.00** |   **7000.0000** |  **4000.0000** | **1000.0000** |  **141.33 MB** |        **1.00** |
| SerializeYamlLib      | Serialize   | 16        |    12.46 ms |   0.632 ms |  0.035 ms |  0.03 |    437.5000 |   171.8750 |  171.8750 |   36.73 MB |        0.26 |
|                       |             |           |             |            |           |       |             |            |           |            |             |
| **SerializeYamlDotNet**   | **Serialize**   | **64**        | **1,758.68 ms** | **302.230 ms** | **16.566 ms** |  **1.00** |  **28000.0000** | **14000.0000** | **2000.0000** |  **566.44 MB** |        **1.00** |
| SerializeYamlLib      | Serialize   | 64        |    56.98 ms |  18.625 ms |  1.021 ms |  0.03 |   1000.0000 |          - |         - |  147.11 MB |        0.26 |
|                       |             |           |             |            |           |       |             |            |           |            |             |
| **SerializeYamlDotNet**   | **Serialize**   | **128**       | **3,331.76 ms** | **213.456 ms** | **11.700 ms** |  **1.00** |  **55000.0000** | **27000.0000** | **2000.0000** | **1133.87 MB** |        **1.00** |
| SerializeYamlLib      | Serialize   | 128       |   111.77 ms |  35.024 ms |  1.920 ms |  0.03 |   2000.0000 |          - |         - |  294.32 MB |        0.26 |
