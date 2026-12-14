$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /target:winexe /optimize+ /out:..\MouseLite-0.2.exe /resource:Shell.xaml,Shell.xaml /reference:"$fx\WPF\PresentationFramework.dll" /reference:"$fx\WPF\PresentationCore.dll" /reference:"$fx\WPF\WindowsBase.dll" /reference:System.Xaml.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll *.cs
if($LASTEXITCODE){throw 'Build failed'}
} finally { Pop-Location }

