// Som, vibração e inclinação do aparelho, chamados por Scripts/Jogo/Immersion.cs. O trabalho é feito em audio.js e controles.js.
mergeInto(LibraryManager.library, {
  RallyMuffle: function (amount) {
    if (window.rallySom) window.rallySom.abafar(amount);
  },
  RallyShake: function (strong, weak, ms) {
    if (window.rallyControles) window.rallyControles.vibrar(strong, weak, ms);
  },
  // 0 = não existe neste aparelho, 1 = falta a permissão, 2 = pronto, 3 = o jogador negou.
  RallyTiltState: function () {
    return window.rallyControles ? window.rallyControles.situacao() : 0;
  },
  RallyTiltAsk: function () {
    if (window.rallyControles) window.rallyControles.pedir();
  },
  // Graus que o aparelho está girado, como um volante: positivo para a direita.
  RallyTilt: function () {
    return window.rallyControles ? window.rallyControles.angulo() : 0;
  }
});
