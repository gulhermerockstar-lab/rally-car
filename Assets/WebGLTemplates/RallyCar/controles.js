// Vibração do controle e do celular, e o celular usado como volante (sensor de inclinação).
(function () {
  "use strict";
  // ---------------------------------------------------------------- vibração
  function pad() {
    var list = navigator.getGamepads ? navigator.getGamepads() : [], best = null;
    for (var i = 0; i < list.length; i++) {
      var g = list[i];
      if (g && g.connected && (g.vibrationActuator || g.hapticActuators && g.hapticActuators.length) && (!best || g.timestamp > best.timestamp)) best = g;
    }
    return best;
  }
  var quiet = 0;
  function shake(strong, weak, ms) {
    var now = performance.now(), force = Math.max(strong, weak);
    // Um tremor fraco não corta um forte que ainda está acontecendo.
    if (force <= 0 || now < quiet && force < 0.6) return;
    quiet = now + ms * 0.7;
    var g = pad(), p;
    try {
      if (g && now - lastPad() < 20000) {
        if (g.vibrationActuator && g.vibrationActuator.playEffect) p = g.vibrationActuator.playEffect("dual-rumble", { startDelay: 0, duration: ms, strongMagnitude: Math.min(1, strong), weakMagnitude: Math.min(1, weak) });
        else if (g.hapticActuators && g.hapticActuators[0]) p = g.hapticActuators[0].pulse(Math.min(1, force), ms);
      }
      // No celular só as pancadas: troca de marcha vibrando o aparelho todo cansaria.
      else if (navigator.vibrate && strong > 0.25 && window.matchMedia("(pointer: coarse)").matches) navigator.vibrate(Math.round(Math.min(ms, 20 + 90 * strong)));
    } catch (e) {}
    if (p && p.catch) p.catch(function () {});
  }
  // Última vez em que o controle foi mexido. O "timestamp" dele para quando ninguém toca.
  var seen = 0, touched = -1e9;
  function lastPad() {
    var g = pad();
    if (g && g.timestamp !== seen) { seen = g.timestamp; touched = performance.now(); }
    return touched;
  }

  // ---------------------------------------------------------------- inclinação
  var ready = false, denied = false, asked = false, angle = 0;
  var exists = typeof window.DeviceOrientationEvent !== "undefined" && window.matchMedia("(pointer: coarse)").matches;
  var needs = exists && typeof DeviceOrientationEvent.requestPermission === "function"; // iPhone e iPad
  function read(e) {
    if (e.beta === null || e.gamma === null) return;
    // Direção do chão vista pelo aparelho, e depois pela tela, que pode estar deitada para qualquer um dos lados.
    var k = Math.PI / 180, b = e.beta * k, g = e.gamma * k;
    var x = Math.cos(b) * Math.sin(g), y = -Math.sin(b);
    var turn = (screen.orientation && typeof screen.orientation.angle === "number" ? screen.orientation.angle : window.orientation || 0) * k;
    var right = x * Math.cos(turn) - y * Math.sin(turn), up = x * Math.sin(turn) + y * Math.cos(turn);
    // Aparelho quase deitado na mesa: não dá para saber o giro; fica o último valor, voltando ao centro.
    if (Math.sqrt(right * right + up * up) < 0.25) { angle *= 0.9; return; }
    angle = Math.atan2(right, -up) / k;
    ready = true;
  }
  function listen() { window.addEventListener("deviceorientation", read); }
  function ask() {
    if (!exists || ready || asked) return;
    asked = true;
    if (!needs) { listen(); return; }
    // O iPhone só aceita o pedido dentro de um toque: espera o próximo.
    var once = function () {
      window.removeEventListener("touchend", once, true);
      window.removeEventListener("click", once, true);
      DeviceOrientationEvent.requestPermission().then(function (r) {
        if (r === "granted") { denied = false; listen(); } else { denied = true; asked = false; }
      }).catch(function () { asked = false; });
    };
    window.addEventListener("touchend", once, true);
    window.addEventListener("click", once, true);
  }

  window.rallyControles = {
    vibrar: shake,
    pedir: ask,
    situacao: function () { return !exists ? 0 : ready ? 2 : denied ? 3 : 1; },
    angulo: function () { return angle; }
  };
})();
