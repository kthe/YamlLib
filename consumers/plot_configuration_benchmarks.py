"""Plot the measured file-configuration package benchmark CSV."""

import argparse
import csv
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Patch

from plot_package_benchmarks import number_with_unit


RUNTIMES = [".NET Framework 4.8", ".NET 10.0", ".NET 11.0"]
LIBRARIES = ["YamlLib.Configuration", "NetEscapades.Configuration.Yaml"]
METHODS = {"LoadYamlLib": LIBRARIES[0], "LoadNetEscapades": LIBRARIES[1]}
COLORS = {LIBRARIES[0]: "#007f77", LIBRARIES[1]: "#3368b3"}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("csv", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()

    rows = {}
    with args.csv.open(encoding="utf-8-sig", newline="") as handle:
        for row in csv.DictReader(handle):
            key = (row["Runtime"], METHODS[row["Method"]])
            rows[key] = {
                "time": number_with_unit(row["Mean"]),
                "error": number_with_unit(row["Error"]),
                "alloc": number_with_unit(row["Allocated"]),
            }

    if len(rows) != len(RUNTIMES) * len(LIBRARIES):
        raise ValueError(f"Expected 6 complete rows; got {len(rows)}")

    labels = [f"{runtime} · {name}" for runtime in RUNTIMES for name in LIBRARIES]
    positions = list(range(len(labels)))
    colors = [COLORS[name] for _ in RUNTIMES for name in LIBRARIES]

    plt.rcParams.update({"font.size": 10, "axes.titlesize": 13, "figure.facecolor": "#ffffff"})
    fig, axes = plt.subplots(1, 2, figsize=(15, 6.3))
    for ax, metric, title, unit in zip(
        axes,
        ("time", "alloc"),
        ("Build configuration · time", "Build configuration · managed allocation"),
        ("µs per build", "KiB per build"),
    ):
        values = [rows[(runtime, name)][metric]
                  for runtime in RUNTIMES for name in LIBRARIES]
        bars = ax.barh(positions, values, color=colors, height=0.66)
        if metric == "time":
            errors = [rows[(runtime, name)]["error"]
                      for runtime in RUNTIMES for name in LIBRARIES]
            ax.errorbar(values, positions, xerr=errors, fmt="none", ecolor="#202428",
                        elinewidth=0.9, capsize=3)
        ax.set_yticks(positions, labels)
        ax.invert_yaxis()
        ax.set_xlabel(unit)
        ax.set_xlim(0, max(values) * 1.19)
        ax.set_title(title)
        ax.grid(axis="x", alpha=0.2)
        ax.set_axisbelow(True)
        for boundary in (1.5, 3.5):
            ax.axhline(boundary, color="#c6c8cc", linewidth=1.1)
        for index, (bar, value) in enumerate(zip(bars, values)):
            error = errors[index] if metric == "time" else 0
            ax.text(value + error + max(values) * 0.015,
                    bar.get_y() + bar.get_height() / 2,
                    f"{value:.1f}", va="center", ha="left", fontsize=9)

    legend = [Patch(facecolor=COLORS[name], label=name) for name in LIBRARIES]
    fig.legend(handles=legend, loc="upper center", ncol=2, frameon=False,
               bbox_to_anchor=(0.5, 0.92))
    fig.suptitle("Packaged YAML configuration providers across .NET runtimes", fontsize=17, y=0.985)
    fig.text(0.5, 0.035,
             "Same 4,439-byte YAML file and equivalent configuration keys; "
             "5 measured BenchmarkDotNet iterations on one Ryzen 5 5600X.",
             ha="center", fontsize=9, color="#4e5359")
    fig.tight_layout(rect=(0.02, 0.09, 0.98, 0.9), w_pad=2.3)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(args.output, dpi=190)
    fig.savefig(args.output.with_suffix(".svg"))
    print(args.output)


if __name__ == "__main__":
    main()
