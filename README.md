![GeoScan para Minecraft Bedrock](docs/geoscan.svg)

# GeoScan for Minecraft Bedrock

Radar de exploração para **Windows x64**. Escolha um minério ou animal, confira a direção e o desnível e marque o caminho de volta. O micro HUD reúne as indicações em uma linha. Os dados ficam no PC.

**[Baixar instalador MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1.msi)** · **[Baixar ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1-Portatil.zip)** · [Último release](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/latest) · [Histórico](CHANGELOG.md) · [Guia completo](Unified.md)

> **Compatibilidade** — O GeoScan 2.4.1 foi preparado para Minecraft Bedrock 1.26.71.1 no Windows, pacote `Microsoft.MinecraftUWP_1.26.7101.0_x64__8wekyb3d8bbwe`. Atualizações do jogo podem interromper a leitura. Confira o diagnóstico com **Ctrl + J**. Não há suporte para Java Edition, consoles ou celular.

## Comece aqui

| Edição | Instalação | Onde ficam os dados |
| --- | --- | --- |
| [Instalável](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1.msi) | Execute o MSI e abra pelo menu Iniciar. Para atualizar, feche o GeoScan anterior primeiro. | `%LOCALAPPDATA%\GeoScan` |
| [Portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1-Portatil.zip) | Extraia o ZIP inteiro numa pasta gravável. Mantenha o arquivo `GeoScan.portable`. | Pasta `Dados` ao lado do aplicativo, independente do MSI |

1. Entre na Superfície e abra **GeoScan.exe**. O aplicativo inicia o motor automaticamente.
2. Em **Lugares → Escolher mundo**, ative o perfil correto. Confirme o perfil novamente após trocar de mundo.
3. Escolha **Radar**, **Fauna** ou **Ambos**. Com o painel em foco, pressione **Ctrl + K** e procure por “base” para marcar a posição inicial.

## Durante a expedição

| Objetivo | Recurso |
| --- | --- |
| Minerar | Combine filtros de carvão, cobre, ferro, lápis-lazúli, ouro, redstone, diamante e esmeralda. Agrupe veios e recalcule o foco quando quiser. |
| Encontrar animais | Escolha a espécie e siga a direção do alvo observado. Uma posição antiga pode já estar vazia. |
| Voltar | Marque lugares, refaça a trilha ou siga diretamente até a base. Uma seta direta pode atravessar paredes. |
| Recuperar itens | Abra **Mortes** e escolha uma observação. O destino escolhido permanece se surgir outra morte. O histórico não confirma a presença de itens. |
| Explorar sem spoilers | Oculte minérios e use a navegação e alertas do Warden. A detecção depende das informações disponíveis no cliente. |

**Teclado** — Ctrl + 1/2/3 alterna os painéis. F6 leva o foco ao alvo para o Narrador. Tab e Shift + Tab percorrem os controles. Esc fecha diálogos.

## Conferir o download

[SHA-256 dos dois arquivos](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/SHA256SUMS.txt) · [Cópia versionada](docs/checksums/v2.4.1.txt)

No PowerShell, abra a pasta de downloads e rode o comando para o arquivo escolhido. Compare os 64 caracteres com a linha correspondente. Se houver diferença, descarte o arquivo.

```powershell
Get-FileHash .\GeoScan-2.4.1.msi -Algorithm SHA256
Get-FileHash .\GeoScan-2.4.1-Portatil.zip -Algorithm SHA256
```

Os pacotes não têm assinatura de editor. O hash permite comparar arquivos e não comprova a identidade de quem os publicou.

## Uso responsável

O GeoScan lê externamente dados do processo local. Não injeta código no jogo, não altera o mundo, não automatiza ações e não rastreia outros jogadores. Use em mundos próprios ou com autorização explícita do responsável e respeite as regras do servidor. Sem sinal confiável, a ausência de alerta não indica segurança.

Não compartilhe a pasta de dados, gravações, coordenadas ou nomes de mundos. Consulte [Segurança e privacidade](SECURITY.md).

## Participar

[Como compilar e contribuir](CONTRIBUTING.md) · [Reportar problema](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/issues/new) · [Licença MIT](LICENSE)

Projeto independente da comunidade. Minecraft é marca de seus respectivos titulares. Este projeto não é oficial, aprovado ou associado à Mojang ou à Microsoft.
