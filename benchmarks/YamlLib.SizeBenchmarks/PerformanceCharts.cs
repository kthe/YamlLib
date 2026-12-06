using System.Globalization;
using System.Net;
using System.Text;

namespace YamlLib.SizeBenchmarks;

internal static class PerformanceCharts
{
    private const int Width = 1216;
    private const int CardWidth = 584;
    private const int PlotLeft = 255;
    private const int PlotRight = 470;
    private const int ValueX = 568;
    private const int FirstGroup = 126;
    private const int RowStep = 23;

    public static string Draw(InputSize[] inputs, Measurement[] rows,
        Dictionary<(string Operation, string Size), Measurement> baselines, int baselineRuntime,
        IReadOnlyList<BenchmarkHost> hosts, bool speed)
    {
        var baselineValue = speed ? 1 : 100;
        var peak = rows.Max(Ratio);
        var step = AxisStep(Math.Max(peak, baselineValue) / 5);
        var end = Math.Ceiling(peak / step) * step;
        var rowCount = rows.Count(row => row.Operation == rows[0].Operation && row.Size == rows[0].Size);
        var groupHeight = 110 + rowCount * RowStep;
        var height = FirstGroup + inputs.Length * groupHeight;
        var column = speed ? "Mean time / op" : "Allocated / op";
        var description = speed
            ? $"Relative speed · YamlDotNet .NET {baselineRuntime} = 1 · higher is better"
            : $"Allocated memory · YamlDotNet .NET {baselineRuntime} = 100% · lower is better";
        var svg = new StringBuilder();
        svg.AppendLine($"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{Width}" height="{height}" viewBox="0 0 {Width} {height}" role="img" aria-label="{description}">
            <title>{description}</title>
            <rect width="100%" height="100%" fill="#f3f6fa"/>
            <g font-family="Arial, Helvetica, sans-serif" fill="#20314a" font-size="13">
            <text x="16" y="27" font-size="21" font-weight="bold">{(speed ? "Speed comparison" : "Managed allocation comparison")}</text>
            <text x="16" y="52" font-size="14">{description} · values show {column.ToLowerInvariant()}</text>
            """);

        for (var index = 0; index < hosts.Count; index++)
        {
            var legend = WebUtility.HtmlEncode(PerformanceReport.VersionLegend(hosts[index]));
            svg.AppendLine($"<text x=\"16\" y=\"{76 + index * 20}\" font-size=\"12\">{legend}</text>");
        }

        for (var inputIndex = 0; inputIndex < inputs.Length; inputIndex++)
        {
            var input = inputs[inputIndex];
            for (var operationIndex = 0; operationIndex < PerformanceReport.Operations.Length; operationIndex++)
            {
                var operation = PerformanceReport.Operations[operationIndex];
                var group = rows.Where(row => row.Operation == operation && row.Size == input.Name).ToArray();
                var groupX = 16 + operationIndex * (CardWidth + 16);
                var groupY = FirstGroup + inputIndex * groupHeight;
                var firstRow = groupY + 70;
                var gridTop = firstRow - 10;
                var gridBottom = firstRow + (rowCount - 1) * RowStep + 10;
                var axisY = gridBottom + 6;
                var heading = $"{operation.ToUpperInvariant()} · {input.Name.ToUpperInvariant()}";
                var detail = FormattableString.Invariant(
                    $"{input.Records:N0} records · YAML {input.YamlBytes:N0} B · JSON {input.JsonBytes:N0} B");
                svg.AppendLine($"<rect x=\"{groupX}\" y=\"{groupY}\" width=\"{CardWidth}\" height=\"{groupHeight - 16}\" rx=\"12\" fill=\"white\" stroke=\"#dce4ef\"/>");
                svg.AppendLine($"<text x=\"{groupX + 14}\" y=\"{groupY + 25}\" font-size=\"16\" font-weight=\"bold\">{heading}</text>");
                svg.AppendLine($"<text x=\"{groupX + 14}\" y=\"{groupY + 45}\" fill=\"#52647b\">{detail}</text>");
                svg.AppendLine($"<text x=\"{groupX + ValueX}\" y=\"{groupY + 45}\" text-anchor=\"end\" font-weight=\"bold\">{column}</text>");

                for (var tick = 0d; tick <= end + step / 10; tick += step)
                {
                    DrawGrid(svg, groupX + Position(tick), gridTop, gridBottom);
                }

                DrawReference(svg, groupX + Position(baselineValue), gridTop, gridBottom);

                for (var index = 0; index < group.Length; index++)
                {
                    var row = group[index];
                    var y = firstRow + index * RowStep;
                    var label = speed ? TimeLabel(row.Mean) : MemoryLabel(row.Allocation);
                    var name = WebUtility.HtmlEncode($"{row.Library} .NET {row.Runtime}");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<text class=\"row-label\" x=\"{groupX + 14}\" y=\"{y + 5}\">{name}</text>");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<rect class=\"bar\" x=\"{groupX + PlotLeft}\" y=\"{y - 7}\" width=\"{Position(Ratio(row)) - PlotLeft:F2}\" height=\"14\" rx=\"3\" fill=\"{Color(row)}\"/>");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<text class=\"row-value\" x=\"{groupX + ValueX}\" y=\"{y + 5}\" text-anchor=\"end\">{label}</text>");
                }

                svg.AppendLine($"<path d=\"M{groupX + PlotLeft} {axisY} H{groupX + PlotRight}\" stroke=\"#becad8\"/>");
                for (var tick = 0d; tick <= end + step / 10; tick += step)
                {
                    DrawTick(svg, groupX + Position(tick), axisY, tick, speed);
                }

                // The baseline tick needs enough space to remain distinct from the regular axis ticks.
                if (speed && step > 1 && Position(1) - PlotLeft >= 18 && Position(step) - Position(1) >= 18)
                {
                    DrawTick(svg, groupX + Position(1), axisY, 1, speed);
                }
            }
        }

        svg.AppendLine("</g></svg>");
        return svg.ToString().ReplaceLineEndings("\n");

        double Ratio(Measurement row)
        {
            var baseline = baselines[(row.Operation, row.Size)];
            return speed ? baseline.Mean / row.Mean : 100d * row.Allocation / baseline.Allocation;
        }

        double Position(double value) => PlotLeft + (PlotRight - PlotLeft) * value / end;
    }

    private static double AxisStep(double target)
    {
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(target)));
        var scaled = target / magnitude;
        var rounded = scaled <= 1 ? 1 : scaled <= 2 ? 2 : scaled <= 2.5 ? 2.5 : scaled <= 5 ? 5 : 10;
        return rounded * magnitude;
    }

    private static void DrawGrid(StringBuilder svg, double x, int top, int bottom)
    {
        svg.AppendLine(CultureInfo.InvariantCulture, $"<path d=\"M{x:F2} {top} V{bottom}\" stroke=\"#dfe5ec\"/>");
    }

    private static void DrawReference(StringBuilder svg, double x, int top, int bottom)
    {
        svg.AppendLine(CultureInfo.InvariantCulture,
            $"<path d=\"M{x:F2} {top} V{bottom}\" stroke=\"#9d6928\" stroke-dasharray=\"5 4\"/>");
    }

    private static void DrawTick(StringBuilder svg, double x, int axisY, double tick, bool speed)
    {
        var suffix = speed ? "" : "%";
        svg.AppendLine(CultureInfo.InvariantCulture,
            $"<text x=\"{x:F2}\" y=\"{axisY + 22}\" text-anchor=\"middle\" font-size=\"13\">{tick:0.##}{suffix}</text>");
    }

    private static string TimeLabel(double ns)
    {
        return ns switch
        {
            >= 1_000_000_000 => FormattableString.Invariant($"{ns / 1_000_000_000:N2} s"),
            >= 1_000_000 => FormattableString.Invariant($"{ns / 1_000_000:N2} ms"),
            >= 1_000 => FormattableString.Invariant($"{ns / 1_000:N2} µs"),
            _ => FormattableString.Invariant($"{ns:N1} ns")
        };
    }

    private static string MemoryLabel(long bytes)
    {
        return bytes switch
        {
            >= 1_048_576 => FormattableString.Invariant($"{bytes / 1_048_576d:N2} MiB"),
            >= 1024 => FormattableString.Invariant($"{bytes / 1024d:N1} KiB"),
            _ => FormattableString.Invariant($"{bytes:N0} B")
        };
    }

    private static string Color(Measurement row)
    {
        return (row.Library, row.Runtime) switch
        {
            ("YamlDotNet", 10) => "#9d6928",
            ("YamlDotNet", 11) => "#d5a35b",
            ("YamlLib", 10) => "#1c64b5",
            ("YamlLib", 11) => "#70a1d9",
            ("YamlLib (generated)", 10) => "#6541a5",
            ("YamlLib (generated)", 11) => "#a48ac9",
            ("System.Text.Json", 10) => "#237b62",
            ("System.Text.Json", 11) => "#77ac98",
            ("System.Text.Json (generated)", 10) => "#0b4b3b",
            ("System.Text.Json (generated)", 11) => "#4f8d79",
            _ => throw new ArgumentOutOfRangeException(nameof(row))
        };
    }
}
