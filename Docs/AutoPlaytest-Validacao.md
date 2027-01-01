# Auto Playtest • validação no TINS-RB

## Calibração dos pilotos

Referências locais em `E:\GameDev\TINS stuff\Videos`. Os dois vídeos são 1920 × 1080, 60 fps. Os tempos abaixo são posições na gravação. As descrições são observações visuais. Não havia um histórico sincronizado de botões e posição da mira.

| Referência | Duração | Momentos usados para interpretar a jogada |
|---|---|---|
| Gameplay angelica - 2026-12-31 12-47-18.mp4 | 51 min 46 s | Em 1min50s a jogadora atira para cima perto da Fornalha. Em 5min50s há um chefe no escuro e em 7min10s aparece a derrota. Em 20min30s há deslocamento para a direita perto do gato. Em 29min50s e 33min50s ela está junto ao núcleo. |
| Gamplay com controle - 2026-12-28 17-59-20.mp4 | 42 min 34 s | Em 4min30s há movimento e em 12min30s o jogador está junto à Fornalha. Em 13min50s aparece a barra de precisão. Em 28min30s ele ataca longe do centro e em 35min10s se desloca durante um aviso. |

Revisei quadros espaçados ao longo das duas gravações e amostras mais densas. Para medir movimento, usei OpenCV a 4 Hz em 9 janelas da primeira gravação e 10 da segunda. Inícios em segundos, respectivamente, 100, 555, 918, 1215, 1620, 1774, 2010, 2330 e 2578, depois 178, 245, 727, 806, 1055, 1695, 1769, 2010, 2093 e 2340. Reduzi para 960 × 540 e rastreei por correlação normalizada a cabeça do personagem e a Fornalha. A diferença entre os dois centros reduz o efeito da câmera.

Mantive a escala mais comum de cada gravação, correlação acima de 0,70 na Fornalha e 0,69 no personagem. Descartei saltos de pelo menos 1,55 larguras do molde da Fornalha por 250 ms. Classifiquei como quase imóvel o deslocamento abaixo de 0,12 largura no mesmo intervalo.

| Amostra | Quadros lidos | Pares aproveitados | Quase imóvel | Deslocamento mediano em larguras | Mudanças maiores que 45° em dois intervalos de movimento |
|---|---:|---:|---:|---:|---:|
| Iniciante | 1.260 | 125 | 36,8% | 0,449 | 18 de 49 |
| Médio | 1.648 | 306 | 25,5% | 0,510 | 48 de 143 |

A cobertura privilegia situações perto do objetivo, com pouca obstrução. Exigir correlação de 0,74 reduz as amostras a 87 e 181 pares e altera as pausas para 24,1% e 26,5%. A diferença entre os jogadores é sensível ao filtro. As janelas não são independentes. Uma pausa pode ser uma entrega, um bloqueio ou uma escolha de mira.

Ajustei a probabilidade condicional de interromper o movimento ao mirar para 0,48, 0,27 e 0,02. Os tempos mínimos de compromisso são 0,44, 0,30 e 0,14 s. Os valores permitem erros de coordenação, mudanças de alvo, visão periférica restrita e hesitação sob pressão. Não representam porcentagem total de imobilidade. As faixas de latência de 400–800, 200–400 e 100–180 ms, a dispersão angular e a antecipação ainda são hipóteses. O atraso observado inclui discretização de leitura e decisão. Falta medir o instante de aparecimento de uma ameaça contra a entrada física do controle, a mira real, a distância dos projéteis, o reconhecimento de objetivos e as escolhas sob cerco. O Expert não tem vídeo de referência.

## Ambiente e isolamento

Projeto Windows em Unity 6000.3.23f1. A primeira recompilação coincidiu com Play Mode no editor principal e apareceram erros em `HordeManagerCommunicator` e `EnemyHealth`. Continuei os ensaios em uma cópia isolada do projeto, com as alterações de campanha compartilhadas conciliadas. A execução de teste usou o Editor em batch e players de desenvolvimento IL2CPP x64 com `-batchmode -nographics`. Nenhum teste precisou publicar uma build na Steam.

As cópias da campanha e do backup mantiveram o mesmo SHA-256 dos arquivos capturados no início. A primeira tentativa simultânea revelou uma disputa de leitura no save legado `player.blood`. A falha foi técnica. O executor passou a isolar também o carregador legado, a gravação e o envio de pontuação. O snapshot intencional é uma leitura da campanha feita pelo menu. Não use arquivos de snapshot em repositórios públicos.

## Verificações repetíveis

- Unity Test Framework em Edit Mode, filtro `TINS.Tests.AutoPlaytest`. Os cinco casos cobrem perfis, detecção de bloqueio, comandos e intervalo de entrada, sandbox, políticas de compra e reprodução do estado do otimizador.
- Em Play Mode, abri o painel real em CampaignTitle, verifiquei 9 campos de entrada e o slider, ativei Debug e iniciei a missão. Durante uma pausa, tempo de missão e relógio virtual ficaram fixos em 5,5667 s e 7,55 s. Depois de continuar, a missão avançou, reiniciar trocou o ID e interromper retornou ao título com `timeScale = 1` e `captureDeltaTime = 0`.
- `python -B -m unittest discover -s Tools/AutoPlaytest -v` verifica cálculos, amostras pequenas, seeds repetidas e grupos incompletos. O caso de confirmação de sinergia usa dados sintéticos exclusivamente no teste.
- `python -B Tools/AutoPlaytest/verify.py PASTA` verifica os tickets, custos, ofertas e saldos. Com eventos verifica ordem temporal, disparos, acertos, dano, dano sofrido, abates e o evento final. O intervalo declarado por disparo admite um frame de diferença na borda de entrada. Antes dessa instrumentação o campo de intervalo valia zero.
- Para repetir o ensaio de velocidade use `-profile Medium -mission nivora:1 -strategy Heuristic -runs 7 -maxDuration 36 -seed 521` e acrescente `-speed` com cada valor da tabela. Execute `verify.py PASTA_1 PASTA_2 PASTA_5 PASTA_10 PASTA_20 --out velocidades.csv`. Os diretórios devem ser as pastas que contêm `runs.jsonl`.


## Velocidade e fidelidade

O primeiro comparativo de 20 partidas curtas motivou a revisão da transição entre cenas. No segundo, com 35, a leitura em tempo real da barra de precisão causou esperas excessivas em alta velocidade. Passei essa barra para o relógio virtual e limitei a insistência em coletas opcionais. O terceiro comparativo abaixo usou a build interna com essa correção, em paralelo a outros trabalhos da máquina, antes da correção das cartas. Não houve falha técnica nessa bateria.

Sete seeds pareadas por velocidade, nível Médio, estratégia Heuristic, Nívora 1, entrada Sector e limite de 36 s de combate. Um timeout não é destruição da Fornalha. O tempo efetivo desconta o carregamento. A análise de longo prazo deve incluir chefes e extração.

| Pedido | Efetiva média | Reação | Abates | Δ de abates e IC 95% pareado contra 1× | DPS | Parado | Progresso | Derrotas / limites |
|---|---:|---:|---:|---|---:|---:|---:|---:|
| 1× | 0,989× | 340 ms | 11,00 | referência | 2,48 | 8,76 s | 10,4% | 2 / 5 |
| 2× | 1,968× | 338 ms | 12,00 | +1,00 [−1,14 a +3,14] | 2,29 | 8,08 s | 11,9% | 1 / 6 |
| 5× | 4,941× | 343 ms | 11,14 | +0,14 [−2,02 a +2,31] | 2,40 | 8,47 s | 10,6% | 1 / 6 |
| 10× | 9,736× | 341 ms | 11,57 | +0,57 [−1,42 a +2,56] | 2,34 | 8,07 s | 11,9% | 1 / 6 |
| 20× | 19,545× | 341 ms | 10,57 | −0,43 [−2,19 a +1,33] | 2,38 | 7,60 s | 10,7% | 1 / 6 |

Nos contrastes de DPS, abates, progresso e duração, os intervalos incluem zero. O tempo parado caiu em 2×, 10× e 20×, com diferença de −1,17 s a 20× [−1,68 a −0,65]. A reação em 5× aumentou 3,2 ms [0,65 a 5,78]. São muitas comparações exploratórias sobre apenas sete pares. A estabilidade do passo não garante equivalência do jogo. Para decisões de balanceamento, use a mesma velocidade por grupo e repita os achados em 1× com seeds reservadas. O ajuste automático reage ao custo de cada frame e a desvios temporais. Não conhece antecipadamente a velocidade com fidelidade estatística.

A simulação usa `Time.captureDeltaTime` a 1/60 s, mantém o intervalo de física original, respeita câmera lenta e pausas, controla o ritmo de execução e virtualiza os relógios sem escala das mecânicas identificadas. Fast reduz pós-processamento, som e renderizações, preservando os objetos e animações que podem ser necessários. A reprodução não é determinística bit a bit. Física 2D, ordem de callbacks, pools, câmeras, corrotinas, variação de carga, chamadas residuais de Random e relógios de terceiros podem mudar a trajetória. Os fluxos específicos de ambiente, decisões, compras, cartas e evolução reduzem a interferência entre escolhas.

## Falhas investigadas

- Houve um acesso concorrente ao save legado e 1 falha técnica no primeiro lote paralelo. A proteção do legado antecede agora a inicialização do perfil.
- O processo IL2CPP não iniciou Python com Process.Start. O caminho nativo do Windows inicia somente o interpretador com o script empacotado, sem shell. O painel offline passou a ser produzido no fim da execução.
- O relógio da barra de precisão e a tentativa contínua de pegar um depósito prenderam o bot em Nívora. Após a correção, as 18 tentativas da mesma busca tiveram de 7 a 13 abates. O objetivo do ensaio de 30 s era testar o mecanismo de pesquisa.
- Em uma sequência de Velária e uma missão de Nívora, o indicador de dica aberta também significava que havia cartas na tela. O watchdog classificou as duas como falha técnica. A escolha da carta agora tem prioridade. Em nova execução o bot venceu as três etapas de Velária, comprou upgrades, escolheu cartas e concluiu as duas partidas em Nívora.
- Um disparo durante o embarque foi registrado com o horário congelado do fim do combate. A verificação de cadência detectou o problema. O gravador agora encerra a instrumentação do combate na resolução do contrato e ainda aguarda a extração para marcar vitória.


## Resultado da build de entrega

A build de desenvolvimento Windows x64 terminou com 0 erros e 489 avisos no total. Os cinco testes de Edit Mode e os três testes de Python passaram. Compilei também os arquivos C# do projeto principal com Roslyn e as referências do Unity para Editor, desenvolvimento e distribuição. Os três conjuntos passaram. Na configuração de distribuição o executor ficou excluído. Não produzi uma build comercial. O diálogo de cena alterada externamente na CampaignBase do editor principal ficou pendente durante a conferência. Não recarreguei a cena nem descartei possíveis edições.

No menu em Play Mode verifiquei que o botão ficou abaixo de Sair, sem interseção com os demais botões a 640 × 480. O slider aceitou 2,75×. A sessão Fast configurada pelos campos do painel executou uma tentativa de 9 s a 2,32× e restaurou o relógio. O editor de teste rodou sem GPU. A leitura dos objetos da UI não substitui uma revisão visual em resoluções reais nem uma sessão com o controle físico.

### Partidas de integração

Foram 65 registros com eventos na build final. Um é reprodução, excluído das médias. Entre os 64 restantes houve 7 vitórias com extração, 22 derrotas por condição de jogo, 35 limites de duração e nenhuma falha técnica. Estes lotes usam condições, orçamentos e limites diferentes. A proporção total de vitórias não representa a dificuldade da campanha.

- Em Velária, o Expert venceu três vezes em sequência. As almas de entrada foram 500, 528 e 282. Os gastos foram 0, 466 e 258. As recompensas foram 28, 220 e 264. A última saída deixou 288. Escolheu duas cartas na segunda partida e outras duas na terceira.
- O Médio venceu duas partidas em Nívora 2 no Cycle. O Expert venceu duas de Sacrifício em 23,98 s e 24,23 s. Também iniciei Nívora 4 no Eclipse, 6, 9, desafio de arma, sobrevivência e Sol. Nívora 6 atingiu o limite de 65 s. As outras cinco terminaram em derrota. Isto verifica o carregamento, controle e classificação dos resultados. A competência do piloto para vencer esses setores ainda precisa de ajustes e amostras maiores.
- Executei seis políticas, incluindo uma ordem fixa no teste de estabilidade. Interrompi um worker da busca após a 5ª tentativa, retomei pelo checkpoint e validei todos os 18 registros. Foram quatro candidatos, duas réplicas por candidato, duas gerações e duas réplicas em seeds de validação. A melhor ordem observada foi `flash-repulsion,weapon-auto-pistol,gun-damage`. Duas tentativas posteriores reutilizaram a ordem. As partidas tinham limite de 30 s. O resultado serve para verificar a busca, sem demonstrar superioridade em uma missão completa.
- Reproduzi o ticket 11 da busca, seed 1398733087. O perfil, cenário, compras, limite e 13 abates se repetiram. Foram 55 disparos e 30 acertos na original e 62 disparos e 32 acertos na reprodução. Para comparar versões, use blocos de seeds e meça a variabilidade dentro de cada versão.
- O controle de `speed` e `gun-damage` executou 16 partidas, com dois blocos por fase. A interação média na função de dano foi −0,0012 na validação, com IC 95% de −0,0878 a +0,0855. **Amostra insuficiente**. O mínimo configurado é 30 blocos por fase. A comparação de versões foi exercitada com duas builds internas do laboratório e quatro seeds por grupo. Não houve alteração intencional no dano da arma ou na vida dos inimigos.
- Conferi as sete abas do HTML em navegador local, incluindo os detalhes de cada tentativa selecionável e a comparação pareada. O relatório funciona sem servidor. Se mover os arquivos brutos, gere o painel novamente para atualizar os caminhos absolutos dos tickets.

### Perfis na mesma missão

Nívora 1, Normal, Heuristic, Budget de 500 almas e 8 de cada material, seed de lote 806, cinco réplicas por perfil, duração máxima de 68 s e dois workers simultâneos. Valores médios, com precisão calculada por partida.

| Perfil | Reação | Precisão | Duração | Abates | DPS | Avanço |
|---|---:|---:|---:|---:|---:|---:|
| Iniciante | 680 ms | 43,6% | 30,20 s | 8,2 | 1,68 | 7,0% |
| Médio | 343 ms | 68,3% | 46,28 s | 19,8 | 3,94 | 19,3% |
| Expert | 160 ms | 83,3% | 54,16 s | 24,0 | 5,41 | 22,1% |

A Fornalha caiu em todas as 15 partidas. O primeiro ponto a investigar é se o piloto abandona a área para coletar enquanto um inimigo se aproxima. Cruzar as decisões de coleta, os danos na torre e o vídeo de uma tentativa antes de mudar o jogo. Os perfis têm desempenho distinto nesta amostra. Ela não permite atribuir as derrotas ao balanceamento.

### Estabilidade e custo

Executei um processo de 100 partidas consecutivas com `-profile Expert -mission nivora:1 -start Budget -strategy Fixed -fixedBuild speed,gun-damage -runs 100 -seed 7 -maxDuration 25 -detail false`. As 100 chegaram ao limite programado, sem falhas técnicas. Foram 2.501,65 s de combate em 148,09 s somando os tempos reais gravados nas tentativas. A média das taxas por partida foi 23,64× descontando carregamentos. Não equivale à taxa sustentada do processo inteiro. As dez primeiras medições de memória alocada pelo Unity tiveram média de 371,78 MB e as dez finais, 373,00 MB. A memória gerenciada variou de 43,31 a 55,40 MB, com médias inicial e final de 51,06 e 53,27 MB. Não houve crescimento grande nesse intervalo. O ensaio não descarta vazamentos lentos, de GPU ou de sessões com milhares de tentativas.

### Limites da validação

O teste não exercitou um snapshot privado pela interface, uma conta Steam com backend ativo, analytics reais, a navegação na nave, cooperativo, artilharia, milhares de runs nem todas as combinações possíveis de build e edição. Não foram enviados placares. Não alterei custos, vida ou dano para favorecer os bots. Os alertas ajudam a selecionar hipóteses. Eles não editam o catálogo.

Para repetir o fluxo de integração no Unity usei as referências locais `common-workflows`, `integration-advanced`, `playmode-verification-loop` e `unity-cli/references/build-run-test.md`. A comparação de arquiteturas e as referências de pesquisa estão em [AutoPlaytest-Arquitetura.md](AutoPlaytest-Arquitetura.md).
