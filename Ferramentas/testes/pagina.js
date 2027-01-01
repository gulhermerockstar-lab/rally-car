// Gravação da conta em online.js, sem navegador: página, jogo e banco de mentira. Uso: node pagina.js (rodar.sh chama sozinho).
"use strict";
const fs = require("fs"), path = require("path"), vm = require("vm"), assert = require("assert");
const source = fs.readFileSync(path.join(__dirname, "../../Assets/WebGLTemplates/RallyCar/online.js"), "utf8");
const wait = ms => new Promise(r => setTimeout(r, ms));

function open(options) {
  const world = { bank: { data: "rally.moedas=1", revision: 5 }, calls: [], game: [], down: false, slow: 0, events: {}, asked: 0, last: "" };
  const element = () => new Proxy(function () {}, { get: (t, k) => k in t ? t[k] : k === "querySelectorAll" ? () => [] : k === "dataset" ? (t.dataset = {}) : k === "value" ? "" : typeof k === "string" ? (t[k] = k === "hidden" || k === "textContent" ? "" : element()) : undefined, set: (t, k, v) => { t[k] = v; return true; }, apply: () => element() });
  const elements = {}, listen = n => (e, f) => { (world.events[n + e] = world.events[n + e] || []).push(f); };
  const document = { getElementById: id => elements[id] = elements[id] || element(), createElement: element, createTextNode: element, addEventListener: listen("d:"), hidden: false, activeElement: null };
  const window = { rallyServidor: { url: "http://banco", chave: "x" }, addEventListener: listen("w:"), scrollTo() {},
    // O jogo: responde a SaveNow na hora, como o SendMessage de verdade.
    rallyInstance: { SendMessage(who, method, text) { world.game.push([method, text]); if (world.react) world.react(method, text); } } };
  const fetch = async (url, o) => {
    const name = url.split("rally_")[1], a = JSON.parse(o.body), answer = (x, status) => ({ ok: !status, status: status || 200, json: async () => x });
    world.calls.push([name, a, o.keepalive]);
    if (world.slow) await wait(world.slow);
    if (world.down) throw new Error("sem rede");
    const all = { gamertag: "ana", admin: false, poder: false, revisao: world.bank.revision, dados: world.bank.data, token: "t" };
    if (name === "minha_conta") return answer(all);
    if (name !== "salvar") return answer({ ok: true });
    if (options.old && "p_revisao" in a) return answer({ code: "PGRST202" }, 404);
    if (a.p_token !== "t") return answer({ erro: "sessao" });
    if (a.p_revisao !== undefined && a.p_revisao !== world.bank.revision) return answer(Object.assign(all, { conflito: true }));
    world.bank.data = a.p_dados;
    return answer({ revisao: ++world.bank.revision });
  };
  const store = { "rally.sessao": "t" };
  vm.runInNewContext(source, { window, document, fetch, console: { warn() {} }, localStorage: { getItem: k => store[k] || null, setItem: (k, v) => { store[k] = v; }, removeItem: k => { delete store[k]; } }, setTimeout: (f, ms) => setTimeout(f, ms >= 1000 ? 30 : ms), clearTimeout, setInterval, clearInterval, WebSocket: function () {} });
  world.page = window.rallyOnline;
  world.save = text => { world.asked++; world.page.salvar(text); };
  world.fire = n => (world.events[n] || []).forEach(f => f({}));
  world.saved = () => world.game.filter(g => g[0] === "AccountSaved").map(g => g[1]);
  return world;
}

(async () => {
  for (const old of [false, true]) {
    const w = open({ old }), name = old ? "banco antigo: " : "banco novo: ";
    w.page.jogoPronto(); await wait(5);
    assert(w.game.some(g => g[0] === "AccountIn" && g[1].startsWith("ana;0;5;0\n")), name + "não entrou sozinho");
    w.save("rally.moedas=2"); await wait(10);
    assert.strictEqual(w.bank.data, "rally.moedas=2", name + "não gravou");
    assert.strictEqual(w.saved().join(), "6;1", name + "resposta da gravação");
    assert(w.calls.filter(c => c[0] === "salvar").every(c => c[2]), "a gravação não sobrevive ao fechar a página");
    // Dois pedidos seguidos: a confirmação do primeiro não pode valer pelo segundo.
    w.slow = 5; w.save("rally.moedas=3"); w.save("rally.moedas=4"); w.save("rally.moedas=5"); await wait(40); w.slow = 0;
    assert.strictEqual(w.saved().slice(1).join(), "7;2,8;4", name + "pedidos seguidos: " + w.saved());
    assert.strictEqual(w.bank.data, "rally.moedas=5", name + "ficou um pedido velho");
    // Sem internet: tenta de novo sozinho.
    w.down = true; w.save("rally.moedas=6"); await wait(15); w.down = false; await wait(60);
    assert.strictEqual(w.bank.data, "rally.moedas=6", name + "não tentou de novo");
    // Outro aparelho gravou no meio: o jogo recebe a conta atual e manda as duas juntas.
    if (!old) {
      w.react = (m, t) => { if (m === "AccountIn") { assert(t.includes("rally.moedas=99")); w.save("rally.moedas=105"); } };
      w.bank.data = "rally.moedas=99"; w.bank.revision += 3;
      w.save("rally.moedas=12"); await wait(20);
      assert.strictEqual(w.bank.data, "rally.moedas=105", "gravou por cima do outro aparelho: " + w.bank.data);
    }
    // Página escondida, e saída da conta: o que esperava no jogo sobe antes.
    w.react = m => { if (m === "SaveNow") w.save("rally.moedas=200"); };
    w.fire("w:pagehide"); await wait(5);
    assert.strictEqual(w.bank.data, "rally.moedas=200", name + "fechar a página perdeu a última mudança");
  }
  // Abriu sem internet: entra na conta quando ela volta.
  const w = open({});
  w.down = true; w.page.jogoPronto(); await wait(10); w.down = false; await wait(60);
  assert(w.game.some(g => g[0] === "AccountIn"), "não entrou quando a internet voltou");
  console.log("ok     Página: gravação da conta");
  process.exit(0);
})().catch(e => { console.log("FALHOU Página: " + e.message); process.exit(1); });
