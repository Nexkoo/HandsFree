$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$target = Join-Path $PWD ('.cache\smoke-' + [guid]::NewGuid())
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Nexko.HandsFree'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'HandsFree.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('Desktop')) 'HandsFree.lnk'
if ((Test-Path $reg) -or (Test-Path $shortcut) -or (Test-Path $desktop) -or
    (Get-Process HandsFree -ErrorAction SilentlyContinue) -or
    (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name HandsFree -ErrorAction SilentlyContinue)) {
    throw 'Existing HandsFree installation. Run this test in a clean account.'
}
function Invoke-Setup($file,$arguments) {
    $p=Start-Process -FilePath $file -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode) {throw "$file exited $($p.ExitCode)"}
}
$version = ([xml](Get-Content src\HandsFree.csproj -Raw)).Project.PropertyGroup.Version
$setup = "$PWD\dist\HandsFree-$version-x64-setup.exe"
Invoke-Setup $setup "/S /D=$target"
try {
    if (!(Test-Path $shortcut) -or (Get-ItemProperty $reg).DisplayVersion -ne $version) {throw 'Registration'}
    Set-Content "$target\keep.txt" 'fixture'
    Invoke-Setup $setup "/S /D=$target"
    & "$target\HandsFree.exe" --test cpu | Out-Host
    if ($LASTEXITCODE) {throw 'CPU'}
    & "$target\HandsFree.exe" --test-ui | Out-Host
    if ($LASTEXITCODE) {throw 'UI'}
} finally {
    Invoke-Setup "$target\Uninstall.exe" "/S _?=$target"
}
if ((Test-Path $reg) -or (Test-Path $shortcut) -or !(Test-Path "$target\keep.txt")) {throw 'Uninstall'}
$left = Get-ChildItem $target | Where-Object Name -NotIn 'keep.txt','Uninstall.exe'
if ($left) {throw $left.FullName}
Remove-Item -LiteralPath "$target\keep.txt","$target\Uninstall.exe"
Remove-Item -LiteralPath $target
'Install, upgrade, CPU, UI, uninstall OK'
