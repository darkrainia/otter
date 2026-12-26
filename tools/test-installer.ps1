# Spielt den ganzen Lebenslauf durch: installieren, Update finden, neu starten, deinstallieren.
$ErrorActionPreference = 'Stop'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$app = "$env:LOCALAPPDATA\OtterBuddy"
$exe = "$app\current\OtterBuddy.exe"
function Check($what, $ok) { "PRUEF $what : $ok"; if (-not $ok) { throw "Fehlgeschlagen: $what" } }
function Ver { (Get-Item $exe).VersionInfo.ProductVersion.Split('+')[0] }

# Testweise eine neuere Version in einem lokalen Ordner bereitstellen
$next = '999.0.0'
dotnet publish $env:PROJ -c Release -r win-x64 --self-contained -o publish-next -p:Version=$next -v q
vpk pack --packId OtterBuddy --packVersion $next --packDir publish-next --mainExe OtterBuddy.exe --outputDir feed | Out-Null

Start-Process (Get-ChildItem releases\*Setup.exe).FullName -ArgumentList '--silent' -Wait
Start-Sleep 5
if (-not (Get-Process OtterBuddy -ErrorAction SilentlyContinue)) { Start-Process $exe; Start-Sleep 6 }
Check 'installiert' ((Ver) -eq $env:VERSION)
Check 'läuft' ([bool](Get-Process OtterBuddy -ErrorAction SilentlyContinue))
Check 'Autostart eingetragen' ((Get-ItemProperty $run).OtterBuddy -eq "`"$exe`"")
Check 'Startmenü' (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Otter Buddy.lnk")
Get-Process OtterBuddy | Stop-Process -Force; Start-Sleep 1

Start-Process $exe -ArgumentList '--feed', "$pwd\feed"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
$cond = New-Object Windows.Automation.PropertyCondition $A::NameProperty, 'Jetzt neu starten'
$btn = $null
foreach ($i in 1..40) {
  Start-Sleep 1
  $btn = $A::RootElement.FindFirst('Descendants', $cond)
  if ($btn) { break }
}
Check 'Otter meldet Update' ([bool]$btn)
$btn.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
foreach ($i in 1..30) { Start-Sleep 1; if ((Test-Path $exe) -and (Ver) -eq $next -and (Get-Process OtterBuddy -ErrorAction SilentlyContinue)) { break } }
Check 'aktualisiert' ((Ver) -eq $next)
Check 'nach Update neu gestartet' ([bool](Get-Process OtterBuddy -ErrorAction SilentlyContinue))

Start-Process "$app\Update.exe" -ArgumentList '--uninstall', '--silent' -Wait
Start-Sleep 4
Check 'deinstalliert' (-not (Test-Path $exe))
Check 'Autostart entfernt' (-not (Get-ItemProperty $run).OtterBuddy)
Check 'Daten bleiben erhalten' (Test-Path "$env:APPDATA\OtterBuddy\daten.json")
Remove-Item feed, publish-next -Recurse -Force
