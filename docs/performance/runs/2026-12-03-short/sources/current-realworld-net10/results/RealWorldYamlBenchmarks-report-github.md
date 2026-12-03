```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores
Memory: 31,91 GB Total, 17,33 GB Available
.NET SDK 11.0.100
  [Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
  .NET 10.0 : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=CsProjCore  
IterationCount=3  LaunchCount=1  WarmupCount=3  

```
| Method          | Categories | Sample               | Mean        | Error        | StdDev      | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------------- |----------- |--------------------- |------------:|-------------:|------------:|------:|-------:|-------:|----------:|------------:|
| **ParseYamlDotNet** | **Parse**      | **appveyor-benchmark**   | **39,263.8 ns** |  **7,002.26 ns** |   **383.82 ns** |  **1.00** | **2.6855** | **0.2441** |   **45168 B** |        **1.00** |
| ParseYamlLib    | Parse      | appveyor-benchmark   |  4,175.6 ns |  1,549.00 ns |    84.91 ns |  0.11 | 0.3052 |      - |    5152 B |        0.11 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **azure(...)otnet [22]** | **21,440.2 ns** |  **2,244.27 ns** |   **123.02 ns** |  **1.00** | **1.8921** | **0.1526** |   **32064 B** |        **1.00** |
| ParseYamlLib    | Parse      | azure(...)otnet [22] |  2,621.7 ns |  1,381.75 ns |    75.74 ns |  0.12 | 0.2060 |      - |    3504 B |        0.11 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **azure(...)nimal [23]** |  **7,660.2 ns** |    **760.94 ns** |    **41.71 ns** |  **1.00** | **0.9079** | **0.0381** |   **15280 B** |        **1.00** |
| ParseYamlLib    | Parse      | azure(...)nimal [23] |    826.2 ns |    258.99 ns |    14.20 ns |  0.11 | 0.0677 |      - |    1136 B |        0.07 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **azure(...)stage [26]** | **33,817.8 ns** |  **6,887.05 ns** |   **377.50 ns** |  **1.00** | **2.8687** | **0.3052** |   **48176 B** |        **1.00** |
| ParseYamlLib    | Parse      | azure(...)stage [26] |  4,026.3 ns |    898.67 ns |    49.26 ns |  0.12 | 0.3204 |      - |    5464 B |        0.11 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **bench(...)ences [26]** | **32,352.8 ns** |  **8,504.89 ns** |   **466.18 ns** |  **1.00** | **2.9297** | **0.3052** |   **49784 B** |        **1.00** |
| ParseYamlLib    | Parse      | bench(...)ences [26] |  4,470.3 ns |  1,045.06 ns |    57.28 ns |  0.14 | 0.2823 |      - |    4752 B |        0.10 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **bench(...)pping [22]** | **33,026.4 ns** | **18,764.95 ns** | **1,028.57 ns** |  **1.00** | **2.4414** | **0.1831** |   **41616 B** |        **1.00** |
| ParseYamlLib    | Parse      | bench(...)pping [22] |  4,198.5 ns |    703.04 ns |    38.54 ns |  0.13 | 0.3052 |      - |    5224 B |        0.13 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **k8s-configmap**        |  **8,199.1 ns** |  **2,542.26 ns** |   **139.35 ns** |  **1.00** | **0.9460** | **0.0305** |   **15976 B** |        **1.00** |
| ParseYamlLib    | Parse      | k8s-configmap        |    881.5 ns |     38.98 ns |     2.14 ns |  0.11 | 0.0715 |      - |    1208 B |        0.08 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **k8s-deployment**       | **17,657.7 ns** |  **5,074.32 ns** |   **278.14 ns** |  **1.00** | **1.7700** | **0.1221** |   **29800 B** |        **1.00** |
| ParseYamlLib    | Parse      | k8s-deployment       |  2,075.5 ns |    204.24 ns |    11.20 ns |  0.12 | 0.1602 |      - |    2688 B |        0.09 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **k8s-deployment-scale** | **17,093.2 ns** |  **3,041.27 ns** |   **166.70 ns** |  **1.00** | **1.7700** | **0.1221** |   **29800 B** |        **1.00** |
| ParseYamlLib    | Parse      | k8s-deployment-scale |  2,075.2 ns |    475.41 ns |    26.06 ns |  0.12 | 0.1602 |      - |    2688 B |        0.09 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **ParseYamlDotNet** | **Parse**      | **k8s-service**          | **10,400.8 ns** |    **812.70 ns** |    **44.55 ns** |  **1.00** | **1.1902** | **0.0610** |   **19896 B** |        **1.00** |
| ParseYamlLib    | Parse      | k8s-service          |  1,227.9 ns |    935.62 ns |    51.28 ns |  0.12 | 0.1011 |      - |    1696 B |        0.09 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **appveyor-benchmark**   | **19,913.6 ns** |  **4,066.81 ns** |   **222.92 ns** |  **1.00** | **0.9766** |      **-** |   **16616 B** |        **1.00** |
| WriteYamlLib    | Write      | appveyor-benchmark   |  1,093.5 ns |    501.69 ns |    27.50 ns |  0.05 | 0.1335 |      - |    2256 B |        0.14 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **azure(...)otnet [22]** | **12,092.0 ns** |  **7,144.70 ns** |   **391.62 ns** |  **1.00** | **0.6104** |      **-** |   **10464 B** |        **1.00** |
| WriteYamlLib    | Write      | azure(...)otnet [22] |    904.9 ns |  2,256.72 ns |   123.70 ns |  0.07 | 0.0687 |      - |    1152 B |        0.11 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **azure(...)nimal [23]** |  **3,504.6 ns** |    **749.38 ns** |    **41.08 ns** |  **1.00** | **0.2594** |      **-** |    **4368 B** |        **1.00** |
| WriteYamlLib    | Write      | azure(...)nimal [23] |    199.7 ns |     44.97 ns |     2.46 ns |  0.06 | 0.0176 |      - |     296 B |        0.07 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **azure(...)stage [26]** | **15,436.7 ns** |  **1,605.80 ns** |    **88.02 ns** |  **1.00** | **0.8545** |      **-** |   **14712 B** |        **1.00** |
| WriteYamlLib    | Write      | azure(...)stage [26] |  1,084.3 ns |    158.21 ns |     8.67 ns |  0.07 | 0.1106 |      - |    1872 B |        0.13 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **bench(...)ences [26]** | **12,625.7 ns** |  **1,325.20 ns** |    **72.64 ns** |  **1.00** | **0.8850** |      **-** |   **15008 B** |        **1.00** |
| WriteYamlLib    | Write      | bench(...)ences [26] |  1,093.7 ns |    134.24 ns |     7.36 ns |  0.09 | 0.0992 |      - |    1664 B |        0.11 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **bench(...)pping [22]** | **15,260.4 ns** |  **9,176.99 ns** |   **503.02 ns** |  **1.00** | **0.7629** |      **-** |   **12872 B** |        **1.00** |
| WriteYamlLib    | Write      | bench(...)pping [22] |    815.3 ns |     66.41 ns |     3.64 ns |  0.05 | 0.0954 |      - |    1600 B |        0.12 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **k8s-configmap**        |  **3,413.4 ns** |  **1,196.55 ns** |    **65.59 ns** |  **1.00** | **0.2632** |      **-** |    **4456 B** |        **1.00** |
| WriteYamlLib    | Write      | k8s-configmap        |    263.4 ns |     60.15 ns |     3.30 ns |  0.08 | 0.0176 |      - |     296 B |        0.07 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **k8s-deployment**       |  **7,081.2 ns** |  **3,401.43 ns** |   **186.44 ns** |  **1.00** | **0.5112** |      **-** |    **8576 B** |        **1.00** |
| WriteYamlLib    | Write      | k8s-deployment       |    576.6 ns |    325.27 ns |    17.83 ns |  0.08 | 0.0401 |      - |     680 B |        0.08 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **k8s-deployment-scale** |  **7,513.0 ns** |  **5,213.25 ns** |   **285.76 ns** |  **1.00** | **0.5035** |      **-** |    **8576 B** |        **1.00** |
| WriteYamlLib    | Write      | k8s-deployment-scale |    578.6 ns |    329.19 ns |    18.04 ns |  0.08 | 0.0401 |      - |     680 B |        0.08 |
|                 |            |                      |             |              |             |       |        |        |           |             |
| **WriteYamlDotNet** | **Write**      | **k8s-service**          |  **4,415.3 ns** |  **1,007.29 ns** |    **55.21 ns** |  **1.00** | **0.3281** |      **-** |    **5488 B** |        **1.00** |
| WriteYamlLib    | Write      | k8s-service          |    323.4 ns |     77.83 ns |     4.27 ns |  0.07 | 0.0224 |      - |     376 B |        0.07 |
