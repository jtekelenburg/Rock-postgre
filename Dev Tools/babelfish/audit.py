#!/usr/bin/env python3
"""Inventory SQL Server dependencies; findings are candidates, not failures."""
import argparse
import json
from pathlib import Path
import re
import subprocess

RULES = {
    "ef6_spatial": r"\b(?:DbGeography|DbGeometry|SqlGeography|SqlGeometry)\b",
    "spatial_sql": r"\b(?:geography|geometry|STIntersects|STDistance|STEquals|STContains|STBuffer|STGeomFromText|STAsBinary|STAsText)\b",
    "spatial_index": r"\bCREATE\s+SPATIAL\s+INDEX\b",
    "sqlclient": r"\b(?:System\.Data\.SqlClient|Microsoft\.Data\.SqlClient|SqlConnection|SqlCommand)\b",
    "bulk_copy": r"\b(?:SqlBulkCopy|SqlBulkCopyOptions|IDENTITY_INSERT|EFBatchOperation)\b",
    "mars": r"MultipleActiveResultSets\s*=\s*true",
    "app_lock": r"\b(?:sp_getapplock|sp_releaseapplock|DistributedLock\.SqlServer)\b",
    "system_catalog": r"\b(?:sys\.|INFORMATION_SCHEMA\.|OBJECT_ID\s*\(|SERVERPROPERTY\s*\(|DBCC\b)",
    "computed_columns": r"\bPERSISTED\b",
    "full_text": r"\b(?:FULLTEXT|CONTAINSTABLE|FREETEXTTABLE|FREETEXT)\b",
    "sql_server_types": r"\b(?:hierarchyid|sql_variant|rowversion)\b",
    "sql_server_ddl": r"\b(?:CREATE\s+TYPE|CREATE\s+TRIGGER|CREATE\s+PROCEDURE|CREATE\s+FUNCTION|ALTER\s+DATABASE)\b",
    "tsql_features": r"\b(?:MERGE|PIVOT|UNPIVOT|OPENJSON|FOR\s+XML|FOR\s+JSON|CROSS\s+APPLY|OUTER\s+APPLY|NOLOCK)\b",
}
PATTERNS = {name: re.compile(pattern, re.I) for name, pattern in RULES.items()}
EXTENSIONS = {".cs", ".sql", ".csproj", ".config", ".example"}

def scan(root):
    # Scan tracked source only, omitting this tool's own examples and fixtures.
    tracked = subprocess.check_output(["git", "-C", str(root), "ls-files", "-z"])
    findings = {name: [] for name in RULES}
    skipped = []
    scanned = 0
    for raw in tracked.split(b"\0"):
        if not raw:
            continue
        name = raw.decode("utf-8", errors="surrogateescape")
        if name.startswith(("Dev Tools/babelfish/", "database/babelfish/")):
            continue
        path = root / name
        if path.suffix.lower() not in EXTENSIONS or path.is_symlink():
            continue
        try:
            content = path.read_text(encoding="utf-8-sig")
        except (UnicodeError, OSError):
            skipped.append(name)
            continue
        scanned += 1
        for index, line in enumerate(content.splitlines(), 1):
            for feature, pattern in PATTERNS.items():
                if pattern.search(line):
                    findings[feature].append({"path": name, "line": index})
    return {"files_scanned": scanned, "skipped": skipped,
            "counts": {key: len(rows) for key, rows in findings.items()},
            "findings": findings}

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    report = scan(args.root.resolve())
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"files_scanned": report["files_scanned"],
                      "skipped": len(report["skipped"]),
                      "counts": report["counts"]}, indent=2))
    return 1 if report["skipped"] else 0

if __name__ == "__main__":
    raise SystemExit(main())
