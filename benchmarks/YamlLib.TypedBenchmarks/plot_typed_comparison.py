#!/usr/bin/env python3
"""Compatibility wrapper for the typed benchmark chart template."""

from __future__ import annotations

from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "BenchmarkCharts"))
from plot_benchmarks import main


if len(sys.argv) != 3:
    print("usage: plot_typed_comparison.py CSV_PATH OUTPUT_PNG", file=sys.stderr)
    raise SystemExit(2)

csv_path = sys.argv[1]
output_prefix = str(Path(sys.argv[2]).with_suffix(""))
config = Path(__file__).resolve().parents[1] / "BenchmarkCharts" / "typed-serialization.json"
sys.argv = [sys.argv[0], csv_path, output_prefix, "--config", str(config)]
raise SystemExit(main())
