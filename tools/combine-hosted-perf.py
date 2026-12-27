"""Combines several hosted-perf runs, each from a fresh Rhino, into one baseline.

Called by `validate.ps1 hosted-perf -UpdateBaseline`; see docs/validation-lanes.md, "hosted-perf". Some cold
stages read a fast or a slow value depending on where a garbage collection lands, and keep it for most of a
run, so a baseline from one run fails the next one by luck. Per metric this records the median of the runs'
medians and the slowest run's median, which is what a later run is judged against.

It refuses runs that cannot be one baseline: different code, machine, stages or finished meshes, a run that
was not held to the performance cores, or whole builds that disagree (the machine was busy).
"""

from __future__ import annotations

import argparse
import json
import statistics
import sys
from pathlib import Path

MARGIN = 0.20
FLOOR_MS = 25.0


def check(runs: list[dict]) -> None:
    first = runs[0]
    meshes = [{k: v for k, v in run["Details"].items() if k.endswith("/output mesh")} for run in runs]
    for number, (run, mesh) in enumerate(zip(runs, meshes), start=1):
        env = run["Environment"]
        if run.get("Error"):
            raise ValueError(f"run {number} failed: {run['Error']}")
        if run.get("Comparison"):
            raise ValueError(f"run {number} was compared against a baseline; record from runs made without one")
        if not env.get("CoreOptimized") or not env.get("TestsOptimized"):
            raise ValueError(f"run {number} measured unoptimized code")
        if not env.get("PowerThrottlingDisabled") or not env.get("CorePinning"):
            raise ValueError(f"run {number} may have run on efficiency cores")
        for key in ("Commit", "Machine", "RhinoVersion", "Runtime", "CorePinning"):
            if env.get(key) != first["Environment"].get(key):
                raise ValueError(f"run {number} differs in {key}: {env.get(key)} against {first['Environment'].get(key)}")
        for key in ("Scenarios", "SamplesPerScenario", "WarmupsDiscarded"):
            if run[key] != first[key]:
                raise ValueError(f"run {number} differs in {key}")
        if run["Metrics"].keys() != first["Metrics"].keys():
            raise ValueError(f"run {number} measured different stages")
        if mesh != meshes[0]:
            raise ValueError(f"run {number} built different meshes")

    for metric in first["Metrics"]:
        if not metric.endswith("/wall"):
            continue
        medians = [run["Metrics"][metric]["MedianMs"] for run in runs]
        if max(medians) - min(medians) > FLOOR_MS and max(medians) > min(medians) * (1 + MARGIN):
            raise ValueError(f"whole builds disagree on {metric}: {[round(m, 1) for m in medians]} ms. "
                             "Something else was using the machine; run again")


def combine(runs: list[dict]) -> dict:
    check(runs)
    result = dict(runs[0])
    result["RunsCombined"] = len(runs)
    result["Metrics"] = {}
    for metric in runs[0]["Metrics"]:
        stats = [run["Metrics"][metric] for run in runs]
        medians = [s["MedianMs"] for s in stats]
        result["Metrics"][metric] = {
            "MedianMs": round(statistics.median(medians), 4),
            "SlowestRunMedianMs": max(medians),
            "P95Ms": max(s["P95Ms"] for s in stats),
            "MinMs": min(s["MinMs"] for s in stats),
            "MaxMs": max(s["MaxMs"] for s in stats),
            "Samples": sum(s["Samples"] for s in stats),
        }
    return result


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("results", nargs="+", type=Path)
    args = parser.parse_args()
    if len({path.resolve() for path in args.results}) < 3:
        print("Combine at least three different runs: fewer cannot show which stages are unsteady.")
        return 2
    try:
        result = combine([json.loads(path.read_text(encoding="utf-8-sig")) for path in args.results])
    except ValueError as error:
        print(f"Not recorded: {error}.")
        return 2
    args.out.write_text(json.dumps(result, indent=2), encoding="utf-8")
    unsteady = [(metric, s) for metric, s in result["Metrics"].items()
                if s["SlowestRunMedianMs"] > s["MedianMs"] * (1 + MARGIN) and s["SlowestRunMedianMs"] - s["MedianMs"] > 10]
    print(f"Combined {len(args.results)} runs, {len(result['Metrics'])} metrics.")
    for metric, s in unsteady:
        print(f"  unsteady: {metric}  median {s['MedianMs']:.0f} ms, slowest run {s['SlowestRunMedianMs']:.0f} ms")
    return 0


if __name__ == "__main__":
    sys.exit(main())
