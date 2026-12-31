![GeoScan para Minecraft Bedrock](docs/geoscan.svg)

# GeoScan for Minecraft Bedrock

Radar de exploração e navegação para **Windows x64** (**WPF / .NET 10 + motor C++20**). Escolha um minério ou animal, confira a direção e o desnível, marque o caminho de volta e receba alertas do Warden. O micro HUD reúne as indicações em uma linha. Todos os dados ficam no PC.

**[Baixar instalador MSI (2.5.0)](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0.msi)** · **[Baixar ZIP portátil (2.5.0)](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0-Portatil.zip)** · [Último release](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/latest) · [Histórico](CHANGELOG.md) · [Guia completo](Unified.md)

> **Compatibilidade e requisitos** — O GeoScan 2.5.0 requer **Windows x64** com **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)** e foi preparado para **Minecraft Bedrock 1.26.71.1** no Windows, pacote `Microsoft.MinecraftUWP_1.26.7101.0_x64__8wekyb3d8bbwe`. A navegação atua na Superfície. Atualizações do jogo podem interromper a leitura; confira o diagnóstico com **Ctrl + J**. Não há suporte para Java Edition, consoles ou celular.

## Comece aqui

| Edição | Instalação | Onde ficam os dados |
| --- | --- | --- |
| [Instalável (MSI)](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0.msi) | Execute o MSI e abra pelo menu Iniciar. Para atualizar, feche o GeoScan anterior primeiro (recomenda-se backup de `%LOCALAPPDATA%\GeoScan` e `%LOCALAPPDATA%\GeoScanFauna`). | `%LOCALAPPDATA%\GeoScan` |
| [Portátil (ZIP)](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0-Portatil.zip) | Extraia o ZIP inteiro numa pasta gravável. Mantenha o arquivo `GeoScan.portable` ao lado de `GeoScan.exe`. | Pasta `Dados` ao lado do aplicativo, independente do MSI |

1. Abra **GeoScan.exe** antes ou depois do Minecraft — o aplicativo espera o jogo abrir e volta a aguardar quando ele fecha.
2. Entre na Superfície. Em **Lugares → Escolher mundo**, ative o perfil correto. Em quedas longas de leitura ou troca de mundo, o perfil fica suspenso e pode ser retomado com um clique.
3. Escolha **Radar**, **Fauna** ou **Ambos**. Com o painel em foco, pressione **Ctrl + K** e procure por “base” para marcar a posição inicial.

## Durante a expedição

| Objetivo | Recurso |
| --- | --- |
| Minerar | Combine filtros de carvão, cobre, ferro, lápis-lazúli, ouro, redstone, diamante e esmeralda. Agrupe veios, acompanhe o terreno carregado após a abertura (com aviso de leitura parcial) e use **Recalcular** quando quiser soltar o alvo fixado. |
| Encontrar animais | Escolha espécies ou faça busca individual. O alvo mantém sua identidade durante o deslocamento; posições distantes antigas ficam sinalizadas e expiram após 10 minutos de leitura válida. |
| Voltar | Marque lugares, refaça a trilha ou siga diretamente até a base. Uma seta direta pode atravessar paredes. |
| Recuperar itens | Abra **Mortes** e escolha uma observação. O destino escolhido permanece se surgir outra morte. O histórico não confirma a presença de itens. |
| Explorar sem spoilers | Oculte minérios e use a navegação e alertas do Warden (com aviso sonoro próprio quando o monitoramento cai). A detecção depende das informações disponíveis no cliente. |

**Teclado** — `Ctrl + 1/2/3` alterna os painéis. `F6` leva o foco ao alvo para o Narrador. `Ctrl + K` abre a paleta de comandos. `Ctrl + J` abre o diagnóstico. `Tab` / `Shift + Tab` percorrem os controles. `Esc` fecha diálogos. `Ctrl + Shift + G` solicita confirmação antes de encerrar o GeoScan.

## Arquitetura atual (2.5.0)

- **Motor externo C++20** (`Engine.cpp`, `src/acquisition/`, `fauna/animals.cpp`, `Bedrock.profile`): leitura externa somente leitura com atualização contínua de terreno e protocolo `GS2` via pipe local.
- **Núcleo compartilhado** (`Core/GeoScan.Core.csproj`, `net10.0`): regras de Radar, Mineração, Fauna, Sessão/Retomada, Navegação, Lugares e Recuperação isoladas de interface e cobertas por testes automatizados.
- **Interface unificada WPF** (`GeoScan.csproj`, `net10.0-windows`): janela única com diálogos em WPF, Micro HUD, voz local via `SAPI.SpVoice`, atalhos globais via `HwndSource` e persistência local em arquivos e SQLite (`winsqlite3.dll`). Os painéis avulsos legados e formulários escondidos foram removidos do build.

## Conferir o download

[SHA-256 dos dois arquivos](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/SHA256SUMS.txt) · [Cópia versionada](docs/checksums/v2.5.0.txt)

No PowerShell, abra a pasta de downloads e rode o comando para o arquivo escolhido. Compare os 64 caracteres com a linha correspondente. Se houver diferença, descarte o arquivo.

```powershell
Get-FileHash .\GeoScan-2.5.0.msi -Algorithm SHA256
Get-FileHash .\GeoScan-2.5.0-Portatil.zip -Algorithm SHA256
```

Os pacotes não têm assinatura de editor. O hash permite comparar arquivos e não comprova a identidade de quem os publicou.

## Uso responsável

O GeoScan lê externamente dados do processo local. Não injeta código no jogo, não altera o mundo, não automatiza ações e não rastreia outros jogadores. Use em mundos próprios ou com autorização explícita do responsável e respeite as regras do servidor. Sem sinal confiável, a ausência de alerta não indica segurança.

Não compartilhe a pasta de dados, gravações, coordenadas ou nomes de mundos. Consulte [Segurança e privacidade](SECURITY.md).

## Participar e contribuir

Quer melhorar o GeoScan? Baixe o código-fonte pelo repositório ou pelos pacotes **Source code (zip / tar.gz)** anexados ao [release v2.5.0](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.5.0) e consulte [Como compilar e contribuir](CONTRIBUTING.md) (`./Build.ps1`, `./Verify.ps1`, `./Test-Core.ps1` com SDK .NET 10 e `clang++`).

[Como compilar e contribuir](CONTRIBUTING.md) · [Reportar problema](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/issues/new) · [Licença MIT](LICENSE)

Projeto independente da comunidade. Minecraft é marca de seus respectivos titulares. Este projeto não é oficial, aprovado ou associado à Mojang ou à Microsoft.
