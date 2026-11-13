#!/usr/bin/env python3
"""Plot typed serialization benchmark results exported by BenchmarkDotNet."""

from __future__ import annotations

import argparse
import csv
import math
import re
import sys
from collections import defaultdict
from pathlib import Path

import matplotlib.pyplot as plt
import numpy as np


SERIES = ("YamlLib", "YamlDotNet", "Json")
SIZES = ("Small", "Records", "Text")
WORKLOADS = ("Read", "Write")
RUNTIMES = (".NET 10", ".NET 11")
COLORS = {"YamlLib": "#2878B5", "YamlDotNet": "#F28E2B", "Json": "#7A7A7A"}


def number_with_unit(value: str) -> tuple[float, str]:
    """Parse BDN values such as '1,234.5 ns' or '2.3 KB'."""
    if not value or value.strip() in ("-", "NA", "N/A"):
        return math.nan, ""
    match = re.fullmatch(r"\s*([+-]?[\d,]+(?:\.\d+)?)\s*([A-Za-zµμ]+)?\s*", value)
    if not match:
        raise ValueError(f"Cannot parse numeric value: {value!r}")
    return float(match.group(1).replace(",", "")), (match.group(2) or "").replace("μ", "µ")


def time_to_ns(value: str) -> float:
    n, unit = number_with_unit(value)
    factor = {"ns": 1, "us": 1_000, "µs": 1_000, "ms": 1_000_000, "s": 1_000_000_000}
    if unit not in factor:
        raise ValueError(f"Unsupported time unit {unit!r} in {value!r}")
    return n * factor[unit]


def bytes_value(value: str) -> float:
    n, unit = number_with_unit(value)
    factor = {"B": 1, "KB": 1024, "KiB": 1024, "MB": 1024**2, "MiB": 1024**2,
              "GB": 1024**3, "GiB": 1024**3, "": 1}
    if unit not in factor:
        raise ValueError(f"Unsupported allocation unit {unit!r} in {value!r}")
    return n * factor[unit]


def normalized(s: str) -> str:
    return re.sub(r"[^a-z0-9]+", "", s.lower())


def classify(row: dict[str, str]) -> tuple[str, str, str, str] | None:
    method = row.get("Method", "")
    match = re.fullmatch(r"(Read|Write)(YamlLib|YamlDotNet|Json)", method)
    shape = row.get("Shape", "")
    runtime_text = row.get("Runtime", "")
    runtime_match = re.fullmatch(r"\.NET (10|11)(?:\.0)?", runtime_text.strip())
    if not match or shape not in SIZES or not runtime_match:
        return None
    workload, series = match.groups()
    return f".NET {runtime_match.group(1)}", workload, shape, series


def read_data(path: Path):
    values: dict[tuple[str, str, str, str], list[tuple[float, float, float]]] = defaultdict(list)
    with path.open("r", newline="", encoding="utf-8-sig") as f:
        reader = csv.DictReader(f)
        required = {"Method", "Shape", "Mean", "Error", "Allocated", "Runtime"}
        missing = required - set(reader.fieldnames or ())
        if missing:
            raise ValueError(f"CSV is missing required columns: {', '.join(sorted(missing))}")
        for row in reader:
            key = classify(row)
            if not key:
                raise ValueError(f"Unexpected benchmark row: Method={row.get('Method')!r}, Shape={row.get('Shape')!r}, Runtime={row.get('Runtime')!r}")
            if key in values:
                raise ValueError(f"Duplicate benchmark row for {key}")
            mean = time_to_ns(row["Mean"])
            err = time_to_ns(row.get("Error", "")) if row.get("Error", "").strip() else math.nan
            allocated = bytes_value(row["Allocated"])
            if not all(math.isfinite(v) for v in (mean, err, allocated)):
                raise ValueError(f"Non-finite metric in benchmark row {key}")
            values[key].append((mean, err, allocated))
    expected = {(runtime, workload, shape, series)
                for runtime in RUNTIMES for workload in WORKLOADS
                for shape in SIZES for series in SERIES}
    missing = expected - values.keys()
    if missing:
        sample = ", ".join(map(str, sorted(missing)[:5]))
        raise ValueError(f"Expected 36 unique rows; found {len(values)}. Missing: {sample}")
    return {key: metrics[0] for key, metrics in values.items()}


def plot(data, output: Path):
    fig, axes = plt.subplots(2, 2, figsize=(14, 8.5), sharex="col")
    fig.suptitle("Typed workloads; JSON is a cross-format reference", fontsize=15, fontweight="bold")
    fig.text(0.5, 0.012,
             "Error bars show BenchmarkDotNet reported Error. Lower values are better. "
             "Three benchmark shapes only; this does not imply general feature parity.",
             ha="center", va="bottom", fontsize=9, color="#444444")
    group_labels = [f"{w}\n{s}" for w in WORKLOADS for s in SIZES]
    group_keys = [(w, s) for w in WORKLOADS for s in SIZES]
    x = np.arange(len(group_keys))
    width = 0.24
    for r, runtime in enumerate(RUNTIMES):
        ax_time, ax_alloc = axes[r]
        for i, series in enumerate(SERIES):
            means, errors, allocs = [], [], []
            for workload, size in group_keys:
                samples = data.get((runtime, workload, size, series))
                if samples:
                    mean, error, allocated = samples
                else:
                    mean, error, allocated = math.nan, math.nan, math.nan
                means.append(mean)
                errors.append(error)
                allocs.append(allocated)
            xpos = x + (i - 1) * width
            ax_time.bar(xpos, means, width, yerr=errors, capsize=2.5, label=series,
                        color=COLORS[series], edgecolor="white", linewidth=0.4)
            ax_alloc.bar(xpos, allocs, width, label=series, color=COLORS[series],
                         edgecolor="white", linewidth=0.4)
        ax_time.set_title(f"{runtime} — Mean time")
        ax_time.set_ylabel("Time (ns)")
        positive = [v[0] for k, v in data.items() if k[0] == runtime and v[0] > 0]
        if positive and max(positive) / min(positive) >= 100:
            ax_time.set_yscale("log")
            ax_time.set_ylabel("Time (ns, log scale)")
        ax_time.grid(axis="y", alpha=0.25)
        ax_time.set_axisbelow(True)
        ax_alloc.set_title(f"{runtime} — Allocated bytes")
        ax_alloc.set_ylabel("Allocated (B)")
        allocs_for_runtime = [v[2] for k, v in data.items() if k[0] == runtime and v[2] > 0]
        if allocs_for_runtime and max(allocs_for_runtime) / min(allocs_for_runtime) >= 100:
            ax_alloc.set_yscale("log")
            ax_alloc.set_ylabel("Allocated (B, log scale)")
        ax_alloc.grid(axis="y", alpha=0.25)
        ax_alloc.set_axisbelow(True)
        for ax in (ax_time, ax_alloc):
            ax.set_xticks(x, group_labels)
            ax.tick_params(axis="x", labelsize=9)
    handles, labels = axes[0, 0].get_legend_handles_labels()
    fig.legend(handles, labels, loc="upper center", bbox_to_anchor=(0.5, 0.93), ncol=3, frameon=False)
    fig.tight_layout(rect=(0.03, 0.055, 0.98, 0.89))
    output.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(output, dpi=180, bbox_inches="tight")
    plt.close(fig)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv_path", type=Path, help="BenchmarkDotNet report CSV")
    parser.add_argument("output_png", type=Path, help="Output chart PNG")
    args = parser.parse_args()
    try:
        plot(read_data(args.csv_path), args.output_png)
    except (OSError, ValueError, csv.Error) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
