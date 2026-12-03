$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$refs = @('PresentationCore', 'PresentationFramework', 'WindowsBase') | ForEach-Object { "/reference:$framework\WPF\$_.dll" }
& "$framework\csc.exe" /nologo /target:winexe "/out:$out\ClassroomPlanner.exe" @refs "/win32icon:$PSScriptRoot\Assets\App.ico" "/resource:$PSScriptRoot\Assets\AppLogo.png,ClassroomPlanner.AppLogo" /reference:System.Xaml.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.Linq.dll "$PSScriptRoot\Planner.cs" "$PSScriptRoot\Files.cs"
exit $LASTEXITCODE

