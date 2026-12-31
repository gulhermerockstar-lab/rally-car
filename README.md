# Rally Car

Rally na neve em 3D, feito na **Unity 6 com URP**, para jogar no navegador do celular (deitado) e do computador. São 2 voltas contra 3 carros, com câmbio automático ou manual, acelerador regulável e freio de mão para drift.

Tudo é gerado por código: pista, floresta, montanhas, carro, texturas, céu e sons. O único arquivo externo é a fonte Saira Condensed (licença livre OFL, em `Assets/RallyCar/Fontes`).

## Abrir na Unity

1. Instale o [Unity Hub](https://unity.com/download) e, por ele, a versão **6000.0.69f1**. Marque o módulo **Web Build Support** na instalação.
2. No Hub: **Add > Add project from disk** e escolha esta pasta.
3. Na primeira abertura o projeto monta a cena sozinho (leva alguns minutos). Se não montar, use o menu **Rally Car > Montar cena**.
4. Aperte **Play**.

O menu **Rally Car > Montar cena** recria `Assets/RallyCar/Cenas/RallyCar.unity` e a pasta `Assets/RallyCar/Gerados`. Mudanças feitas à mão nesses dois lugares são perdidas ao usar o menu de novo.

## Gerar a versão Web

Menu **Rally Car > Gerar versão Web**. O jogo sai em `Build/Web`. A primeira vez é demorada, porque a Unity compila todo o código e os shaders.

Para testar no computador (abrir o arquivo direto não funciona, precisa de um servidor):

```bash
cd Build/Web
python3 -m http.server 8000
```

Depois abra `http://localhost:8000`.

## Publicar e abrir no celular

### itch.io (mais simples)

1. Entre na pasta `Build/Web`, selecione tudo e compacte em um `.zip`. O `index.html` precisa ficar na raiz do zip.
2. No [itch.io](https://itch.io), crie um projeto com **Kind of project: HTML** e envie o zip.
3. Marque **This file will be played in the browser**, **Mobile friendly** com orientação **Landscape** e **Fullscreen button**.
4. Salve, publique e abra o link no celular.

### GitHub Pages, gerando pelo GitHub

O arquivo `.github/workflows/web.yml` gera e publica o jogo nos servidores do GitHub. Ele usa a sua licença da Unity (a Personal gratuita serve), que precisa ser ativada uma vez em um computador:

1. Instale o Unity Hub, entre na sua conta e ative a licença em **Preferences > Licenses**.
2. Ache o arquivo `Unity_lic.ulf`:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - Mac: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
3. No GitHub, abra **Settings > Secrets and variables > Actions** deste repositório e crie três segredos:
   - `UNITY_LICENSE`: o conteúdo inteiro do arquivo `.ulf`
   - `UNITY_EMAIL`: e-mail da conta Unity
   - `UNITY_PASSWORD`: senha da conta Unity
4. Em **Settings > Pages**, escolha **Source: GitHub Actions**. Em repositório privado o Pages exige plano pago.
5. Vá em **Actions > Versão Web > Run workflow**. O botão só aparece quando o arquivo está no branch principal.
6. No fim, o endereço do jogo aparece na própria execução. Também dá para baixar `rally-car-web` e enviar ao itch.io.

Os segredos são usados pela ação de terceiros [GameCI](https://game.ci), que é quem abre a Unity no servidor. Se não quiser entregar sua senha a ela, gere no computador e use o itch.io.

### No celular

- **Android (Chrome):** abra o link, toque em **JOGAR** e vire o celular. O jogo entra em tela cheia e trava na horizontal.
- **iPhone (Safari):** o iPhone não deixa um site entrar em tela cheia. Toque em **Compartilhar > Adicionar à Tela de Início** e abra pelo ícone.

O site precisa ser `https://`. Itch.io e GitHub Pages já são.

## Controles

| Ação | Teclado | Controle | Tela |
|---|---|---|---|
| Acelerar e frear | W / S ou setas | Gatilhos | Barra ACELERA (altura do dedo = força) e FREIO |
| Limitar o acelerador | Z / X | Pressão no gatilho | Altura do dedo |
| Virar | A / D ou setas | Analógico esquerdo | Volante |
| Freio de mão | Espaço | A / ✕ | FREIO DE MÃO |
| Subir e descer marcha (manual) | E / Q | RB / LB | + / – |
| Automático ou manual | T | Direcional para cima | Menu ou pausa |
| Câmera | C | Y / △ | CÂMERA |
| Voltar à pista | R | Select | PISTA |
| Pausar | Esc ou P | Start | PAUSA |

No automático, segurar o freio com o carro parado engata a ré.

**Drift:** entre na curva a uns 80 km/h, vire, puxe o freio de mão por meio segundo e solte. Controle o resto com o acelerador e o volante para o lado contrário.

## Os 12 itens de realismo

| Item | Como foi feito | No celular fraco (Baixa) |
|---|---|---|
| 1. Procedural noise | Relevo e textura de neve gerados por ruído | Igual |
| 2. Normal maps | Rastros de pneu e neve com mapa de normais | Rastros iguais |
| 3. Roughness map | Gelo liso e brilhante, borracha fosca | Igual |
| 4. Ambient occlusion | Sombra de contato e oclusão nas malhas; SSAO na Alta | Sem SSAO |
| 5. HDRI sky | Panorama HDR de fim de tarde calculado por código | Igual |
| 6. Soft shadows | Sombras suaves da floresta, 1 a 4 cascatas | Mais curtas |
| 7. Planar reflection | Segunda câmera espelhada no lago | Reflexo só do céu |
| 8. Subsurface scattering | Luz azulada que atravessa a neve | Versão simples |
| 9. Particles | Neve em cada roda e flocos em dois tamanhos 1:2 | Menos partículas |
| 10. Volumetric light | Fachos com neve passando dentro | Desligado |
| 11. Motion blur | Só na Alta; nas outras, flocos esticados e campo de visão | Desligado |
| 12. Color grade | Tonemapping, tom dividido, vinheta, bloom e grão | Sem bloom e grão |

A qualidade é escolhida pelo tipo de aparelho e pode ser trocada no menu. Se o jogo ficar abaixo de 30 FPS no celular, ele reduz a resolução e, no modo automático, o nível.

## Onde ajustar

| O quê | Arquivo em `Assets/RallyCar` |
|---|---|
| Aderência, freios, direção, drift | `Scripts/Jogo/CarController.cs` |
| Marchas e torque | `Scripts/Nucleo/Drivetrain.cs` |
| Suspensão e curvas dos pneus | `Editor/SceneBuilder.cs`, função `Wheel` |
| Traçado, saltos e gelo | `Scripts/Nucleo/TrackLayout.cs` |
| Dificuldade dos adversários e voltas | `Scripts/Jogo/RaceManager.cs` (`Skill`, `Laps`) |
| Níveis de qualidade | `Editor/PipelineFactory.cs` e `Scripts/Jogo/GraphicsQuality.cs` |
| Cores e efeitos de cinema | `Editor/AssetFactory.cs`, função `Grade` |
| Página do navegador | `Assets/WebGLTemplates/RallyCar` |

Depois de mudar algo na pasta `Editor`, use **Rally Car > Montar cena**.

## A pasta `web/`

É a versão anterior do jogo em JavaScript (three.js). Não usa a Unity e não recebe as mudanças daqui.
