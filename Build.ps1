$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'Windows .NET Framework 4.x C# compiler not found.' }
$refs = @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','System.Xaml.dll')
$flags = foreach ($name in $refs) {
  $file = @((Join-Path $fw $name), (Join-Path $fw ('WPF\'+$name))) | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
  if (!$file) { throw "Missing WPF reference: $name" }
  "/reference:$file"
}
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /utf8output @flags "/out:$PSScriptRoot\Codex-Silver-Boot.exe" "$PSScriptRoot\Boot.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }