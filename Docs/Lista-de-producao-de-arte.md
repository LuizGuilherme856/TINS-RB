# TINS-RB · Lista de produção de arte

Referência do projeto em `035bcda4`. Inventário para substituir arte provisória em jogo. Cada caixa representa um conjunto de entregas. As prioridades e a divisão das animações são sugestões de produção. Os nomes dos lugares e dos inimigos seguem o português do jogo.

| Prioridade | Quando produzir | Critério |
| --- | --- | --- |
| P0 | Primeira entrega | Leitura do combate, orientação e conteúdo da demo em Dumont e Kepler |
| P1 | Campanha completa | Quatro mundos novos, inimigos, chefes, Sol, efeitos e desfecho |
| P2 | Acabamento e publicação | Variações decorativas, restauração da nave e exportações para a Steam |

**Ordem sugerida.** Testar o Corredor, o Devorador de almas e Argus juntos na Avenida. Repetir o teste no gelo com o elenco de Kepler. Aprovar um mapa de cada bioma seguinte antes de produzir as demais variações. Reservar uma etapa própria para a batalha solar e o reencontro.

## Entregas comuns a todos os planetas

### P0 · Leitura do combate

- [ ] **Aviso de investida.** Seta direcional no chão, preparação, disparada e cancelamento pelo Flash. Diferenciar da seta de destino pela silhueta.
- [ ] **Área de ataque.** Contorno, indicação de tempo, impacto e interrupção. Usar o alcance real de dano como limite. A marca precisa funcionar sozinha ou em grupos de três e cinco.
- [ ] **Alvo de caçada.** Mira que acompanha a criatura sem ocultar sua animação.
- [ ] **Objetivo fora do campo de visão.** Seta de navegação para resgate, depósito, caçada, purificação e final. Preservar a indicação de extração já existente.
- [ ] **Núcleo de corrupção.** Intacto, atingido pelo Flash e dissipando. A mesma arte pode ser usada nos três pontos de uma missão.
- [ ] **Marcas de inimigos.** Insígnia de elite e de chefe. Substituir os símbolos genéricos de velocidade, roubo ou dreno, proteção, explosão, emboscada, divisão e escuridão onde ainda forem necessários.
- [ ] **Estados de combate.** Impacto, atordoamento pelo Flash e interrupção de ataque. Usar a mesma linguagem visual nos seis mundos.

### P0 · Habilidades disponíveis desde a demo

- [ ] **Luz Residual.** Ícone e clarão em cadeia a partir de um inimigo atordoado derrotado.
- [ ] **Tiro Perfurante.** Ícone e traço que atravessa o primeiro alvo.
- [ ] **Ressonância.** Ícone, onda na entrega de almas e sinal de cura do jogador.
- [ ] **Rastro Solar.** Ícone, chama deixada pelo dash e dissipação do rastro.
- [ ] **Santuário.** Ícone, pulso defensivo da fornalha e recuperação de vida.
- [ ] **Ricochete.** Ícone de carta e desvio do disparo entre alvos. Hoje usa o ícone de Disparo Duplo.
- [ ] **Supernova.** Ícone de carta e explosão no primeiro alvo do Flash. Hoje usa o ícone de Área do Flash.
- [ ] **Sobrecarga.** Ícone de carta que comunique cadência de tiro. Hoje reaproveita o de dano da arma.

**Base de animação sugerida para cada criatura e chefe.** Silhueta própria, repouso, deslocamento, antecipação, ataque, recuperação, reação ao dano, atordoamento e morte. Acrescentar os estados específicos abaixo. Em chefes, deixar legível a mudança de intensidade na segunda metade da vida. Reaproveitar efeitos compartilhados nas listas individuais.

## 1 · Dumont 14b · Cidade

**P0.** Preservar os cenários urbanos, inclusive a Avenida.

- [ ] **Corredor.** Postura inclinada, preparação travada, disparada, frenagem e queda. A seta deve coincidir com o sentido do corpo.
- [ ] **Devorador de almas.** Busca da alma no chão, absorção, estado carregado e liberação ao morrer. É o ladrão de almas citado na lista anterior.
- [ ] **Argus.** Chefe com silhueta distinta do Corredor. Preparação, investida pesada, rastro, impacto, interrupção e derrota.

## 2 · Kepler 33b · Gelo

**P0.** Preservar a arte Geada. Conferir a leitura das novas silhuetas e áreas de perigo em neve clara e durante a nevasca.

- [ ] **Escudeiro.** Corpo, ativação do escudo, aura de proteção aos aliados, quebra pelo Flash e retorno da proteção.
- [ ] **Bombardeiro.** Corpo, preparação, indicação de queda da bomba, explosão e dissipação.
- [ ] **Boreas.** Chefe, preparação e rajada de gelo transversal. Mostrar três impactos e depois cinco na fase intensa. Incluir interrupção e derrota.

## 3 · Kartsch 94a · Oceano

**P1.** Referência interna `marevia`. Começar pela Orla, usada em duas missões.

- [ ] **Orla.** Piso e composição da costa nas missões 1 e 4.
- [ ] **Nácar.** Segunda composição de costa e canais.
- [ ] **Atol Lyra.** Terceira composição, com recifes e passagens legíveis.
- [ ] **Tálassa.** Arena do chefe com espaço para a onda de maré.
- [ ] **Cenário compartilhado.** Três grupos de corais ou formações marinhas, bordas do canal, correnteza, espuma e transição entre maré baixa e alta.
- [ ] **Divisor.** Corpo e morte com divisão em duas criaturas. Um sprite animado de filhote pode servir às duas e às invocações de Nereus.
- [ ] **Parasita.** Aproximação, fixação na fornalha, pulsos de dano e desprendimento.
- [ ] **Nereus.** Preparação, onda com impactos alinhados em profundidade, invocação dos filhotes, interrupção e derrota.

## 4 · Lutz 45 · Deserto mineral

**P1.** Referência interna `asterim`. Kartsch e Lutz podem ser produzidos em paralelo após Kepler.

- [ ] **Zéfiro.** Piso e composição de dunas nas missões 1 e 4.
- [ ] **Al Khar.** Segunda composição do deserto.
- [ ] **Kharis.** Terceira composição, com terreno mineral.
- [ ] **Mina Helion.** Arena com espaço para os impactos em anel.
- [ ] **Cenário compartilhado.** Três formações minerais, dunas e cristais. Frente de tempestade, poeira, movimento sob a areia, aviso da área, ruptura e retorno ao solo.
- [ ] **Estilhaçador.** Preparação, granada mineral, estilhaços e três explosões em linha.
- [ ] **Imitador.** Disfarce com a aparência do depósito de poeira solar existente, revelação por proximidade ou Flash, ataque e morte.
- [ ] **Helion.** Preparação, ruptura central e impactos ao redor do jogador, interrupção e derrota.

## 5 · Planck 21 · Floresta viva

**P1.** Referência interna `dorsalia`.

- [ ] **Selva Íris.** Piso e composição de vegetação nas missões 1 e 4.
- [ ] **Sylva.** Segunda composição da floresta. O local tem o mesmo nome da chefe.
- [ ] **Vale Éolia.** Terceira composição, com caminhos legíveis entre as raízes.
- [ ] **Arbor.** Arena da chefe.
- [ ] **Cenário compartilhado.** Três formações vegetais, raízes, brotos e flores. Mostrar estado dormente, abertura na luz, área de lentidão dos inimigos e retração no escuro.
- [ ] **Sanguessuga.** Aproximação, conexão com a fornalha, sucção de luz e rompimento. Diferenciar do dano do Parasita.
- [ ] **Perseguidor.** Camuflagem na escuridão, revelação pelo Flash, ataque e retorno à sombra.
- [ ] **Sylva, chefe.** Trilha de raízes entre a fornalha e o jogador, impacto, regeneração, interrupção e derrota.

## 6 · Lattes 47 · Mundo consumido

**P1.** Referência interna `varkora`.

- [ ] **Umbral.** Piso e composição do terreno consumido nas missões 1 e 4.
- [ ] **Vorax.** Segunda composição de terreno e fendas.
- [ ] **Ínferos.** Terceira composição de superfície corrompida.
- [ ] **Nadir.** Arena do chefe.
- [ ] **Cenário compartilhado.** Três formações corrompidas, veios, fissura em abertura, janela de ameaça, fechamento e recuo da luz se houver um inimigo dentro.
- [ ] **Caçador das sombras.** Camuflagem, aparição antes do salto, investida e aterrissagem.
- [ ] **Devorador de luz.** Criação, manutenção e dissipação do bolsão de breu. Deixar perceptível o limite do efeito.
- [ ] **Umbra.** Impactos em zigue-zague, expansão da zona escura, interrupção e derrota. Reutilizar a base do efeito de breu.

## Sol · Nódoa e epílogo

**P1.** A animação da Nódoa do mapa é usada na batalha. Manter a do mapa e produzir as ações específicas do confronto.

- [ ] **Fase 1 · Defesa.** Superfície eclipsada, formações de terreno, coroa solar, sombra da Nódoa e transição de entrada na entidade.
- [ ] **Fase 2 · Interior.** Ambiente interno, véu escuro, trilha revelada pelo Flash e um conjunto de ponto fraco oculto, exposto e desativado, reutilizado em quatro posições.
- [ ] **Fase 3 · Resgate.** Libertação do gato laranja, área de ameaça contra ele, três núcleos finais com estados ativo e destruído e restauração do Sol. Pode reutilizar a base dos núcleos de purificação.
- [ ] **Nódoa em combate.** Silhueta de batalha, preparação, ataque, reação à perda de cada ponto fraco, ruptura e dissipação. Conservar a identidade e a animação ociosa existentes.
- [ ] **Epílogo.** Terra animada na janela, transição de amanhecer, luz na cabine e composição do reencontro antes dos créditos. Aproveitar o gato laranja e o carinho existentes.

## Nave · Itens compartilhados

### P0 · Estações visíveis desde o início

- [ ] **Laboratório.** Terminal próprio e símbolo de frasco.
- [ ] **Abrigo dos gatos.** Estação própria e símbolo de pata.
- [ ] **Arquivo de bordo.** Terminal próprio e símbolo de páginas.

As três estações usam a mesma base provisória. Cada uma precisa ser reconhecível pela forma mesmo sem ler o nome ou perceber a cor.

### P2 · Vida a bordo

- [ ] **Descanso.** Caminhas individuais e em dupla, com posição adequada para gatos deitados.
- [ ] **Brinquedos.** Bolinha e variações para as brincadeiras.
- [ ] **Restauração.** Luminária apagada e acesa, vegetação e vasos. Montar como peças independentes que aparecem conforme a purificação.
- [ ] **Seis lembranças.** Uma amostra de cada planeta para a nave, substituindo os depósitos em miniatura. Manter os depósitos originais nas missões.

## Steam · Conquistas

**P2.** Revisar os ícones de `Resources/AchievementIcons` antes de redesenhar. Preparar 20 pares de imagens, cada par com versão conquistada em cores e bloqueada em cinza. A lista de nomes e os identificadores oficiais do projeto estão em [Steam-achievements.tsv](Steam-achievements.tsv).

- [ ] Primeira luz · cor e cinza
- [ ] Amanhecer urbano · cor e cinza
- [ ] Pegadas no gelo · cor e cinza
- [ ] Degelo · cor e cinza
- [ ] Guarda impecável · cor e cinza
- [ ] Linha de defesa · cor e cinza
- [ ] Contra a maré · cor e cinza
- [ ] Última trincheira · cor e cinza
- [ ] No ponto · cor e cinza
- [ ] Ritmo de luz · cor e cinza
- [ ] Cem centelhas · cor e cinza
- [ ] Banquete solar · cor e cinza
- [ ] Achado valioso · cor e cinza
- [ ] Nada se perde · cor e cinza
- [ ] Dose dupla · cor e cinza
- [ ] Faça-se luz · cor e cinza
- [ ] Em ascensão · cor e cinza
- [ ] Arsenal de bordo · cor e cinza
- [ ] Passageiro felino · cor e cinza
- [ ] Já chega! · cor e cinza

## Referências técnicas para a entrega

Os valores abaixo descrevem os substitutos em uso. Manter o tamanho aparente em jogo, o ponto de apoio no chão e a correspondência com as colisões. Separar o chão, obstáculos e efeitos móveis em camadas. Uma biblioteca de peças pode atender aos quatro cenários de um planeta.

| Elemento | Referência atual | Arquivos de integração |
| --- | --- | --- |
| Piso dos quatro mundos novos e do Sol | 1280 × 1280 px, 12 pixels por unidade. Ordem das composições por missão nos planetas 1, 2, 3, 1, 4 | FrontierTerrain.cs |
| Formações | 48 × 58 px, 12 pixels por unidade. Pivô em 50% da largura e 14% da altura a partir da base. Colisão de 1,65 × 1,05 unidade. Verificar também o espelhamento horizontal | FrontierTerrain.cs |
| Marcas de missão | 33 × 33 px, filtro Point. Núcleo, mira, aviso, estrela, seta, lâmina, onda, presa, gota, olho e névoa | WorldSignal.cs e ExpeditionTask.cs |
| Ataques inimigos | Investidas com 0,75 s de aviso e demais ataques sinalizados com 1,45 s. A animação deve parar se o Flash interromper a preparação | PlanetFoe.cs |
| Habilidades | Cinco ícones permanentes e três temporários. As cartas atuais reservam 82 × 82 unidades de interface ao ícone | CampaignSpecializations.cs e CampaignMissionBonus.cs |
| Nave e desfecho | Console base de 16 × 16 px. Terra de 96 × 96 px a 16 pixels por unidade. A grade dos consoles não obriga a Terra ou os gatos a seguir essa escala | ShipFittings.cs, EarthWindow.cs, SolarFinale.cs e CampaignHomecoming.cs |

**Critério de aprovação.** Verificar cada entrega no tamanho real de jogo, com pouca e muita luz, sobre o piso de destino e em uma horda. O aviso deve terminar junto ao golpe, o efeito de dano deve coincidir com a área atingida e o personagem precisa passar onde o cenário indica uma passagem.

**Arte preservada.** Cenários de Dumont e Kepler, abertura, menu principal, planetas giratórios do mapa, camadas da viagem, nave em voo, personagem, armas e pelagens existentes. A lista cobre substituições identificadas em [Arte-pendente.md](Arte-pendente.md) e no código da campanha. As poses e variações adicionais descritas são sugestões para completar os conjuntos.
