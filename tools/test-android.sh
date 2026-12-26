#!/usr/bin/env bash
# Bedient die Handy-App auf einem Android-Emulator. Der Firestore-Emulator läuft auf Port 8080, "peer" spielt den PC.
set -u
APK=$1; P=de.darkrainia.otterbuddy; mkdir -p shots; bad=0
peer() { dotnet run --no-build --project tests/OtterBuddy.Tests -- --peer http://127.0.0.1:8080 /tmp/peer "$@"; }
check() { if [ "$2" = 0 ]; then echo "PRUEF $1 : True"; else echo "PRUEF $1 : False"; bad=1; fi; }
shot() { adb exec-out screencap -p > "shots/handy-$1.png"; }
dump() { for i in 1 2 3; do adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1 && adb exec-out cat /sdcard/ui.xml > /tmp/ui.xml && return; sleep 1; done; }
where() { dump; python3 - "$1" 2>/dev/null <<'PY'
import re,sys,xml.etree.ElementTree as E
for n in E.parse('/tmp/ui.xml').iter('node'):
    t=[n.get('text',''),n.get('content-desc',''),n.get('hint',''),'#feld' if n.get('class')=='android.widget.EditText' else '']
    if any(sys.argv[1]==x or (sys.argv[1].endswith('*') and x.startswith(sys.argv[1][:-1])) for x in t):
        a,b,c,d=map(int,re.findall(r'\d+',n.get('bounds')))
        if c>a and d>b: print((a+c)//2,(b+d)//2); sys.exit()
sys.exit(1)
PY
}
tap() { for i in $(seq 8); do pos=$(where "$1") && { adb shell input tap $pos; sleep 1; return 0; }; sleep 1; done; echo "nicht gefunden: $1"; grep -oE '(text|content-desc|hint)="[^"]+"' /tmp/ui.xml | sort -u | head -40; bad=1; return 1; }
has() { for i in $(seq ${2:-10}); do where "$1" >/dev/null && return 0; sleep 1; done; return 1; }
note() { adb shell dumpsys notification --noredact | grep -A60 "pkg=$P" | grep -q "$1"; }

adb shell settings put global animator_duration_scale 0
adb shell settings put global transition_animation_scale 0
adb shell settings put global window_animation_scale 0
adb install -r "$APK" | tail -1
adb logcat -c
adb shell am start -W -n "$(adb shell cmd package resolve-activity --brief $P | tail -1)" | grep -E "Status|TotalTime"
has "Später verbinden" 40; check "App startet" $?
shot 1-hallo
tap "Später verbinden"; sleep 2; shot 2-erlaubnis; tap "Allow"; sleep 1; shot 3-heute

tap "#feld"; adb shell input text "'Vom%sHandy'"; adb shell input keyevent 66; sleep 1
has "Vom Handy"; check "Todo am Handy angelegt" $?

CODE=$(peer code); peer add "Vom PC"
tap "Mehr"; tap "PC verbinden*"; tap "#feld"; adb shell input text "'$CODE'"; sleep 1; tap "Verbinden"; sleep 6; shot 4-verbunden
has "Verbunden"; check "Mit Regeln und Verschlüsselung verbunden" $?
peer list | tee /tmp/l; grep -q "Vom Handy" /tmp/l; check "PC sieht den Eintrag vom Handy" $?
tap "Todos*"; has "Vom PC"; check "Handy sieht den Eintrag vom PC" $?; shot 5-todos

tap "Heute"; tap "#feld"; adb shell input text "'in%s1%smin%sTee'"; adb shell input keyevent 66; sleep 3; shot 6-erinnerung
adb shell dumpsys alarm | grep -A3 "$P" | head -8
adb shell input keyevent 3; sleep 2; adb shell am kill $P; sleep 1
adb shell pidof $P >/dev/null; [ $? -ne 0 ] && echo "App ist beendet" || echo "App läuft noch im Hintergrund"
for i in $(seq 90); do note Tee && break; sleep 1; done; note Tee; check "Erinnerung klingelt bei geschlossener App" $?
adb shell cmd statusbar expand-notifications; sleep 2; shot 7-benachrichtigung
tap "Erledigt" || { tap "Tee"; }
sleep 8; note Tee; [ $? -ne 0 ]; check "Bestätigt per Knopf in der Benachrichtigung" $?
adb shell cmd statusbar collapse
peer list | tee /tmp/l; ! grep -q "erinnerung Tee" /tmp/l; check "Auch am PC erledigt" $?

peer add "Nachzügler"; adb shell cmd jobscheduler run -f $P 1; sleep 8
adb shell am start -W -n "$(adb shell cmd package resolve-activity --brief $P | tail -1)" >/dev/null; sleep 4
tap "Todos*"; has "Nachzügler"; check "Hintergrund-Abgleich" $?
adb shell input keyevent 4; sleep 1; tap "Würfel auswählen"; sleep 1; shot 8-wuerfel
tap "Kalender*"; tap "Neuer Termin"; sleep 1; shot 9-termin
adb logcat -d | grep -E "AndroidRuntime|Otter|mono-rt|Uncaught|chromium.*ERROR" | grep -v "chromium.*WARNING" | tail -30
! adb logcat -d | grep -q "FATAL EXCEPTION"; check "Kein Absturz" $?
exit $bad
