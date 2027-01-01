#!/usr/bin/env bash
# Testes de regressão do núcleo do jogo, sem abrir a Unity. Precisa só do SDK do .NET (8 ou mais novo).
#   DOTNET=/caminho/dotnet   SDK em outro lugar (padrão: o do PATH)
#   JOGO=/caminho/Scripts    testa outra cópia do jogo
#   SAIDA=/pasta             onde guardar a compilação (padrão: pasta temporária, apagada no fim)
#   bash rodar.sh malhas     roda só os testes com esse texto no nome
# Devolve 0 se tudo passou, 1 se algo falhou, 2 se o filtro não achou nenhum teste.
set -euo pipefail
aqui="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
dotnet="${DOTNET:-dotnet}"
export JOGO="${JOGO:-$aqui/../../Assets/RallyCar/Scripts}"
if [ -z "${SAIDA:-}" ]; then SAIDA="$(mktemp -d)"; trap 'rm -rf "$SAIDA"' EXIT; fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
"$dotnet" build "$aqui/testes.csproj" -c Release -v quiet -clp:NoSummary -o "$SAIDA/bin" "-p:BaseIntermediateOutputPath=$SAIDA/obj/" "-p:MSBuildProjectExtensionsPath=$SAIDA/obj/"
"$dotnet" "$SAIDA/bin/testes.dll" "$@"
# A parte da página, se houver Node e nenhum filtro.
if [ $# -eq 0 ] && command -v node >/dev/null; then node "$aqui/pagina.js"; fi
