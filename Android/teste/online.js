// Uma pessoa no aplicativo (emulador) e outra no navegador, na mesma sala. As duas contas são criadas e excluídas aqui.
const { chromium, _android } = require("playwright"), { execSync } = require("child_process"), crypto = require("crypto");
const SITE = process.env.SITE || "https://gulhermerockstar-lab.github.io/rally-car/";
const shot = (n) => { try { execSync(`adb exec-out screencap -p > fotos/${n}.png`); } catch (e) {} };
const wait = (ms) => new Promise((r) => setTimeout(r, ms));
const CAR = "compacto;0,0,0,0,0,0,0,0,0,0";
// O teclado cobre os botões: com ele aberto, foto do campo em uso; depois fecha, como a pessoa faz.
const hide = async (p, n) => { if (n) { await wait(3000); shot(n); } await p.evaluate(() => document.activeElement && document.activeElement.blur()); await wait(2500); };
async function sign(p, name, pass) {
  await p.evaluate((c) => window.rallyOnline.abrir(c), CAR);
  await wait(1500);
  await p.locator("#online-corpo input[type=text]").first().fill(name);
  await p.locator("#online-corpo input[type=password]").first().fill(pass);
  await hide(p, name.startsWith("andr") && "teclado");
  await p.locator("text=CRIAR CONTA NOVA").first().click({ timeout: 120000 });
  await p.waitForFunction(() => document.getElementById("online-titulo").textContent === "SALAS", null, { timeout: 120000 });
}
async function erase(p, pass, who) {
  try {
    await p.evaluate((c) => window.rallyOnline.abrir(c), CAR);
    await wait(1500);
    const out = p.locator("text=SAIR DA SALA");
    if (await out.count()) { await out.first().click({ timeout: 120000 }); await wait(2000); }
    await p.locator("text=CONTA E SENHA").first().click({ timeout: 120000 });
    await p.locator("text=EXCLUIR CONTA").first().click({ timeout: 120000 });
    await p.locator("#online-corpo input[type=password]").first().fill(pass); await hide(p);
    await p.locator("text=EXCLUIR PARA SEMPRE").first().click({ timeout: 120000 });
    await p.waitForFunction(() => /Conta excluída/.test(document.getElementById("online-aviso").textContent), null, { timeout: 90000 });
    console.log(who + ": conta de teste excluída");
  } catch (e) { console.log(who + ": não excluiu a conta: " + e.message.split("\n")[0]); process.exitCode = 1; }
}
(async () => {
  // O celular virtual é muito lento: prazos folgados.
  const pass = crypto.randomBytes(9).toString("hex"), id = crypto.randomBytes(3).toString("hex");
  const [device] = await _android.devices();
  const view = await device.webView({ pkg: "com.rallycar.game" }), app = await view.page();
  console.log("página interna:", app.url());
  const b = await chromium.launch({ args: ["--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader"] });
  const web = await b.newPage({ viewport: { width: 480, height: 270 } });
  web.on("console", (m) => /Rally Car online/.test(m.text()) && console.log("navegador:", m.text()));
  await web.goto(SITE);
  await web.waitForSelector("#jogar:not([hidden])", { timeout: 240000 });
  await web.click("#jogar");
  await sign(app, "andr" + id, pass); shot("online1");
  await sign(web, "nav" + id, pass);
  try {
    await web.locator("#online-corpo select").first().selectOption("neve");
    await web.locator("#online-corpo button", { hasText: /^CORRIDA$/ }).click();
    await web.waitForSelector(".codigo", { timeout: 90000 });
    const code = (await web.locator(".codigo").textContent()).trim();
    console.log("sala", code);
    await app.locator("#online-corpo input[type=text]").last().fill(code); await hide(app);
    await app.locator("text=ENTRAR NA SALA").first().dispatchEvent("click"); // clique direto: o WebView do Android 11 não deixa simular o dedo aqui
    await app.waitForSelector(".codigo", { timeout: 90000 }); await wait(2500); shot("online2");
    await web.locator("text=COMEÇAR CORRIDA").click({ timeout: 120000 });
    const went = (p) => p.waitForFunction(() => { const s = window.rallyOnline.situacao(); return s.corrida && s.corrida.largou; }, null, { timeout: 240000 });
    await Promise.all([went(app), went(web)]);
    console.log("os dois largaram");
    // O aplicativo precisa estar recebendo as posições de quem joga no navegador, e o contrário.
    // O celular virtual faz cerca de 1 quadro por segundo: conta até os dois receberem, por no máximo 3 minutos.
    const count = (p) => p.evaluate(() => new Promise((r) => { let n = 0; const t = Date.now(), i = window.rallyInstance, old = i.SendMessage; i.SendMessage = function (a, m) { if (m === "OnlineState") n++; return old.apply(i, arguments); }; const c = setInterval(() => { if (n < 5 && Date.now() - t < 180000) return; clearInterval(c); i.SendMessage = old; r(n); }, 500); }));
    shot("corrida1");
    const [a, w] = await Promise.all([count(app), count(web)]);
    shot("corrida2");
    const how = await app.evaluate(() => JSON.stringify(window.rallyOnline.situacao().corrida));
    console.log(`aplicativo recebeu ${a} posições, navegador recebeu ${w}; ${how}`);
    await web.screenshot({ path: "fotos/navegador.png" });
    if (!a || !w) process.exitCode = 1;
  } catch (e) { console.log("FALHOU:", e.message.slice(0, 600)); shot("falha"); await web.screenshot({ path: "fotos/navegador-falha.png" }).catch(() => {}); process.exitCode = 1; }
  for (const p of [app, web]) await p.evaluate(() => window.rallyOnline.evento("saiu"));
  await erase(app, pass, "aplicativo"); await erase(web, pass, "navegador"); shot("conta-excluida");
  await b.close(); await device.close();
  process.exit(process.exitCode || 0);
})().catch((e) => { console.log("FALHOU:", e.message.slice(0, 900)); process.exit(1); });
