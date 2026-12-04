# YamlLib performance

Use the same commands in a terminal on Windows, Linux, or macOS.

```powershell
git clone https://github.com/kthe/1003-yaml.git
cd 1003-yaml
pwsh -File tools/Run-QuickPerformance.ps1
```

Open `artifacts/quick-performance/report.html` in a browser. The workload and measurement method are explained above the charts. The report is self-contained and can be shared as a single file. It includes the machine, .NET versions, Git commit, input hashes, both charts, and exact values with a CSV download.

Use **PowerShell 7** and the **.NET 11 SDK** for the build. The command measures whichever of the .NET 10 and 11 runtimes are installed. Install the .NET 10 runtime alongside the SDK to include both. To select a single runtime, run `./tools/Run-QuickPerformance.ps1 -Runtime 11` from PowerShell. The runner targets about 30 seconds with packages already restored. The first restore and slower machines may take longer.

GitHub Actions runs the report on all three platforms and attaches the resulting HTML for each machine. [Benchmark report workflow](https://github.com/kthe/1003-yaml/actions/workflows/benchmark-report.yml)

## Repository reference

The charts below were generated on the machine listed in the [reference report](performance/report.html). Download that HTML file to open the full report in your browser. The [exact CSV](performance/measurements.csv) is also checked in. Your local measurements will reflect your hardware, runtime patches, and system load.

**Speed.** YamlDotNet .NET 10 is 1 for each case. Longer bars mean higher throughput. The column on the right shows the measured average time per operation.

![Read and write speed with measured time per operation](performance/speed.svg)

**Allocated memory.** YamlDotNet .NET 10 is 100% for each case. Shorter bars mean fewer managed bytes allocated. The column on the right shows the measured amount per operation.

![Read and write memory with allocated bytes per operation](performance/allocation.svg)

Each input contains records with integers, decimals, fractional values, booleans, text, and optional values. The YAML inputs are 768 bytes, 4 KiB, and 256 KiB. Both YAML readers receive the same input and JSON contains the equivalent data. Reads convert text to objects and writes convert objects to text. File I/O is outside the measurement.

The quick job uses two warmups and five measured iterations per case with tiered compilation disabled. It checks that all values round trip before measuring. Use the confidence intervals in the report to interpret close timings. A run with one runtime uses YamlDotNet on that runtime as its reference.

To regenerate the reference assets on a maintainer machine with both runtimes, run `./tools/Run-QuickPerformance.ps1 -Reference -OutputDirectory docs/performance` from PowerShell.
