#!/usr/bin/env python3
"""Fails when the line coverage of the production server code is below the threshold (NFR-19).

Reads every *.cobertura.xml under the results directory. A line is a unique (assembly, file, line number)
and is covered when any report hit it. One run writes several reports, each showing only a part of what the
tests ran, so they are merged line by line and their line-rate values are not used. Standard library only.
From the repository root:

    dotnet test src/server/TripTracker.Server/TripTracker.Server.sln --results-directory TestResults/server \\
        --collect "Code Coverage;Format=cobertura" --settings tests/coverage.runsettings
    python .github/scripts/check_coverage.py TestResults/server

Delete the results directory before measuring again: old reports would be counted too.
"""
import argparse
import os
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

# The lowest accepted line coverage, in percent. The only place where it is set.
MINIMUM_LINE_COVERAGE = 70.0


def source_path(filename):
    """One spelling per file: on Windows the drive letter can differ in case between the reports of one run."""
    path = filename.replace("\\", "/")
    return path[0].upper() + path[1:] if path[1:2] == ":" else path


def read_lines(reports):
    """Maps (assembly, file, line number) of the production code to whether any report hit the line."""
    lines = {}
    for report in reports:
        for package in ET.parse(report).getroot().iter("package"):
            assembly = package.get("name")
            # tests/coverage.runsettings leaves only these. Checked again: other code must not move the number.
            if not assembly.startswith("TripTracker.") or assembly.endswith(".Tests"):
                continue
            for cls in package.iter("class"):
                source = source_path(cls.get("filename"))
                for line in cls.iter("line"):
                    key = (assembly, source, int(line.get("number")))
                    lines[key] = lines.get(key, False) or int(line.get("hits")) > 0
    return lines


def percent(covered, total):
    """Rounded down, so that a result below the threshold is never shown as reaching it."""
    return f"{covered * 10000 // total / 100:.2f}%"


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("results", type=Path, help="directory with the *.cobertura.xml reports")
    parser.add_argument("--minimum", type=float, default=MINIMUM_LINE_COVERAGE, help="threshold, for local trials")
    arguments = parser.parse_args()

    reports = sorted(arguments.results.rglob("*.cobertura.xml"))
    if not reports:
        sys.exit(f"Coverage check FAILED: no *.cobertura.xml under '{arguments.results}'.")

    lines = read_lines(reports)
    if not lines:
        sys.exit("Coverage check FAILED: the reports contain no lines of TripTracker assemblies.")
    if any("/Migrations/" in source for _, source, _ in lines):
        sys.exit("Coverage check FAILED: the reports contain EF migrations; run the tests with tests/coverage.runsettings.")

    assemblies = {}
    for (assembly, _, _), hit in lines.items():
        covered, total = assemblies.get(assembly, (0, 0))
        assemblies[assembly] = (covered + hit, total + 1)

    covered, total = sum(lines.values()), len(lines)
    passed = covered * 100 >= arguments.minimum * total
    headline = (
        f"Server line coverage {'passed' if passed else 'FAILED'}: {percent(covered, total)} "
        f"({covered} of {total} lines), minimum {arguments.minimum:g}%"
    )
    rows = [f"| {name} | {percent(*counts)} | {counts[0]} | {counts[1]} |" for name, counts in sorted(assemblies.items())]
    table = "\n".join(["| Assembly | Coverage | Covered lines | Lines |", "| --- | --- | --- | --- |", *rows])

    print(f"Reports read: {len(reports)}")
    print(table)
    print(headline)

    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as file:
            file.write(f"### {headline}\n\n{table}\n")

    if not passed:
        sys.exit(f"Coverage check FAILED: {percent(covered, total)} is below the minimum of {arguments.minimum:g}%.")


if __name__ == "__main__":
    main()
