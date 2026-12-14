$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
New-Item .cache,.cache\fonts,dist -ItemType Directory -Force | Out-Null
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
$sans = 'https://raw.githubusercontent.com/adobe-fonts/source-sans/87b37a2daaed80fcb8e8ccb0085c4d72ddade12e/TTF'
Get-Asset fonts\SourceSans3-Regular.ttf $sans/SourceSans3-Regular.ttf 4644c81b86ec9caaa76b634889968ed3c4f4f52f054855933acc7c2b21e53b0f
Get-Asset fonts\SourceSans3-Semibold.ttf $sans/SourceSans3-Semibold.ttf a3f4f8dcf343a8f24dc61951de93f3ba1558b15cd250ba24af8a40e957081b7d
Get-Asset fonts\Literata36pt-Medium.ttf https://raw.githubusercontent.com/googlefonts/literata/0c2761b727a1b3a7cffd313c37f0f5163dfc7a63/fonts/ttf/Literata36pt-Medium.ttf 288d42c9bafbeff6aa84d0cc564e62f85b52680d9ae51bef654bc2b7b4fad140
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
Copy-Item LICENSE,THIRD-PARTY.md,LICENSE-sherpa-onnx.txt,LICENSE-onnxruntime.txt,LICENSE-literata.txt,LICENSE-source-sans.txt $release
Copy-Item .cache\transcribe\licenses "$release\transcribe\licenses" -Recurse
Get-ChildItem $release -Recurse -File | Where-Object FullName -NotMatch '\\(linux-x64|win-x86|win-arm64)\\' | ForEach-Object {
    'Delete "$INSTDIR\' + $_.FullName.Substring($release.Length+1) + '"'
} | Set-Content .cache\remove.nsh -Encoding UTF8
Get-ChildItem $release -Recurse -Directory | Sort-Object FullName -Descending | ForEach-Object {
    'RMDir "$INSTDIR\' + $_.FullName.Substring($release.Length+1) + '"'
} | Add-Content .cache\remove.nsh -Encoding UTF8
& .cache\release\HandsFree.exe --test cpu | Out-Host
if ($LASTEXITCODE) {throw 'Whisper CPU smoke test'}
& .cache\release\HandsFree.exe --test-ui | Out-Host
if ($LASTEXITCODE) {throw 'WPF'}
if (Test-Path dist/models/parakeet-ultra) {
    & .cache\release\HandsFree.exe --test-parakeet "$PWD\dist\models\parakeet-ultra" | Out-Host
    if ($LASTEXITCODE) {throw 'Parakeet Ultra'}
}
$version = ([xml](Get-Content HandsFree.csproj -Raw)).Project.PropertyGroup.Version
# The installer window runs on the .NET Framework of Windows 11, without any file of its own.
New-Item .cache\front -ItemType Directory -Force | Out-Null
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$parts = 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework' | ForEach-Object {"/r:$framework\$_.dll"}
dotnet $compiler /nologo /noconfig /nostdlib /deterministic /optimize /langversion:latest /nullable:enable /define:SETUP /target:winexe /platform:x64 /win32icon:logo.ico /out:.cache\front\HandsFreeSetup.exe $parts Install.cs Look.cs Logo.cs
if ($LASTEXITCODE) {throw 'Installer window'}
$total = (Get-ChildItem $release -Recurse -File | Where-Object FullName -NotMatch '\\(linux-x64|win-x86|win-arm64)\\' | Measure-Object Length -Sum).Sum
& .cache\nsis-3.11\makensis.exe /V2 /DVERSION=$version /DTOTAL=$total /INPUTCHARSET UTF8 setup.nsi
if ($LASTEXITCODE) {throw 'NSIS'}
# Same file under a second name: GitHub then counts new downloads apart from updates, see stats.ps1.
Copy-Item "dist\HandsFree-$version-x64-setup.exe" dist\HandsFree-Setup.exe -Force
Get-ChildItem dist -Recurse -File | Where-Object Extension -In '.exe','.bin','.onnx','.txt' | Where-Object Name -ne 'SHA256SUMS.txt' | Get-FileHash | ForEach-Object {
    "$($_.Hash)  $($_.Path.Substring($PSScriptRoot.Length+6))"
} | Set-Content dist\SHA256SUMS.txt -Encoding Ascii
Get-FileHash "dist\HandsFree-$version-x64-setup.exe"
