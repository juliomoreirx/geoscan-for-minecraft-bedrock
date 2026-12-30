# GeoScan Radar | Bedrock 1.26.71.1 x64

1. Extraia o ZIP inteiro. Mantenha GeoScan.exe, GeoScanEngine.exe e locator.exe juntos.
2. Entre em um mundo local ou Realm autorizado, no mundo superior. Aguarde o terreno carregar e fique em pé.
3. Abra GeoScan.exe uma vez. A inicialização pode levar alguns segundos. Por padrão, o radar abre em uma **janela externa** fora da tela do Minecraft (automaticamente no segundo monitor, se houver), permitindo continuar vendo e usando o radar mesmo sem o jogo em foco.
4. Você pode arrastar a janela do GeoScan clicando com o botão esquerdo em qualquer ponto do painel; a posição fica salva automaticamente em `%LOCALAPPDATA%\GeoScan\posicao.txt`. Clique com o botão direito no painel (ou no ícone junto ao relógio do Windows) para mover entre monitores, alternar **Sempre no topo**, trocar entre janela externa e modo sobreposto ao jogo, ou abrir os filtros.
5. Se o radar já estiver ativo, abrir GeoScan.exe novamente mostra os filtros da sessão existente. Você também pode usar o ícone do GeoScan junto ao relógio do Windows.
6. Para encerrar, pressione **Ctrl + Shift + G**. Se o atalho estiver ocupado, clique com o botão direito no painel ou no ícone junto ao relógio e escolha **Encerrar GeoScan**. O radar fica ativo enquanto o Minecraft estiver aberto. Feche antes de trocar de mundo.

Na janela externa, o painel permanece visível mesmo quando outra janela está em primeiro plano, e todos os atalhos (**Ctrl + Shift + H**, **B**, **M**, **F**, **G**) continuam funcionando normalmente tanto com o Minecraft em foco quanto com o GeoScan selecionado. No modo sobreposto ao jogo (`--overlay` ou pelo menu), o painel fica acoplado à janela do Minecraft e oculto quando outro programa está em primeiro plano. Se o leitor parar, o painel tenta reconectar automaticamente e mantém a base, o histórico e os filtros. Se o próprio GeoScan estiver fechado, abra GeoScan.exe novamente. Os filtros, a posição da janela e as preferências de exibição são salvos entre sessões.

O topo do radar indica a frente do jogador. As cores associam pontos e linhas. A lista mostra o bloco mais próximo de cada um dos oito tipos de minério do mundo superior e a distância em blocos. As barras indicam proximidade. A distância horizontal usa uma escala de raiz quadrada com margem central e pequeno deslocamento radial para separar alvos próximos. O ângulo exibido segue a convenção do Minecraft, com zero ao sul.

**Sua camada** é o Y dos pés arredondado para baixo. **Camada** é o Y do bloco de minério. Se você está em Y 165, um ferro em Y 166 aparece com ↑ 1 (suba um bloco) e uma esmeralda em Y 156 aparece com ↓ 9 (desça nove). “Igual” indica a mesma camada.

Na janela externa, o painel abre automaticamente no segundo monitor (ou fora da janela do Minecraft em monitor único) e lembra onde você o deixou após arrastar. Para abrir manualmente em uma coordenada específica da tela (ou usar o modo sobreposto clássico dentro do Minecraft), execute no PowerShell da pasta extraída:

~~~powershell
./GeoScan.exe 1960 60
./GeoScan.exe --overlay -40 110
~~~

No modo `--overlay`, o primeiro número negativo mede a margem direita, positivo mede a margem esquerda e o segundo mede a margem superior; o painel mede 422 por 276 pixels, acompanha a janela do Minecraft e deixa os cliques passarem.

Protótipo externo de leitura. A abertura é manual a cada sessão. Você pode criar um atalho para GeoScan.exe na área de trabalho. O programa não distingue automaticamente mundos locais e servidores. Leitura e filtros testados nos mundos locais GeoScan NAT e TESTE. A leitura pode ficar indisponível durante rotação, movimento, agachamento, troca de região ou após atualizações. Ausência de um marcador não garante ausência de minério. Sem suporte validado para tela cheia exclusiva.

## Histórico de exploração

Com o Minecraft em primeiro plano, **Ctrl + Shift + H** alterna entre minérios e histórico. A lista mostra os cinco últimos pontos, do mais recente ao mais antigo. O primeiro ponto é a posição inicial. O próximo é registrado quando a distância horizontal entre blocos chega a três blocos ou a camada muda em pelo menos dois níveis. Teletransportes também contam. Os pontos verdes indicam direções dentro do raio de 40 blocos com posição válida. O histórico fica na memória e é descartado ao encerrar o radar. Se o atalho estiver ocupado, o painel continua no modo de minérios.

## Micro HUD opcional

No menu do botão direito, ative **Micro HUD sobre o jogo**. A faixa aparece no alto quando a janela do Minecraft está em primeiro plano. O mouse atravessa o painel. Repita a ação para ocultar. O alvo é o minério mais próximo do filtro atual. A seta curva indica o giro, Y indica a camada do minério e a seta vertical mostra quanto subir ou descer. O Warden tem prioridade. Se a leitura não for confiável, a faixa avisa que o Warden não está sendo monitorado.

O Radar e o Fauna podem ser abertos em qualquer ordem. O motor compartilhado inicia automaticamente. Não abra GeoScanEngine.exe manualmente. Os filtros antigos são lidos até a primeira gravação no novo formato. Os arquivos originais ficam preservados.

## Perfis de mundo

Com o Radar ao vivo, clique com o botão direito no painel externo ou no ícone junto ao relógio. Em **Mundo**, escolha ou crie um perfil antes de marcar a base ou salvar um ponto manual com Ctrl + Shift + R. Para consultar esse ponto, use **Ver ponto manual salvo**. A opção **Importar morte antiga** copia o arquivo global ultima-morte.csv sem substituir um registro existente.

O aplicativo começa em modo temporário e volta a ele se perder a leitura. A seleção descarta os pontos temporários. Confirme o perfil ao entrar e selecione **Usar sessão temporária** antes de mudar de mundo. O leitor não identifica o mundo automaticamente. Arquivos ficam em `%LOCALAPPDATA%\GeoScan\mundos`, separados por perfil e dimensão. Navegação ao vivo somente no mundo superior.

## Atalhos personalizados

Para trocar uma letra, crie `%LOCALAPPDATA%\GeoScan\atalhos.txt` com uma mudança por linha, por exemplo `C=V` para abrir baús com Ctrl + Shift + V. Use letras A–Z sem duplicar nenhuma tecla em uso. Reinicie o Radar. Se o arquivo for inválido, serão usados os padrões. O menu funciona mesmo com atalhos ocupados. Para encerrar pelo menu ou atalho, confirme a saída.

O alerta aumenta ao atingir 32 e 16 m. Ao se afastar, só diminui em 19 e 35 m.

## Voltar à base

Com o jogo em primeiro plano, **Ctrl + Shift + B** marca o bloco dos pés como base. Repita para limpar. O losango dourado na borda mostra a direção mesmo além dos 40 blocos. A distância horizontal é medida até o centro do bloco e as setas mostram o desnível em camadas. “Aqui” indica o mesmo bloco. Na mesma coluna X/Z com altura diferente, o radar indica 0 m na horizontal e a seta vertical mostra a diferença. Use Ctrl + Shift + H para consultar as coordenadas da base e os blocos restantes por eixo. Ao voltar ao mesmo bloco X, Y e Z, o topo mostra “CHEGOU À BASE” por seis segundos e depois “Base aqui”. No histórico, o aviso permanece enquanto você estiver nesse bloco. Em sessão temporária, a base desaparece ao perder o sinal ou fechar o radar.

## Seleção de minérios

Com o Minecraft em primeiro plano, pressione **Ctrl + Shift + F**. Use **Limpar**, marque um ou vários minérios e clique em **Aplicar**. Para voltar à seleção completa, use **Todos** e **Aplicar**. Esc cancela. A janela pode pausar o Minecraft. Volte ao jogo depois de aplicar.

Somente os minérios marcados entram na lista, nos pontos e no foco. A seleção fica salva em `%LOCALAPPDATA%\GeoScan\minerios.txt.v1` e vale para as próximas sessões. A base e o histórico são temporários.

## Orientação e foco

Quando a posição está disponível e falta orientação, o mapa mostra **NORTE ↑** com o norte no topo e o jogador como um círculo. As direções voltam a seguir a câmera quando a seta central reaparece.

**Ctrl + Shift + M** destaca um tipo por vez sem esconder os demais. No início, o destaque acompanha o mais próximo. O ciclo pula os tipos desmarcados e passa por diamante, esmeralda, ferro, carvão, cobre, ouro, lápis-lazúli, redstone, detritos e quartzo e volta ao mais próximo. O atalho também retorna do histórico ao radar.

O radar agrupa as variantes comuns e de ardósia pelo tipo e mostra as coordenadas do alvo destacado abaixo do círculo. “Sem sinal em 40 m” significa que o leitor não confirmou esse minério no raio atual. O anel central indica a mesma coluna X/Z. Use o desnível para localizar a camada. A distância em metros usa o centro horizontal do bloco e a altura da face inferior.

## Realm autorizado

Quando há uma única cópia legível de uma seção, o radar aguarda três leituras idênticas. Só entram blocos disponíveis no cliente. Se aparecer Ocultos pelo filtro, use **Ctrl + Shift + F**, **Todos** e **Aplicar**.

## Bússola de recuperação

Ctrl + Shift + D mostra a última morte lida nos dados do jogador. O GeoScan confere duas leituras da posição, dimensão e indicador de morte. A leitura inicial salva o ponto e uma mudança confirmada abre o painel. A navegação é para o mundo superior. O losango aponta para o destino e a seta vertical indica o desnível. Não é necessário ter a bússola no inventário.

Cada perfil guarda a morte por dimensão. A seta fica desativada até a confirmação. O registro da morte não informa se os itens ainda existem.

Ctrl + Shift + L mostra os drops carregados e prioriza diamantes e redstone. Ctrl + Shift + R grava um destino manual separado. Ctrl + Shift + B controla a base. Para trocar de versão, feche o radar antigo com Ctrl + Shift + G antes de iniciar este.

## Alerta de Warden

A faixa inferior acompanha o Warden carregado mais próximo. O W marca a direção e fica na borda se estiver além dos 40 m. A distância indicada inclui o desnível. A direção é relativa ao jogador ou cardeal quando falta orientação.

O alerta fica amarelo até 32 m e vermelho até 16 m. São limites do radar, sem garantia de segurança. O Windows pode silenciar as notificações. Um novo Warden pode demorar alguns segundos para aparecer. Sem detecção não significa área segura.

## Sonar do Warden
O som começa ligado. Use Ctrl + Shift + S ou clique com o botão direito no painel ou no ícone junto ao relógio e selecione Som do Warden. A escolha fica em %LOCALAPPDATA%\GeoScan\warden-som.txt. Em modo mudo a faixa visual continua ativa e os avisos do Windows sobre o Warden são suspensos.
Até 32 m, o intervalo cai de 1,5 s para 0,2 s à medida que a distância diminui. O som para se o alvo sair do alcance ou a leitura ficar desatualizada.

## Baús e Cidade Ancestral
Ctrl + Shift + C abre e fecha o painel. Ctrl + Shift + N alterna entre alvos. Os dois comandos também estão no menu do botão direito. O losango aponta para o bloco escolhido. No topo aparecem distância horizontal e desnível. Na lista aparece a distância em linha reta.
O painel conta blocos de baú, incluindo as duas metades de um baú duplo. Um gerador a até 6 m é sinalizado. Ardósia reforçada é uma pista de Cidade Ancestral. Gritadores, sensores e o Warden, sozinhos, não confirmam uma cidade.
A busca subterrânea usa seções legíveis no cliente até 160 m. Fora da área imediata, examina apenas as seções até Y 15 quando o jogador está em Y 64 ou abaixo. Sensores aparecem até 40 m. Os minérios mantêm o alcance de 40 m.
O conteúdo dos baús não é lido. Ctrl + Shift + L prioriza também itens raros reconhecidos no chão, como fragmentos de eco.
