# Contribuir com o GeoScan

Faça um fork, crie uma branch para cada mudança e envie um pull request com o comportamento esperado e os testes executados. Para alterar uma dependência principal, descreva a proposta antes em uma issue.

## Ambiente e compilação

Use Windows x64, PowerShell 7, .NET Framework 4.x com WPF, compilador C# do Framework64 e LLVM-MinGW UCRT x64 com `clang++` no PATH. O empacotamento usa Windows Installer e makecab. Para os testes do núcleo, instale o SDK .NET 10.

Na raiz de uma cópia limpa, execute os comandos abaixo. O build gera as edições em `dist` e também compila os painéis legados. O produto atual é a janela unificada.

```powershell
./Build.ps1
./Verify.ps1
./Test-Core.ps1
New-Item -ItemType Directory -Force audit/evidence | Out-Null
./audit/Probe.ps1 -Label local -RenderOnly
./audit/Portable.ps1
./audit/Installer.ps1
```

O teste do MSI confere a estrutura e a extração administrativa. Para avaliar uma instalação completa, use uma conta de teste isolada. Builds locais podem ter hashes diferentes dos arquivos publicados.

## Mapa do código

| Área | Arquivos principais |
| --- | --- |
| Leitura externa | `Engine.cpp`, `src/acquisition`, `fauna/animals.cpp`, `Bedrock.profile` |
| Comunicação e validade do sinal | `EngineClient.cs`, `Health.cs`, `Session.cs` |
| Interface WPF | `Unified.cs`, `Controls.cs`, `DeckView.cs`, `MicroHud.cs` |
| Navegação e persistência | `Core/Journey.cs`, `Core/RadarSession.cs`, `Core/Recovery.cs`, `Core/Places.cs`, `Journey.cs` (SQLite), `Trips.cs`, `DeathHistory.cs` |
| Filtros e expedições | `DeckData.cs`, `Expedition.cs`, `fauna/Fauna.cs` |

## Antes do pull request

- Mantenha a leitura externa, local e sem injeção, escrita no jogo, automação de ações ou rastreamento de jogadores.
- Diferencie leituras atuais, estimativas, registros antigos e sinal perdido. Inclua um teste de regressão com dados fictícios.
- Em alterações de interface, verifique teclado, foco, contraste, Narrador e escalas de 100% e 150%.
- Em alterações no motor, informe CPU, memória, latência de alerta e condições de medição. Descreva o que ficou sem teste.
- Não envie binários, arquivos do jogo, perfis pessoais ou gravações reais. As contribuições seguem a licença MIT do projeto.
