# There Is No Sun · Entrega de campanha para teste

Projeto TINS-RB, Unity 6000.3.23f1. As alterações partem de 49fdc388 e mantêm o trabalho local de telemetria, tela de resultados e traduções. Os testes automatizados usam perfis descartáveis. A versão normal abre a campanha completa e lê o progresso local compatível.

## Como testar

- Use a pasta **TINS-RB-Playtest-20261226-v3** inteira. Abra TINS.exe para jogar a campanha. A demonstração e a edição de verificação usam configurações separadas.
- Na nave, visite o laboratório depois de vencer os primeiros invasores, examine os registros e procure o abrigo ao resgatar um gato. A estação de habilidades tem cinco especializações. O mapa oferece duas rotas depois de Kepler. A travessia até o Sol exige a purificação dos seis planetas.
- Após o reencontro, abra o **arquivo da nave** para acessar os modos adicionais. O desafio usa a arma equipada no arsenal. Nova Partida+ pede confirmação, guarda uma cópia do ciclo anterior e preserva equipamentos e gatos.
- Para a Avenida em dupla, veja [teste da Avenida](Testes-Avenida.md). A campanha principal continua individual. Não há pareamento pela Steam.
- Consulte [arte pendente](Arte-pendente.md), [economia, licenças e validação comercial](Validacao-comercial.md) e [preparação da Steam](Steamworks-TINS.md). A arte de teste usa o material do próprio projeto e formas geradas durante o jogo.

## Conteúdo implementado

| Planeta | Variações de mapa | Ambiente e acontecimentos | Adversários característicos | Chefe |
| --- | ---: | --- | --- | --- |
| Dumont 14b | 5 | Tutorial, ruas, sombras e obstáculos urbanos | Corredor e ladrão de almas | Argus |
| Kepler 33b | 4 | Gelo, vento, primeiro temporal, resgate e nevasca forte | Escudeiro e bombardeiro | Boreas |
| Kartsch 94a | 4 | Marés e caminhos entre recifes | Divisor e parasita | Nereus |
| Lutz 45 | 4 | Areia, pouca visibilidade e ataques subterrâneos | Estilhaçador e imitador | Helion |
| Planck 21 | 4 | Vegetação que reage à luz | Sanguessuga e perseguidor | Sylva |
| Lattes 47 | 4 | Corrupção que avança sobre a luz | Caçador das sombras e devorador de luz | Umbra |

As 25 variações usam cenas urbanas e cenários montados na cena compartilhada. A campanha tem 29 missões planetárias, incluindo a introdução. O Sol é um confronto adicional. A distribuição alterna defesa, cerco, purificação, resgate, sobrecarga, expedição, caçada e confronto. Os chefes têm ataques sinalizados que podem ser interrompidos com Flash.

- **Combate.** As especializações de Flash, armas, almas, mobilidade e defesa acrescentam reações em cadeia, perfuração, pulsos e cura, rastro de esquiva e proteção da fornalha. Nas missões planetárias após a introdução surgem duas escolhas de três melhorias, a 33% e 66% da expansão. Os bônus duram uma missão.
- **Nave e história.** A nave recebe luzes, plantas e lembranças do progresso. Laboratório, bestiário, arquivo, tempos, estações de compra e arsenal ficam disponíveis a bordo. O álbum identifica origem, nome e personalidade de cada gato. Há camas, brinquedos, perseguições, descanso e companhia. O gato laranja pertence exclusivamente à história.
- **Desfecho.** Os sinais de cada mundo conduzem à última fornalha. Dentro da Nódoa, o jogador revela quatro pontos com o Flash e protege o gato enquanto desativa três núcleos. O reencontro junto à Terra termina com carinho e créditos.
- **Pós-jogo.** Sobrevivência com recorde, dificuldade Eclipse, desafio por arma, Nova Partida+, estatísticas e melhores tempos por missão. A coleção mostra os seis resgates.
- **Interface e progresso.** Teclado, mouse e controles usam o remapeamento e os ícones do projeto. As opções incluem intensidade do tremor, redução dos efeitos luminosos, contraste e tamanho de texto. Perfis têm backup, recuperação e proteção contra versões futuras. O Dev Menu fica no pause da nave e das missões no Editor e em builds de desenvolvimento. A demonstração TINS_DEMO fica nos dois primeiros planetas com save próprio.

## Verificação local

### Campanha em Windows

Duas execuções automatizadas partiram de perfis vazios, passaram pelo menu e pela introdução, voltaram à nave 29 vezes com as vitórias esperadas, fizeram 29 compras, concluíram o Sol e atingiram os créditos. Ambas registraram PASS credits errors=0. Os caminhos abaixo são relativos à raiz do projeto.

| Build de verificação | Ordem das rotas | Amostras de quadros | Média ponderada | Maior intervalo | Memória alocada observada |
| --- | --- | ---: | ---: | ---: | ---: |
| Alpha02 · 1680 × 720 | Kartsch antes de Lutz | 16.525 | 16,76 ms | 70,4 ms | 532–539 MB, final 536 |
| Alpha03 · 1280 × 720 | Lutz antes de Kartsch | 10.813 | 17,13 ms | 194,5 ms | 527–535 MB, final 531 |

Registros em `Builds/CampaignQA/Alpha02/journey-1.log` e `Builds/CampaignQA/Alpha03/journey-1.log`. A primeira travessia bem-sucedida revelou 34 avisos de som em inimigos eliminados antes da inicialização do feedback. A segunda passou sem esses avisos. O piloto de teste força dano, relógios, entrada e objetivos. Os números refletem execuções aceleradas em segundo plano. Não medem duração humana nem desempenho gráfico representativo. O pico de 194,5 ms merece medição de tempo de quadro em primeiro plano.

### Testes por sistema

Os nomes dos registros abaixo são relativos a `Library/CampaignWork`. Os scripts em Tools permitem repetir os ensaios. A pasta Library é local e pode ser recriada pelo Unity.

| Sistema | Resultado observado |
| --- | --- |
| Encontros | Encounter-20261226-010026.txt passou em 30 verificações de tipos inimigos, preparo e interrupção de ataques dos seis chefes e especializações carregadas nos seis mundos. |
| Estações e final | Stations.txt e FinaleRun.txt registram o abrigo, laboratório, arquivo e as três fases. O teste do epílogo chegou aos créditos. Nova Partida+ preservou seis gatos e as habilidades e reiniciou os planetas após o tutorial. |
| Modos extras | Extra-20261226-004016.txt confirmou Eclipse, 40 abates, registro da vitória por arma, quatro ondas e 100 s simulados de sobrevivência. |
| Economia | EconomyProbe confirmou uma compra possível em cada uma das 29 vitórias das duas rotas simuladas. A renda mínima foi de 14.335 almas por primeira passagem. Ver premissas em Validacao-comercial.md. |
| Save | ProfileProbe simulou uma escrita interrompida, recuperou a cópia de segurança, protegeu uma versão futura e migrou um perfil v1 com um gato antigo. As compras persistiram após a leitura do arquivo. |
| Controles | ControlsProbe testou 47 vínculos com alteração e restauração e 112 referências de ícone. Crew-20261226-005705.txt registrou união na nave, entrada na Avenida, movimento, disparos e Flash do segundo jogador com dispositivos Xbox e PlayStation simulados. O primeiro ficou parado. |
| Idiomas | LocalizationProbe examinou 608 chaves em dez idiomas, os parâmetros e 2.943 pares de idioma e caractere nas fontes TinsUI. Nenhuma ausência. Subset-Campaign.py mantém os caracteres anteriores e ampliou os arquivos em 128 glifos japoneses, 143 chineses e 77 coreanos. |
| Painéis | Panels-20261226-011529.txt registrou 100 combinações de painel, tamanho e idioma, com 883 visualizações de páginas. Nenhuma falha detectada de foco, navegação, caractere ausente ou texto cortado. Inclui o laboratório já pesquisado e a arma com desafio concluído. |
| Steam | SteamOfflineProbe exercitou a fila de 20 conquistas, confirmação perdida, nova tentativa, cópia local de perfil e recuperação por backup. Foram confirmadas 20 no simulador. O identificador está zerado e nenhuma publicação foi feita. |
| Rede | TransportProbe exercitou seis tamanhos de pacote, mudança de ordem, truncamento e corrupção. O teste de dois processos simula perda de conexão e reconexão. |

### Primeiro ciclo de validação no Editor

- Perfil temporário da ferramenta de teste de jornada. Editor Windows 6000.3.23f1 em lote.
- SurveyWorlds abriu os 25 estágios de Kepler a Lattes, verificando fornalha ativa e inimigos na cena. Resultado em Library/CampaignWork/Survey-20261225-234331.txt.
- ObjectiveProbe concluiu 28 de 28 missões não introdutórias, escolheu dois bônus em cada uma e confirmou a contagem no save ao voltar à nave. Incluiu 6 confrontos, 4 cercos, 4 caçadas, 5 sobrecargas, 3 expedições, 3 purificações, 2 defesas e 1 resgate. Resultado em Library/CampaignWork/Goals-20261225-235046.txt.
- O teste simula crescimento do raio, avanço do relógio do cerco, dano, acertos dos minijogos, Flash nos núcleos e posição de embarque. Não mede tempo real de combate, controle físico ou legibilidade. Não houve erros do Unity. Os avisos do Flash em corpos estáticos motivaram a verificação do tipo de corpo antes de zerar a velocidade.
- A primeira passagem antecede a integração das especializações, dos registros da nave e dos desafios.

### Pasta final de playtest

A execução Windows x64 IL2CPP em modo Development gerou a pasta interna `Builds/Windows/Playtest-20261226-011637` em 1 min 35 s com zero erros. Os quatro avisos são o vínculo ausente de Unity Services, a propriedade obsoleta isKinematic de um script de ND_VariaBULLET, o evento OnCheat usado apenas pelo Editor e um campo de pré-visualização de SkillCheckBar. A compilação isolada dos scripts com TINS_DEMO também passou.

A cópia para jogar está em `Builds/TINS-RB-Playtest-20261226-v3`. Contém 73 arquivos, aproximadamente 387 MiB, com os 12 avisos de licença disponíveis. Os hashes dos arquivos copiados coincidem com os da build. A pasta não contém símbolos PDB, IP de conexão do Editor ou o ID Steam de exemplo. O piloto de verificação de campanha não é compilado nesse perfil.

A última prova de rede usou a cópia acima, com duas instâncias Windows no mesmo computador pelo adaptador da rede privada. As duas saíram com código 0, 425 e 338 pacotes, movimento de 6,95 unidades do convidado, disparo, Flash, cinco inimigos replicados e reconexão. O teste de áudio verificou a ausência de reprodução simultânea da trilha antiga com as instâncias silenciadas. Logs em `Library/CampaignWork/avenue-20261225-221929-072-host.log` e `Library/CampaignWork/avenue-20261225-221929-072-guest.log`.

As duas travessias completas usaram builds de verificação anteriores ao ajuste final das fontes, da indicação de desafio completo, do foco do laboratório e do evento de saldo. Na versão mais recente foram verificados localmente a compilação, os arquivos de distribuição, a Avenida em dupla, o perfil e a fila de conquistas. A cópia para jogar não contém comandos de automação da campanha.

## Antes da publicação

- [ ] Substituir a arte provisória e confirmar as licenças ainda sem comprovante. Os avisos reunidos na build são um inventário parcial.
- [ ] Medir com jogadores novos a duração desejada de 4–6 horas, 7–10 horas para completar e 10 horas ou mais com desafios. Confirmar leitura das dicas, equilíbrio dos encontros e vontade de continuar após Kepler. Usar os tempos do arquivo de bordo e Tools/Measure-Campaign.ps1.
- [ ] Repetir a campanha em primeiro plano em equipamento modesto. Medir o pico de quadro, memória em sessão longa, legibilidade ultrawide e latência com controles físicos. Revisar a naturalidade dos dez idiomas.
- [ ] Testar a Avenida com dois computadores e conexões diferentes. A verificação local é de protocolo e replicação.
- [ ] Quando houver App ID do jogo, configurar conquistas, ícones, Steam Auto-Cloud e testar com contas e instalações distintas. O escopo atual é a preparação e o teste local.
