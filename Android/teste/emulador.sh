#!/bin/bash
# Instala o jogo no emulador, abre, fotografa e joga uma partida online contra um jogador no navegador.
P=com.rallycar.game; mkdir -p fotos
foto() { adb exec-out screencap -p > "fotos/$1.png"; }
adb install -r RallyCar.apk || exit 1
adb shell settings put global window_animation_scale 0
adb shell settings put secure immersive_mode_confirmations confirmed
adb shell wm size 720x1280; adb shell wm density 320 # menos pontos para desenhar sem placa de vídeo
# Sem placa de vídeo, a tela inicial do Android trava e o aviso dela cobre o jogo: avisos desligados e um tempo para ela assentar.
adb shell settings put global hide_error_dialogs 1
sleep 20
adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS > /dev/null
adb logcat -c
adb shell monkey -p $P -c android.intent.category.LAUNCHER 1 > /dev/null
(adb logcat -v time > fotos/registro.txt) &
for i in 1 2 3 4 5 6; do sleep 15; foto "abrir$i"; adb get-state > /dev/null 2>&1 || { echo "o emulador caiu, não o jogo"; free -m; sudo dmesg | grep -iE "oom|killed|segfault|trap" | tail; exit 1; }; done
timeout 900 node Android/teste/online.js; saida=$?
foto fim
adb shell dumpsys meminfo $P | head -40 > fotos/memoria.txt
vivo=$(adb shell pidof $P)
grep -E "FATAL|CRASH|Exception|RallyWeb|signal [0-9]+" fotos/registro.txt | tail -60
echo "processo: ${vivo:-FECHOU}   online: $saida"
[ -n "$vivo" ] && [ $saida -eq 0 ]

