$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force bin | Out-Null
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:bin\QuickShot.exe /win32icon:QuickShot.ico /win32manifest:app.manifest /r:"$fw\WPF\PresentationFramework.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll *.cs
if($LASTEXITCODE){throw "Build failed"}

