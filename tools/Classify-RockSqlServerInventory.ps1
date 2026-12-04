[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$InventoryPath,
    [string]$OutputPath = 'RockPostgreSqlConversionReview.json'
)
$ErrorActionPreference = 'Stop'
$inventory = Get-Content -LiteralPath $InventoryPath -Raw | ConvertFrom-Json
if ($inventory.formatVersion -ne 1) { throw 'Unsupported inventory format.' }
$sets = $inventory.resultSets
$required = @('database','columns','indexes','foreignKeys','checkConstraints','modules','triggers','sequences','dependencies')
foreach ($name in $required) {
    if ($null -eq $sets.PSObject.Properties[$name]) { throw "Missing inventory section: $name" }
}
$items = New-Object 'System.Collections.Generic.List[object]'
function Add-Review($kind,$identity,$category,$reason,$candidate) {
    $items.Add([ordered]@{ kind=$kind; identity=$identity; category=$category; reason=$reason; candidate=$candidate; status='PendingReview' })
}
$types = @{
    int='integer'; bigint='bigint'; smallint='smallint'; bit='boolean'; uniqueidentifier='uuid';
    real='real'; float='double precision'; decimal='numeric'; numeric='numeric';
    varchar='varchar'; nvarchar='varchar'; char='char'; nchar='char';
    varbinary='bytea'; binary='bytea'; datetime='timestamp'; datetime2='timestamp';
    datetimeoffset='timestamptz'; date='date'; time='time'; text='text'; ntext='text'; image='bytea'
}
foreach ($c in $sets.columns) {
    $id = @($c.SchemaName,$c.TableName,$c.ColumnName)
    $type = [string]$c.TypeName
    if ($types.ContainsKey($type)) {
        Add-Review 'column' $id 'TranslationRequired' 'Verify facets, ranges, collation and provider semantics.' $types[$type]
    } else {
        Add-Review 'column' $id 'ManualRedesign' "Unmapped SQL Server type: $type" $null
    }
    if ($null -ne $c.DefaultExpression) { Add-Review 'default' $id 'TranslationRequired' 'Review SQL expression semantics.' $null }
    if ($null -ne $c.ComputedExpression) { Add-Review 'computed' $id 'ManualRedesign' 'Review immutability and generated-column restrictions.' $null }
    if ($null -ne $c.seed_value) { Add-Review 'identity' $id 'TranslationRequired' 'Verify sequence bounds, increment and existing values.' 'IDENTITY' }
}
foreach ($g in ($sets.indexes | Group-Object -Property SchemaName,TableName,IndexName)) {
    $i = $g.Group[0]
    $category = 'TranslationRequired'
    $candidate = 'btree'
    if ($i.type_desc -ne 'NONCLUSTERED' -or $i.is_disabled -or $i.filter_definition -or @($g.Group | Where-Object is_included_column).Count -gt 0) {
        $category = 'ManualRedesign'; $candidate = $null
    }
    Add-Review 'index' @($i.SchemaName,$i.TableName,$i.IndexName) $category 'Review ordering, uniqueness, NULL semantics and index features.' $candidate
}
foreach ($g in ($sets.foreignKeys | Group-Object -Property SourceSchema,SourceTable,name)) {
    $f = $g.Group[0]
    Add-Review 'foreignKey' @($f.SourceSchema,$f.SourceTable,$f.name) 'TranslationRequired' 'Verify actions, column order, trust and enabled state.' $null
}
foreach ($c in $sets.checkConstraints) { Add-Review 'check' @($c.SchemaName,$c.TableName,$c.name) 'TranslationRequired' 'Review expression and validation state.' $null }
foreach ($m in $sets.modules) { Add-Review 'module' @($m.SchemaName,$m.name) 'ManualRedesign' "Review $($m.type_desc); missing definitions require source recovery." $null }
foreach ($t in $sets.triggers) { Add-Review 'trigger' @($t.ParentSchema,$t.ParentName,$t.name) 'ManualRedesign' 'Review timing, scope and transaction semantics.' $null }
foreach ($q in $sets.sequences) { Add-Review 'sequence' @($q.SchemaName,$q.name) 'TranslationRequired' 'Verify sequence settings and state.' $null }
foreach ($d in $sets.dependencies) { Add-Review 'dependency' @($d.ReferencingSchema,$d.ReferencingObject,$d.referenced_server_name,$d.referenced_database_name,$d.referenced_schema_name,$d.referenced_entity_name) 'ManualReview' 'Resolve dependency and external references.' $null }
$result = [ordered]@{ formatVersion=1; sourceSha256=(Get-FileHash -LiteralPath $InventoryPath -Algorithm SHA256).Hash; items=$items.ToArray() }
$result | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
