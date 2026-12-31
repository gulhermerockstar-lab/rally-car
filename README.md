# Rally Car

Jogo de rally na neve feito em Unity: tração 4x4, câmbio **automático ou manual**, **acelerador regulável** e **freio de mão** para fazer drift.

## Como abrir

1. Instale o [Unity Hub](https://unity.com/download) e uma versão **Unity 6 (6000.0 LTS)**. O projeto foi feito para a `6000.0.69f1`; outra 6000.0 também serve, basta aceitar a conversão.
2. No Unity Hub: **Add → Add project from disk** e escolha esta pasta.
3. Abra a cena `Assets/RallyCar/Scenes/RallyCar.unity` e aperte **Play**.

A cena parece vazia antes do Play: carro, pista, floresta, sons e telas são criados por código quando o jogo começa.

## Versão web

A pasta `web/` tem uma versão que roda direto no navegador, sem instalar nada. É uma adaptação para JavaScript (three.js) com a mesma física, pista e carro, não um build feito pela Unity. Para rodar no seu computador:

```bash
cd web
python3 -m http.server 8000
```

Depois abra `http://localhost:8000`. Mudanças feitas nos scripts C# não passam sozinhas para essa pasta.

## Objetivo

Passe pelos 5 checkpoints e volte ao pórtico antes de o tempo acabar. Cada checkpoint dá mais 27 segundos.

| Medalha | Tempo |
|---|---|
| Ouro | 2:05 |
| Prata | 2:20 |
| Bronze | 2:45 |

## Controles

| Ação | Teclado | Controle | Tela (celular) |
|---|---|---|---|
| Acelerar | W / ↑ | Gatilho direito (analógico) | Pedal ACELERA: mais alto = mais força |
| Regular o acelerador | Roda do mouse, Z / X | Pressão no gatilho | Altura do dedo |
| Frear (e ré no automático) | S / ↓ | Gatilho esquerdo | Pedal FREIA |
| Virar | A / D, ← / → | Analógico esquerdo | Barra ◄ ► |
| **Freio de mão** | Espaço | A / ✕ | FREIO DE MÃO |
| Subir / descer marcha | E / Q | RB / LB | MARCHA + / − |
| Trocar automático ↔ manual | T | D-pad para cima | Menu ou pausa |
| Câmera | C | Y / △ | CÂM |
| Voltar à pista | R | Select | PISTA |
| Pausar | Esc / P | Start | II |

Para usar os botões da tela no computador, ligue **CONTROLES NA TELA** no menu.

### Como fazer drift

Entre na curva a uns 70 km/h, vire, puxe o freio de mão por meio segundo e solte. Depois controle a derrapagem com o acelerador e o volante para o lado contrário.

## Gerar o jogo

**File → Build Profiles**, escolha Windows, Android etc. e clique em **Build**. No Android, instale antes o módulo *Android Build Support* pelo Unity Hub.

## Onde ajustar

| O quê | Arquivo em `Assets/RallyCar/Scripts` |
|---|---|
| Marchas, torque, troca automática | `Core/Drivetrain.cs` |
| Aderência, freios, freio de mão, direção | `Core/VehicleModel.cs` |
| Traçado da pista | `Core/TrackLayout.cs` |
| Tempos, medalhas, checkpoints | `Game/GameManager.cs` |
| Cores | `Core/Palette.cs` |

O projeto usa o Built-in Render Pipeline (não URP), com shaders próprios em `Assets/RallyCar/Resources/Shaders`.
