[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$InventoryPath,
    [Parameter(Mandatory=$true)][string]$EfInventoryPath,
    [Parameter(Mandatory=$true)][string]$BaselineInventoryPath,
    [string]$OutputPath = 'RockSchemaReconciliation.json',
    [switch]$FailOnDifference
)
$ErrorActionPreference = 'Stop'
function Read-Inventory([string]$path) {
    $doc = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($doc.formatVersion -ne 1) { throw "Unsupported inventory format: $path" }
    return $doc
}
function New-Map($items) {
    $map = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach ($item in $items) {
        if ([string]::IsNullOrWhiteSpace($item.kind) -or @($item.identity).Count -eq 0) {
            throw 'Invalid inventory object.'
        }
        $key = ConvertTo-Json -InputObject @($item.kind,@($item.identity)) -Compress -Depth 8
        if ($map.ContainsKey($key)) { throw "Duplicate inventory object: $key" }
        $map.Add($key,$item)
    }
    return ,$map
}
$source = Read-Inventory $InventoryPath
$ef = Read-Inventory $EfInventoryPath
$baseline = Read-Inventory $BaselineInventoryPath
if ($null -eq $source.resultSets.PSObject.Properties['columns'] -or
    $null -eq $ef.PSObject.Properties['items'] -or $null -eq $baseline.PSObject.Properties['items']) {
    throw 'Missing inventory sections.'
}
$sourceItems = New-Object 'System.Collections.Generic.List[object]'
$tables = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($c in $source.resultSets.columns) {
    $id = @($c.SchemaName,$c.TableName)
    $key = ConvertTo-Json -InputObject $id -Compress
    if ($tables.Add($key)) { $sourceItems.Add(@{kind='table';identity=$id}) }
    $sourceItems.Add(@{kind='column';identity=@($c.SchemaName,$c.TableName,$c.ColumnName)})
}
if ($sourceItems.Count -eq 0) { throw 'Empty SQL Server inventory.' }
$maps = @((New-Map $sourceItems),(New-Map $ef.items),(New-Map $baseline.items))
$keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($map in $maps) { $keys.UnionWith($map.Keys) }
$rows = @(foreach ($key in ($keys | Sort-Object -CaseSensitive)) {
    $a=$maps[0].ContainsKey($key); $b=$maps[1].ContainsKey($key); $c=$maps[2].ContainsKey($key)
    $item = if ($a) {$maps[0][$key]} elseif ($b) {$maps[1][$key]} else {$maps[2][$key]}
    [ordered]@{kind=$item.kind;identity=$item.identity;sqlServer=$a;ef=$b;baseline=$c;difference=(-not ($a -and $b -and $c))}
})
$differences = @($rows | Where-Object difference)
$result = [ordered]@{formatVersion=1;scope='TableAndColumnIdentityOnly';sourceSha256=(Get-FileHash -LiteralPath $InventoryPath).Hash;efSha256=(Get-FileHash -LiteralPath $EfInventoryPath).Hash;baselineSha256=(Get-FileHash -LiteralPath $BaselineInventoryPath).Hash;total=$rows.Count;differences=$differences.Count;baselineCertified=$false;items=$rows}
$result | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
if ($FailOnDifference -and $differences.Count -gt 0) { throw "$($differences.Count) inventory differences." }
