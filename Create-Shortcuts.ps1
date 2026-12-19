$ErrorActionPreference='Stop'
$w=New-Object -ComObject WScript.Shell
$exe=Join-Path $PSScriptRoot 'Codex-Silver-Boot.exe'
$ico=Join-Path $PSScriptRoot 'assets/Codex-client.ico'
if(!(Test-Path -LiteralPath $exe)){throw 'Run Build.ps1 first'}
function Set-LauncherShortcut($path,$arguments,$description) {
  $link=$w.CreateShortcut($path)
  if((Test-Path -LiteralPath $path) -and ($link.TargetPath -ne $exe -or [string]$link.Arguments -ne [string]$arguments)){
    throw "Non-matching shortcut already exists: $path"
  }
  $link.TargetPath=$exe
  $link.Arguments=$arguments
  $link.WorkingDirectory=$PSScriptRoot
  $link.Description=$description
  if(Test-Path -LiteralPath $ico){$link.IconLocation="$ico,0"}
  $link.Save()
}
$desktop=[Environment]::GetFolderPath('DesktopDirectory')
Set-LauncherShortcut (Join-Path $desktop 'Codex Silver Boot.lnk') '' 'Play animation and launch the installed client'
Set-LauncherShortcut (Join-Path $PSScriptRoot 'Preview animation.lnk') '--preview' 'Play without opening the client'