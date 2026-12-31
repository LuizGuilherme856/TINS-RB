# Preparação para lançamento de There Is No Sun

## Versões

A edição completa habilita seis planetas, Sol e pós-jogo. A demonstração usa `TINS_DEMO`, restringe a navegação a Dumont e Kepler e salva em `tins-demo.json`. Ela não abre nem migra o progresso da campanha completa. O perfil completo usa `tins-campaign.json`.

### Dev Menu

No Editor e em builds de desenvolvimento, abra a pausa da nave ou de uma missão e escolha **Dev Menu**. Verifique que a versão de lançamento não exibe esse botão.

- Os cheats começam desligados. São aplicados à partida atual e permanecem ativos entre cenas. Compras feitas na campanha normal continuam salvas mesmo quando custam zero. Use **Desativar todos** para desligar os cheats.
- Para testar sem gravar progresso, selecione um planeta, escolha a missão ou a defesa da nave e confirme **Iniciar teste**. O salto encerra a partida em curso e usa um perfil temporário em memória. O tutorial começa com um perfil novo. Os outros testes mantêm o equipamento e liberam o Flash. O setor 03 de Kepler refaz o resgate do gato.
- **Final e pós-jogo** permite ir ao Sol, ao reencontro na nave e ao pós-jogo na edição completa. **Encerrar teste** descarta o progresso temporário e desativa os cheats. Voltar ao título também encerra o teste.

A ferramenta `Tools/BuildCampaign.cs` é um trecho para a avaliação de scripts da Unity CLI. Executar com o editor em Edit Mode. O processo do editor lê a variável `TINS_EDITION`. Não fixe símbolos de edição em Player Settings.

| Perfil | Configuração | Uso |
| --- | --- | --- |
| Full | Windows 64, sem Development Build | Candidata comercial de campanha completa |
| Demo | Windows 64 com TINS_DEMO | Demonstração com dois planetas |
| Playtest | Windows 64 Development Build | Campanha e cooperativo experimental da Avenida, sem o simulador de campanha |
| Verify | Windows 64 Development Build com TINS_AUTOMATED | Teste interno isolado por linha de comando |

A saída de cada execução fica em uma nova pasta de Builds/Windows. Verifique Build.txt e a pasta Notices. Mantenha símbolos, arquivos de depuração, relatórios e pastas marcadas como DoNotShip em armazenamento interno. A pasta de um playtest não deve ser usada como produto final.

## Inventário da auditoria

A ferramenta ReleaseInventory cruzou as dependências das nove cenas habilitadas com as entradas do relatório da primeira build Windows. A lista em Library/CampaignWork/Inventario.tsv permite localizar cada referência. O inventário inclui entradas de serialização de código e recursos. Uma referência não comprova execução, titularidade nem permissão comercial.

- A lista de cenas começa em CampaignTitle. A nave, as cinco cenas urbanas, Settings Menu e a cena compartilhada HR Floor one completam as nove. A cena compartilhada hospeda Kepler, os quatro mundos novos e o Sol.
- O relatório inicial apresentou referências a 555 PNG, 5 PSD, 6 TTF, 258 OGG, 110 WAV e 22 MP3. A pasta de scripts herdados ainda abriga combate, câmera, movimento, chefes e elementos da interface. As mudanças foram feitas exclusivamente dentro da cópia TINS-RB.
- Os componentes de Feel continuam responsáveis por feedback, Kamgam participa do remapeamento de comandos e ND_VariaBULLET integra parte das armas. O relatório inclui 724 referências de script em Feel, 269 em Kamgam e 83 em ND_VariaBULLET. Antes de remover uma dependência, conferir cenas, prefabs, referências dos eventos serializados e o conteúdo de Resources. A remoção em massa arriscaria quebrar funcionalidades ativas.
- Na pasta SFX/Music há referências a Cave 4 Loop e Passing_the_Outer_Rim na nave, First strike no prefab MANAGER & CANVAS e em Settings Menu, e Nigth no prefab Managers. O bloqueio da música antiga na Avenida continua ativo. A presença das faixas no pacote merece revisão individual de origem e de uso.
- A geração de builds pela Unity cria dados de Addressables e testes de desempenho, incluindo arquivos no diretório Assets/Settings/AddressableAssetsData. A pasta do projeto também recebe o steam_appid.txt de exemplo do pacote. Esse arquivo não entra nas pastas de teste compartilháveis. A integração rejeita o número de exemplo.
- Os 20 identificadores e os textos em dez idiomas estão em Steam-achievements.tsv. Consulte Steamworks-TINS.md para os passos do parceiro quando houver um App ID próprio.

## Evidências de licença e pendências

| Grupo | Evidência local | Próxima verificação |
| --- | --- | --- |
| Fontes da interface e da telemetria | Seis avisos OFL nas pastas Localization/Fonts e Campaign/Fonts/Telemetry | Verificar o mapeamento dos arquivos finais e dos atlas de glifos |
| Liberation Sans, Lato e EmojiOne | Dois avisos OFL e uma atribuição na pasta Packages B | Conferir a versão incorporada e os créditos |
| Alagard, VonwaonBitmap-16px, orange kid e SkillCheckPixelFont | Aparecem no relatório, sem licença individual confirmada pela busca no projeto | Recuperar licença e origem de cada fonte antes da publicação |
| Steamworks.NET, Nice Vibrations e Shakesprite | LICENSE.md e avisos de terceiros locais | A lista Avisos-build.txt alimenta a pasta Notices da build |
| Feel, Kamgam e ND_VariaBULLET | Arquivos dos pacotes e texto de licença do Feel | Conferir titularidade, comprovantes, versões, assentos e conteúdo de exemplo |
| Arte e animações | Há material original, recursos de protótipos anteriores e placeholders | Conferir autoria e direitos, substituir os itens em Arte-pendente.md |
| Música, stems, vozes e efeitos | Créditos de Mr Pepê e nomes de arquivos, inclusive faixas legadas | Confirmar autorizações escritas para jogo, divulgação e distribuição e retirar do pacote faixas sem uso |

O inventário não autoriza publicação. As licenças individuais e os contratos que não estão no projeto continuam sem confirmação. Não se enviou conteúdo para lojas, serviços de terceiros ou repositórios.

## Duração e economia

A meta da campanha principal é 4 a 6 horas. O objetivo de conclusão é 7 a 10 horas, com 10 horas ou mais incluindo desafios. A soma dos intervalos por trecho vai de 220 a 320 minutos, antes de deslocamentos e repetições. A contagem de tempo do diário diferencia missões, tempo na nave, ciclos e Eclipse. A nave registra o tempo antes de transferir o controle à missão seguinte.

| Trecho | Minutos-alvo | Entregas de referência por missão | Mínimo de almas por vitória |
| --- | --- | --- | --- |
| Tutorial | 5–10 | 18 | 18 coletadas e 7 de bônus |
| Dumont 14b após tutorial | 15–25 | 22, cerco de 155 s e 87 no confronto | 220 |
| Kepler 33b | 25–35 | 83 ou cerco de 222 s | 400 |
| Kartsch 94a | 30–40 | 117 | 460 |
| Lutz 45 | 30–40 | 133 ou cerco de 275 s | 540 |
| Planck 21 | 35–45 | 158 | 620 |
| Lattes 47 | 40–50 | 188 ou cerco de 360 s | 710 |
| Sol | 10–15 | Defesa, quatro pontos ocultos e três núcleos | 710 |
| Nave | 30–60 | Compras, gatos, expedições e exploração | — |

As entregas são estimativas calculadas pela diferença entre raios dividida pelo crescimento de luz, sem bônus, drenagem ou modificadores. Uma defesa só termina após cumprir o objetivo e vencer as ondas obrigatórias. O cerco tem duração determinada. A dificuldade Eclipse acrescenta pressão e cada NG+ mantém o equipamento e eleva a dificuldade.

EconomyProbe simulou o caminho por Kartsch primeiro e o caminho por Lutz primeiro. Escolheu o upgrade acessível mais caro a cada etapa, sem depósitos, derrotas nem a recompensa do Sol. Em ambos os caminhos os 29 pontos de compra tiveram uma opção. A renda mínima acumulada foi de 14.335 almas. Na segunda passagem sem tutorial, a soma chegou a 28.645. Uma combinação completa de habilidades compatíveis consumiu 26.744. O custo muda de acordo com o ramo mutuamente exclusivo. O nó de isca descontinuado ficou fora da simulação. Os seis materiais participam de compras e o custo de um nível não passa de 850 almas. As devoluções continuam usando os valores efetivamente pagos.

Para analisar o ritmo, use Tools/Measure-Campaign.ps1 com o argumento `-Save` apontando para uma cópia do perfil de teste. O relatório separa tentativas e vitórias do ciclo normal e mostra o tempo acumulado da nave. Repetições contam para a duração de cada trecho. Use um perfil novo por jogador e registre à parte tempo de carregamento, pausas longas, troca de idioma, quedas e primeira compra. Para encerrar o balanceamento, medir uma turma de jogadores novos, o abandono em Kepler, busca opcional de gatos e o tempo até a primeira especialização. A automação força dano, coleta, luz e tempo e não comprova as metas de duração.

## Verificações externas restantes

- Avaliar legibilidade e naturalidade dos textos com falantes dos dez idiomas e controles físicos de Xbox e PlayStation em telas reais.
- Comparar 16:9, 21:9 e telas pequenas em outro computador com CPU e vídeo modestos. Medir alocação após sessões longas com densidade normal de combate e várias sobrevivências.
- Medir estabilidade entre dois computadores em redes diferentes. Os dois processos na mesma máquina validam o protocolo e a recuperação de perda simulada.
- Fazer a homologação externa da Steam após a criação do App ID. Até lá o teste de fila e transferência de arquivos usa dados locais descartáveis.
