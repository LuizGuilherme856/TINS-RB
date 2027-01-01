# Auto Playtest • diagnóstico e decisões antes da implementação

Auditoria do checkout Post-Incubation a partir de a5ad4aae, incluindo os arquivos locais CampaignBalance e CampaignRoute. A referência para um teste é sempre o conteúdo carregado pela versão em execução.

## Caminho da partida

- Unity 6000.3.23f1, URP 17.3.0, Input System 1.20, uGUI 2.0, Cinemachine 3.1.5, Localization 1.5.14, Test Framework 1.6, Steamworks.NET e Analytics 3.8.2. ML-Agents não está instalado. Inference e Navigation estão disponíveis.
- CampaignTitle → CampaignBase → CampaignTravel → uma das cinco cidades ou HR Floor one → CampaignMissionRuntime → liquidação e extração. Os índices das rotas persistem no save. O ensaio deve ler o catálogo, os pontos da rota e a edição. JourneyVerification força marcos para verificar o fluxo e não serve para medir habilidade.
- PlayerInputHandler já aceita AvenueCommands, com vetores limitados e bordas de botão da interface IAvenueInput. PlayerMovement aplica força ao Rigidbody2D, resolve paredes e mantém o jogador na área. GunManager rege pente, cadência, disparo e recarga. BeamMeleeAttack e BeamMeleeUsesManager validam cargas, acerto de recarga e flash. A esquiva depende da árvore. O callback legado de melee informa CanPerformMelee falso neste checkout. O agente deve preservar essa restrição e não chamar ataques diretamente.
- EnemySpawnManager combina terreno, grupos, pressão, ondas e pools. EnemyAI e MoveTowardsPlayer perseguem objetivos, com efeitos de clima, choque, flash e repulsão. EnemyHealth reativa a cada uso do pool. Não reutilizar velocidade lembrada de uma vida anterior. Observar só alvos em campo de visão, coletas, ameaças sinalizadas e informações fornecidas pela interface.
- A defesa depende de coleta, entrega, luz e ondas. Rede distribui entregas. Exploração usa mochila, tochas e interação final. Escolta depende de combustível. Em Sacrifício há duas barras, segmento, abertura e derrota por nascimento. O chefe exige objetivo e confronto. O fim é decidido pelo jogo, inclusive na destruição da Fornalha. O avatar da expedição já tem regras próprias de proteção. Medir também o dano à estrutura.
- CampaignProfile.CanBuy/TryBuy, requisitos da árvore, custos por nível, escolha de arma e recursos do planeta são a autoridade. As cartas de CampaignMissionBonus são temporárias. Campanhas sequenciais preservam saldos e compras. Séries independentes começam de uma cópia limpa. CampaignBalance fornece economia, dificuldade, recuperação e parâmetros do tutorial. Nunca balancear o asset a partir de uma medição.
- O modo trial de CampaignProfile evita gravar. Isolar também Load, SteamProgress e ajudas do menu de desenvolvimento. Não iniciar a base normal entre os ensaios. A referência analítica é um perfil separado do save real, inclusive na reprodução. Em cenários pré-configurados, registrar as condições de partida.
- FixedUpdate usa passo 0,02 s e maximumDeltaTime 0,333 s. Disparo, contato, animações e decisões também dependem de Update. As cartas e dicas usam tempo sem escala. O MMTimeManager altera o ritmo nas apresentações. Multiplicar só timeScale reduziria as oportunidades de decisão por segundo. Manter o mesmo orçamento de passos por segundo simulado, acelerar a entrega de frames, medir a vazão e limitar a solicitação quando não for sustentável. [Tempo da Unity](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Time-captureDeltaTime.html) · [Passo fixo](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Time-fixedDeltaTime.html)
- Gargalos prováveis a medir incluem recarga da cena, reconstrução de terreno, UI, áudio, renderização e consultas de física. Preferir consultas locais com buffers, caches, eventos e escrita incremental. Manter Animator de combate, callbacks de impacto, câmera lógica e física. Testar backends gráficos e sem render separadamente. [Argumentos do Player](https://docs.unity3d.com/6000.0/Documentation/Manual/PlayerCommandLineArguments.html)

## Escolha das técnicas

| Abordagem | Aplicação e custo |
| --- | --- |
| [Utility AI](https://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf) | Principal. Comparar o risco de deixar passar um inimigo com o custo de perder uma entrega. Os pesos, a decisão e a persistência são inspecionáveis. |
| Behavior Trees | Servem para sequências com condições. As ramificações por perfil e tipo de missão custariam manutenção adicional neste projeto. |
| Máquina de estados | Boa para iniciar, observar, pausar, concluir, interromper e restaurar. Em combate exigiria muitas transições concorrentes. |
| Mapas de influência | Amostrar o risco em rotas locais de saída e em várias distâncias economiza uma grade global do cenário. |
| [Steering behaviors](https://www.red3d.com/cwr/steer/gdc99/) | Compor aproximação, evasão, separação e desvio nas direções possíveis. O controlador real executa o resultado. |
| [Unity ML-Agents](https://unity-technologies.github.io/ml-agents/ML-Agents-Overview/) | Útil se houver treinamento recorrente, várias instâncias e ambiente estabilizado. Custo de operação alto para a primeira ferramenta. |
| Imitação | Os vídeos permitem calibrar comportamentos. Faltam os vetores de entrada sincronizados, estados completos e diversidade de demonstrações para treinar uma política. |
| Reforço | Pode descobrir formas inesperadas de jogar. Tem alto custo de amostragem e risco de explorar uma recompensa incompleta. |
| [Monte Carlo Tree Search](https://arxiv.org/abs/1802.06881) | Já foi usado com personas de playtest. Aqui não há modelo barato e reversível de física, efeitos e corrotinas. Preferir réplicas Monte Carlo de partidas reais. |
| [Evolução](https://arxiv.org/abs/2001.01326) | Adequada para combinações discretas de escolhas. Evoluir prioridades, executar somente compras legais, preservar elites e reservar seeds de validação. |
| [Otimização bayesiana](https://arxiv.org/abs/1206.2944) | Interessante para ajustar poucas variáveis contínuas caras. Um espaço de sequências com requisitos, níveis e orçamento variável exigiria outra representação e ajuste de modelo. |
| [Bandits](https://homes.di.unimi.it/~cesabian/Pubblicazioni/ml-02.pdf) | Úteis para distribuir testes entre candidatos já observados e escolhas com pouca cobertura. Uma recompensa isolada por habilidade pode confundir sinergia e ordem. Preferir avaliação contextual da estratégia inteira. |

As fontes acima motivam as escolhas. A integração, a calibração e a velocidade atingida precisam de validação própria no TINS. Comparações observacionais não isolam o efeito de uma compra. Reservar grupos de controle pareados e validação fora da amostra. O resultado publicado é a melhor estratégia observada nas condições especificadas.
