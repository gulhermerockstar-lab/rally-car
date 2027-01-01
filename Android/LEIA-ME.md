# Aplicativo Android

O online é o mesmo do navegador: `Assets/Plugins/Android/RallyWeb.java` abre, dentro do aplicativo, a página `Android/app.html` com o `online.js` do site. Conta, salas e posições usam o mesmo servidor.

## Gerar uma versão nova

1. Aumente o número em `Android/versao.txt`. A Play Store recusa número repetido.
2. Envie para um branch `claude/...` ou use Actions > "Aplicativo Android" > Run workflow.
3. Baixe o arquivo `rally-car-android-...` da execução. Ele traz `RallyCar.aab` e `RallyCar.apk` com assinatura de teste.
4. Assine com a sua chave:

```
zip -d RallyCar.aab 'META-INF/*'
jarsigner -keystore rally-car.keystore RallyCar.aab rallycar
apksigner sign --ks rally-car.keystore RallyCar.apk
```

**Nunca** ponha a chave ou a senha neste repositório, que é público. Guarde duas cópias: toda atualização precisa da mesma chave.

## Testes

Cada execução abre o jogo em um celular virtual e faz uma corrida online entre o aplicativo e o navegador (`Android/teste`).
As fotos e o registro ficam no arquivo `teste-android-...`, um por jeito de desenhar.

Textos e respostas para a loja: `Android/loja/textos.md`.
