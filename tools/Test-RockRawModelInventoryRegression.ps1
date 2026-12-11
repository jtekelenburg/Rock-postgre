$ErrorActionPreference = 'Stop'
$dir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $dir | Out-Null
try {
    $fixture = '{"formatVersion":1,"baselineCertified":false,"tableCount":1,"columnCount":1,"reviewItemCount":0,"reviewItems":[],"candidateTypeDistribution":{"integer":1},"tables":[{"schema":"dbo","table":"Probe","requiresStorageQueryReview":false,"columns":[{"name":"Id","candidatePostgreSqlType":"integer","reviewReasons":[]}]}]}'
    $cases = @(
        @{ Name='Valid'; Edit={param($r)}; Valid=$true },
        @{ Name='Certified'; Edit={param($r) $r.baselineCertified=$true}; Valid=$false },
        @{ Name='Table count'; Edit={param($r) $r.tableCount=2}; Valid=$false },
        @{ Name='Column count'; Edit={param($r) $r.columnCount=2}; Valid=$false },
        @{ Name='Duplicate table'; Edit={param($r) $r.tables+= $r.tables[0]; $r.tableCount=2}; Valid=$false },
        @{ Name='Duplicate column'; Edit={param($r) $r.tables[0].columns+= $r.tables[0].columns[0]; $r.columnCount=2}; Valid=$false },
        @{ Name='Type count'; Edit={param($r) $r.candidateTypeDistribution.integer=2}; Valid=$false },
        @{ Name='Review count'; Edit={param($r) $r.reviewItemCount=1}; Valid=$false }
    )
    foreach ($case in $cases) {
        $r = $fixture | ConvertFrom-Json
        & $case.Edit $r
        $path = Join-Path $dir 'fixture.json'
        $r | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $path
        $passed = $true
        try { & "$PSScriptRoot/Test-RockRawModelInventory.ps1" -Path $path } catch { $passed = $false }
        if ($passed -ne $case.Valid) { throw "Unexpected result: $($case.Name)" }
        Write-Host "PASS: $($case.Name)"
    }
} finally { Remove-Item -LiteralPath $dir -Recurse -Force }
