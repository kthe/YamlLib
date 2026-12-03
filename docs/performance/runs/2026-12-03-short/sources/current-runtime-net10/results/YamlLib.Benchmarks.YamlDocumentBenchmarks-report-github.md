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
| Method          | Categories | Scenario    | Size   | Mean           | Error         | StdDev       | Ratio | Gen0     | Gen1     | Gen2    | Allocated | Alloc Ratio |
|---------------- |----------- |------------ |------- |---------------:|--------------:|-------------:|------:|---------:|---------:|--------:|----------:|------------:|
| **ParseYamlDotNet** | **Parse**      | **AppSettings** | **Large**  |   **190,095.1 ns** |  **19,225.31 ns** |  **1,053.80 ns** |  **1.00** |  **14.8926** |   **4.1504** |       **-** |  **252368 B** |        **1.00** |
| ParseYamlLib1   | Parse      | AppSettings | Large  |    27,334.4 ns |   2,317.15 ns |    127.01 ns |  0.14 |   1.3733 |   0.0916 |       - |   23224 B |        0.09 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **AppSettings** | **Medium** |    **58,230.9 ns** |   **4,172.65 ns** |    **228.72 ns** |  **1.00** |   **4.6387** |   **0.6714** |       **-** |   **77872 B** |        **1.00** |
| ParseYamlLib1   | Parse      | AppSettings | Medium |     7,239.8 ns |     752.31 ns |     41.24 ns |  0.12 |   0.4883 |   0.0076 |       - |    8184 B |        0.11 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **AppSettings** | **Small**  |    **25,902.0 ns** |   **3,170.44 ns** |    **173.78 ns** |  **1.00** |   **2.2888** |   **0.1831** |       **-** |   **38552 B** |        **1.00** |
| ParseYamlLib1   | Parse      | AppSettings | Small  |     3,011.7 ns |     205.87 ns |     11.28 ns |  0.12 |   0.2708 |   0.0038 |       - |    4568 B |        0.12 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **ISA95-B2MML** | **Large**  | **8,448,137.5 ns** | **657,937.97 ns** | **36,063.80 ns** |  **1.00** | **500.0000** | **484.3750** |       **-** | **8408856 B** |        **1.00** |
| ParseYamlLib1   | Parse      | ISA95-B2MML | Large  |   879,118.2 ns | 191,975.76 ns | 10,522.84 ns |  0.10 |  44.9219 |  20.5078 |       - |  761008 B |        0.09 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **ISA95-B2MML** | **Medium** | **1,405,196.9 ns** |   **2,407.34 ns** |    **131.95 ns** |  **1.00** |  **99.6094** |  **42.9688** |       **-** | **1695080 B** |        **1.00** |
| ParseYamlLib1   | Parse      | ISA95-B2MML | Medium |   171,194.5 ns |  20,531.59 ns |  1,125.41 ns |  0.12 |   9.2773 |   2.4414 |       - |  157048 B |        0.09 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **ISA95-B2MML** | **Small**  |   **164,765.2 ns** |   **8,579.26 ns** |    **470.26 ns** |  **1.00** |  **10.9863** |   **3.1738** |       **-** |  **184424 B** |        **1.00** |
| ParseYamlLib1   | Parse      | ISA95-B2MML | Small  |    18,117.2 ns |   1,908.96 ns |    104.64 ns |  0.11 |   1.1292 |   0.0610 |       - |   19056 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Minimal**     | **Large**  |    **88,327.6 ns** |   **2,492.51 ns** |    **136.62 ns** |  **1.00** |   **8.0566** |   **1.7090** |       **-** |  **135264 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Minimal     | Large  |    12,785.0 ns |   1,204.78 ns |     66.04 ns |  0.14 |   0.7477 |   0.0305 |       - |   12752 B |        0.09 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Minimal**     | **Medium** |    **21,157.3 ns** |   **4,547.17 ns** |    **249.25 ns** |  **1.00** |   **2.1667** |   **0.1526** |       **-** |   **36528 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Minimal     | Medium |     2,948.2 ns |     104.53 ns |      5.73 ns |  0.14 |   0.1869 |        - |       - |    3152 B |        0.09 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Minimal**     | **Small**  |     **6,002.0 ns** |     **614.15 ns** |     **33.66 ns** |  **1.00** |   **0.8469** |   **0.0305** |       **-** |   **14256 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Minimal     | Small  |       720.4 ns |      16.18 ns |      0.89 ns |  0.12 |   0.0572 |        - |       - |     960 B |        0.07 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Services**    | **Large**  |   **255,077.1 ns** |  **42,105.75 ns** |  **2,307.96 ns** |  **1.00** |  **19.5313** |   **6.8359** |       **-** |  **334744 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Services    | Large  |    35,707.0 ns |   2,591.37 ns |    142.04 ns |  0.14 |   2.0142 |   0.2441 |       - |   34544 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Services**    | **Medium** |    **60,712.6 ns** |   **5,054.98 ns** |    **277.08 ns** |  **1.00** |   **4.8828** |   **0.7324** |       **-** |   **83688 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Services    | Medium |     8,388.6 ns |     361.80 ns |     19.83 ns |  0.14 |   0.5035 |   0.0153 |       - |    8624 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **Services**    | **Small**  |    **16,546.5 ns** |   **2,182.43 ns** |    **119.63 ns** |  **1.00** |   **1.6174** |   **0.0916** |       **-** |   **27144 B** |        **1.00** |
| ParseYamlLib1   | Parse      | Services    | Small  |     2,170.6 ns |     214.09 ns |     11.73 ns |  0.13 |   0.1640 |        - |       - |    2752 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **TypedValues** | **Large**  |   **245,545.8 ns** |  **16,625.91 ns** |    **911.32 ns** |  **1.00** |  **19.5313** |   **6.3477** |       **-** |  **331784 B** |        **1.00** |
| ParseYamlLib1   | Parse      | TypedValues | Large  |    36,594.6 ns |   3,991.81 ns |    218.80 ns |  0.15 |   2.0142 |   0.1831 |       - |   34272 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **TypedValues** | **Medium** |    **58,884.3 ns** |   **8,075.88 ns** |    **442.67 ns** |  **1.00** |   **4.9438** |   **0.7935** |       **-** |   **83288 B** |        **1.00** |
| ParseYamlLib1   | Parse      | TypedValues | Medium |     8,779.6 ns |     792.28 ns |     43.43 ns |  0.15 |   0.5035 |   0.0153 |       - |    8584 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **ParseYamlDotNet** | **Parse**      | **TypedValues** | **Small**  |    **16,256.1 ns** |     **657.82 ns** |     **36.06 ns** |  **1.00** |   **1.6174** |   **0.0916** |       **-** |   **27424 B** |        **1.00** |
| ParseYamlLib1   | Parse      | TypedValues | Small  |     2,414.9 ns |     395.80 ns |     21.69 ns |  0.15 |   0.1717 |        - |       - |    2872 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **AppSettings** | **Large**  |    **88,365.0 ns** |  **20,151.41 ns** |  **1,104.57 ns** |  **1.00** |   **4.6387** |   **0.2441** |       **-** |   **79104 B** |        **1.00** |
| WriteYamlLib1   | Write      | AppSettings | Large  |     6,314.8 ns |     736.80 ns |     40.39 ns |  0.07 |   0.5493 |        - |       - |    9256 B |        0.12 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **AppSettings** | **Medium** |    **26,865.2 ns** |   **1,075.04 ns** |     **58.93 ns** |  **1.00** |   **1.4038** |        **-** |       **-** |   **23800 B** |        **1.00** |
| WriteYamlLib1   | Write      | AppSettings | Medium |     1,958.0 ns |     515.77 ns |     28.27 ns |  0.07 |   0.1678 |        - |       - |    2856 B |        0.12 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **AppSettings** | **Small**  |    **13,607.2 ns** |   **1,020.23 ns** |     **55.92 ns** |  **1.00** |   **0.7172** |        **-** |       **-** |   **12024 B** |        **1.00** |
| WriteYamlLib1   | Write      | AppSettings | Small  |       826.0 ns |      70.97 ns |      3.89 ns |  0.06 |   0.0839 |        - |       - |    1416 B |        0.12 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **ISA95-B2MML** | **Large**  | **3,649,358.1 ns** | **837,994.78 ns** | **45,933.32 ns** |  **1.00** | **222.6563** | **144.5313** | **89.8438** | **2675414 B** |        **1.00** |
| WriteYamlLib1   | Write      | ISA95-B2MML | Large  |   272,357.4 ns |  10,288.30 ns |    563.94 ns |  0.07 |  79.5898 |  79.5898 | 79.5898 |  489185 B |        0.18 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **ISA95-B2MML** | **Medium** |   **681,874.2 ns** | **287,999.37 ns** | **15,786.22 ns** |  **1.00** |  **32.2266** |   **4.8828** |       **-** |  **548824 B** |        **1.00** |
| WriteYamlLib1   | Write      | ISA95-B2MML | Medium |    88,800.3 ns |  42,972.40 ns |  2,355.46 ns |  0.13 |  30.2734 |  30.2734 | 30.2734 |   98247 B |        0.18 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **ISA95-B2MML** | **Small**  |    **71,326.7 ns** |   **4,491.43 ns** |    **246.19 ns** |  **1.00** |   **3.9063** |   **0.2441** |       **-** |   **65960 B** |        **1.00** |
| WriteYamlLib1   | Write      | ISA95-B2MML | Small  |     5,142.1 ns |     640.12 ns |     35.09 ns |  0.07 |   0.6104 |        - |       - |   10280 B |        0.16 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Minimal**     | **Large**  |    **37,745.9 ns** |   **3,275.66 ns** |    **179.55 ns** |  **1.00** |   **2.1973** |        **-** |       **-** |   **37392 B** |        **1.00** |
| WriteYamlLib1   | Write      | Minimal     | Large  |     3,096.9 ns |     251.61 ns |     13.79 ns |  0.08 |   0.2174 |        - |       - |    3664 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Minimal**     | **Medium** |     **8,870.5 ns** |   **1,151.94 ns** |     **63.14 ns** |  **1.00** |   **0.5951** |        **-** |       **-** |   **10056 B** |        **1.00** |
| WriteYamlLib1   | Write      | Minimal     | Medium |       734.1 ns |      92.20 ns |      5.05 ns |  0.08 |   0.0486 |        - |       - |     824 B |        0.08 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Minimal**     | **Small**  |     **2,541.4 ns** |     **231.90 ns** |     **12.71 ns** |  **1.00** |   **0.2213** |        **-** |       **-** |    **3736 B** |        **1.00** |
| WriteYamlLib1   | Write      | Minimal     | Small  |       183.7 ns |       9.33 ns |      0.51 ns |  0.07 |   0.0119 |        - |       - |     200 B |        0.05 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Services**    | **Large**  |   **123,440.9 ns** |   **2,629.53 ns** |    **144.13 ns** |  **1.00** |   **6.1035** |   **0.2441** |       **-** |  **102960 B** |        **1.00** |
| WriteYamlLib1   | Write      | Services    | Large  |     9,306.2 ns |   1,338.11 ns |     73.35 ns |  0.08 |   0.8545 |        - |       - |   14384 B |        0.14 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Services**    | **Medium** |    **28,437.0 ns** |   **3,846.96 ns** |    **210.87 ns** |  **1.00** |   **1.5259** |   **0.0305** |       **-** |   **25928 B** |        **1.00** |
| WriteYamlLib1   | Write      | Services    | Medium |     2,147.2 ns |     176.76 ns |      9.69 ns |  0.08 |   0.1945 |        - |       - |    3304 B |        0.13 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **Services**    | **Small**  |     **7,952.6 ns** |   **1,707.45 ns** |     **93.59 ns** |  **1.00** |   **0.4883** |        **-** |       **-** |    **8168 B** |        **1.00** |
| WriteYamlLib1   | Write      | Services    | Small  |       528.5 ns |      43.57 ns |      2.39 ns |  0.07 |   0.0477 |        - |       - |     808 B |        0.10 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **TypedValues** | **Large**  |   **123,539.7 ns** |  **55,531.67 ns** |  **3,043.88 ns** |  **1.00** |   **5.9814** |   **0.3662** |       **-** |  **101320 B** |        **1.00** |
| WriteYamlLib1   | Write      | TypedValues | Large  |     9,735.3 ns |   3,008.99 ns |    164.93 ns |  0.08 |   0.7477 |        - |       - |   12608 B |        0.12 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **TypedValues** | **Medium** |    **28,581.4 ns** |  **16,760.80 ns** |    **918.72 ns** |  **1.00** |   **1.5259** |   **0.0305** |       **-** |   **25792 B** |        **1.00** |
| WriteYamlLib1   | Write      | TypedValues | Medium |     2,539.2 ns |   6,219.88 ns |    340.93 ns |  0.09 |   0.1755 |        - |       - |    2936 B |        0.11 |
|                 |            |             |        |                |               |              |       |          |          |         |           |             |
| **WriteYamlDotNet** | **Write**      | **TypedValues** | **Small**  |     **8,656.6 ns** |   **2,889.34 ns** |    **158.37 ns** |  **1.00** |   **0.5035** |        **-** |       **-** |    **8432 B** |        **1.00** |
| WriteYamlLib1   | Write      | TypedValues | Small  |       681.9 ns |     268.25 ns |     14.70 ns |  0.08 |   0.0477 |        - |       - |     808 B |        0.10 |
