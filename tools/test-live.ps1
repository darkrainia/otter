# Bedient die gebaute App mit echter Maus und Tastatur und fotografiert den Bildschirm.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;using System.Runtime.InteropServices;
public class M{
 [StructLayout(LayoutKind.Sequential)]public struct P{public int X,Y;}
 [DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,uint d,IntPtr e);
 [DllImport("user32.dll")]public static extern IntPtr WindowFromPoint(P p);
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 public static uint PidAt(int x,int y){uint p;GetWindowThreadProcessId(WindowFromPoint(new P{X=x,Y=y}),out p);return p;}
}
'@
function Check($what, $ok) { "PRUEF $what : $ok"; if (-not $ok) { $script:bad = $true } }
function Cap($n) { $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; [Drawing.Graphics]::FromImage($i).CopyFromScreen(0, 0, 0, 0, $i.Size); $i.Save("$pwd\shots\$n.png") }
function Click($x, $y, $down = 2, $up = 4) { [M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -m 300; [M]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -m 80; [M]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -m 900 }
$A = [Windows.Automation.AutomationElement]
function Find($name) {
  $c = New-Object Windows.Automation.AndCondition (New-Object Windows.Automation.PropertyCondition $A::NameProperty, $name), (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id)
  $A::RootElement.FindFirst('Descendants', $c)
}
function Middle($name) { $r = (Find $name).Current.BoundingRectangle; [int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2) }
function Data { Get-Content "$d\daten.json" -Raw | ConvertFrom-Json }

$d = "$env:RUNNER_TEMP\live"
$p = Start-Process publish/OtterBuddy.exe -ArgumentList '--data', $d -PassThru
Start-Sleep 6
$s = (Data).Settings
# Figur beginnt bei +16/+34, Massstab 150/456
function Px($x, $y) { [int]($s.X + 16 + $x * 150 / 456), [int]($s.Y + 34 + $y * 150 / 456) }
$belly = Px 215 300
Check 'Otter ist anklickbar' ([M]::PidAt($belly[0], $belly[1]) -eq $p.Id)
Click @belly; Click @belly      # Begrüssung -> Tag -> zu
$c = Px 170 415; Click @c; Start-Sleep 1; Cap 'live-kreis-ecke'
$screen = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$names = 'D4', 'D6', 'D8', 'D10', 'D12', 'D20', 'D100'
$places = $names | ForEach-Object { , (Middle $_) }
Check 'Alle Würfel sichtbar' (-not ($places | Where-Object { -not $screen.Contains($_[0], $_[1]) }))
$tight = 0; foreach ($i in 0..5) { foreach ($j in ($i + 1)..6) { if ([Math]::Sqrt([Math]::Pow($places[$i][0] - $places[$j][0], 2) + [Math]::Pow($places[$i][1] - $places[$j][1], 2)) -lt 42) { $tight++ } } }
Check 'Kein Würfel verdeckt einen anderen' ($tight -eq 0)
$c = Middle 'D8'; Click @c; Start-Sleep 1; Cap 'live-wuerfel'
Check 'Würfel sind nach der Wahl weg' (-not (Find 'D8'))
Check 'Ergebnis vom D8' ([bool](Find 'mit dem D8'))
$c = Middle 'Nochmal'; Click @c; Start-Sleep 1; Check 'Nochmal würfelt wieder' ([bool](Find 'mit dem D8'))
Start-Sleep 6; $c = Px 262 415; Click @c; Start-Sleep 1; Cap 'live-muenze'; Start-Sleep 6

Click $belly[0] $belly[1] 8 16
[Windows.Forms.Clipboard]::SetText('nächsten Samstag Flohmarkt'); [Windows.Forms.SendKeys]::SendWait('^v'); Start-Sleep -m 500; Cap 'live-eingabe'
[Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 1; Cap 'live-eingetragen'
Check 'Schnelleingabe landet im Kalender' (@((Data).Appointments | Where-Object { $_.Title -eq 'Flohmarkt' -and $_.AllDay }).Count -eq 1)
$c = Middle 'Kalender'; Click @c
$tomorrow = (Get-Date).AddDays(1).ToString('d. MMMM yyyy', [Globalization.CultureInfo]'de-DE')
$c = Middle $tomorrow; [M]::SetCursorPos($c[0], $c[1]) | Out-Null; Start-Sleep -m 300
foreach ($k in 1..2) { [M]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [M]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -m 90 }
Start-Sleep 1; Cap 'live-termin'
[Windows.Forms.SendKeys]::SendWait('Friseur{ENTER}'); Start-Sleep 1; Cap 'live-kalender'
$saved = @((Data).Appointments | Where-Object { $_.Title -eq 'Friseur' })
Check 'Termin per Doppelklick angelegt' ($saved.Count -eq 1 -and $saved[0].Title -eq 'Friseur' -and ([datetime]$saved[0].Start).Date -eq (Get-Date).Date.AddDays(1) -and $saved[0].LeadMinutes -eq 60)

# Ein "Spiel": randloses Fenster über den ganzen Bildschirm
$game = Start-Process pwsh -PassThru -ArgumentList '-NoProfile', '-Command', "Add-Type -AssemblyName System.Windows.Forms; `$f=New-Object Windows.Forms.Form; `$f.FormBorderStyle='None'; `$f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds; `$f.StartPosition='Manual'; `$f.BackColor='DarkGreen'; `$f.Add_Shown({`$f.Activate()}); [Windows.Forms.Application]::Run(`$f)"
Start-Sleep 5; Click 30 30; Start-Sleep 3
[M]::SetCursorPos($belly[0], $belly[1]) | Out-Null; Start-Sleep 1; Cap 'live-spiel'
Check 'Im Spiel geht die Maus durch den Otter' ([M]::PidAt($belly[0], $belly[1]) -ne $p.Id)
$b = New-Object Drawing.Bitmap 1, 1; [Drawing.Graphics]::FromImage($b).CopyFromScreen($belly[0], $belly[1] - 10, 0, 0, $b.Size)
Check 'Im Spiel bleibt der Otter sichtbar' ($b.GetPixel(0, 0).R -gt 90)
Check 'Menü ist im Spiel ausgeblendet' (-not (Find 'Neuer Termin'))
$game.Kill(); Start-Sleep 2
Check 'Menü kommt danach zurück' ([bool](Find 'Neuer Termin'))
Check 'Danach wieder anklickbar' ([M]::PidAt($belly[0], $belly[1]) -eq $p.Id)
# In die Mitte ziehen: dort schweben die Würfel rundherum
[M]::SetCursorPos($belly[0], $belly[1]) | Out-Null; Start-Sleep -m 300; [M]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
foreach ($k in 1..20) { [M]::SetCursorPos($belly[0] - 19 * $k, $belly[1] - 11 * $k) | Out-Null; Start-Sleep -m 20 }
[M]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep 1
Click ($belly[0] - 380) ($belly[1] - 220) 8 16      # Menü zu
$s = (Data).Settings; $c = Px 170 415; Click @c; Start-Sleep 1; Cap 'live-kreis-mitte'
Check 'Auch in der Mitte alle da' (-not ($names | Where-Object { -not (Find $_) }))
Check 'Keine Fehler protokolliert' (-not (Test-Path "$d\fehler.log"))
if (Test-Path "$d\fehler.log") { Get-Content "$d\fehler.log" }
$p.Kill()
if ($bad) { exit 1 }
