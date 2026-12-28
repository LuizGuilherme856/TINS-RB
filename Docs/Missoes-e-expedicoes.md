# Missões e expedições

Campanha individual do TINS-RB, com base nas 34 decisões aprovadas no GDD de missões e expedições. Os nomes no menu vêm do catálogo do jogo. O primeiro planeta usa a chave interna `velaria` e aparece como Dumont 14b. O de neve usa `nivora` e aparece como Kepler 33b.

## Onde começar

1. Use **F** no quadro da nave. Na cidade, as quatro etapas atuais são de defesa clássica. O encontro com o gato da cidade segue a regra anterior.
2. Ao tentar descer em um mundo novo, confira o bloqueio. Na nave, vá ao terminal com mira à direita do quadro e use **F**. Mundos com progresso anterior preservam o acesso.
3. No primeiro combate, mire com o mouse e segure o botão esquerdo ou use o analógico direito e RT. Intercepte as criaturas, acerte o ponto exposto dos tentáculos e destrua o olho. É possível repetir o combate. Só a primeira abertura paga almas. Em combates avançados, segure o botão direito para carregar, use **R** para resfriar e **Espaço** para repelir.
4. Na superfície, selecione um local para ver a meta, as caveiras, a recompensa e os desafios. O pouso abre Minas, Resgate e Ninhos. Minas leva à defesa múltipla e Resgate leva ao Lago. Basta uma dessas duas rotas para chegar ao chefe. Travessia e Última luz são desvios opcionais. A primeira vitória em cada local ilumina o planeta. Só derrotar o chefe completa a purificação nos mundos com rotas.

## Regras de superfície

| Missão | Como jogar |
|---|---|
| Defesa | Leve almas à Fornalha. Ela começa com 5 PV e só recebe vida extra ou cura por depósito com habilidades. Os encontros de elite continuam obrigatórios. |
| Defesa múltipla | Abasteça todas as unidades e mantenha-as ativas. Cada uma tem luz, vida e cota próprias. Os avisos indicam a próxima ameaça. A queda de todas encerra a defesa. |
| Reconstrução | Vá aos destroços com uma alma, use **F** e aperte **F** no centro da faixa três vezes. Sair de perto cancela. O custo de uma alma no acerto e o retorno com vida cheia são provisórios. |
| Exploração | Siga os pulsos e os sinais no chão. O Flash revela depósitos por instantes. Reative os dois apoios com **F** e uma alma por posto se quiser estender a luz. Abra dois depósitos e volte à Fornalha ou explore a reserva antes de voltar. |
| Resgate | Siga o sinal e os miados, aproxime-se e use **F** para conquistar a confiança do gato. Volte à Fornalha e complete a extração para levá-lo à nave. Depois, o local vira uma defesa. |
| Travessia | A Fornalha percorre um trajeto com núcleo de luz pequeno e penumbra larga. Leve almas para mover a plataforma quando o combustível acabar. |
| Última luz | Reponha a luz por 150 segundos. Perder toda a luz põe a Fornalha em risco. |
| Ninhos | Cada ninho gera inimigos. Destrua os três com o Flash ou interaja de perto. A área de cada ninho destruído permanece iluminada. |
| Chefe | Abasteça a Fornalha e elimine o campeão. O planeta fica purificado e os outros locais continuam acessíveis. |

Os desafios aparecem a partir da terceira partida registrada. O limite por missão sobe de um para dois e depois três. Bônus de vitória chegam a 40% e se aplicam a almas e materiais, com arredondamento para unidades inteiras. Falhar em um desafio só custa o bônus correspondente.

## Tripulação

Use **F** no terminal à esquerda do quadro. Em **Viagens**, troque o destino no botão central e o tipo de viagem pelas setas laterais. Escolha gatos disponíveis e confira o tempo e a probabilidade antes de enviar. O relógio usa o tempo de jogo aberto, inclusive com os painéis abertos. O resultado fica disponível para receber uma vez. O grupo pode trazer uma recompensa maior, integral ou parcial, ou voltar cansado.

- **Postos** permite designar artilharia, radar, engenharia, exploração ou enfermaria. Selecione Descanso para liberar um gato. Para levá-lo à superfície, use o abrigo. A agilidade afeta a coleta em campo.
- **Móveis** permite investir almas em conforto e atributos. A torre de gatos libera a terceira vaga. A caminha ajuda na recuperação. Fazer carinho também pode reduzir o tempo de descanso.
- **Investigar sinal** revela as reservas escondidas nas próximas explorações em caso de êxito.
- Uma expedição pode estar ativa por vez. Durações base de 3, 5, 10, 8, 12 e 15 minutos. Os atributos do grupo ajustam o tempo e a chance. As quantidades, preços, dificuldades e tempos são valores iniciais para o playtest.

## Limites desta versão

A artilharia é uma primeira versão jogável em primeira pessoa com elementos 2D. A cabine e os encontros avançados usam arte e variações provisórias. Os nodos usam os cenários existentes de cada planeta. O novo texto de interface foi escrito em português. A tradução para os demais idiomas e a revisão de equilíbrio ainda precisam ser feitas.

Foram preservados o fluxo cooperativo, o final solar e os modos extras anteriores. A Caçada e a antiga sequência de modos na cidade foram reprovadas. As oito decisões do capítulo 9 permanecem abertas, inclusive a quinta etapa da cidade, a fila detalhada de elites, a regra de reconstrução por cinco almas, o drone, a emboscada em etapas, a perda de almas por contato, o sorteio de gatos extras e a proposta de primeira viagem guiada.

## Referência técnica

Os scripts ficam em `Assets/TINS - New Mechanics/Campaign/Runtime`. Rotas e compatibilidade de saves ficam em `CampaignRoutes.cs`, objetivos e luzes em `SurfaceField.cs` e `ExpeditionTask.cs`, desafios em `SideGoals.cs`, combate orbital em `OrbitalGunnery.cs` e a gestão de gatos em `Voyage.cs`. O shader `DiscreteDarknessBands.shader` combina as áreas de luz com a escuridão em faixas.

O projeto usa Unity 6000.3.23f1, uGUI e TextMesh Pro. A integração seguiu as convenções locais de CampaignPanel e os guias de Unity sobre interface, botões, linha de comando e testes em Play Mode.


## O que foi verificado em Play Mode

Foram usados perfis temporários isolados. As verificações cobriram abertura dos painéis, requisitos das rotas, repetição sem avanço duplicado, entrada nos oito tipos de missão, quantidade de Fornalhas em quatro planetas, perda de uma unidade, três acertos simulados e reconstrução, derrota da rede, revelação pelo Flash, luz dos ninhos destruídos, bloqueio da vitória com chefe vivo, parada sem combustível e fim do temporizador. O teste de tripulação enviou um gato, releu a viagem salva, avançou o relógio e conferiu o recebimento único.

Em modo de lote o mouse virtual ficou em (0, 0). Para testar o combate completo, uma execução de diagnóstico alimentou o canhão diretamente com a posição do alvo, o gatilho e passos de 50 ms. A vitória na neve ocorreu em cerca de 94 s simulados. O perfil gravou a abertura da órbita e a interface retornou ao mapa. O teste usa mira ideal. Os controles originais foram restaurados em seguida.

Ainda falta medir o ritmo com jogadores reais, testar os comandos físicos de mouse e controle, passar por todas as rotas de ponta a ponta e conferir a legibilidade em diferentes resoluções. A execução em lote também não mede a dificuldade de jogar sob pressão.
