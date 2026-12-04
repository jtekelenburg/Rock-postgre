param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [switch]$FailOnMismatch
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $Root 'RockWeb/Bin'
[xml]$config = Get-Content (Join-Path $Root 'RockWeb/web.config') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($config.NameTable)
$ns.AddNamespace('a','urn:schemas-microsoft-com:asm.v1')
$redirects = @{}
foreach ($entry in $config.SelectNodes('//a:dependentAssembly[a:bindingRedirect]',$ns)) {
    $name = [string]$entry.assemblyIdentity.name
    $redirects[$name] = @($redirects[$name] | Where-Object { $_ }) + @($entry)
}
$refreshFiles = @{}
foreach ($refresh in Get-ChildItem $bin -File -Filter '*.dll.refresh') {
    $refreshFiles[$refresh.Name.Substring(0,$refresh.Name.Length-12)] = $refresh
}
$names = @($refreshFiles.Keys) + @($redirects.Keys) + @(Get-ChildItem $bin -File -Filter '*.dll' | ForEach-Object { $_.BaseName })
$report = @(foreach ($name in ($names | Sort-Object -Unique)) {
    $refresh = $refreshFiles[$name]
    $dll = Join-Path $bin ($name + '.dll')
    $sourceExists = $null
    if ($refresh) {
        $source = (Get-Content $refresh.FullName -Raw).Trim()
        $sourceExists = $false
        if ($source) {
            $sourcePath = Join-Path (Join-Path $Root 'RockWeb') $source
            $sourceExists = Test-Path -LiteralPath $sourcePath -PathType Leaf
        }
    }
    $exists = Test-Path -LiteralPath $dll -PathType Leaf
    $version = $null; $token = $null; $status = 'OK'
    $entries = @($redirects[$name] | Where-Object { $_ })
    if (!$exists) {
        $status = if ($refresh) { 'MissingDeployment' } else { 'RedirectTargetNotInBin' }
    } else {
        try {
            $identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
            $version = $identity.Version.ToString()
            $bytes = $identity.GetPublicKeyToken()
            $token = if ($bytes -and $bytes.Length) { [BitConverter]::ToString($bytes).Replace('-','').ToLowerInvariant() } else { '' }
            $culture = if ($identity.CultureName) { $identity.CultureName } else { 'neutral' }
            if ($identity.Name -ne $name) { $status = 'NameMismatch' }
            elseif ($entries.Count -and !@($entries | Where-Object {
                $_.bindingRedirect.newVersion -eq $version -and
                $_.assemblyIdentity.publicKeyToken -eq $token -and
                $_.assemblyIdentity.culture -eq $culture
            }).Count) { $status = 'RedirectMismatch' }
        } catch [System.BadImageFormatException] { $status = 'UnreadableOrNative' }
        catch { $status = 'InspectionError' }
    }
    [pscustomobject]@{
        Name=$name; HasRefresh=[bool]$refresh; SourceExists=$sourceExists
        DeploymentExists=$exists; AssemblyVersion=$version; PublicKeyToken=$token
        RedirectVersion=($entries | ForEach-Object { $_.bindingRedirect.newVersion }) -join ';'
        Status=$status
    }
})
$report | Sort-Object Name | Export-Csv (Join-Path $Root 'assembly-audit.csv') -NoTypeInformation
$report | Group-Object Status | Select-Object Name,Count | Format-Table
if ($FailOnMismatch -and @($report | Where-Object {
    $_.Status -in 'MissingDeployment','RedirectMismatch','NameMismatch','InspectionError' -or
    ($_.HasRefresh -and $_.SourceExists -eq $false)
}).Count) { exit 1 }
