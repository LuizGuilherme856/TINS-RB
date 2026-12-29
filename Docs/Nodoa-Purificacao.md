# Nódoa — purificação do mapa de expedições

## Integração

- Seis elos em idle a 12 quadros por segundo. A posição da ponta de cada um acompanha o marcador real no Canvas, inclusive quando o planeta ainda está bloqueado.
- A última vitória do planeta registra uma pendência no perfil com a ordem da vitória e o estágio anterior da superfície. O fluxo do chefe das missões de superfície também registra essa pendência.
- Cada recuo usa os 57 quadros visíveis da folha fornecida. As centelhas, a onda e a reação dos olhos continuam até o quadro 64. Os outros elos continuam no ciclo de idle, sem reinício.
- As superfícies anteriores aparecem sob a onda extraída dos arquivos Aseprite. A rotação purificada retoma o mesmo relógio de animação durante a dissipação.
- O controlador usa imagens sem raycast e uma camada própria para os anéis. A imagem original da Nódoa continua no centro, com uma variante temporária de sua textura apenas durante a reação dos olhos.
- O relógio do recuo pausa durante pop-ups, troca de painel, zoom e arraste. A pendência só é retirada no término do efeito, com salvamento no perfil.
- A restauração do Sol oculta a criatura e os elos. A purificação dos seis planetas mantém o destino final disponível conforme as regras existentes.

## Arquivos

| Arquivo ou pasta | Alteração |
|---|---|
| `Runtime/CampaignNodoaLinks.cs` | Controlador dos elos, superfície, centelhas e fila de recuos. |
| `Runtime/CampaignNodoaSelectionGraphic.cs` | Renderização dos anéis e dos indicadores acima das imagens dos elos. |
| `Runtime/CampaignPlanetMapGraphic.cs` | Integração da criatura existente, os efeitos e o Canvas. |
| `Runtime/CampaignPlanetMapViewport.cs` | Pausa de efeitos durante manipulação do mapa. |
| `Runtime/CampaignPlanetNavigation.cs` | Sincronização da tela e do relógio da rotação. |
| `Runtime/CampaignProgression.cs` | Registro e confirmação persistente das purificações. |
| `Runtime/CampaignRoutes.cs` | Registro da purificação no fluxo do chefe de planeta. |
| `Runtime/CampaignJournal.cs` | Limpeza das pendências ao iniciar um novo ciclo. |
| `Resources/PlanetMap/Elo/` | 12 folhas originais de idle/recuo, 6 folhas de superfície, 6 de centelhas e 1 de reação dos olhos, com os respectivos metadados Unity. |

As imagens foram importadas como Texture2D, filtro Point, Clamp, NPOT None, Max Size 4096, sem compressão e sem mipmaps. As posições de referência usam a composição original de 896 × 400 e o Sol de 57 px. A textura dos olhos foi derivada da folha original da Nódoa e da região de reação do Aseprite, preservando todos os pixels do corpo fora dessa região.

## Validação realizada

Unity 6000.3.23f1, cena CampaignBase, em Play Mode com saves isolados.

| Teste | Resultado |
|---|---|
| Compilar e importar as 25 texturas | Aprovado |
| Dumont → Kepler → Lutz → Kartsch → Planck → Lattes | Ordem persistente verificada |
| Dumont → Kepler → Kartsch → Planck → Lutz → Lattes | Ordem persistente e reprodução na tela verificadas |
| Save antigo já purificado | Sem recuo retroativo |
| Serializar e desserializar a fila de recuos | Pendências preservadas |
| Repetir missão já concluída | Sem nova pendência |
| Interromper a cena visual e reabrir o mapa | Recuo retomado |
| Clique no marcador e retorno dos detalhes | Aprovado, inclusive por raycast |
| Zoom durante o recuo | Relógio pausado durante a manipulação |
| Dumont concluído e outras rotas bloqueadas | Cinco elos restantes visíveis |
| Trocar de perfil e restaurar o Sol | Aprovado |
| Liberar o sexto planeta | Nódoa central permanece visível |
| Revisar capturas de 16:9 | Aprovado |
| Game View real de 1024 × 747 | Aprovado, planetas circulares e elos alinhados |

As capturas foram realizadas diretamente no Game View do Unity. A prévia de seis vitórias pendentes usa um save de teste que acumula os seis resultados; a prévia de Dumont usa somente a primeira purificação. O teste não percorreu partidas completas de combate nem produziu novas builds.

Capturas e logs em `D:/Codex - AI/TINS/outputs/TINS-RB-Nodoa-Purificacao`.
