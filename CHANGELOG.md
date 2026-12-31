# Versões do GeoScan

As tags preservam os números exibidos nos arquivos distribuídos. O histórico público começa em 2.1 e reúne as entregas locais em ordem de lançamento. Prefira a [versão mais recente](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/latest).

## [2.5.0](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.5.0)

- O terreno carregado depois da abertura passa a ser lido, e o painel avisa quando a leitura está incompleta.
- Falhas curtas de leitura mantêm o mundo. Após falha longa ou salto de posição, o perfil fica suspenso e volta com um clique, com trilha, caixa-preta e resgate.
- Aviso sonoro próprio quando o monitoramento do Warden cai.
- Mapa de trilhas e caixa-preta descartam o registro mais antigo ao encher, e podem ser apagados.
- O aplicativo espera o Minecraft abrir e volta a esperar quando ele fecha.
- ProductCode do instalador derivado da versão.
- Aplicativo unificado migrado para **.NET 10 + WPF**, com núcleo `GeoScan.Core` isolado, diálogos em WPF, remoção dos formulários escondidos e dos painéis antigos do build, e voz local via `SAPI.SpVoice`.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.5.0/GeoScan-2.5.0-Portatil.zip) · [SHA-256](docs/checksums/v2.5.0.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.5.0)

## 2.4.3 (local)

Atualização dos chunks em segundo plano e retomada do resgate após uma interrupção breve, sem mostrar uma posição vencida.

## 2.4.2 (local)

Reconhecimento estimado do perfil pela última morte ou pelas referências de terreno. Evidências ambíguas mantêm a sessão temporária.

## [2.4.1](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.4.1)

Remoção individual de pontos manuais, registros de morte, trilha de volta e perfis de expedição. Excluir o lugar ativo encerra a rota correspondente. Rótulos acessíveis distinguem ações em lugares diferentes.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4.1/GeoScan-2.4.1-Portatil.zip) · [SHA-256](docs/checksums/v2.4.1.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.4.1)

## [2.4](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.4)

Histórico de mortes por perfil na Superfície. Escolher um resgate mantém o destino quando o radar observa uma nova morte.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4/GeoScan-2.4.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.4/GeoScan-2.4-Portatil.zip) · [SHA-256](docs/checksums/v2.4.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.4)

## [2.3.1](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.3.1)

Voltar à base mostra um destino único. O histórico da caminhada fica separado e a chegada tem indicação acessível.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.3.1/GeoScan-2.3.1.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.3.1/GeoScan-2.3.1-Portatil.zip) · [SHA-256](docs/checksums/v2.3.1.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.3.1)

## [2.3](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.3)

Controles adaptáveis à largura da janela, zoom persistente, navegação pelo teclado e acesso às leituras com o Narrador.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.3/GeoScan-2.3.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.3/GeoScan-2.3-Portatil.zip) · [SHA-256](docs/checksums/v2.3.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.3)

## [2.2](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.2)

O alvo de mineração ou fauna mantém sua identidade durante deslocamentos e pequenas alterações ao redor. Inclui recálculo manual do foco.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.2/GeoScan-2.2.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.2/GeoScan-2.2-Portatil.zip) · [SHA-256](docs/checksums/v2.2.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.2)

## [2.1](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/tag/v2.1)

Janela unificada com Radar, Fauna e micro HUD. Diagnóstico local, foco por teclado, edição portátil e instalador por usuário.

[MSI](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.1/GeoScan-2.1.msi) · [ZIP portátil](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/releases/download/v2.1/GeoScan-2.1-Portatil.zip) · [SHA-256](docs/checksums/v2.1.txt) · [Código](https://github.com/juliomoreirx/geoscan-for-minecraft-bedrock/tree/v2.1)
