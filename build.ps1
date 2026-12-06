$ErrorActionPreference='Stop'
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll','System.Xaml.dll','System.Runtime.Serialization.dll','System.Windows.Forms.dll')
$bin=Join-Path $PSScriptRoot 'out'
New-Item -ItemType Directory -Path $bin -Force|Out-Null
& "$fw\csc.exe" /nologo /target:winexe /optimize+ "/out:$bin\Flot.exe" ($refs|ForEach-Object {"/r:$fw\$_"}) "$PSScriptRoot\Flot.cs"
if($LASTEXITCODE -ne 0){throw "Build failed: $LASTEXITCODE"}
Write-Output "$bin\Flot.exe"