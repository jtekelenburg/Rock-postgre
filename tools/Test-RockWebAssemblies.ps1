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
foreach ($entry in $config.SelectNodes('//a:dependentAssembly',$ns)) {
    $redirects[$entry.assemblyIdentity.name] = $entry
}
$refreshFiles = @{}
foreach ($refresh in Get-ChildItem $bin -Filter '*.dll.refresh') {
    $refreshFiles[($refresh.Name -replace '\.dll\.refresh
    $dll = Join-Path $bin ($name + '.dll')
    $sourcePath = $null
    if ($refresh) {
        $source = (Get-Content $refresh.FullName -Raw).Trim()
        $sourcePath = Join-Path (Join-Path $Root 'RockWeb') $source
    }
    $version = $null; $token = $null; $status = 'OK'
    $redirect = $redirects[$name]
    if (!(Test-Path $dll)) { $status = if ($refresh) { 'MissingDeployment' } else { 'RedirectTargetNotInBin' } }
    else {
        try {
            $identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
            $version = $identity.Version.ToString()
            $token = [BitConverter]::ToString($identity.GetPublicKeyToken()).Replace('-','').ToLowerInvariant()
            if ($redirect -and ($redirect.bindingRedirect.newVersion -ne $version -or $redirect.assemblyIdentity.publicKeyToken -ne $token)) { $status = 'RedirectMismatch' }
        } catch { $status = 'UnreadableOrNative' }
    }
    [pscustomobject]@{ Name=$name; SourceExists=if($sourcePath){Test-Path $sourcePath}else{$null}; HasRefresh=[bool]$refresh; DeploymentExists=(Test-Path $dll); AssemblyVersion=$version; PublicKeyToken=$token; RedirectVersion=if($redirect){$redirect.bindingRedirect.newVersion}else{$null}; Status=$status }
}
$report | Sort-Object Name | Export-Csv (Join-Path $Root 'assembly-audit.csv') -NoTypeInformation
$report | Group-Object Status | Select-Object Name,Count | Format-Table
if ($FailOnMismatch -and @($report | Where-Object { $_.Status -in 'MissingDeployment','RedirectMismatch' -or ($_.HasRefresh -and $_.SourceExists -eq $false) }).Count) { exit 1 }
,'')] = $refresh
}
$names = @($refreshFiles.Keys) + @($redirects.Keys) + @(Get-ChildItem $bin -Filter '*.dll' | ForEach-Object { $_.BaseName })
$report = foreach ($name in ($names | Sort-Object -Unique)) {
    $refresh = $refreshFiles[$name]
    $dll = Join-Path $bin ($name + '.dll')
    $source = (Get-Content $refresh.FullName -Raw).Trim()
    $sourcePath = Join-Path (Join-Path $Root 'RockWeb') $source
    $version = $null; $token = $null; $status = 'OK'
    $redirect = $redirects[$name]
    if (!(Test-Path $dll)) { $status = 'MissingDeployment' }
    else {
        try {
            $identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
            $version = $identity.Version.ToString()
            $token = [BitConverter]::ToString($identity.GetPublicKeyToken()).Replace('-','').ToLowerInvariant()
            if ($redirect -and ($redirect.bindingRedirect.newVersion -ne $version -or $redirect.assemblyIdentity.publicKeyToken -ne $token)) { $status = 'RedirectMismatch' }
        } catch { $status = 'UnreadableOrNative' }
    }
    [pscustomobject]@{ Name=$name; SourceExists=(Test-Path $sourcePath); DeploymentExists=(Test-Path $dll); AssemblyVersion=$version; PublicKeyToken=$token; RedirectVersion=if($redirect){$redirect.bindingRedirect.newVersion}else{$null}; Status=$status }
}
$report | Sort-Object Name | Export-Csv (Join-Path $Root 'assembly-audit.csv') -NoTypeInformation
$report | Group-Object Status | Select-Object Name,Count | Format-Table
if ($FailOnMismatch -and @($report | Where-Object { $_.Status -in 'MissingDeployment','RedirectMismatch' }).Count) { exit 1 }
