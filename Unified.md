# GeoScan 2.5.0 · Janela unificada

O instalador MSI adiciona o GeoScan ao menu Iniciar do usuário atual. Para remover o aplicativo, use Aplicativos instalados no Windows. Os perfis ficam em %LOCALAPPDATA% e são preservados.

A edição portátil é independente. Extraia o ZIP em uma pasta com permissão de escrita. Mantenha o arquivo GeoScan.portable junto aos executáveis. Preferências e histórico são gravados em Dados, sem importar os perfis atuais. Não compartilhe a pasta Dados.

**Diagnóstico** ou **Ctrl + J** mostra uma leitura local do estado dos módulos. Salvar relatório gera um arquivo de texto sem coordenadas, nomes de mundos ou alvos. Use Tab e Shift + Tab para navegar e Esc para fechar os diálogos.


1. Extraia a pasta completa e mantenha GeoScanEngine.exe ao lado de GeoScan.exe.
2. Abra o Minecraft, entre no mundo superior e execute apenas GeoScan.exe. Feche os painéis antigos antes de abrir a janela unificada.
3. **Ambos** mostra os dois painéis. **Radar** e **Fauna** deixam só um à vista e escolhem o alvo do HUD. O monitoramento do Warden continua nos três modos.
4. **Ligar HUD** mostra uma faixa no topo enquanto o Minecraft está em primeiro plano. **Alvo** alterna entre o minério e o animal mais próximos do filtro. O HUD só usa animais com leitura atual. A distância considera a altura. A seta curva indica o giro e a vertical mostra quantos blocos subir ou descer. O aviso do Warden tem prioridade.
5. **Minérios** abre o filtro. Use **Espécies** para selecionar o grupo ou **Buscar** para procurar uma espécie. Para sair da busca, selecione **Usar filtros**. Os arquivos de filtros são compartilhados com as versões separadas.
6. **Menu** abre o perfil do mundo, histórico, base, retorno aos itens, som e outros controles. Na primeira visita, confirme o perfil em **Lugares → Escolher mundo**. O GeoScan tenta reconhecê-lo em retornos futuros. **Auto** indica uma estimativa. Confira o nome antes de marcar lugares. O diagnóstico (Ctrl + J) informa a origem da identificação.

O motor não fornece um ID do Realm. O reconhecimento procura coincidência única da última morte observada em leituras consecutivas ou de pelo menos seis veios em três chunks já conhecidos. As referências ficam no PC e não são aprendidas no modo sem spoiler. Mundos clonados ou com a mesma geração podem se parecer. Se faltar sinal ou houver conflito, use **Mortes → Sem perfil** e escolha o mundo manualmente. **Iniciar sessão temporária** desativa o reconhecimento até ativar um perfil ou reabrir o aplicativo.
7. **Fixar** mantém a janela acima das outras. A posição é salva ao sair. Ctrl + Shift + G solicita confirmação antes de fechar somente o GeoScan.

Só aparecem entidades e blocos disponibilizados pelo jogo. Sem leitura confiável, o HUD informa que o Warden não está monitorado. A faixa foi testada no Minecraft em janela e em tela cheia com F11 a 1920 × 1080. Tela cheia exclusiva e a troca entre monitores com escalas diferentes ainda precisam de validação.

## Comandos e ajustes

Com o GeoScan em foco, pressione **Ctrl + K** ou use **Menu**. Digite parte do nome do comando ou escolha **Agora**, **Buscar**, **Lugares** ou **Ajustes**. Em **Lugares**, use **Voltar à base** para ver a direção direta, a distância e o desnível de um único destino. **Parar retorno** sai da navegação e preserva a base. **Histórico da caminhada** mostra separadamente até cinco posições recentes. Essas posições não são lugares salvos. Para refazer as curvas de uma trilha gravada, escolha **Refazer trilha de volta**. **Agora → Voltar aos minérios** fecha a navegação. **Ajustes → Editar atalhos** permite trocar as letras e conferir conflitos. **Guia rápido** abre o guia de quatro passos.

A seta na borda aponta para o alvo principal. Uma posição antiga na busca de animais não é uma detecção ao vivo.

## Primeira abertura

O guia verifica o sinal dos dois painéis. Escolha o perfil certo e a posição da faixa no topo ou embaixo. Ao concluir, o guia deixa de abrir automaticamente. Use **?** para reabri-lo. A paleta de comandos organiza as ações em Agora, Buscar, Lugares e Ajustes. Use Ctrl + K, digite “base”, pressione ↓ e depois Enter para voltar à base. Antes da primeira volta, use **Marcar base**.

## Remover marcações

- Em **Lugares**, escolha **Remover ponto manual**, **Limpar base** ou **Remover trilha de volta**. O mapa das áreas visitadas permanece salvo.
- Para lugares nomeados, use **Lugares → Pontos salvos → Excluir**. Excluir o destino ativo interrompe a navegação até ele.
- Em **Mortes**, use **Remover** ao lado das coordenadas. A bússola do jogo e a caixa-preta permanecem intactas. Para evitar que a mesma leitura reapareça, o último ponto removido pode ficar oculto no arquivo até a próxima leitura diferente.
- Em **Agora → Perfis de expedição**, use **Remover** para excluir um conjunto de filtros. Para desfazer as marcações de mineração em conjunto, escolha **Mostrar novamente veios minerados** no modo Veios.

## Histórico de mortes

Abra **Mortes → Escolher mundo**, selecione o mundo e clique em **Ativar perfil**. Escolha as coordenadas para seguir em linha direta. Outra morte detectada entra na lista sem trocar o ponto escolhido. Para encerrar, use **Mortes → Parar resgate**. Durante uma falha, a direção fica pausada. Uma interrupção inferior a quatro segundos mantém o perfil se o terreno continuar compatível. Após perda prolongada ou quebra de continuidade, trocar filtros ou modos preserva o perfil suspenso. Se o reconhecimento identificar o mesmo perfil, o GeoScan recupera a trilha e o destino. Se identificar outro perfil, ativa esse mundo sem levar o destino anterior. Se houver dúvida, confira o mundo atual antes de clicar em **Retomar**. Em outro mundo, escolha o perfil correspondente.

O histórico local guarda até 4096 registros da Superfície por perfil. O horário indica quando a leitura foi observada. Sem perfil ativo, as observações ficam separadas em **Sem perfil** e exigem confirmação do mundo antes de navegar. A primeira leitura da bússola pode ser antiga. Mortes no mesmo bloco podem gerar uma leitura idêntica. A lista não confirma a presença de itens.

## Lugares e trilha

- Em **Lugares → Marcar lugar**, digite o nome e salve a posição atual. A estrela coloca favoritos primeiro. Para renomear, preencha o novo nome e use **Renomear** na linha desejada. **Ir** inicia a navegação. A posição registrada é a dos pés.
- Na entrada da caverna, escolha **Lugares → Iniciar trilha na entrada**. Para começar a volta, escolha **Refazer trilha de volta**. A rota reaproveita os pontos percorridos em ordem inversa. Siga cada ponto na altura indicada até alcançar o bloco inicial. Não há cálculo de obstáculos.
- Para usar a faixa sobre o jogo, ligue o HUD. O retorno usa o modo de minérios. O alerta de Warden continua prioritário. **Parar trilha e navegação** mantém os pontos gravados.
- A gravação para em caso de perda de sinal, mudança de perfil, morte confirmada ou salto maior que oito blocos em um eixo entre amostras. Saltos menores podem passar despercebidos. Para começar a volta, esteja a no máximo quatro blocos por eixo do último ponto.
- Os dados ficam em SQLite na pasta local de cada perfil e dimensão. Limites de 128 lugares e uma trilha de até 2.048 pontos por perfil e dimensão. A trilha anterior só é substituída após confirmação. A base continua no arquivo local compatível com a versão anterior.

## Atalhos do painel

Com o GeoScan em foco, Ctrl + 1 mostra ambos os painéis, Ctrl + 2 mostra o Radar e Ctrl + 3 mostra a Fauna. Em telas estreitas, o modo Ambos coloca um painel abaixo do outro, com rolagem. F6 leva o foco ao alvo para leitura com o Narrador e alterna entre os painéis visíveis. Tab e Shift + Tab percorrem os botões. Ctrl + K abre os comandos.

Em Acessibilidade, escolha 100%, 125% ou 150%. Ctrl + mais e Ctrl + menos também ajustam a interface, e Ctrl + 0 restaura 100%. O limite se adapta à largura da tela. A alteração fica salva para a próxima abertura. A faixa sobre o jogo permanece no tamanho compacto.

O botão Recalcular reinicia a escolha no painel visível. Quando ambos estão visíveis, recalcula os dois.

## Foco automático

O Radar fixa o bloco elegível mais próximo em distância 3D. O painel e o HUD seguem a mesma coordenada enquanto houver confirmação em 40 m, mesmo que outro bloco fique mais perto. Na Fauna, acompanham o mesmo animal em movimento enquanto o identificador local estiver disponível. Vale para um ou vários filtros. Em Veios, a prioridade escolhida define o grupo inicial.

Ao perder o sinal do alvo, a seta é suspensa por até 1,8 s de reconferência. Se o alvo não voltar, o próximo disponível é escolhido. A ausência pode ser coleta, saída de alcance ou perda de leitura. Mudar o filtro ou usar **Ctrl + K → Recalcular alvo mais próximo** permite uma nova escolha. Uma posição histórica de animal aparece identificada no painel, sem direção no HUD. O alerta de Warden continua prioritário.

## Copiloto de expedição

- Antes de sair, use **Lugares → Escolher mundo**. O perfil é uma confirmação manual. A leitura de terreno só está validada na Superfície. Após perder o sinal ou trocar de mundo, confira o perfil de novo. Em sessão temporária a base não sobrevive à perda do sinal.
- **Marcar base** passa a **Voltar à base**. Para salvar uma rota, inicie a trilha na entrada. Em **Ctrl + K**, procure **mapa** para ver os blocos registrados, escolher a camada e percorrer o histórico com as setas. Os segmentos amarelos começam após interrupções. O mapa guarda até 8.192 posições no perfil. O trajeto simplificado de volta fica separado.
- Em **Perfis de expedição**, salve a seleção de minérios e espécies com um nome. Aplicar usa esses filtros na sessão. O conversor Nether calcula X e Z manualmente, sem localizar portais.
- **Sem spoiler** oculta minérios e itens no chão e os remove dos novos registros do Radar unificado. Não altera arquivos anteriores. Volte à paleta para desativar.
- Procure **veios** e escolha a prioridade. A contagem mínima inclui blocos observados ligados por faces, com limite dos 64 grupos mais próximos em 40 m no instante da varredura. **Marcar minerado** oculta a referência local enquanto o grupo mantiver a mesma âncora. **Mostrar novamente** desfaz. Alterações no grupo ou na cobertura podem fazê-lo reaparecer.
- **Caixa-preta** guarda até 32 eventos no perfil escolhido. Registra até 60 segundos de observações locais antes da confirmação de uma nova morte na Superfície. A leitura inicial da bússola não gera evento. Mortes repetidas no mesmo bloco podem ser indistinguíveis. No mapa, anéis vermelhos indicam onde o jogador estava ao detectar o Warden.
- No resgate, **Via trilha** exige um trecho contínuo já registrado até a morte. Fora dele a indicação é direta e pode atravessar paredes. Posição não confirma itens presentes. O tempo restante é indeterminado porque o cliente não confirma a simulação da área no servidor.
- O HUD prioriza o Warden. Em **Ajustes** ligue, se desejar, **estéreo direcional** ou **voz local**. Ambos respeitam o controle principal do som. A voz depende de sintetizador instalado no Windows. "Sem detecção" não garante segurança. Uma ameaça em região ainda não indexada pode demorar mais para aparecer.
