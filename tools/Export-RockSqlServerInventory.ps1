[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$ConnectionString,
    [string]$OutputPath = "RockSqlServerInventory.json"
)
$ErrorActionPreference = 'Stop'
$names = @('database','columns','indexes','foreignKeys','checkConstraints','modules','triggers','sequences','dependencies')
$connection = New-Object System.Data.SqlClient.SqlConnection($ConnectionString)
$reader = $null
$command = $null
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandTimeout = 120
    $command.CommandText = "SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION')"
    if ([int]$command.ExecuteScalar() -ne 1) {
        throw 'Database VIEW DEFINITION permission is required for inventory.'
    }
    $command.CommandText = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Export-RockSqlServerInventory.sql'))
    $reader = $command.ExecuteReader()
    $inventory = [ordered]@{ formatVersion = 1; capturedUtc = [DateTime]::UtcNow.ToString('o'); resultSets = [ordered]@{} }
    $index = 0
    do {
        if ($index -ge $names.Count) { throw 'Unexpected inventory result set.' }
        $rows = New-Object 'System.Collections.Generic.List[object]'
        while ($reader.Read()) {
            $row = [ordered]@{}
            for ($i=0; $i -lt $reader.FieldCount; $i++) {
                $name = $reader.GetName($i)
                if ($row.Contains($name)) { throw "Duplicate column name: $name" }
                $value = $null
                if (-not $reader.IsDBNull($i)) {
                    $value = $reader.GetValue($i)
                    if ($value -is [byte[]]) { $value = [Convert]::ToBase64String($value) }
                    elseif ($value -is [DateTime]) { $value = $value.ToString('o') }
                    elseif ($value -is [decimal] -or $value -is [long]) {
                        $value = $value.ToString([Globalization.CultureInfo]::InvariantCulture)
                    }
                }
                $row[$name] = $value
            }
            $rows.Add($row)
        }
        $inventory.resultSets[$names[$index]] = $rows.ToArray()
        $index++
    } while ($reader.NextResult())
    if ($index -ne $names.Count) { throw 'Incomplete inventory result sets.' }
    $json = ConvertTo-Json -InputObject $inventory -Depth 12
    $fullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    [System.IO.File]::WriteAllText($fullPath, $json, (New-Object System.Text.UTF8Encoding($false)))
    Write-Output $fullPath
}
finally {
    if ($null -ne $reader) { $reader.Dispose() }
    if ($null -ne $command) { $command.Dispose() }
    $connection.Dispose()
}
