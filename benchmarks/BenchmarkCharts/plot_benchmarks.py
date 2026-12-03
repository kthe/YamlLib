#!/usr/bin/env python3
"""Render reusable time/allocation comparison charts from BenchmarkDotNet CSV."""

from __future__ import annotations

import argparse
import csv
import json
import math
import re
import sys
from pathlib import Path

import matplotlib.pyplot as plt
import numpy as np


def number_with_unit(value: str) -> tuple[float, str]:
    if not value or value.strip() in ("-", "NA", "N/A"):
        return math.nan, ""
    match = re.fullmatch(r"\s*([+-]?[\d,]+(?:\.\d+)?)\s*([A-Za-zµμ]+)?\s*", value)
    if not match:
        raise ValueError(f"Cannot parse numeric value: {value!r}")
    return float(match.group(1).replace(",", "")), (match.group(2) or "").replace("μ", "µ")


def to_ns(value: str) -> float:
    number, unit = number_with_unit(value)
    factors = {"ns": 1, "us": 1_000, "µs": 1_000, "ms": 1_000_000, "s": 1_000_000_000}
    if unit not in factors:
        raise ValueError(f"Unsupported time unit {unit!r} in {value!r}")
    return number * factors[unit]


def to_bytes(value: str) -> float:
    number, unit = number_with_unit(value)
    factors = {"B": 1, "KB": 1024, "KiB": 1024, "MB": 1024**2,
               "MiB": 1024**2, "GB": 1024**3, "GiB": 1024**3, "": 1}
    if unit not in factors:
        raise ValueError(f"Unsupported allocation unit {unit!r} in {value!r}")
    return number * factors[unit]


def format_time_label(value: float, unit: str) -> str:
    number = f"{value:,.0f}" if value >= 1_000 else f"{value:.3g}"
    return f"{number} {unit}"


def load_data(csv_path: Path, config: dict):
    columns = config["columns"]
    workload_columns = [] if "workload_constant" in config else config.get("workload_columns", [columns["workload"]])
    workload_separator = config.get("workload_separator", " · ")
    method_re = re.compile(config["method_pattern"])
    values: dict[tuple[str, str, str, str], tuple[float, float, float]] = {}
    with csv_path.open("r", newline="", encoding="utf-8-sig") as source:
        reader = csv.DictReader(source)
        required = {columns[k] for k in ("method", "runtime", "mean", "error", "allocated")} | set(workload_columns)
        missing = required - set(reader.fieldnames or ())
        if missing:
            raise ValueError(f"CSV is missing required columns: {', '.join(sorted(missing))}")
        for row in reader:
            method = method_re.fullmatch(row[columns["method"]].strip())
            runtime_match = re.fullmatch(config.get("runtime_pattern", r"(?P<runtime>.+)"),
                                         row[columns["runtime"]].strip())
            if not method or not runtime_match:
                raise ValueError(f"Unexpected benchmark row: Method={row[columns['method']]!r}, Runtime={row[columns['runtime']]!r}")
            dimensions = method.groupdict()
            runtime = runtime_match.groupdict().get("runtime") or runtime_match.group(0)
            operation = dimensions[config.get("operation_group", "operation")]
            series = dimensions[config.get("series_group", "series")]
            workload = config.get("workload_constant", workload_separator.join(row[column].strip() for column in workload_columns))
            key = (runtime, operation, workload, series)
            if key in values:
                raise ValueError(f"Duplicate benchmark row for {key}")
            mean = to_ns(row[columns["mean"]])
            error_text = row[columns["error"]]
            error = to_ns(error_text) if error_text.strip() else math.nan
            allocated = to_bytes(row[columns["allocated"]])
            if not all(math.isfinite(v) for v in (mean, error, allocated)):
                raise ValueError(f"Non-finite metric in benchmark row {key}")
            values[key] = (mean, error, allocated)

    expected = {(runtime, operation, workload, series)
                for runtime in config["runtimes"] for operation in config["operations"]
                for workload in config["workloads"] for series in config["series"]}
    missing = expected - values.keys()
    unexpected = values.keys() - expected
    if missing or unexpected:
        details = []
        if missing:
            details.append("missing: " + ", ".join(map(str, sorted(missing)[:5])))
        if unexpected:
            details.append("unexpected: " + ", ".join(map(str, sorted(unexpected)[:5])))
        raise ValueError(f"Expected {len(expected)} complete cases; found {len(values)} ({'; '.join(details)})")
    return values


def plot(data, config: dict, output: Path, dpi: int):
    runtimes = config["runtimes"]
    operations = config["operations"]
    workloads = config["workloads"]
    series = config["series"]
    descriptions = config.get("workload_descriptions", {})
    workload_labels = [f"{name} — {descriptions.get(name, name)}" for name in workloads]
    output.parent.mkdir(parents=True, exist_ok=True)

    allocation_unit = config.get("allocation_unit", "B")
    allocation_divisor = {"B": 1, "KiB": 1024, "MiB": 1024**2}[allocation_unit]
    for metric in ("time", "allocation"):
        fig, axes = plt.subplots(len(runtimes), len(operations),
                                 figsize=(16, max(7.5, 3.5 * len(runtimes))), squeeze=False)
        fig.patch.set_facecolor("#f6f8fb")
        fig.suptitle(f"{config['title']} · {metric.title()}", fontsize=18,
                     fontweight="bold", y=0.985, color="#172033")
        fig.text(0.5, 0.952, config.get("subtitle", ""), ha="center", va="top",
                 fontsize=10, color="#4a5568")
        y = np.arange(len(workloads))
        height = 0.78 / len(series)
        for r, runtime in enumerate(runtimes):
            for c, operation in enumerate(operations):
                ax = axes[r, c]
                time_measures_ns = [data[(runtime, operation, w, s)][0] for w in workloads for s in series]
                time_divisor = 1_000_000 if min(time_measures_ns) >= 1_000_000 else 1_000
                time_unit = "ms" if time_divisor == 1_000_000 else "µs"
                for i, name in enumerate(series):
                    samples = [data[(runtime, operation, workload, name)] for workload in workloads]
                    measure = 0 if metric == "time" else 2
                    values = [item[measure] / time_divisor if metric == "time" else item[measure] / allocation_divisor for item in samples]
                    errors = [item[1] / time_divisor for item in samples] if metric == "time" else None
                    positions = y + (i - (len(series) - 1) / 2) * height
                    bars = ax.barh(positions, values, height, xerr=errors, capsize=2,
                                   label=config.get("series_labels", {}).get(name, name),
                                   color=config["colors"].get(name, "#64748b"),
                                   edgecolor="white", linewidth=0.5)
                    for bar, value in zip(bars, values):
                        label = format_time_label(value, time_unit) if metric == "time" else (f"{value:,.0f} B" if allocation_unit == "B" else f"{value:,.2f} {allocation_unit}")
                        ax.annotate(label, (bar.get_width(), bar.get_y() + bar.get_height() / 2),
                                    xytext=(5, 0), textcoords="offset points", va="center",
                                    fontsize=7.5, color="#263246", clip_on=False)
                ax.set_title(f"{runtime} · {config['operation_labels'].get(operation, operation)}",
                             loc="left", fontweight="bold", fontsize=11)
                ax.set_yticks(y, workload_labels)
                ax.invert_yaxis()
                if metric == "time":
                    ax.set_xlabel(f"Mean time per operation ({time_unit}{', log scale' if max(time_measures_ns) / min(time_measures_ns) >= config.get('log_threshold', 100) else ''})")
                    if max(time_measures_ns) / min(time_measures_ns) >= config.get("log_threshold", 100):
                        ax.set_xscale("log")
                    else:
                        ax.set_xlim(left=0)
                else:
                    ax.set_xlabel(f"Managed allocation per operation ({allocation_unit})")
                    measures = [data[(runtime, operation, w, s)][2] for w in workloads for s in series]
                    if max(measures) / min(measures) >= config.get("log_threshold", 100):
                        ax.set_xscale("log")
                        ax.set_xlabel(f"Managed allocation per operation ({allocation_unit}, log scale)")
                ax.set_facecolor("white")
                ax.grid(axis="x", alpha=0.22)
                ax.set_axisbelow(True)
                ax.tick_params(axis="y", labelsize=8)
                ax.spines[["top", "right"]].set_visible(False)
                ax.spines[["left", "bottom"]].set_color("#d7deea")

        handles, names = axes[0, 0].get_legend_handles_labels()
        fig.legend(handles, names, loc="upper center", bbox_to_anchor=(0.5, 0.925),
                   ncol=min(len(series), 5), frameon=False, fontsize=9)
        note = config.get("run_details", "")
        footer = config.get("footer", "Lower values are better. Time error bars show BenchmarkDotNet reported Error.")
        fig.text(0.5, 0.015, f"{note}\n{footer}" if note else footer,
                 ha="center", va="bottom", fontsize=8, color="#4a5568", wrap=True)
        fig.tight_layout(rect=(0.025, 0.085, 0.985, 0.89), h_pad=2.0, w_pad=2.0)
        target = output.with_name(f"{output.stem}-{metric}{output.suffix}")
        fig.savefig(target, dpi=dpi, bbox_inches="tight", facecolor=fig.get_facecolor())
        plt.close(fig)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv_path", type=Path, help="BenchmarkDotNet report CSV")
    parser.add_argument("output_prefix", type=Path, help="Output path prefix; creates -time and -allocation images")
    parser.add_argument("--config", type=Path, required=True, help="JSON chart template configuration")
    parser.add_argument("--dpi", type=int, default=180, help="Raster resolution for PNG output")
    args = parser.parse_args()
    try:
        config = json.loads(args.config.read_text(encoding="utf-8"))
        plot(load_data(args.csv_path, config), config, args.output_prefix, args.dpi)
    except (OSError, ValueError, KeyError, csv.Error, json.JSONDecodeError, re.error) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
