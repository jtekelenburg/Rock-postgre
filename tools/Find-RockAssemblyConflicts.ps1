param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [switch]$FailOnConflict
)
$ErrorActionPreference = 'Stop'
$rootPath = (Resolve-Path $Root).Path
$assemblies = foreach ($file in Get-ChildItem $rootPath -Recurse -File -Filter '*.dll') {
    $relative = $file.FullName.Substring($rootPath.Length)
    if ($relative -notmatch '[\\/]bin[\\/]' -or $relative -match '[\\/](packages|node_modules|\.git|obj)[\\/]') { continue }
    try {
        $identity = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
        $token = [BitConverter]::ToString($identity.GetPublicKeyToken()).Replace('-','').ToLowerInvariant()
        [pscustomobject]@{
            Name = $identity.Name
            Version = $identity.Version.ToString()
            Token = $token
            Culture = $identity.CultureName
            Path = $relative
            Scope = if ($relative -match '^[\\/]RockWeb[\\/]Bin[\\/]') { 'Deployment' } else { 'BuildOutput' }
        }
    } catch [System.BadImageFormatException] { continue }
}
$conflicts = @(foreach ($group in $assemblies | Group-Object Name,Token,Culture) {
    $deployed = @($group.Group | Where-Object Scope -eq 'Deployment')
    if (!$deployed.Count) { continue }
    $versions = @($group.Group.Version | Sort-Object -Unique)
    if ($versions.Count -gt 1) { $group.Group }
})
$report = Join-Path $rootPath 'assembly-conflicts.csv'
if ($conflicts.Count) {
    $conflicts | Sort-Object Name,Version,Path | Export-Csv $report -NoTypeInformation
    $conflicts | Group-Object Name | Select-Object Name,Count | Format-Table
} else {
    'Name,Version,Token,Culture,Path,Scope' | Set-Content $report
    Write-Host 'No candidate version conflicts found.'
}
if ($FailOnConflict -and $conflicts.Count) { exit 1 }
