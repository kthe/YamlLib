using System.Globalization;
using System.Net;
using System.Text;

internal static class PerformanceCharts
{
    private const int Width = 1120;
    private const int PlotLeft = 239;
    private const int PlotRight = 983;
    private const int ValueX = 1104;
    private const int FirstGroup = 50;
    private const int RowStep = 23;

    public static string Draw(InputSize[] inputs, Measurement[] rows,
        Dictionary<(string Operation, string Size), Measurement> baselines, int baselineRuntime, bool speed)
    {
        var baselineValue = speed ? 1 : 100;
        var peak = rows.Max(Ratio);
        var step = AxisStep(Math.Max(peak, baselineValue) / 5);
        var end = Math.Ceiling(peak / step) * step;
        var rowCount = rows.Count(row => row.Operation == rows[0].Operation && row.Size == rows[0].Size);
        var groupHeight = 48 + rowCount * RowStep;
        var axisY = FirstGroup + inputs.Length * PerformanceReport.Operations.Length * groupHeight - 14;
        var height = axisY + 68;
        var column = speed ? "Mean time / op" : "Allocated / op";
        var description = speed
            ? $"Relative speed · YamlDotNet .NET {baselineRuntime} = 1 · higher is better"
            : $"Allocated memory · YamlDotNet .NET {baselineRuntime} = 100% · lower is better";
        var svg = new StringBuilder();
        svg.AppendLine($"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{Width}" height="{height}" viewBox="0 0 {Width} {height}" role="img" aria-label="{description}">
            <rect width="100%" height="100%" fill="white"/>
            <g font-family="Arial, Helvetica, sans-serif" fill="#20314a" font-size="15">
            <text x="{ValueX}" y="22" text-anchor="end" font-weight="bold">{column}</text>
            """);

        var groupY = FirstGroup;
        foreach (var operation in PerformanceReport.Operations)
        {
            foreach (var input in inputs)
            {
                var group = rows.Where(row => row.Operation == operation && row.Size == input.Name).ToArray();
                var heading = FormattableString.Invariant(
                    $"{operation} {input.Name.ToLowerInvariant()} — {input.Records:N0} records · YAML {input.YamlBytes:N0} B / JSON {input.JsonBytes:N0} B");
                svg.AppendLine($"<text x=\"16\" y=\"{groupY}\" font-size=\"17\" font-weight=\"bold\">{heading}</text>");
                var firstRow = groupY + 25;
                var gridTop = firstRow - 10;
                var gridBottom = firstRow + (rowCount - 1) * RowStep + 10;
                for (var tick = 0d; tick <= end + step / 10; tick += step)
                    DrawGrid(svg, Position(tick), gridTop, gridBottom);
                DrawReference(svg, Position(baselineValue), gridTop, gridBottom);

                for (var index = 0; index < group.Length; index++)
                {
                    var row = group[index];
                    var y = firstRow + index * RowStep;
                    var label = speed ? TimeLabel(row.Mean) : MemoryLabel(row.Allocation);
                    var name = WebUtility.HtmlEncode($"{row.Library} .NET {row.Runtime}");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<text x=\"16\" y=\"{y + 5}\">{name}</text>");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<rect x=\"{PlotLeft}\" y=\"{y - 7}\" width=\"{Position(Ratio(row)) - PlotLeft:F2}\" height=\"14\" rx=\"1\" fill=\"{Color(row)}\"/>");
                    svg.AppendLine(CultureInfo.InvariantCulture,
                        $"<text x=\"{ValueX}\" y=\"{y + 5}\" text-anchor=\"end\">{label}</text>");
                }
                groupY += groupHeight;
            }
        }

        svg.AppendLine($"<path d=\"M{PlotLeft} {axisY} H{PlotRight}\" stroke=\"#becad8\"/>");
        for (var tick = 0d; tick <= end + step / 10; tick += step)
            DrawTick(svg, Position(tick), axisY, tick, speed);
        if (speed && step > 1 && Position(1) - PlotLeft >= 18 && Position(step) - Position(1) >= 18)
            DrawTick(svg, Position(1), axisY, 1, speed);
        svg.AppendLine($"<text x=\"{PlotLeft}\" y=\"{axisY + 49}\">{description}</text>");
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

    private static void DrawGrid(StringBuilder svg, double x, int top, int bottom) =>
        svg.AppendLine(CultureInfo.InvariantCulture, $"<path d=\"M{x:F2} {top} V{bottom}\" stroke=\"#dfe5ec\"/>");

    private static void DrawReference(StringBuilder svg, double x, int top, int bottom) =>
        svg.AppendLine(CultureInfo.InvariantCulture,
            $"<path d=\"M{x:F2} {top} V{bottom}\" stroke=\"#9d6928\" stroke-dasharray=\"5 4\"/>");

    private static void DrawTick(StringBuilder svg, double x, int axisY, double tick, bool speed)
    {
        var suffix = speed ? "" : "%";
        svg.AppendLine(CultureInfo.InvariantCulture,
            $"<text x=\"{x:F2}\" y=\"{axisY + 22}\" text-anchor=\"middle\" font-size=\"13\">{tick:0.##}{suffix}</text>");
    }

    private static string TimeLabel(double ns) => ns switch
    {
        >= 1_000_000_000 => FormattableString.Invariant($"{ns / 1_000_000_000:N2} s"),
        >= 1_000_000 => FormattableString.Invariant($"{ns / 1_000_000:N2} ms"),
        >= 1_000 => FormattableString.Invariant($"{ns / 1_000:N2} µs"),
        _ => FormattableString.Invariant($"{ns:N1} ns")
    };

    private static string MemoryLabel(long bytes) => bytes switch
    {
        >= 1_048_576 => FormattableString.Invariant($"{bytes / 1_048_576d:N2} MiB"),
        >= 1024 => FormattableString.Invariant($"{bytes / 1024d:N1} KiB"),
        _ => FormattableString.Invariant($"{bytes:N0} B")
    };

    private static string Color(Measurement row) => (row.Library, row.Runtime) switch
    {
        ("YamlDotNet", 10) => "#9d6928",
        ("YamlDotNet", 11) => "#d5a35b",
        ("YamlLib", 10) => "#1c64b5",
        ("YamlLib", 11) => "#70a1d9",
        ("System.Text.Json", 10) => "#237b62",
        ("System.Text.Json", 11) => "#77ac98",
        _ => throw new ArgumentOutOfRangeException(nameof(row))
    };
}
