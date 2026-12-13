$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
New-Item .cache,dist -ItemType Directory -Force | Out-Null
function Get-Asset($name,$url,$sha) {
    $path = ".cache\$name"
    if (!(Test-Path $path)) {
        curl.exe -fsSL --retry 3 $url -o "$path.tmp"
        if ($LASTEXITCODE) {throw $name}
        Move-Item "$path.tmp" $path
    }
    if ((Get-FileHash $path).Hash -ne $sha) {throw "SHA-256: $name"}
}
Get-Asset tiny.bin https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-tiny.bin be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21
Get-Asset vad.bin https://huggingface.co/ggml-org/whisper-vad/resolve/main/ggml-silero-v5.1.2.bin 29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf
Get-Asset jfk.wav https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/samples/jfk.wav 59DFB9A4ACB36FE2A2AFFC14BACBEE2920FF435CB13CC314A08C13F66BA7860E
Get-Asset transcribe.tar.gz https://github.com/handy-computer/transcribe.cpp/releases/download/v0.6.0/transcribe-native-0.6.0-windows-x86_64-cpu-vulkan.tar.gz d30604227513b5b6545544940806379b5d4e2349efd47265d4db6611cdab453f
New-Item .cache\transcribe -ItemType Directory -Force | Out-Null
tar.exe -xmzf .cache\transcribe.tar.gz -C .cache\transcribe --strip-components=1
if ($LASTEXITCODE) {throw 'transcribe.cpp'}
Get-Asset nsis.zip https://downloads.sourceforge.net/project/nsis/NSIS%203/3.11/nsis-3.11.zip C7D27F780DDB6CFFB4730138CD1591E841F4B7EDB155856901CDF5F214394FA1
if (!(Test-Path .cache\nsis-3.11\makensis.exe)) {Expand-Archive .cache\nsis.zip .cache}
dotnet restore --packages .cache/packages --locked-mode
if ($LASTEXITCODE) {throw 'Restore'}
$release = "$PSScriptRoot\.cache\release"
if (Test-Path $release) {
    if ((Resolve-Path $release).Path -ne $release -or (Get-Item $release).LinkType) {throw $release}
    Remove-Item -LiteralPath $release -Recurse -Force
}
dotnet publish --no-restore -c Release -o $release
if ($LASTEXITCODE) {throw 'Publish'}
$crt = Get-Item "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT" | Sort-Object FullName -Descending | Select-Object -First 1
if (!$crt) {throw 'Missing Visual C++ x64 CRT'}
Copy-Item "$($crt.FullName)\*.dll" $release
# Windows looks next to a library for its dependencies, not next to the executable.
Copy-Item "$($crt.FullName)\msvcp140.dll", "$($crt.FullName)\vcruntime140.dll", "$($crt.FullName)\vcruntime140_1.dll" "$release\transcribe"
Copy-Item LICENSE,THIRD-PARTY.md,LICENSE-sherpa-onnx.txt,LICENSE-onnxruntime.txt $release
Copy-Item .cache\transcribe\licenses "$release\transcribe\licenses" -Recurse
Get-ChildItem $release -Recurse -File | Where-Object FullName -NotMatch '\\(linux-x64|win-x86|win-arm64)\\' | ForEach-Object {
    'Delete "$INSTDIR\' + $_.FullName.Substring($release.Length+1) + '"'
} | Set-Content .cache\remove.nsh -Encoding UTF8
Get-ChildItem $release -Recurse -Directory | Sort-Object FullName -Descending | ForEach-Object {
    'RMDir "$INSTDIR\' + $_.FullName.Substring($release.Length+1) + '"'
} | Add-Content .cache\remove.nsh -Encoding UTF8
& .cache\release\HandsFree.exe --test cpu | Out-Host
if ($LASTEXITCODE) {throw 'Whisper CPU smoke test'}
$version = ([xml](Get-Content HandsFree.csproj -Raw)).Project.PropertyGroup.Version
& .cache\release\HandsFree.exe --test-ui | Out-Host
if ($LASTEXITCODE) {throw 'WPF'}
if (Test-Path dist/models/parakeet-ultra) {
    & .cache\release\HandsFree.exe --test-parakeet "$PWD\dist\models\parakeet-ultra" | Out-Host
    if ($LASTEXITCODE) {throw 'Parakeet Ultra'}
}
& .cache\nsis-3.11\makensis.exe /V2 /DVERSION=$version /INPUTCHARSET UTF8 setup.nsi
if ($LASTEXITCODE) {throw 'NSIS'}
Get-ChildItem dist -Recurse -File | Where-Object Extension -In '.exe','.bin','.onnx','.txt' | Where-Object Name -ne 'SHA256SUMS.txt' | Get-FileHash | ForEach-Object {
    "$($_.Hash)  $($_.Path.Substring($PSScriptRoot.Length+6))"
} | Set-Content dist\SHA256SUMS.txt -Encoding Ascii
Get-FileHash "dist\HandsFree-$version-x64-setup.exe"
