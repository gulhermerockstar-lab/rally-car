// Conta, salas, corrida e passeio entre jogadores.
//
// Banco: funções "rally_..." do Supabase (Servidor/banco.sql). Recados da sala (carregou, largou, chegou, saiu) passam pelo
// canal em tempo real do Supabase. As posições dos carros vão direto de um aparelho para o outro (WebRTC); quando a rede
// não deixa, passam pelo mesmo canal, em ritmo menor.
(function () {
  "use strict";
  var $ = function (id) { return document.getElementById(id); };
  var server = window.rallyServidor || {}, base = String(server.url || "").replace(/\/+$/, ""), key = server.chave || "", ready = !!(base && key);
  var MAPS = { mundo: "Grande Rota (mundo aberto)", neve: "Vale Branco", serra: "Serra Alta", terra: "Sertão", aberto: "Mundo Aberto", litoral: "Costa Azul", canion: "Cânion Rubro", outono: "Bosque Dourado", neon: "Cidade Neon" };
  var MOST = 8, LEVELS = ["Fácil", "Médio", "Difícil"], LAPS = [0, 1, 2, 3, 5, 10];
  var CARS = {}; // nomes sorteados no jogo: chegam pelo evento "nomes"
  var ICE = server.ice || [{ urls: ["stun:stun.l.google.com:19302", "stun:stun1.l.google.com:19302"] }];
  var token = read("rally.sessao"), me = null, room = null, player = { carro: "compacto", visual: "" }, page = "", drawn = "", lastRace = 0, race = null;

  function read(k) { try { return localStorage.getItem(k) || ""; } catch (e) { return ""; } }
  function write(k, v) { try { if (v) localStorage.setItem(k, v); else localStorage.removeItem(k); } catch (e) {} }
  function game(method, text) {
    if (!window.rallyInstance) { setTimeout(function () { game(method, text); }, 200); return; }
    if (text === undefined) window.rallyInstance.SendMessage("Jogo", method); else window.rallyInstance.SendMessage("Jogo", method, String(text));
  }

  // ---------------------------------------------------------------- banco
  function call(name, args) {
    var body = {}, stop = window.AbortController ? new AbortController() : null, timer = stop && setTimeout(function () { stop.abort(); }, 12000);
    if (name !== "entrar" && name !== "criar_conta") body.p_token = token;
    for (var k in args || {}) body["p_" + k] = args[k];
    return fetch(base + "/rest/v1/rpc/rally_" + name, { method: "POST", headers: { "Content-Type": "application/json", apikey: key }, body: JSON.stringify(body), signal: stop ? stop.signal : undefined, keepalive: name === "sair_sala" || name === "salvar" })
      .then(function (r) { if (!r.ok) { var e = new Error("banco " + r.status); e.codigo = r.status; throw e; } return r.json(); })
      .then(function (r) { clearTimeout(timer); return r || { erro: "O servidor não respondeu direito." }; },
        function (e) { clearTimeout(timer); console.warn("Rally Car online: " + e.message); return { erro: "Sem conexão com o servidor. Confira a internet e tente de novo.", rede: true, codigo: e.codigo }; });
  }
  // Mostra o erro na tela; sessão vencida volta para a entrada.
  function run(name, args, done) {
    warn("");
    busy(true);
    return call(name, args).then(function (r) {
      busy(false);
      if (r.erro === "sessao") { expired(); return; }
      if (r.erro === "fora") { leftRoom("Você não está mais nessa sala."); return; }
      if (r.erro) { warn(r.erro); return; }
      done(r);
    });
  }
  function expired() {
    var had = !!me;
    if (race) game("OnlineEnd");
    token = ""; write("rally.sessao", ""); me = null; room = null;
    pending = ""; // senão iria para a próxima conta aberta aqui
    endNet();
    game("AccountOut");
    if (page) { show("entrar"); if (had) warn("Sua sessão terminou. Entre de novo."); }
  }

  // ---------------------------------------------------------------- telas
  function el(tag, props, children) {
    var e = document.createElement(tag);
    for (var k in props || {}) { if (k === "attrs") for (var a in props.attrs) e.setAttribute(a, props.attrs[a]); else e[k] = props[k]; }
    (children || []).forEach(function (c) { if (c) e.appendChild(typeof c === "string" ? document.createTextNode(c) : c); });
    return e;
  }
  function button(text, click, main) { return el("button", { type: "button", textContent: text, onclick: click, className: main ? "principal" : "" }); }
  function field(text, props, attrs) { var i = el("input", props); for (var a in attrs || {}) i.setAttribute(a, attrs[a]); return { input: i, box: el("label", {}, [el("span", { textContent: text }), i]) }; }
  function check(text, value, change) { var i = el("input", { type: "checkbox", checked: value }); if (change) i.onchange = function () { change(i.checked); }; return { input: i, box: el("label", { className: "marca" }, [i, el("span", { textContent: text })]) }; }
  // Lista de escolha: options = [[valor, texto], ...].
  function pick(text, options, value, change) {
    var s = el("select", {}, options.map(function (o) { return el("option", { value: String(o[0]), textContent: o[1], selected: String(o[0]) === String(value) }); }));
    if (change) s.onchange = function () { change(s.value); };
    return { input: s, box: el("label", {}, [el("span", { textContent: text }), s]) };
  }
  function mapSelect(value, change) { return pick("Mapa", Object.keys(MAPS).map(function (k) { return [k, MAPS[k]]; }), value, change); }
  function bots(n) { return n === 0 ? "Só os jogadores" : n === 1 ? "1 adversário" : n + " adversários"; }
  function tag(p) { return el("span", {}, [p.gamertag, p.admin ? el("b", { className: "selo", textContent: "ADMIN" }) : null, p.dono ? el("b", { className: "selo", textContent: "DONO" }) : null]); }
  function warn(text, good) { var a = $("online-aviso"); a.textContent = text || ""; a.className = good ? "bom" : ""; a.hidden = !text; if (text) $("online").scrollTop = 0; }
  function card(title, nodes) { return el("section", { className: "cartao" }, [title ? el("h3", { textContent: title }) : null].concat(nodes)); }
  // Senha com um botão para conferir o que foi escrito.
  var fields = 0;
  function secret(text, hint) {
    var f = field(text, { type: "password", maxLength: 72 }, { autocomplete: hint }), eye = button("MOSTRAR", function () {
      var plain = f.input.type === "password";
      f.input.type = plain ? "text" : "password";
      eye.textContent = plain ? "ESCONDER" : "MOSTRAR";
    });
    eye.setAttribute("aria-label", "Mostrar ou esconder a senha");
    var box = el("div", { className: "senha" }, [f.input, eye]);
    f.box = el("div", { className: "campo" }, [f.box, box]); // o botão fica fora do rótulo: tocar no nome do campo não aperta ele
    f.input.id = "senha-" + ++fields;
    f.box.querySelector("label").htmlFor = f.input.id;
    return f;
  }
  function busy(on) { $("online").classList.toggle("ocupado", on); Array.prototype.forEach.call($("online-corpo").querySelectorAll("button"), function (b) { if (on) { b.dataset.antes = b.disabled ? "1" : ""; b.disabled = true; } else if (b.dataset.antes !== undefined) { b.disabled = b.dataset.antes === "1"; delete b.dataset.antes; } }); }
  function put(title, nodes) { $("online-titulo").textContent = title; var c = $("online-corpo"); c.textContent = ""; nodes.forEach(function (n) { if (n) c.appendChild(n); }); }
  function form(nodes, submit) { var f = el("form", { noValidate: true }, nodes); f.onsubmit = function (e) { e.preventDefault(); submit(); }; return f; }

  function show(name) {
    page = name; drawn = "";
    $("online").hidden = false;
    warn("");
    ({ desligado: off, entrar: login, trocar: change, conta: account, excluir: erase, salas: rooms, sala: lobby })[name]();
    $("online").scrollTop = 0;
    // No computador já dá para escrever; no celular o teclado só abre quando a pessoa toca no campo.
    var first = name !== "salas" && name !== "sala" && window.matchMedia("(pointer: fine)").matches && $("online-corpo").querySelector("input:not([hidden])");
    (first || $("online-fechar")).focus({ preventScroll: true });
  }
  function close() {
    if (!page) return;
    page = "";
    $("online").hidden = true;
    if (document.activeElement) document.activeElement.blur();
    window.scrollTo(0, 0); // o teclado do iPhone deixa a página deslocada
    $("unity-canvas").focus();
    game("PanelClosed");
  }

  function off() { put("ONLINE", [el("p", { textContent: "O modo online ainda não foi ligado neste site. As corridas contra o computador funcionam normalmente." }), button("VOLTAR", close, true)]); }

  function login() {
    var g = field("Gamertag", { type: "text", maxLength: 16 }, { autocomplete: "username", autocapitalize: "none", autocorrect: "off", spellcheck: "false" });
    var s = secret("Senha", "current-password");
    var go = function (name) {
      var tagName = g.input.value.trim();
      if (!tagName || !s.input.value) { warn("Escreva o gamertag e a senha."); (tagName ? s : g).input.focus(); return; }
      if (name === "criar_conta") {
        if (!/^[A-Za-z0-9_]{3,16}$/.test(tagName)) { warn("O gamertag usa de 3 a 16 letras sem acento, números ou _."); g.input.focus(); return; }
        if (s.input.value.length < 8) { warn("A senha precisa de 8 letras ou números, no mínimo."); s.input.focus(); return; }
      }
      run(name, { gamertag: tagName, senha: s.input.value }, signed);
    };
    put("ENTRAR", [el("p", { textContent: "Com uma conta, moedas, carros, recordes e controles da tela aparecem em qualquer aparelho, e dá para correr com os amigos." }), form([el("div", { className: "linha" }, [g.box, s.box]), el("div", { className: "linha" }, [el("button", { type: "submit", className: "principal", textContent: "ENTRAR" }), button("CRIAR CONTA NOVA", function () { go("criar_conta"); })])], function () { go("entrar"); }),
      card("Primeira vez aqui?", [el("p", { textContent: "Escreva o gamertag e a senha que você quer (8 letras ou números, no mínimo) e toque em Criar conta nova. Anote a senha: o jogo não pede e-mail, então não há como recuperar sozinho." })])]);
  }
  function signed(r) {
    token = r.token || token;
    write("rally.sessao", token);
    if (r.trocar_senha) { me = { gamertag: r.gamertag, admin: r.admin, trocar: true }; show("trocar"); return; }
    enter(r);
    show("salas");
  }
  function enter(r) {
    pending = ""; // pode ser de outra conta; o que faltar desta, o jogo manda de novo
    me = { gamertag: r.gamertag, admin: r.admin, trocar: false, revisao: r.revisao };
    saved = "ok";
    game("AccountIn", r.gamertag + ";" + (r.admin ? 1 : 0) + ";" + r.revisao + ";" + (r.poder ? 1 : 0) + "\n" + (r.dados || ""));
  }

  function change() {
    var forced = me && me.trocar;
    var user = el("input", { type: "text", value: me ? me.gamertag : "", hidden: true }); user.setAttribute("autocomplete", "username");
    var a = secret("Senha atual", "current-password");
    var n = secret("Senha nova", "new-password");
    var r = secret("Repita a senha nova", "new-password");
    put("TROCAR SENHA", [forced ? el("p", { textContent: "Primeira entrada de " + me.gamertag + ": troque a senha para continuar." }) : null,
      form([user, a.box, n.box, r.box, el("div", { className: "linha" }, [el("button", { type: "submit", className: "principal", textContent: "SALVAR SENHA" }), forced ? button("SAIR DA CONTA", logout) : button("VOLTAR", function () { show("conta"); })])], function () {
        if (n.input.value !== r.input.value) { warn("As duas senhas novas estão diferentes."); return; }
        run("trocar_senha", { atual: a.input.value, nova: n.input.value }, function (x) { signed(x); warn("Senha trocada. Os outros aparelhos precisam entrar de novo.", true); });
      })]);
  }
  function account() {
    put("CONTA", [el("p", {}, [tag(me)]), el("p", { textContent: me.admin ? "Administrador: moedas infinitas e comando em todas as salas." : "Moedas, carros, recordes e controles da tela ficam guardados nesta conta e aparecem em qualquer aparelho." }), saveNote(),
      el("div", { className: "linha" }, [button("VOLTAR ÀS SALAS", function () { show("salas"); }, true), button("TROCAR SENHA", function () { show("trocar"); }), button("SAIR DA CONTA", logout), me.admin ? null : button("EXCLUIR CONTA", function () { show("excluir"); })]),
      el("small", {}, [el("a", { href: "https://gulhermerockstar-lab.github.io/rally-car/privacidade.html", target: "_blank", rel: "noopener", textContent: "Política de privacidade" })])]);
  }
  function erase() {
    var s = secret("Senha", "current-password");
    put("EXCLUIR CONTA", [el("p", { textContent: "A conta " + me.gamertag + " será apagada para sempre, com moedas, carros e recordes. Não dá para desfazer." }),
      form([s.box, el("div", { className: "linha" }, [button("VOLTAR", function () { show("conta"); }), el("button", { type: "submit", className: "principal", textContent: "EXCLUIR PARA SEMPRE" })])], function () {
        run("excluir_conta", { senha: s.input.value }, function () {
          pending = ""; token = ""; write("rally.sessao", ""); me = null; room = null;
          clearTimeout(pollTimer);
          endNet();
          game("AccountOut");
          show("entrar");
          warn("Conta excluída.", true);
        });
      })]);
  }
  function logout() {
    // O que mudou agora há pouco sobe antes de a sessão acabar; se não der, o jogo guarda no aparelho para a próxima entrada.
    var old = token, who = me;
    game("SaveNow");
    var left = pending;
    pending = "";
    lastSave.then(function () { return left ? call("salvar", plain ? { token: old, dados: left } : { token: old, dados: left, revisao: who.revisao }) : null; })
      .then(function () { return call("sair", { token: old }); });
    token = ""; write("rally.sessao", ""); me = null; room = null;
    endNet();
    game("AccountOut");
    show("entrar");
  }

  // Mapa só de explorar: não tem corrida.
  function onlyFree(map) { return map === "mundo"; }

  function rooms() {
    var list = el("ul"), m = mapSelect(read("rally.salaMapa") || "mundo"), pub = check("Aparecer na lista de salas", true);
    var create = function (kind) { return function () {
      write("rally.salaMapa", m.input.value);
      run("criar_sala", { mapa: m.input.value, publica: pub.input.checked, carro: player.carro, visual: player.visual, modo: onlyFree(m.input.value) ? "livre" : kind }, joined);
    }; };
    var code = field("Código da sala", { type: "text", maxLength: 5 }, { autocomplete: "off", autocapitalize: "characters", autocorrect: "off", spellcheck: "false" });
    put("SALAS", [el("div", { className: "linha" }, [el("div", {}, [el("p", {}, ["Conta: ", tag(me)]), saveNote()]), button("CONTA E SENHA", function () { show("conta"); })]),
      card("Salas abertas", [list]),
      el("div", { className: "colunas" }, [
        card("Criar sala", [m.box, pub.box, el("div", { className: "linha" }, [button("CORRIDA", create("corrida"), true), button("MAPA ABERTO", create("livre"), true)]),
          el("small", { textContent: "Corrida tem voltas e chegada. No mapa aberto todos dirigem juntos para onde quiserem. A Grande Rota é sempre mapa aberto." })]),
        card("Entrar com código", [form([code.box, el("div", { className: "linha" }, [el("button", { type: "submit", textContent: "ENTRAR NA SALA" })])], function () { if (code.input.value.trim()) join(code.input.value.trim()); else { warn("Escreva o código de 5 letras que o dono da sala passou."); code.input.focus(); } }),
          el("small", { textContent: "O código aparece na tela de quem criou a sala." })])])]);
    list.appendChild(el("li", {}, [el("span", { textContent: "Procurando salas..." })]));
    refreshRooms(list);
  }
  function refreshRooms(list) {
    if (page !== "salas" || !list.isConnected) return;
    call("salas").then(function (r) {
      if (page !== "salas" || !list.isConnected) return;
      if (r.erro === "sessao") { expired(); return; }
      var now = JSON.stringify(r);
      if (now !== list.dataset.visto) {
        list.dataset.visto = now;
        list.textContent = "";
        if (r.erro) list.appendChild(el("li", {}, [el("span", { textContent: r.erro })]));
        else if (!r.salas.length) list.appendChild(el("li", {}, [el("span", { textContent: "Nenhuma sala aberta agora. Crie a sua e passe o código para os amigos." })]));
        else r.salas.forEach(function (s) {
          list.appendChild(el("li", {}, [el("div", {}, [el("span", {}, [el("b", { className: "nome", textContent: "Sala de " + s.dono }), s.admin ? el("b", { className: "selo", textContent: "ADMIN" }) : null]), el("small", { textContent: (MAPS[s.mapa] || s.mapa) + (s.modo === "livre" ? ", mapa aberto, " : ", corrida, ") + s.jogadores + " de 4" + (s.npcs ? " e " + bots(s.npcs) : "") + (s.correndo ? ", dirigindo agora" : "") + (s.publica ? "" : ", fechada") })]),
            seats(s.jogadores),
            el("button", { type: "button", textContent: s.jogadores >= 4 ? "CHEIA" : "ENTRAR", disabled: s.jogadores >= 4, onclick: function () { join(s.codigo); } })]));
        });
      }
      setTimeout(function () { refreshRooms(list); }, 4000);
    });
  }
  function seats(n) { var d = el("span", { className: "lugares", attrs: { "aria-hidden": "true" } }); for (var i = 0; i < 4; i++) d.appendChild(el("i", { className: i < n ? "cheio" : "" })); return d; }
  function copy(code) {
    var done = function () { warn("Código " + code + " copiado. Mande para os amigos.", true); };
    var mark = function () {
      var range = document.createRange(), pick = window.getSelection(), at = $("online-corpo").querySelector(".codigo");
      if (!at) return;
      range.selectNodeContents(at); pick.removeAllRanges(); pick.addRange(range);
      try { if (document.execCommand("copy")) { done(); return; } } catch (e) {}
      warn("Não deu para copiar sozinho. O código é " + code + ".");
    };
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(code).then(done, mark); else mark();
  }
  function join(code) { run("entrar_sala", { codigo: code, carro: player.carro, visual: player.visual }, joined); }
  function joined(r) {
    room = r;
    lastRace = r.corrida; // corrida que já estava em andamento não me puxa
    listen();
    poll(1500);
    show("sala");
  }
  function leftRoom(text) {
    room = null;
    clearTimeout(pollTimer);
    endNet();
    if (page) { show(me ? "salas" : "entrar"); warn(text); }
  }

  function lobby() {
    if (!room) { show("salas"); return; }
    var now = JSON.stringify([room.codigo, room.mapa, room.contato, room.publica, room.modo, room.voltas, room.npcs, room.nivel, room.correndo, room.manda, room.jogadores]);
    if (now === drawn) return;
    drawn = now;
    var order = function (a, v) { return function () { run("mandar", { codigo: room.codigo, acao: a, valor: v === undefined ? null : v }, function (r) { if (r.codigo) { update(r); } else if (r.ok) leftRoom(""); }); }; };
    var gone = room.jogadores.filter(function (p) { return !p.pronto; }).length, people = room.jogadores.length;
    var list = el("ul", {}, room.jogadores.map(function (p) {
      var mine = p.lugar === room.lugar;
      return el("li", { className: mine ? "eu" : "" }, [el("div", {}, [tag(p), el("small", { textContent: (mine ? "Você, " : "") + (CARS[p.carro] || p.carro) + (p.pronto ? "" : ", dirigindo") })]), room.manda && !mine ? button("RETIRAR", order("expulsar", p.gamertag)) : null]);
    }));
    for (var v = people; v < 4; v++) list.appendChild(el("li", { className: "vaga" }, [el("span", { textContent: "Vaga livre" })]));
    var free = room.modo === "livre", most = Math.min(6, MOST - people), rivals = Math.min(room.npcs || 0, most), counts = [];
    for (var n = 0; n <= most; n++) counts.push([n, bots(n)]);
    var set = function (a) { return function (v) { order(a, typeof v === "boolean" ? v ? "1" : "0" : v)(); }; };
    var controls = room.manda ? [el("div", { className: "linha" }, [mapSelect(room.mapa, set("mapa")).box, pick("Modo", onlyFree(room.mapa) ? [["livre", "Mapa aberto"]] : [["corrida", "Corrida"], ["livre", "Mapa aberto"]], room.modo, set("modo")).box, pick("Computador", counts, rivals, set("npcs")).box,
        rivals ? pick("Dificuldade", LEVELS.map(function (t, i) { return [i, t]; }), room.nivel, set("nivel")).box : null,
        free ? null : pick("Voltas", LAPS.map(function (l) { return [l, l === 0 ? "As do mapa" : l === 1 ? "1 volta" : l + " voltas"]; }), room.voltas, set("voltas")).box]),
      el("div", { className: "linha" }, [check("Carros batem uns nos outros", room.contato, set("contato")).box, check("Aparecer na lista de salas", room.publica, set("publica")).box])]
      : [el("p", { textContent: MAPS[room.mapa] + ", " + (free ? "mapa aberto" : "corrida" + (room.voltas ? " de " + room.voltas + (room.voltas > 1 ? " voltas" : " volta") : "")) + ". " + (rivals ? bots(rivals) + " do computador. " : "Só os jogadores. ") + (room.contato ? "Os carros batem uns nos outros." : "Os carros não se tocam.") })];
    if (room.manda && gone) controls.forEach(function (c) { Array.prototype.forEach.call(c.querySelectorAll("select"), function (x) { x.disabled = true; }); });
    var state = gone ? "Ainda tem gente dirigindo. Quando todos voltarem para a sala, dá para começar outra." : people < 2 ? "Falta mais alguém. Passe o código para um amigo." : room.manda ? "" : "Esperando o dono da sala começar.";
    var start = button(free ? "ENTRAR NO MAPA" : "COMEÇAR CORRIDA", order("correr"), true); start.disabled = people < 2 || gone > 0;
    put("SALA", [card("Código para os amigos entrarem", [el("div", { className: "convite" }, [el("div", { className: "codigo", textContent: room.codigo }), button("COPIAR", function () { copy(room.codigo); })]), state ? el("p", { textContent: state }) : null]),
      el("div", { className: "linha" }, [room.manda ? start : null, button("SAIR DA SALA", function () { clearTimeout(pollTimer); call("sair_sala"); leftRoom(""); }), room.manda ? button("FECHAR SALA", order("fechar")) : null]),
      el("div", { className: "colunas" }, [card("Jogadores, " + people + " de 4", [list]), card("Como vai ser", controls)])]);
  }

  // ---------------------------------------------------------------- acompanhar a sala
  var pollTimer = 0, polling = false;
  function poll(ms) { clearTimeout(pollTimer); pollTimer = setTimeout(tick, ms); }
  function tick() {
    if (!room || polling) return;
    polling = true;
    call("sala", { terminada: race ? race.id - 1 : lastRace, carro: player.carro, visual: player.visual }).then(function (r) {
      polling = false;
      if (!room) return;
      if (r.erro === "sessao") { expired(); return; }
      if (r.erro === "fora") { if (race) { race = null; game("OnlineEnd"); } leftRoom("Você não está mais nessa sala."); return; }
      if (!r.erro) update(r);
      if (room) poll(race ? 6000 : 1500);
    });
  }
  function update(r) {
    var changed = room && r.chave !== room.chave;
    room = r;
    if (changed) listen();
    var mine = r.jogadores.filter(function (p) { return p.lugar === r.lugar; })[0];
    if (!race && r.corrida > lastRace && mine && !mine.pronto && r.participantes.some(function (p) { return p.lugar === r.lugar; })) { begin(r); return; }
    if (page === "sala") lobby();
  }

  // ---------------------------------------------------------------- canal da sala (Supabase Realtime)
  var socket = null, topic = "", ref = 0, beat = 0, retry = 0, joinedTopic = false;
  function listen() {
    var want = "realtime:sala-" + room.codigo + "-" + room.chave;
    if (socket && topic === want) return;
    hang();
    topic = want;
    connect();
  }
  function connect() {
    if (!topic) return;
    var mine = topic, s;
    try { s = socket = new WebSocket(base.replace(/^http/, "ws") + "/realtime/v1/websocket?apikey=" + encodeURIComponent(key) + "&vsn=1.0.0"); } catch (e) { return; }
    s.onopen = function () {
      frame("phx_join", { config: { broadcast: { self: false, ack: false }, presence: { key: "" }, postgres_changes: [], private: false } });
      clearInterval(beat);
      beat = setInterval(function () { if (s.readyState === 1) s.send(JSON.stringify({ topic: "phoenix", event: "heartbeat", payload: {}, ref: String(++ref) })); }, 25000);
    };
    s.onmessage = function (e) {
      var m;
      try { m = JSON.parse(e.data); } catch (x) { return; }
      if (s !== socket || m.topic !== mine) return;
      if (m.event === "phx_reply" && m.payload && m.payload.status === "ok") { if (!joinedTopic) { joinedTopic = true; retry = 0; step(); } }
      else if (m.event === "phx_reply" && m.payload && m.payload.status === "error") console.warn("Rally Car online: canal recusado", JSON.stringify(m.payload.response));
      else if (m.event === "phx_error" || m.event === "phx_close") s.close();
      else if (m.event === "broadcast" && m.payload && m.payload.payload) heard(m.payload.payload);
    };
    s.onclose = function () {
      if (s !== socket) return;
      joinedTopic = false; clearInterval(beat); socket = null;
      setTimeout(function () { if (!socket && topic === mine) connect(); }, Math.min(8000, 500 * Math.pow(2, retry++)));
    };
  }
  function frame(event, payload) { if (socket && socket.readyState === 1) socket.send(JSON.stringify({ topic: topic, event: event, payload: payload, ref: String(++ref) })); }
  function say(o) {
    if (!race || !joinedTopic) return;
    o.de = race.me; o.c = race.id;
    frame("broadcast", { type: "broadcast", event: "m", payload: o });
  }
  function hang() { var s = socket; socket = null; topic = ""; joinedTopic = false; clearInterval(beat); if (s) s.close(); }

  // ---------------------------------------------------------------- corrida
  function begin(r) {
    lastRace = r.corrida;
    race = { id: r.corrida, me: r.lugar, others: {}, loaded: false, went: false, readyAt: 0, timer: 0, sent: 0 };
    r.participantes.forEach(function (p) { if (p.lugar !== r.lugar) race.others[p.lugar] = { ready: false, pc: null, ch: null, tries: 0, since: 0, queue: [] }; });
    // Som e tela cheia continuam liberados pelo toque anterior; aqui só escondemos o painel.
    if (page) { page = ""; $("online").hidden = true; if (document.activeElement) document.activeElement.blur(); $("unity-canvas").focus(); }
    var people = r.participantes.length;
    game("OnlineStart", [r.mapa, r.lugar, r.contato ? 1 : 0, r.modo || "corrida", r.voltas || 0, Math.min(r.npcs || 0, MOST - people), r.nivel === undefined ? 1 : r.nivel, seed(r.codigo + r.corrida)].join(";") + "\n" + r.participantes.map(function (p) { return [p.lugar, p.gamertag, p.carro, p.visual].join(";"); }).join("\n"));
    race.timer = setInterval(step, 1000);
    poll(6000);
    step();
  }
  // Número igual em todos os aparelhos: com ele cada um sorteia os mesmos adversários.
  function seed(text) { var h = 7; for (var i = 0; i < text.length; i++) h = (h * 31 + text.charCodeAt(i)) % 2147483647; return h; }
  function step() {
    if (!race) return;
    var now = Date.now(), slots = Object.keys(race.others).map(Number);
    if (race.loaded && !race.went) {
      say({ t: "pronto" });
      var leader = slots.every(function (s) { return s > race.me; }), all = slots.every(function (s) { return race.others[s].ready; });
      // Quem não carregar em 25 s larga atrasado. Se o aparelho que dá a largada sumir, cada um larga sozinho.
      if (!slots.length || leader && (all || now - race.readyAt > 25000)) { say({ t: "go" }); go(); }
      else if (now - race.readyAt > 35000) go();
    }
    // O jogador de lugar maior pede a ligação direta e o de lugar menor oferece.
    slots.forEach(function (s) {
      var o = race.others[s];
      if (joinedTopic && s < race.me && !(o.ch && o.ch.readyState === "open") && o.tries < 6 && now - o.since > 5000 && window.RTCPeerConnection) { o.since = now; o.tries++; say({ t: "quero", para: s }); }
    });
  }
  function go() { if (race && !race.went) { race.went = true; game("OnlineGo"); } }
  function heard(m) {
    if (!race || m.c !== race.id || !race.others[m.de]) return;
    var o = race.others[m.de];
    if (m.t === "p") game("OnlineState", m.de + ":" + m.d);
    else if (m.t === "pronto") { o.ready = true; if (race.went) say({ t: "go" }); else allReady(); }
    else if (m.t === "go") { if (race.loaded) go(); else race.early = true; }
    else if (m.t === "chegou") { var who = m.s === undefined ? m.de : m.s | 0; if (who === m.de || who > 3 && who < 12) game("OnlineFinish", who + ";" + (m.v | 0)); }
    else if (m.t === "saiu") { drop(m.de); }
    else if (m.t === "explodir") { if (mighty(m.de)) game("OnlineBoom", m.s | 0); }
    else if (m.para === race.me) signal(m, o);
  }
  // Só vale o pedido de quem tem esse poder no banco.
  function mighty(slot) { return !!room && (room.jogadores || []).some(function (p) { return p.lugar === slot && p.poder; }); }
  // Largada assim que o último avisa, sem esperar o próximo segundo.
  function allReady() {
    var slots = Object.keys(race.others).map(Number);
    if (race.loaded && slots.every(function (s) { return s > race.me && race.others[s].ready; })) { say({ t: "go" }); go(); }
  }
  function drop(slot) {
    var o = race && race.others[slot];
    if (!o) return;
    if (o.pc) o.pc.close();
    delete race.others[slot];
    game("OnlineLeft", slot);
  }

  // ---------------------------------------------------------------- ligação direta (WebRTC)
  function peer(slot, o) {
    if (o.pc) o.pc.close();
    var pc = o.pc = new RTCPeerConnection({ iceServers: ICE });
    o.ch = null; o.queue = [];
    pc.onicecandidate = function (e) { if (e.candidate && o.pc === pc) say({ t: "ice", para: slot, i: o.id, d: e.candidate.toJSON() }); };
    pc.ondatachannel = function (e) { wire(slot, o, e.channel); };
    return pc;
  }
  function wire(slot, o, ch) { o.ch = ch; ch.onmessage = function (e) { if (typeof e.data === "string" && e.data.length < 1500 && race && race.others[slot] === o) game("OnlineState", slot + ":" + e.data); }; }
  function signal(m, o) {
    var pc, slot = m.de, failed = function (e) { console.warn("Rally Car online: ligação direta falhou (" + e.message + ")"); };
    if (m.t === "quero") {
      if (!window.RTCPeerConnection) return;
      o.id = Date.now();
      pc = peer(slot, o);
      wire(slot, o, pc.createDataChannel("p", { ordered: false, maxRetransmits: 0 }));
      pc.createOffer().then(function (d) { return pc.setLocalDescription(d); }).then(function () { say({ t: "oferta", para: slot, i: o.id, d: pc.localDescription.sdp }); }).catch(failed);
    } else if (m.t === "oferta") {
      o.id = m.i;
      pc = peer(slot, o);
      pc.setRemoteDescription({ type: "offer", sdp: m.d }).then(function () { flush(o, pc); return pc.createAnswer(); }).then(function (d) { return pc.setLocalDescription(d); }).then(function () { say({ t: "resposta", para: slot, i: o.id, d: pc.localDescription.sdp }); }).catch(failed);
    } else if (!o.pc || m.i !== o.id) return;
    else if (m.t === "resposta") { pc = o.pc; pc.setRemoteDescription({ type: "answer", sdp: m.d }).then(function () { flush(o, pc); }).catch(failed); }
    else if (m.t === "ice") { if (o.pc.remoteDescription) o.pc.addIceCandidate(m.d).catch(function () {}); else o.queue.push(m.d); }
  }
  function flush(o, pc) { o.queue.splice(0).forEach(function (c) { pc.addIceCandidate(c).catch(function () {}); }); }

  function endRace() {
    if (!race) return;
    clearInterval(race.timer);
    Object.keys(race.others).forEach(function (s) { if (race.others[s].pc) race.others[s].pc.close(); });
    race = null;
  }
  function endNet() { endRace(); hang(); }

  // ---------------------------------------------------------------- gravação do progresso
  var pending = "", saving = false, asked = 0, plain = false, lastSave = Promise.resolve(), saved = "ok";
  var SAVED = { ok: "Tudo salvo na conta", salvando: "Salvando na conta...", rede: "Sem internet. O jogo salva na conta quando ela voltar.", erro: "O último progresso não foi aceito pela conta." };
  function saveNote() { return el("p", { className: "situacao " + saved, textContent: SAVED[saved], attrs: { role: "status" } }); }
  function note(now) {
    saved = now;
    Array.prototype.forEach.call($("online-corpo").querySelectorAll(".situacao"), function (p) { p.className = "situacao " + now; p.textContent = SAVED[now]; });
  }
  function flushSave() {
    if (!pending || saving || !token || !me || me.trocar) return;
    var data = pending, number = asked, who = me, args = { dados: data };
    // A revisão impede gravar por cima do que outro aparelho salvou; um banco ainda sem ela responde 404.
    if (!plain) args.revisao = me.revisao;
    pending = ""; saving = true;
    note("salvando");
    lastSave = call("salvar", args).then(function (r) {
      saving = false;
      if (!r.erro && !r.conflito && r.revisao !== undefined) who.revisao = r.revisao;
      if (me !== who) { flushSave(); return; } // saiu ou trocou de conta no meio
      if (r.erro === "sessao") { expired(); return; }
      if (r.codigo === 404 && !plain) { plain = true; if (!pending) pending = data; flushSave(); return; }
      if (r.rede) { if (!pending) pending = data; note("rede"); setTimeout(flushSave, 10000); return; }
      // Recusado pelo banco: avisa e guarda; a próxima gravação do jogo tenta de novo.
      if (r.erro) { if (!pending) pending = data; note("erro"); warn("O progresso não foi salvo na conta: " + r.erro); return; }
      if (r.conflito) { enter(r); return; } // o jogo junta os dois e grava de novo
      if (r.revisao !== undefined) game("AccountSaved", r.revisao + ";" + number);
      if (pending) flushSave(); else note("ok");
    });
  }

  // ---------------------------------------------------------------- ligação com o jogo
  function car(line) { var p = String(line).split(";"); if (p.length > 1) player = { carro: p[0], visual: p[1] }; }
  window.rallyOnline = {
    abrir: function (line) {
      car(line);
      if (!ready) { show("desligado"); return; }
      if (!me) { show("entrar"); if (token) restore(true); return; }
      if (me.trocar) { show("trocar"); return; }
      if (room) { show("sala"); poll(0); return; }
      show("salas");
    },
    salvar: function (data) { asked++; if (!me) return; pending = data; flushSave(); },
    evento: function (text) {
      var p = text.split(";");
      if (p[0] === "carro") car(p.slice(1).join(";"));
      if (p[0] === "nomes") p.slice(1).forEach(function (s) { var cut = s.indexOf("="); if (cut > 0) CARS[s.slice(0, cut)] = s.slice(cut + 1); });
      if (!race) return;
      if (p[0] === "pronto") { race.loaded = true; race.readyAt = Date.now(); if (race.early) go(); step(); }
      else if (p[0] === "chegou") { var tell = function () { var m = { t: "chegou", v: +p[1] }; if (p.length > 2) m.s = +p[2]; say(m); }; tell(); setTimeout(tell, 1500); setTimeout(tell, 4000); }
      else if (p[0] === "explodir") say({ t: "explodir", s: +p[1] });
      else if (p[0] === "saiu") { say({ t: "saiu" }); endRace(); poll(0); }
    },
    estado: function (text) {
      if (!race) return;
      var relay = false;
      for (var s in race.others) {
        var ch = race.others[s].ch;
        if (ch && ch.readyState === "open") { if (ch.bufferedAmount < 4000) try { ch.send(text); } catch (e) {} } else relay = true;
      }
      var now = Date.now();
      if (relay && now - race.sent > 220) { race.sent = now; say({ t: "p", d: text }); }
    },
    jogoPronto: function () { if (ready && token && !me) restore(false); },
    situacao: function () { return { conta: me, sala: room && room.codigo, corrida: race && { largou: race.went, ligacoes: Object.keys(race.others).map(function (s) { var c = race.others[s].ch; return s + ":" + (c ? c.readyState : "canal"); }) } }; }
  };
  // Sessão guardada no aparelho: entra sozinho ao abrir o jogo.
  var again = 0;
  function restore(visible) {
    clearTimeout(again);
    if (visible) busy(true);
    call("minha_conta").then(function (r) {
      if (visible) busy(false);
      if (me) return;
      if (r.erro === "sessao") { expired(); return; }
      if (r.erro) { if (page === "entrar") warn(r.erro); if (r.rede) { clearTimeout(again); again = setTimeout(function () { if (token && !me) restore(false); }, 15000); } return; }
      if (r.trocar_senha) me = { gamertag: r.gamertag, admin: r.admin, trocar: true }; else enter(r);
      if (page === "entrar") show(me.trocar ? "trocar" : "salas");
    });
  }

  $("online-fechar").addEventListener("click", close);
  // O jogo escuta o teclado na janela inteira: com o painel aberto, as teclas ficam só no painel.
  ["keydown", "keyup", "keypress"].forEach(function (n) {
    window.addEventListener(n, function (e) {
      if (!page) return;
      if (n === "keydown" && e.key === "Escape") close();
      e.stopImmediatePropagation();
    }, true);
  });
  window.addEventListener("pagehide", function () { if (room) { say({ t: "saiu" }); call("sair_sala"); } });
  window.addEventListener("online", function () { if (ready && token && !me) restore(false); else flushSave(); });
  // Com o celular deitado, o teclado cobre metade da tela: o campo em uso rola para a parte que sobrou.
  function seeField() { setTimeout(function () { var f = document.activeElement; if (page && f && /^(INPUT|SELECT)$/.test(f.tagName) && f.scrollIntoView) f.scrollIntoView({ block: "center" }); }, 120); }
  window.addEventListener("resize", seeField);
  if (window.visualViewport) window.visualViewport.addEventListener("resize", seeField);
  // Página escondida ou fechando: o jogo entrega na hora o que ia juntar por mais alguns segundos.
  ["visibilitychange", "pagehide"].forEach(function (n) { (n === "pagehide" ? window : document).addEventListener(n, function () { if (me && (n === "pagehide" || document.hidden)) game("SaveNow"); }); });
})();
