#!/usr/bin/env python3
"""Rewrite ONLY the two known Rock baseline spatial-index statements."""
import argparse
from pathlib import Path
import re

# Deliberately match exactly the index, table, column and SQL Server tuning
# form observed in the Rock baseline. Leave all other DDL untouched.
INDEX = re.compile(
    r"^CREATE SPATIAL INDEX \[(?P<name>IX_GeoFence|IX_GeoPoint)\]"
    r"\s+ON \[dbo\]\.\[Location\]\s*\(\s*"
    r"\[(?P<column>GeoFence|GeoPoint)\]\s*\)\s*USING\s+GEOGRAPHY_GRID\s*"
    r"WITH\s*\(GRIDS\s*=\s*\(LEVEL_1\s*=\s*MEDIUM,\s*LEVEL_2\s*=\s*MEDIUM,"
    r"\s*LEVEL_3\s*=\s*MEDIUM,\s*LEVEL_4\s*=\s*MEDIUM\),\s*"
    r"CELLS_PER_OBJECT\s*=\s*16,\s*PAD_INDEX\s*=\s*OFF,\s*"
    r"STATISTICS_NORECOMPUTE\s*=\s*OFF,\s*SORT_IN_TEMPDB\s*=\s*OFF,\s*"
    r"DROP_EXISTING\s*=\s*OFF,\s*ONLINE\s*=\s*OFF,\s*"
    r"ALLOW_ROW_LOCKS\s*=\s*ON,\s*ALLOW_PAGE_LOCKS\s*=\s*ON\)"
    r"(?=\s*\nGO\s*(?:\n|$))", re.IGNORECASE | re.MULTILINE)
EXPECTED = {"ix_geopoint": "geopoint", "ix_geofence": "geofence"}

def convert(sql):
    seen = set()
    def replace(match):
        name, column = match.group("name", "column")
        key = name.lower()
        if key in seen or EXPECTED[key] != column.lower():
            raise ValueError("Unexpected or duplicate index: " + name)
        seen.add(key)
        return f"CREATE SPATIAL INDEX [{name}] ON [dbo].[Location] ([{column}])"
    result = INDEX.sub(replace, sql)
    if seen != set(EXPECTED):
        raise ValueError("Baseline differs from audited form; refusing partial conversion")
    return result

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--confirm-basic-spatial-index-support", action="store_true", required=True,
                        help="Only use after the TDS probe confirms basic index support")
    args = parser.parse_args()
    if args.source.resolve() == args.destination.resolve():
        parser.error("The original SQL Server baseline must remain unchanged")
    try:
        sql = args.source.read_text(encoding="utf-8-sig")
        result = convert(sql)
        with args.destination.open("x", encoding="utf-8") as output:
            output.write(result)
    except (ValueError, OSError) as exc:
        parser.exit(1, f"{exc}\n")
    print("Converted 2 spatial indexes. Other SQL compatibility is NOT verified.")

if __name__ == "__main__":
    main()
