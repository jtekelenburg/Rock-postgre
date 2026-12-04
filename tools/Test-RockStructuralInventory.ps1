$ErrorActionPreference = 'Stop'
$dir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
try {
    $expected = Join-Path $dir 'expected.json'
    $actual = Join-Path $dir 'actual.json'
    $report = Join-Path $dir 'report.json'
    $fixture = @{
        formatVersion=1;rockVersion='21.0.3';scope='TablesColumnsPrimaryKeysRequiredConstraints'
        tables=@(@{schema='dbo';name='Probe';primaryKey=@('Id','Code');columns=@(
            @{name='Id';clrType='System.Int32';nullable=$false;identity=$true},
            @{name='Code';clrType='System.Int32';nullable=$false;identity=$false;defaultExpression='0'}
        )})
        constraints=@(@{kind='index';schema='dbo';table='Probe';columns=@('Code','Id');unique=$false})
    }
    $json = ConvertTo-Json -InputObject $fixture -Depth 20
    Set-Content -LiteralPath $expected -Value $json -Encoding UTF8
    function Test-Case($name,[scriptblock]$change,[int]$count) {
        $doc = $json | ConvertFrom-Json
        & $change $doc
        $doc | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $actual -Encoding UTF8
        & (Join-Path $PSScriptRoot 'Compare-RockStructuralInventory.ps1') -ExpectedPath $expected -ActualPath $actual -OutputPath $report
        $result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        if ($result.differences -ne $count -or $result.baselineCertified) { throw "Failed: $name" }
        Write-Host "PASS: $name"
    }
    Test-Case 'Identical' {} 0
    Test-Case 'Missing column' {param($d) $d.tables[0].columns=@($d.tables[0].columns[0])} 1
    Test-Case 'Changed type' {param($d) $d.tables[0].columns[0].clrType='System.Int64'} 1
    Test-Case 'Changed default' {param($d) $d.tables[0].columns[1].defaultExpression='1'} 1
    Test-Case 'Reordered primary key' {param($d) $d.tables[0].primaryKey=@('Code','Id')} 1
    Test-Case 'Missing index' {param($d) $d.constraints=@()} 1
    Test-Case 'Reordered index' {param($d) $d.constraints[0].columns=@('Id','Code')} 2
    Test-Case 'Version mismatch' {param($d) $d.rockVersion='21.0.4'} 1
    $failed = $false
    try { & (Join-Path $PSScriptRoot 'Compare-RockStructuralInventory.ps1') -ExpectedPath $expected -ActualPath $actual -OutputPath $report -FailOnDifference }
    catch { $failed = $true }
    if (!$failed) { throw 'Strict gate accepted a mismatch.' }
    Write-Host 'PASS: Strict gate'
} finally { Remove-Item -LiteralPath $dir -Recurse -Force }
