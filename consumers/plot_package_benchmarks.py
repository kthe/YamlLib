"""Plot raw BenchmarkDotNet CSV rows from the package consumer benchmark."""

import argparse
import csv
import re
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Patch


RUNTIMES = [".NET Framework 4.8", ".NET 10.0", ".NET 11.0"]
LIBRARIES = ["YamlLib", "YamlDotNet", "SharpYaml", "System.Text.Json"]
COLORS = {
    "YamlLib": "#007f77",
    "YamlDotNet": "#3368b3",
    "SharpYaml": "#d17b1f",
    "System.Text.Json": "#777b84",
}


def number_with_unit(value):
    match = re.fullmatch(r"\s*([\d,.]+)\s*(ns|μs|µs|ms|B|KB|MB)\s*", value)
    if not match:
        raise ValueError(f"Unexpected BenchmarkDotNet value: {value!r}")
    number = float(match.group(1).replace(",", ""))
    scale = {"ns": 0.001, "μs": 1, "µs": 1, "ms": 1000,
             "B": 1 / 1024, "KB": 1, "MB": 1024}[match.group(2)]
    return number * scale


def library(method):
    for name in LIBRARIES:
        if name.replace(".", "") in method:
            return name
    raise ValueError(method)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("csv", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()

    rows = {}
    with args.csv.open(encoding="utf-8-sig", newline="") as handle:
        for row in csv.DictReader(handle):
            method = row["Method"]
            operation = "Deserialize" if method.startswith("Deserialize") else "Serialize"
            rows[(operation, row["Runtime"], library(method))] = {
                "time": number_with_unit(row["Mean"]),
                "error": number_with_unit(row["Error"]),
                "alloc": number_with_unit(row["Allocated"]),
            }

    expected = 2 * len(RUNTIMES) * len(LIBRARIES)
    if len(rows) != expected:
        raise ValueError(f"Expected {expected} complete rows; got {len(rows)}")

    plt.rcParams.update({"font.size": 10, "axes.titlesize": 13, "figure.facecolor": "#ffffff"})
    fig, axes = plt.subplots(2, 2, figsize=(15, 12))
    labels = [f"{runtime} · {name}" for runtime in RUNTIMES for name in LIBRARIES]
    positions = list(range(len(labels)))

    for row_index, operation in enumerate(("Deserialize", "Serialize")):
        for column_index, metric in enumerate(("time", "alloc")):
            ax = axes[row_index][column_index]
            values = [rows[(operation, runtime, name)][metric]
                      for runtime in RUNTIMES for name in LIBRARIES]
            colors = [COLORS[name] for _ in RUNTIMES for name in LIBRARIES]
            bars = ax.barh(positions, values, color=colors, height=0.68)
            if metric == "time":
                errors = [rows[(operation, runtime, name)]["error"]
                          for runtime in RUNTIMES for name in LIBRARIES]
                ax.errorbar(values, positions, xerr=errors, fmt="none", ecolor="#222222",
                            elinewidth=0.8, capsize=2)
            ax.set_xscale("log")
            ax.set_xlim(min(values) * 0.55, max(values) * 2.2)
            ax.set_yticks(positions, labels if column_index == 0 else [""] * len(labels))
            ax.invert_yaxis()
            ax.grid(axis="x", which="both", alpha=0.19)
            ax.set_axisbelow(True)
            for boundary in (3.5, 7.5):
                ax.axhline(boundary, color="#c6c8cc", linewidth=1.2)
            ax.set_title(f"Typed {operation.lower()} · " +
                         ("time (µs per call)" if metric == "time" else "allocated (KiB per call)"))
            for index, (bar, value) in enumerate(zip(bars, values)):
                label = f"{value:.3g}"
                after_error = value + errors[index] * 1.06 if metric == "time" else value
                ax.text(max(value * 1.08, after_error * 1.04),
                        bar.get_y() + bar.get_height() / 2,
                        label, va="center", ha="left", fontsize=8)

    legend = [Patch(facecolor=COLORS[name], label=name if name != "System.Text.Json"
                    else "System.Text.Json (JSON input/output)") for name in LIBRARIES]
    fig.legend(handles=legend, loc="upper center", ncol=4, frameon=False,
               bbox_to_anchor=(0.5, 0.946))
    fig.suptitle("Packaged serializers across .NET runtimes", fontsize=19, y=0.985)
    fig.text(0.5, 0.035,
             "Small nested model; same CLR values. JSON is a format reference. "
             "Time bars show BenchmarkDotNet 99.9% error; 5 measured iterations on one Ryzen 5 5600X.",
             ha="center", fontsize=10, color="#4e5359")
    fig.tight_layout(rect=(0.02, 0.06, 0.98, 0.93), h_pad=2.4, w_pad=2.5)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(args.output, dpi=190)
    fig.savefig(args.output.with_suffix(".svg"))
    print(args.output)


if __name__ == "__main__":
    main()
