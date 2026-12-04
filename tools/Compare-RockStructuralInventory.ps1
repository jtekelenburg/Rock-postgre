[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$ExpectedPath,
    [Parameter(Mandatory=$true)][string]$ActualPath,
    [string]$OutputPath = 'RockStructuralDifferences.json',
    [switch]$FailOnDifference
)
$ErrorActionPreference = 'Stop'
function Read-Manifest($path) {
    $doc = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($doc.formatVersion -ne 1 -or $doc.scope -cne 'TablesColumnsPrimaryKeysRequiredConstraints' -or
        @($doc.tables).Count -eq 0 -or $null -eq $doc.PSObject.Properties['constraints']) {
        throw "Invalid structural inventory: $path"
    }
    return $doc
}
function Encode($value) { ConvertTo-Json -InputObject $value -Depth 20 -Compress }
function Build-Map($doc) {
    $map = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($t in $doc.tables) {
        $key = Encode @('table',$t.schema,$t.name)
        $map.Add($key,(Encode @($t.primaryKey)))
        foreach ($c in $t.columns) {
            $key = Encode @('column',$t.schema,$t.name,$c.name)
            $map.Add($key,(Encode ([ordered]@{
                clrType=$c.clrType;maxLength=$c.maxLength;precision=$c.precision;scale=$c.scale;
                nullable=$c.nullable;identity=$c.identity;defaultExpression=$c.defaultExpression;
                generatedExpression=$c.generatedExpression
            })))
        }
    }
    foreach ($c in $doc.constraints) {
        switch -CaseSensitive ($c.kind) {
            'foreignKey' { $key = Encode @('foreignKey',$c.schema,$c.table,@($c.columns),$c.targetSchema,$c.targetTable,@($c.targetColumns),$c.deleteAction) }
            'unique' { $key = Encode @('unique',$c.schema,$c.table,@($c.columns)) }
            'index' { $key = Encode @('index',$c.schema,$c.table,@($c.columns),$c.unique) }
            default { throw "Unsupported constraint kind: $($c.kind)" }
        }
        $map.Add($key,'present')
    }
    return ,$map
}
$expected = Read-Manifest $ExpectedPath
$actual = Read-Manifest $ActualPath
$a = Build-Map $expected
$b = Build-Map $actual
$keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$keys.UnionWith($a.Keys)
$keys.UnionWith($b.Keys)
$issues = @(foreach ($key in ($keys | Sort-Object -CaseSensitive)) {
    if (!$a.ContainsKey($key)) { @{kind='Unexpected';key=$key;actual=$b[$key]} }
    elseif (!$b.ContainsKey($key)) { @{kind='Missing';key=$key;expected=$a[$key]} }
    elseif ($a[$key] -cne $b[$key]) { @{kind='Mismatch';key=$key;expected=$a[$key];actual=$b[$key]} }
})
if ($expected.rockVersion -cne $actual.rockVersion) {
    $issues += @{kind='VersionMismatch';expected=$expected.rockVersion;actual=$actual.rockVersion}
}
[ordered]@{formatVersion=1;expectedSha256=(Get-FileHash -LiteralPath $ExpectedPath -Algorithm SHA256).Hash;
actualSha256=(Get-FileHash -LiteralPath $ActualPath -Algorithm SHA256).Hash;
differences=$issues.Count;baselineCertified=$false;issues=$issues} |
    ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
if ($FailOnDifference -and $issues.Count -gt 0) { throw "$($issues.Count) structural differences." }
