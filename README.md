# Rally Car

Rally em 3D para um jogador ou até 4 pela internet, feito na **Unity 6 com URP**, para jogar no navegador do celular (deitado) e do computador. São 21 carros, 9 mapas (um deles é um mundo aberto) e corridas de até 8 carros (ou passeio sem corrida), com câmbio automático ou manual, acelerador regulável e freio de mão para drift. Moedas, carros e recordes ficam salvos no próprio aparelho ou, com o modo online ligado, na conta do jogador.

Pistas, cidade, carros e sons são gerados por código. Vêm de fora: um dos carros (`Assets/RallyCar/Resources`, autor em [CREDITOS.md](CREDITOS.md)), os céus (`Assets/StreamingAssets/Ceus`) e os detalhes de chão, rocha, parede e folhagem (`Assets/RallyCar/Fotos`; a folhagem é montada por `Ferramentas/folhagem.py`), feitos com fotos do [Poly Haven](https://polyhaven.com) de licença livre CC0, e a fonte Saira Condensed (licença livre OFL, em `Assets/RallyCar/Fontes`).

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

O arquivo `.github/workflows/web.yml` gera e publica o jogo nos servidores do GitHub. Dá para fazer tudo pelo celular, sem instalar a Unity:

1. Crie uma conta gratuita em [id.unity.com](https://id.unity.com) com e-mail e senha e confirme o e-mail. Entrar com Google ou Apple não serve: a conta precisa ter senha própria.
2. No GitHub, abra **Settings > Secrets and variables > Actions** deste repositório e crie dois segredos:
   - `UNITY_EMAIL`: e-mail da conta Unity
   - `UNITY_PASSWORD`: senha da conta Unity
3. Em **Settings > Pages**, escolha **Source: GitHub Actions**. Em repositório privado o Pages exige plano pago.
4. Vá em **Actions > Versão Web > Run workflow**. O botão só aparece quando o arquivo está no branch principal.
5. No fim, o endereço do jogo aparece na própria execução. Também dá para baixar `rally-car-web-…` e enviar ao itch.io.

Quando o jogo não mudou desde um build já feito, a Unity nem abre: o fluxo reaproveita esse build, troca só os arquivos da página (`js`, `css`, músicas, `servidor.js`) e publica em cerca de um minuto. Para obrigar a gerar de novo, marque **Gerar de novo com a Unity**.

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
| Virar | A / D ou setas | Analógico esquerdo | Volante, setas ou inclinar o celular (Opções > Controles) |
| Freio de mão | Espaço | A / ✕ | FREIO DE MÃO |
| Subir e descer marcha (manual) | E / Q | RB / LB | + / – |
| Automático ou manual | T | Direcional para cima | Menu ou pausa |
| Câmera | C | Y / △ | CÂMERA |
| Girar a câmera | Arrastar com o mouse (fica onde parar; dois cliques centralizam); V mostra a frente | Analógico direito; apertado, mostra a frente | Arrastar o dedo fora dos botões (fica onde parar; dois toques centralizam) |
| Voltar à pista ou restaurar o carro | R | Select | PISTA ou o botão grande que aparece quando o carro está preso ou perdido |
| Abrir o mapa (mundo aberto) | M | Direcional para baixo | Toque no mapinha |
| Traçado ideal | L | Direcional para a esquerda | Tela de mapas ou Opções |
| Pausar | Esc ou P | Start | PAUSA |

No automático, segurar o freio com o carro parado engata a ré. A câmera passa por perto, longe, capô e interior. Os menus do jogo também funcionam pelo controle e pelo teclado; o painel online, só com mouse, toque ou teclado. Sensibilidade, folga do analógico e vibração ficam em **Opções > Controles**.

**Drift:** entre na curva a uns 80 km/h, vire, puxe o freio de mão por meio segundo e solte. Controle o resto com o acelerador e o volante para o lado contrário.

## O que há de melhor por dentro

- **Carros:** interior completo em seis estilos, com painel, ponteiros e volante funcionando, vidro transparente e câmera de dentro (`CarInteriorMesh.cs`, `CarInterior.cs`). Um controle de estabilidade ajuda em desvios. Para o drift, puxe o freio de mão com o volante virado e segure o acelerador.
- **Mundo:** serras, vilas e estradas ligadas ao mapa grande, carregadas por partes (`Relief.cs`, `World.cs`). Prédios com sacadas e lojas, casas de telha, placas brasileiras (`Facades.cs`, `StreetProps.cs`). Capim, moitas e pedras em volta da câmera (`Meadow.cs`), mar com arrebentação, neblina com altura e chuva com rajadas.
- **Trânsito:** 23 tipos de veículo com setas, luz de freio, massa e comportamento próprios. Os 16 modelos prontos são de Polyfork (CC BY 4.0, ver [CREDITOS.md](CREDITOS.md)) e saem de `Ferramentas/transito.py`.
- **Conta:** progresso, controles da tela, volumes e regras da corrida seguem a pessoa. O que foi feito sem internet ou em dois aparelhos é somado sem perder nem contar em dobro (`AccountMerge.cs`). A qualidade da imagem é de cada aparelho.
- **Testes:** `bash Ferramentas/testes/rodar.sh` confere malhas, pistas, conta, rede e som sem abrir a Unity.

## Carros, mapas e moedas

Os nomes são zoados e sorteados ("Vespa Pernilonga", "Jegue Turbinado"): cada aparelho recebe os seus, e o botão **SORTEAR NOMES** da garagem troca todos. Marcas e emblemas não existem. Você começa com o compacto, o Vale Branco e 500 moedas; o resto é comprado na garagem e na tela de mapas com moedas ganhas nas corridas. Não existe compra com dinheiro real. Quem tinha um veículo que saiu do jogo recebe de volta o preço dele e das peças.

| Veículo (chave) | Tipo | Preço |
|---|---|---|
| `compacto` | Compacto | inicial |
| `vovozinho` | Hatch clássico | 700 |
| `sedanovo` | Sedã | 1300 |
| `familia` | Suv compacto | 1700 |
| `carregatudo` | Picape média | 3900 |
| `hatchveloz` | Hatch esportivo | 4400 |
| `cabrito` | Jipe | 5000 |
| `buggy` | Buggy | 5200 |
| `classico` | Clássico | 6500 |
| `bichao` | Picape grande | 6800 |
| `quadradao` | Jipe de luxo | 7000 |
| `amarelao` | Muscle | 7200 |
| `madame` | Suv de luxo | 8200 |
| `dentuco` | Cupê esportivo | 11000 |
| `prototipo` | Protótipo | 12000 |
| `monstrojapa` | Esportivo 4x4 | 14000 |
| `patraofino` | Grã-turismo | 15000 |
| `touroalto` | Super suv | 18000 |
| `vermelhinha` | Supercarro | 23500 |
| `hipercarro` | Hipercarro | 30000 |

| Mapa | O que tem | Preço |
|---|---|---|
| Vale Branco | Neve, gelo e lago congelado | inicial |
| Serra Alta | Cascalho, grampos e subidas | 800 |
| Sertão | Terra, poeira, lama e saltos | 1500 |
| Mundo Aberto | Cidade, asfalto e estradas do campo | 2500 |
| Costa Azul | Praia, mar, coqueiros, farol e barcos | 3200 |
| Bosque Dourado | Outono, lago, celeiros e ponte coberta | 4000 |
| Cânion Rubro | Paredões, arcos de pedra e cactos | 5000 |
| Cidade Neon | Asfalto molhado, prédios e letreiros | 7000 |

- **Tudo quebra:** cercas, muretas, postes, placas, balizas, árvores, barracas, quiosques, celeiros, moinhos, caixas-d'água, toras, fardos e pneus cedem quando a batida é mais forte que eles, e a peça leva parte do movimento do carro. Vans, carros parados, rolos e contêineres são empurrados. Fica de pé o que é firme: pedras, prédios, casas, pontes, farol e arquibancadas com gente. O mapa volta inteiro a cada largada; no passeio, um minuto depois, longe de todo mundo (`Breakage.cs`, `Wreckage.cs`).
- **Lataria que amassa:** cada batida deforma a malha do carro no ponto certo, arranha a tinta e trinca vidros; raspar na mureta achata a lateral aos poucos (`Crumple`, em `Breakage.cs`).
- **Estragos na mecânica:** a lataria cede fácil e protege a mecânica, então o carro amassado continua andando. Batida forte entorta a suspensão daquele lado, que fica arriada e puxa a direção; só as muito fortes estouram o pneu ou soltam a roda. Com um pneu furado o carro anda até uns 65 km/h, com dois uns 45, sem uma roda uns 30; sem duas rodas ou depois de explodir, ele para. O motor batido perde força e solta fumaça. O botão **RESTAURAR** devolve o carro inteiro no último checkpoint. Os rivais também quebram e voltam sozinhos (`CarController.cs`).
- **Direção:** pneus que sentem peso, temperatura, desgaste e piso; motores aspirado, turbo, diesel e V8 com freio-motor e embreagem; diferencial conforme a tração; ABS por roda (`CarController.cs`, `Drivetrain.cs`).
- **Estrago por lado:** a frente fura o radiador e o motor ferve, a lateral entorta a suspensão daquela roda. Retrovisores, lábio dianteiro, difusor e asa podem cair (`Panels.cs`, `LooseParts.cs`); nas salas online cada tela pode mostrar peças diferentes.
- **Trânsito:** no passeio livre, fora das salas online, carros de rua respeitam faixas, semáforos e preferência no Mundo Aberto, na Costa Azul, na Cidade Neon e na Grande Rota. Opção DESLIGADO, POUCO, NORMAL ou MUITO (`Traffic.cs`, `TrafficSim.cs`).
- **Cidade viva:** semáforos, pontos de ônibus, hidrantes que jorram ao quebrar, lojas acesas à noite, pássaros, folhas ao vento e fumaça nas chaminés (`StreetProps.cs`, `CityLife.cs`).
- **Suspensão:** molas macias com batente no fim do curso: mergulha na freada, inclina na curva e absorve o pouso dos saltos.
- **Garagem:** troque de carro com as setas ou deslizando o dedo. Pintura, rodas, aerofólio, adesivos, número e suspensão são grátis.
- **Criador de carros:** na garagem, **CRIADOR** monta a frente, a traseira e a cabine de outros carros no seu, veste o kit que só aquele carro tem, a blindagem de apocalipse (grades, chapas, limpa-trilhos) e os espinhos nas rodas. É grátis e aparece para os outros na sala. Blindagem segura a pancada e empurra a terra, mas pesa; espinhos furam o pneu de quem encostar do lado (só com as batidas entre carros ligadas; 3 segundos de proteção depois da largada ou de voltar à pista). Contra o computador, os rivais só vêm armados se você também estiver.
- **Jeito de cada carro:** equilíbrio de peso, inércia, freio, molas e a hora em que o pneu escapa são próprios de cada um, e as peças da oficina rendem diferente (cada carro tem as suas duas trocas de motor). Uma linha por carro em `Scripts/Nucleo/Kits.cs`.
- **Mundo aberto (Grande Rota):** liga todos os lugares do jogo por rodovia, sem corrida. Toque no mapinha (ou M) para abrir o mapa inteiro, escolha um lugar e toque em **IR PARA LÁ**. Dá para andar sozinho ou com amigos pela internet. Regiões e estradas em `Scripts/Nucleo/Biomes.cs`.
- **Peças:** motor (com duas trocas próprias de cada carro), turbo, escapamento, câmbio, pneus, freios, suspensão e peso, pagos com moedas e guardados por carro. Mudam força, peso, trocas de marcha e aderência; motor e escapamento mudam o ronco. Dá para ver e ouvir antes de comprar. Regras e preços em `Scripts/Nucleo/CarParts.cs`.
- **Fogo no escapamento:** sai ao tirar o pé, na troca de marcha e no corte de giro; quanto melhor o escapamento, mais fogo (`Backfire.cs`).
- **Voltas:** 1, 2, 3, 5 ou 10, na tela de mapas. O prêmio acompanha o número de voltas e cada número tem o seu recorde.
- **Adversários:** de 0 a 7, na tela de mapas.
- **Traçado ideal:** setas no chão, verdes para acelerar, amarelas para aliviar e vermelhas para frear, conforme a velocidade do carro. Completo, só nas freadas ou desligado (`RacingLine.cs`).
- **Voltar à pista:** o carro volta andando e atravessa os rivais por dois segundos. Capotado, preso ou dentro da água, volta sozinho.
- **Passeio livre:** anda por qualquer mapa seu, sem tempo nem posição, com os outros pilotos rodando por lá.
- **Rivais:** dificuldade fácil, média ou difícil, e a batida com eles pode ser desligada na tela de mapas.
- **Vácuo:** colado atrás de outro carro o ar segura menos e o carro ganha embalo para ultrapassar. O medidor **VÁCUO** enche ao lado do velocímetro. Vale também para os rivais e nas salas online (`Drafts`, em `RaceManager.cs`).
- **Hora e clima:** nas opções dá para escolher manhã, dia, entardecer, noite ou **CICLO** (o dia inteiro em 20 minutos) e céu limpo, nublado, chuva, tempestade, neblina ou neve, também no meio da corrida. No automático o clima muda aos poucos, e as poças enchem e secam. Chuva molha a pista e diminui a aderência, menos nas salas online, onde a pista é igual para todos (`Atmosphere.cs`, `Weather.cs`).
- **Som e painel:** motor em camadas que muda com carga e giro; pneus, batidas e suspensão com som por piso e material; cidade, mata, mar, pássaros e grilos conforme o lugar; som abafado dentro do carro. Painel de relógios ou simples, e minimapa que gira (`EngineSynth.cs`, `SoundScape.cs`, `Dials.cs`).
- **Opções:** em abas: jogo, áudio, gráficos (qualidade, sombras, efeitos e alcance da visão) e controles, com tela cheia, medidor de desempenho e o editor dos controles da tela (mover, tamanho, opacidade, salvar e restaurar).

## Rivais, drift e música

- **Rivais**: a cada corrida o jogo sorteia carros de força e peças parecidas com as do seu, pintura, número, lugar no grid, linha na pista, ritmo, reação na largada e erros (`Nature` em `AiDriver.cs`, sorteio em `RaceManager.PickRivals`).
- **Drift**: conta acima de 38 km/h, com o carro de lado a partir de 15 graus. Velocidade, ângulo e duração aumentam os pontos (até x5). Um drift de 200 pontos ou mais vira moedas, 1 a cada 25 pontos. Bater ou voltar para a pista perde o que ainda não foi guardado (`DriftScore.cs`).
- **Música**: 4 faixas originais, compostas por `Ferramentas/musica.py`. Músicas de filmes têm dono e não podem ir para um site público sem licença. Para usar outra faixa que você possa publicar, ponha o MP3 em `Assets/WebGLTemplates/RallyCar/musica/` e o nome dela na lista `tracks` de `audio.js`.

## Modo online

Contas com gamertag e senha, progresso guardado no banco e salas de 2 a 4 jogadores. Quem cria a sala escolhe o mapa, **corrida** ou **mapa aberto** (sem tempo nem posição), as voltas e quantos carros do computador entram, até 8 carros no total; com zero, só os jogadores correm. Quem chega com a sala já dirigindo espera nela até o fim. O banco é o [Supabase](https://supabase.com), que tem plano gratuito.

1. Crie um projeto no Supabase, abra **SQL Editor**, cole `Servidor/banco.sql` inteiro e toque em **Run**.
2. Em **Project Settings > API Keys**, copie a chave **publishable** (ou **anon**). O endereço do projeto é `https://<id>.supabase.co`.
3. Preencha os dois em `Assets/WebGLTemplates/RallyCar/servidor.js` e gere a versão Web de novo. Nunca use ali a chave **secret** ou **service_role**.

Para tornar uma conta administradora (manda em todas as salas e tem moedas infinitas), rode no SQL Editor: `update interno.contas set admin = true where gamertag = 'nome';`

Para deixar uma conta explodir o carro dos outros (opções, **INIMIGO**): `update interno.contas set poder = true where gamertag = 'nome';` O carro explodido volta para o penúltimo checkpoint.

Quem esqueceu a senha recebe uma provisória, trocada na entrada seguinte: `update interno.contas set senha = extensions.crypt('provisoria1', extensions.gen_salt('bf', 10)), trocar_senha = true where gamertag = 'nome';`

Limites: as posições vão direto de um aparelho para o outro (WebRTC), então os jogadores de uma sala podem descobrir o endereço de internet uns dos outros; quando a rede não permite a ligação direta, elas passam pelo Supabase em ritmo menor. As moedas e os tempos são calculados no aparelho, e alguém com conhecimento técnico consegue alterar os próprios.

## Desempenho

- Cenário dividido em blocos de terreno que são criados aos poucos em volta do carro e reaproveitados; blocos atrás da câmera ou escondidos pelo relevo não são desenhados.
- Árvores, pedras e carros têm versões leves para longe; árvores repetidas são desenhadas em lote (GPU instancing). Os shaders são compatíveis com o SRP Batcher.
- A luz e a sombra do cenário fixo são calculadas uma vez, ao criar cada bloco, e guardadas nos vértices. Sombra em tempo real só até 28, 45 ou 70 m, conforme a qualidade.
- Partículas, marcas de pneu, vozes de áudio e malhas são reaproveitadas, sem criar memória nova a cada quadro.
- Resolução dinâmica e qualidade automática: primeiro saem os efeitos pesados, depois cai um pouco a resolução e o nível de qualidade; a imagem nunca fica abaixo de 76% da nitidez do nível.
- Se reduzir a qualidade não trouxer ganho (tela de 30 ou 50 Hz, economia de energia), o jogo devolve a imagem. Sombras, efeitos e distância de visão podem ser escolhidos à parte.
- No celular a imagem não muda no meio da corrida, porque isso trava: o jogo mede cada corrida e ajusta antes da próxima (`GraphicsQuality.EndRace`). Só socorre na hora abaixo de 22 quadros por segundo, uma vez por corrida.
- Carros, sons e efeitos são preparados atrás da tela de carregamento, e as moedas de drift são gravadas só na pausa ou na chegada.
- **Opções > Quadros por seg.** fixa 30 ou 60; 30 constantes parecem mais lisos que 45 irregulares.
- **Opções > Medidor** mostra FPS, tempo de quadro, o 1% pior, a resolução e a qualidade durante a corrida.

## Testes

`bash Ferramentas/testes/rodar.sh` confere carros, kits, blindagens, peças, corrida, traçado, drift, moedas e conta sem abrir a Unity. Precisa do SDK do .NET 8 ou mais novo; aceita um filtro, como `rodar.sh malhas`.

## Os 12 itens de realismo

| Item | Como foi feito | No celular fraco (Baixa) |
|---|---|---|
| 1. Procedural noise | Relevo e textura de neve gerados por ruído | Igual |
| 2. Normal maps | Rastros de pneu e neve com mapa de normais | Rastros iguais |
| 3. Roughness map | Gelo liso e brilhante, borracha fosca | Igual |
| 4. Ambient occlusion | Sombra de contato e oclusão nas malhas; SSAO na Alta | Sem SSAO |
| 5. HDRI sky | Seis céus fotografados, com brilho HDR e reflexos próprios | Igual |
| 6. Soft shadows | Sombras suaves perto do carro; as do cenário fixo já vêm calculadas | Mais curtas |
| Reflection Probes | Duas sondas seguem o carro e se revezam: lataria e vidros refletem a pista e os prédios (`CarProbe.cs`) | Reflexo só do céu |
| 7. Planar reflection | Segunda câmera espelhada no lago | Reflexo só do céu |
| 8. Subsurface scattering | Luz azulada que atravessa a neve | Versão simples |
| 9. Particles | Neve, poeira ou lama em cada roda e flocos em dois tamanhos 1:2 | Menos partículas |
| 10. Volumetric light | Neblina iluminada pelo sol e clarão de explosões e raios | Igual |
| 11. Motion blur | Retirado: borrava o próprio carro; a velocidade aparece nos flocos esticados e no campo de visão | Desligado |
| 12. Color grade | Tonemapping, tom dividido, vinheta e bloom | Sem bloom |

A qualidade é escolhida pelo tipo de aparelho e pode ser trocada no menu. No modo automático o jogo se ajusta sozinho para manter a fluidez.

## Onde ajustar

| O quê | Arquivo em `Assets/RallyCar` |
|---|---|
| Ficha e física de cada carro, preços | `Scripts/Nucleo/CarSpec.cs` |
| Carros de rua, SUVs e picapes | `Scripts/Nucleo/Fleet.cs` |
| Jeito de andar, kit e trocas de motor de cada carro; mistura de peças, blindagem e espinhos | `Scripts/Nucleo/Kits.cs`, `CarMods.cs` (desenho) |
| Nomes sorteados | `Scripts/Nucleo/Nicknames.cs` |
| O que quebra, com que força e em quantos pedaços | `Scripts/Nucleo/Breakage.cs` |
| Mapas, superfícies, clima e preços | `Scripts/Nucleo/MapInfo.cs` |
| Enfeites dos mapas (público, placas, casas, letreiros) | `Scripts/Nucleo/Props.cs` |
| Prêmios em moedas | `Scripts/Jogo/Profile.cs`, função `Reward` |
| Aderência, freios, direção, drift | `Scripts/Jogo/CarController.cs` |
| Marchas e torque | `Scripts/Nucleo/Drivetrain.cs` |
| Curvas dos pneus | `Editor/SceneBuilder.cs`, função `Wheel` |
| Construção da pista, saltos e gelo | `Scripts/Nucleo/TrackLayout.cs` |
| Dificuldade dos rivais | `Scripts/Jogo/RaceManager.cs` |
| Menus e painel | `Scripts/UI/Menus.cs` e `Scripts/UI/Hud.cs` |
| Níveis de qualidade | `Editor/PipelineFactory.cs` e `Scripts/Jogo/GraphicsQuality.cs` |
| Cores e efeitos de cinema | `Editor/AssetFactory.cs`, função `Grade` |
| Página do navegador | `Assets/WebGLTemplates/RallyCar` |

Depois de mudar algo na pasta `Editor`, use **Rally Car > Montar cena**.

## A pasta `web/`

É a versão anterior do jogo em JavaScript (three.js). Não usa a Unity e não recebe as mudanças daqui.
