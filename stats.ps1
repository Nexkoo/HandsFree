# Downloads counted by GitHub, see "Publier une version" in HANDOFF.md. The app itself reports nothing.
# shortcut: the last 100 releases, read further pages when there are more.
param([string]$From = 'https://api.github.com/repos/Nexkoo/HandsFree/releases?per_page=100')
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$releases = Invoke-RestMethod $From -Headers @{ 'User-Agent' = 'HandsFree' }
$rows = @($releases | Where-Object { $_.tag_name -and -not $_.draft } | ForEach-Object {
    $count = @{}; foreach ($file in $_.assets) { $count[$file.name] = $file.download_count }
    [pscustomobject]@{
        Version = $_.tag_name
        Date = ([datetime]$_.published_at).ToString('yyyy-MM-dd')
        Nouveaux = [int]$count['HandsFree-Setup.exe']
        MisesAJour = [int]$count["HandsFree-$($_.tag_name.TrimStart('v'))-x64-setup.exe"]
    }
})
if (!$rows) { 'Aucune release publique.'; return }
$rows | Format-Table -AutoSize
"Nouveaux telechargements, total : $(($rows | Measure-Object Nouveaux -Sum).Sum)"
"Installations actives, environ : $($rows[0].MisesAJour) mises a jour vers $($rows[0].Version)"
