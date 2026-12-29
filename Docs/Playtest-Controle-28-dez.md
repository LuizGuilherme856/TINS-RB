# TINS-RB · Playtest com controle de 28 de dezembro

O retorno contém 107 observações. Foram 93 aprovações, 13 itens ignorados e uma decisão pendente, C051. Entre as aprovações há elogios, pedidos de estudo e pedidos de comparação. O retorno posterior, **TINS-Escolhas-UI.md**, escolheu 11 propostas e rejeitou 2. A escolha C051 A resolveu a pendência sobre a cura. O jogo continua no Unity 6000.3.23f1.

## O que experimentar

- **C003, C005, C022, C025, C038.** Áudio e vídeo ficam nas configurações atuais. O A aparece em Sair e o indicador de início foi reposicionado. A navegação ignora botões herdados que levavam ao antigo HUB. A proteção foi implementada sem reproduzir o travamento original.
- **C016, C017, C020, C021, C024, C027, C040, C046, C047, C084.** Na árvore e no mapa, o esquerdo navega, o direito move a área e os gatilhos ajustam o zoom. O foco da árvore centraliza a habilidade. O cursor no mapa pulsa em branco. Abrir uma estação e confirmar uma opção usam pressionamentos distintos. A compra usa A e o reembolso usa X ou quadrado.
- **C023, C029, C043, C044, C088, C090.** Laser ativo por padrão no controle, com opção de desligar. LT/L2 é a indicação principal para Flash e recarga ativa. RB permanece como alternativa. O teste de habilidade mostra o símbolo do botão e usa bipes mais discretos. Troca de arma bloqueada durante a missão.
- **C015, C019, C039, C057, C058, C059, C062, C063, C064, C066.** A nave começa com o quadro e a árvore. Adotei o primeiro gato para o abrigo, o segundo para expedições, três tentativas para o arquivo, a segunda arma para o arsenal e a purificação de Dumont para o canhão. Viagens em andamento mantêm a cabine. A câmera destaca cada novidade. O laboratório fica oculto. As dicas explicam a rota, lembram compras acessíveis e apresentam a primeira expedição. A tripulação só viaja para destinos liberados.
- **C049, C056, C061, C082, C096.** Uma dica surge após 30 segundos sem tentar o resgate. No resgate dedicado, o gato começa a cerca de 13 unidades da Fornalha. No abrigo, o botão Renomear abre um teclado de letras latinas e acentos. É possível continuar digitando diretamente no campo. Ronronar mais audível.
- **C008, C011, C013, C028, C032, C075.** Contadores compactos, com ícones e valores. A cura realça a vida na barra e tem som. A chegada indica missão, tipo e objetivo. Um colisor atrás da Fornalha impede que ameaças pequenas se escondam. A extração usa a arte existente da Couraçada na ponta do feixe.
- **C010, C045, C052, C055, C092, C093, C099, C102, C104.** Menos espera entre grupos no tutorial. A terceira missão de Dumont traz nove Pretinhos em grupo. O Rastejante do Bosque fecha o planeta. A faixa vermelha marca a onda. Uma entrega que atravessa a faixa inteira de uma vez pode pular a elite. Entrega parcial e chefe final mantêm o encontro. Kepler e a estreia de modos têm pressão inicial menor. O gelo desliza mais. Sobrevivência passou de 150 para 105 segundos.
- **C074, C076, C080, C081, C085, C086, C087, C091.** Nodos identificados por tipo e setor. Kepler limita o objetivo secundário a um. Na exploração, os depósitos surgem entre 11 e 17 unidades do centro. O aviso de apoio mostra a interação e explica que ativá-lo consome uma alma.
- **C030, C031, C034, C077, C106.** A entrada das cartas usa uma breve ampliação e acomodação. O foco responde com escala e som. A contagem de recompensas acelera e sobe de tom. O som de entrada anterior foi mantido após a rejeição de todas as opções de áudio.
- **C054, C067, C069, C070, C071, C072.** Na artilharia, o primeiro grupo tem 8 ou 11 alvos. Na fase seguinte, o olho central recebe dano direto. Romper o tentáculo com cinco tiros normais ou um carregado tira 10% do olho. Há clarão de acerto e intervalos mais curtos. A navegação descarta referências a botões destruídos. A exceção original não reapareceu nos testes.
- **C089, C103.** O chamado em torno de 35min08s e 40min51s coincidia com o som da nevasca. Substituí o efeito por um trecho de Magic Element Ice 02, com saída suave e volume menor.
- **C014, C035, C042, C097.** Mantive o painel de vitória, a sinalização amarela de compra e a indicação da arma equipada. **C007 e C068** estão em Docs/Backlog.md para o trabalho de arte da abertura e da artilharia.

## Aplicação das escolhas de interface

A galeria **Previa-Unity.html** reúne as capturas em português com um perfil isolado de teste. Os exemplos usam valores controlados para verificar o layout e a soma das recompensas. A galeria original permanece em **Escolhas.html**.

| Escolha | Resultado |
|---|---|
| C009 B | Pixel Operator HB do tema com contorno escuro no contador em campo. |
| C012 A | O canto superior esquerdo mostra temporariamente o objetivo secundário e reage às mudanças. O tutorial usa a barra para entregas. |
| C051 A | O valor de vida recuperado cresce e desaparece sobre a Fornalha. |
| C036 B | O painel de vitória mantém a moldura. A soma discrimina coleta, vitória e o adicional por objetivo. O cálculo usa as mesmas parcelas arredondadas que entram no saldo. |
| C044 A | O trilho ficou fino, com marcas, limites de acerto e pontas no cursor. A regra de acerto permanece a mesma. |
| C045 B | ELITE WAVE aparece sob a barra. A câmera recua após uma aproximação de 14% ao primeiro grupo visível, em 0,68 segundo. |
| C060 B | Diário com ícones e linhas separadas para abates, disparos, almas entregues e vitórias. |
| C065 A | A vitrine compara os sete itens. O abrigo e a tela de expedições dão acesso à mesma loja. |
| C073 A | A primeira vitória que libera uma rota anuncia o planeta antes dos botões. |
| C079 A | Ficha com estado do gato, botão de companhia, renomeação e atalho para móveis. A habilidade Gatos Coletores habilita levar o gato. |
| C083 A | Medalhão lilás no abrigo e no resgate. |
| C026, C034 | Nenhuma alternativa aplicada ao painel do planeta ou ao som de entrada das cartas. |

## Economia · C048, C094 e C095

Mantive as recompensas normais por vitória. Os valores abaixo excluem coleta, bônus opcionais e a recompensa especial do tutorial.

| Planeta | Almas | Material |
|---|---:|---|
| Dumont 14b | 220 | 5 Éter |
| Kepler 33b | 400 | 4 Cristais Frios |
| Kartsch 94a | 460 | 6 Granalitas |
| Lutz 45 | 540 | 2 Poeiras Estelares |
| Planck 21 | 620 | 3 Fragmentos Umbrais |
| Lattes 47 | 710 | 1 Núcleo Rubro |

Estimativa de vitórias a partir de saldo zero no planeta do material, sem outras compras. Quem já tem saldo pode comprar antes.

| Arma | Almas e material | Vitórias antes → agora |
|---|---|---|
| Legacy | 310 e 5 Éter | 1 → 2 |
| Crimson Heart | 450 e 7 Éter | 2 → 3 |
| Amber | 390 e 6 Éter | 1 → 2 |
| Moonlight | 660 e 6 Cristais | 2 → 2 |
| Triad | 790 e 7 Cristais | 2 → 2 |
| Setting Sun | 1.000 e 9 Cristais | 2 → 3 |

**C041.** A classe aparece na árvore e no arsenal para as seis armas e para a pistola inicial.

Em **Campaign → Skills**, selecione a habilidade e abra **Preços → Material por nível**. O primeiro item equivale ao desbloqueio. Os 17 upgrades com múltiplos níveis variam o material entre compras consecutivas na campanha completa. Por exemplo, Reparo da Fornalha custa 150 almas, depois 225 e 3 Éter, depois 338 e 3 Cristais Frios. A demo converte materiais posteriores em Cristais Frios.

### Teste de compra

Usei o catálogo e o perfil do jogo. Comecei com 18 almas coletadas e 7 de recompensa, comprei o Flash por 10 e simulei uma compra após cada vitória seguinte. Percorri as três ordens intermediárias de planetas e escolhi ora a opção disponível mais cara, ora a mais barata. Cada percurso simula a quantidade de vitórias definida no catálogo. Não há coleta adicional, bônus, derrotas ou compras extras no modelo.

Nas 168 decisões após a abertura, houve sempre uma compra possível. O mínimo foi de três opções no percurso de maior custo e cinco no de menor custo. **Ainda sobra saldo no fim.** Nas respectivas estratégias restaram 4.362 e 11.107 almas. Vale medir o saldo de jogadores que compram mais de uma vez por visita antes de reduzir recompensas. A simulação não garante uma compra após toda derrota ou sequência de gastos.

## Verificação

A rodada anterior às escolhas visuais em Play Mode usou perfil isolado e controle virtual do Input System. Foram 88 verificações automáticas, incluindo preços, comandos, foco, compra, artilharia até a vitória, nome do gato, horda, chefe, distâncias, sprite da nave, ícone do teste e duração da sobrevivência. A compra do Flash passou de 560 para 505 almas apenas na segunda confirmação. Parte das verificações de missão consulta o estado de execução diretamente. Não foi uma campanha inteira jogada manualmente.

Ainda vale avaliar a sensação do controle físico, o volume relativo na mixagem e os enquadramentos em movimento. O Inspector foi verificado por compilação. Referências locais de uGUI usadas para foco e confirmação incluem script-EventSystem.md e script-Button.md.

