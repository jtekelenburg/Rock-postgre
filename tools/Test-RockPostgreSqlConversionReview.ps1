[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$InventoryPath,
    [Parameter(Mandatory=$true)][string]$ReviewPath,
    [string]$OutputPath = 'RockPostgreSqlConversionStatus.json',
    [switch]$FailOnUnresolved
)
$ErrorActionPreference = 'Stop'
$review = Get-Content -LiteralPath $ReviewPath -Raw | ConvertFrom-Json
$hash = (Get-FileHash -LiteralPath $InventoryPath -Algorithm SHA256).Hash
if ($review.formatVersion -ne 1 -or $review.sourceSha256 -ne $hash) {
    throw 'Review format or source inventory fingerprint mismatch.'
}
$temp = [IO.Path]::GetTempFileName()
try {
    & (Join-Path $PSScriptRoot 'Classify-RockSqlServerInventory.ps1') -InventoryPath $InventoryPath -OutputPath $temp
    $expected = Get-Content -LiteralPath $temp -Raw | ConvertFrom-Json
} finally { Remove-Item -LiteralPath $temp -Force }
function Get-Key($item) {
    ConvertTo-Json -InputObject @($item.kind,@($item.identity)) -Compress -Depth 8
}
$remaining = [System.Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)
foreach ($item in $expected.items) {
    $key = Get-Key $item
    if (!$remaining.ContainsKey($key)) { $remaining.Add($key,0) }
    $remaining[$key]++
}
$issues = New-Object 'System.Collections.Generic.List[object]'
$approved = 0
foreach ($item in $review.items) {
    $key = Get-Key $item
    if (!$remaining.ContainsKey($key) -or $remaining[$key] -le 0) { throw "Unexpected or duplicate review item: $key" }
    $remaining[$key]--
    $reason = $null
    if ($item.status -ne 'Approved') { $reason = 'Not approved' }
    elseif ([string]::IsNullOrWhiteSpace($item.reviewer) -or
            [string]::IsNullOrWhiteSpace($item.evidence) -or
            [string]::IsNullOrWhiteSpace($item.rationale)) { $reason = 'Missing reviewer, rationale or evidence' }
    elseif ($item.disposition -notin @('Convert','Preserve','Omit')) { $reason = 'Invalid disposition' }
    elseif ($item.disposition -eq 'Convert' -and [string]::IsNullOrWhiteSpace($item.replacementSql)) { $reason = 'Missing replacement SQL' }
    if ($reason) { $issues.Add([ordered]@{kind=$item.kind;identity=$item.identity;reason=$reason}) }
    else { $approved++ }
}
foreach ($entry in $remaining.GetEnumerator()) {
    if ($entry.Value -ne 0) { throw "Missing review entries: $($entry.Key)" }
}
if (@($expected.items).Count -eq 0) { throw 'Empty conversion inventory cannot be approved.' }
$result = [ordered]@{
    formatVersion=1; sourceSha256=$hash; reviewSha256=(Get-FileHash -LiteralPath $ReviewPath -Algorithm SHA256).Hash;
    total=@($expected.items).Count; approved=$approved; unresolved=$issues.Count;
    reviewComplete=($issues.Count -eq 0); baselineCertified=$false; issues=$issues.ToArray()
}
$result | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
if ($FailOnUnresolved -and $issues.Count -gt 0) { throw "$($issues.Count) unresolved conversion reviews." }
