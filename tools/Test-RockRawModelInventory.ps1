param([Parameter(Mandatory=$true)][string]$Path)
$ErrorActionPreference = 'Stop'
$r = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
if ($r.formatVersion -ne 1 -or $r.baselineCertified -isnot [bool] -or $r.baselineCertified) { throw 'Invalid format or certification flag' }
$tables = @($r.tables)
if ($tables.Count -eq 0 -or $tables.Count -ne $r.tableCount) { throw 'Invalid table count' }
$seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$types = [System.Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)
$columns = 0
$reviews = 0
foreach ($t in $tables) {
    if ([string]::IsNullOrWhiteSpace($t.schema) -or [string]::IsNullOrWhiteSpace($t.table)) { throw 'Missing table identity' }
    $key = ConvertTo-Json -InputObject @($t.schema,$t.table) -Compress
    if (!$seen.Add($key)) { throw 'Duplicate table' }
    $names = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    if ($t.requiresStorageQueryReview) { $reviews++ }
    foreach ($c in $t.columns) {
        if ([string]::IsNullOrWhiteSpace($c.name) -or !$names.Add($c.name)) { throw 'Invalid column identity' }
        $columns++
        $type = if ($null -eq $c.candidatePostgreSqlType) { '(unsupported)' } else { [string]$c.candidatePostgreSqlType }
        if (!$types.ContainsKey($type)) { $types.Add($type,0) }
        $types[$type]++
        if (@($c.reviewReasons).Count -gt 0) { $reviews++ }
    }
}
if ($columns -le 0 -or $columns -ne $r.columnCount) { throw 'Invalid column count' }
if ($reviews -ne $r.reviewItemCount -or $reviews -ne @($r.reviewItems).Count) { throw 'Invalid review count' }
$reported = @($r.candidateTypeDistribution.PSObject.Properties)
if ($reported.Count -ne $types.Count) { throw 'Invalid type distribution' }
foreach ($p in $reported) {
    if (!$types.ContainsKey($p.Name) -or $types[$p.Name] -ne $p.Value) { throw 'Type count mismatch' }
}
Write-Host "Inventory consistency passed: $columns columns, $reviews review items."
