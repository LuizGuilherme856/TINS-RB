# Campanha do TINS

## Ajustes no Inspector

Os caminhos desta tabela partem de `Assets/TINS - New Mechanics/Campaign`. Ajuste os assets fora do Play Mode e inicie uma nova missão para testar. A simulação de encontros e o jogo usam o mesmo cálculo e modificam apenas uma cópia do elenco.

| Ajuste | Asset | Efeito |
| --- | --- | --- |
| Economia | `Resources/CampaignBalance.asset` → Economy | Bônus inicial, taxa de reembolso, almas por drop e recuperação na derrota. A referência por planeta continua no catálogo. |
| Tutorial | Mesmo asset → Tutorial | Etapas × almas por etapa definem a meta. Os padrões são 3 × 6. A pausa depois de entregar uma leva usa o tempo efetivo anterior de 0,4 s. |
| Fornalha | Mesmo asset → Furnace | Vida antes dos upgrades e almas por cura no primeiro nível de reparo. |
| Abertura, ciclos e eclipse | Mesmo asset → Difficulty | Quantidade e tempo iniciais, intervalo e recuperação, reforços, multiplicador dos grupos de elite. |
| Flash | `Resources/FlashData.asset` | Cone, alcance, recarga e multiplicador de dano contra atordoados. |
| Cartas | `Resources/MissionUpgrades.asset` | De uma a três opções no layout atual. O progresso em ordem crescente define quando há uma oferta. Deixar a lista vazia desativa as ofertas. Os efeitos são únicos por missão. |
| Planeta | `Resources/CampaignCatalog.asset` | Recompensas, raios, pré-requisitos, rota, inclusão na demo e quantidade de Fornalhas em defesa múltipla. |
| Encontros | `Mission Enemies/Planeta N.asset` | Vida, intervalo, limite, tropas e ajustes de elite por setor. O botão **Simular setores da campanha solo** considera uma vitória por setor anterior, ciclo inicial e sem eclipse. |
| Progressão de vida | Mesmo elenco → Health Step Radius | A vida sobe por faixas do raio de pressão. O número de passos é a diferença entre a faixa atual e a faixa inicial. `Wave Radii` continua controlando os avisos. |
| Variantes especiais | Mesmo elenco → Variant Interval | Zero desliga. O primeiro e o segundo tipo se alternam pelo intervalo. Elites também recebem uma variante quando o sistema está ativo. O raio da Sentinela e a fração de dano protegido ficam no mesmo asset. |

## Criar conteúdo

- Para mudar o dano, abra o `GunData` da arma e edite `damage`. Em **Tools → TINS → Combat Preview**, selecione a arma, o planeta e o inimigo. O cálculo por projétil considera voo, nível de dano, dispersão, primeira bala e atordoamento. Resistências, críticos, modificadores herdados e efeitos especiais não entram na estimativa.
- Para criar uma variante, selecione a raiz de um prefab de inimigo e use **Assets → TINS → Create Enemy Variant**. Escolha um novo nome. Edite o novo `EnemyData` e adicione o prefab gerado à lista de inimigos do planeta, com peso e raio mínimo. Revise componentes especiais que usem dados próprios.
- Para criar um mapa ramificado, duplique `Surface Route.asset` e atribua a cópia ao planeta. Os índices começam em zero e ocupam bits no save. Preserve a ordem dos pontos publicados e acrescente novos ao final, até 31. Basta concluir um predecessor. O índice do chefe define o ponto de purificação. Sem rota, o mapa usa a sequência linear. Os ajustes de elite do elenco usam setores a partir de 1.
- Para uma habilidade cadastrada no catálogo, abra `CampaignBase`, execute **Tools → TINS → Skills → Sync missing nodes in open Base** e salve a cena. O comando acrescenta nós e conexões novos. Ele preserva o layout manual e não exclui nós antigos. Um efeito inédito ainda requer código.
- Execute **Tools → TINS → Validate Campaign Content** depois de editar. Incluir um planeta ainda exige arte, marcador, textos e configuração da cena adequada. O verificador não substitui um teste de jogo.

## Verificações

Os scripts em `Tools` são sondas para `script eval` do Unity. Os testes de saldo usam perfil isolado. `BalanceProbe.cs` e `ContentProbe.cs` verificam os padrões publicados. Caso o balanceamento mude intencionalmente, revise também as expectativas.

`CampaignPerfProbe.cs` mede uma janela de 120 frames no Play Mode, usando `ProfilerRecorder`. O log grava mediana, percentil 95 e máximo em ms, KiB de alocação por frame e MiB de memória. O custo do Editor e a distribuição dos inimigos afetam a amostra. `CampaignLoopProbe.cs` força o encerramento com vitória, move o jogador ao feixe e aguarda o retorno à Base. Ele exige um perfil de teste após o tutorial.

## Medições no Unity 6000.3.23f1

Em Velaria, os inimigos foram posicionados pelo spawner do jogo com o limite de quantidade suspenso para o teste. A Fornalha e o jogador ficaram protegidos para que a fase não terminasse durante a amostragem. Cada linha corresponde a 120 frames em Play Mode. O tempo de criar o grupo ficou fora da janela.

| Cenário | PlayerLoop mediano | PlayerLoop p95 | Física 2D p95 |
| --- | ---: | ---: | ---: |
| Início do tutorial, antes do primeiro inimigo | 7,8 ms | 9,3 ms | 0,07 ms |
| 50 inimigos | 10,4 ms | 11,5 ms | 0,23 ms |
| 100 inimigos | 14,4 ms | 15,4 ms | 1,04 ms |
| 200 inimigos | 26,8 ms | 36,1 ms | 13,62 ms |
| 200 inimigos em uma segunda distribuição | 36,3 ms | 46,5 ms | 21,05 ms |

A distribuição e o tempo de aproximação diferiram entre as duas sessões. Os dados não permitem concluir que houve ganho global de FPS. Não houve medição separada para o A*.

- Uma chamada de ricochete com 200 alvos passou de 3,41 ms para 0,067 ms em média em dois lotes de 48 chamadas no Editor. O teste usou dano mínimo para preservar o grupo. O registro local foi comparado com os inimigos ativos, inclusive ao desativar e reativar uma instância.
- Na repetição com pistola automática, o teste chamou o disparo da arma diretamente. Houve 57 disparos e 132 mortes, sem pausa para escolher cartas. O p95 do PlayerLoop chegou a 135,9 ms. O custo inclui física, efeitos e mortes. Não é uma medição da cadência normal da arma.
- A purificação eliminou todos os 149 inimigos restantes em uma sessão e todos os 68 na outra. As sessões tiveram picos de alocação de cerca de 1,46 MiB e 0,78 MiB por frame.
- Em um teste concentrado, 100 cristais surgiram junto ao jogador, foram coletados e chegaram à Fornalha em aproximadamente 14,6 s. O raio por alma ficou em 0,01 apenas nessa instância para evitar o encerramento precoce. A criação simultânea teve um pico de alocação de cerca de 2 MiB. O teste não demonstra que o custo se repete em uma partida normal.
- Em cinco vitórias com encerramento forçado e extração pelo feixe, o saldo aumentou 220 almas por vitória. A Base terminou cada ciclo com zero missões e inimigos ativos e uma cópia de RunData. A memória total alocada pelo Unity variou de 1.434 a 1.456 MiB entre os cinco retornos. Esse intervalo curto não exclui vazamentos.
- Na Avenida, duas instâncias do jogador tiveram vida e listas de armas independentes. O teste não cobriu partida pela rede ou dois controles físicos.

Priorize uma captura em build de desenvolvimento durante aglomerações na Fornalha, com marcadores de física, navegação e efeitos de morte. Evite alterar a matriz de colisão ou adotar pooling de cristais com base apenas na criação artificial de cem itens simultâneos.
