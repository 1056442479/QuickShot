$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force bin | Out-Null
& "$fw\csc.exe" /nologo /resource:vendor\onnxruntime.dll,onnxruntime.dll /resource:vendor\det.onnx,det.onnx /resource:vendor\rec.onnx,rec.onnx /resource:vendor\keys.txt,keys.txt /resource:licenses\PaddleOCR-Apache.txt /resource:licenses\ONNXRuntime.txt /resource:licenses\ThirdPartyNotices.txt /resource:licenses\Resources.txt /target:winexe /platform:x64 /optimize+ /out:bin\QuickShot.exe /win32icon:QuickShot.ico /win32manifest:app.manifest /r:"$fw\WPF\PresentationFramework.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\WindowsBase.dll" /r:"$fw\WPF\UIAutomationClient.dll" /r:"$fw\WPF\UIAutomationTypes.dll" /r:System.Xaml.dll *.cs
if($LASTEXITCODE){throw "Build failed"}
