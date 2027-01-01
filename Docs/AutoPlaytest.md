# Auto Playtest • There’s No Sun

Use em **CampaignTitle → Auto Playtest** no Editor ou em uma build interna de desenvolvimento. Em uma build comum, o menu, os hooks de medição e o executor ficam fora da compilação. O símbolo opcional `TINS_AUTOPLAY` habilita a ferramenta em uma build de teste dedicada.

## Primeiro experimento

1. Clique em **Auto Playtest** e escolha o perfil. Trocar de perfil aplica a estratégia inicial recomendada. Depois, qualquer estratégia pode ser selecionada.
2. Escolha a missão pelas setas. Para ver uma defesa com compras, use `nivora:1`, progressão **Budget**, 500 almas e 8 de cada material. Para testar o tutorial, use `velaria:1` e **Sector**.
3. Em **Visual**, deixe a velocidade em 1× e ative **Debug**. O verde indica a rota, o ciano a mira e o amarelo o alvo. As linhas rosas mostram as trajetórias previstas. O quadro mostra a observação que já passou pelo atraso do piloto, os valores de utilidade e o motivo da ação.
4. Selecione **Iniciar**. Use **Pausar**, **Continuar**, **Interromper** e **Reiniciar** no painel da execução. Reiniciar mantém a configuração e usa uma nova pasta. A interrupção registra a tentativa incompleta como cancelada.
5. Para um lote, mude para **Fast**, habilite **Auto Speed** e desative **Eventos** para reduzir o volume de arquivos. Escolha uma seed explícita para comparar versões. O valor 0 gera uma seed antes de iniciar e o preset do experimento guarda o valor usado.
6. Clique em **Salvar preset** para guardar uma cópia. O botão **Preset** percorre as opções do Inspector e os arquivos locais. **Resultados** abre a pasta `AutoPlaytest` em `Application.persistentDataPath`. Em Windows a pasta padrão fica em `%USERPROFILE%\AppData\LocalLow\TechBooh\There Is No Sun\AutoPlaytest`.

Cada lote cria uma pasta com a data UTC e um identificador. Abra `dashboard.html` localmente. A aba **Partidas** permite escolher um registro e copiar o comando para tentar reproduzi-lo. O relatório completo usa Python 3.10 ou posterior no PATH e apenas a biblioteca padrão. Sem Python permanecem disponíveis o resumo interno em Markdown, o CSV, os tickets e os dados JSON. O painel não precisa de servidor ou internet.

## Inspector e regras da campanha

Em `Assets/TINS - New Mechanics/Campaign/Resources/AutoPlaytest`, ajuste **Settings** e os três assets de perfil. As configurações são copiadas para a sessão. Os pesos dos grupos são usados em Weighted. Os pesos de desempenho e as escalas de referência são usados em Balanced. A seção de limites define o intervalo de amostragem, janela de DPS, watchdog, teto de velocidade e critérios para alertas.

| Início | O que representa |
|---|---|
| Sector | Estado de entrada do setor, pelo mesmo gerador de cenário de testes do projeto. A primeira missão começa sem Flash. As posteriores simulam a primeira conquista, com o Flash inicial e os pré-requisitos do mapa. |
| Snapshot | Cópia em memória do save da campanha no início do experimento, limitada aos setores que o perfil pode jogar. Respeita os ciclos e o Eclipse do save. Use pelo menu. |
| Budget | O estado do setor com orçamento inicial explícito de almas e materiais. Use o mesmo orçamento em cada grupo. |
| Sequence | Começa com o orçamento indicado. Reinveste as recompensas reais na próxima visita à missão escolhida. O número de partidas por sequência controla o reinício do perfil. A missão final do Sol é de conclusão única. |

O estado inicial é uma condição experimental. As compras passam por `CanBuy` e `TryBuy`, com exclusividade, níveis, custo e requisitos reais. Não há dinheiro infinito. A árvore é comprada entre missões. Durante a fase, o piloto só pode escolher as cartas mostradas pela Fornalha. O plano fixo usa IDs separados por vírgula, como `gun-damage,speed`. Uma compra ilegal invalida a configuração. A carta padrão de Fixed é a primeira ofertada. O bot usa o controle alternativo da campanha, sujeito às colisões, munição, recarga, mira, interação e cooldowns. O melee desligado no projeto permanece desligado.

O modo de dificuldade **Normal** usa o setor, **Cycle** usa um ciclo e **Eclipse** usa o modificador correspondente. Os contratos vêm das rotas carregadas pelo catálogo. Os números dos setores começam em 1. O executor cobre as missões terrestres, a sobrevivência, os desafios de arma e o final do Sol. Ele controla o personagem de combate. Não navega na nave, na artilharia orbital, no cooperativo ou nas telas externas da campanha.

## Linha de comando

O preset `nivora-1.json` repete dez partidas de defesa com o Expert, semente 806, 500 almas, oito unidades de cada material, registro detalhado e limite de 240 s. Mantenha o mesmo limite nos grupos de comparação. Uma partida encerrada pelo relógio é registrada como `Timeout`.

Na primeira missão individual de Nívora, o ajuste em `Mission Enemies/Planeta 2` antecipa a primeira carta ao entregar 18 almas. Se os bônus de crescimento atingirem antes o percentual normal, ele continua valendo. O peso da Massa de Olhos passa de 5 para 10 após a 18ª entrega. Grupos de elite usam suas próprias regras.

A versão `tins-driver-2` registra `enemyId` para cruzar aparições, acertos, abates e golpes recebidos pela Fornalha dentro da partida. Cada reutilização do mesmo objeto recebe um novo número. Zero indica ausência de identificação. Para reproduzir registros da versão anterior use a build que os gerou.

A build criada por `Tools/BuildCampaign.cs` em Playtest inclui o analisador em `Tools/AutoPlaytest`. Em builds internas feitas por outro fluxo, copie essa pasta para junto de `TINS.exe`. Rode no PowerShell da pasta da build. A opção **Headless** requer iniciar o processo sem gráficos. O slider contínuo do menu atende Visual e Fast.

```powershell
.\TINS.exe -batchmode -nographics -autoPlaytest -preset Tools\AutoPlaytest\presets\nivora-1.json -output D:\TINS-QA -logFile D:\TINS-QA.log
.\TINS.exe -batchmode -nographics -autoPlaytest -preset Tools\AutoPlaytest\presets\perfil-1.json -version ajuste -output D:\TINS-QA
.\TINS.exe -batchmode -nographics -autoPlaytest -replay D:\TINS-QA\LOTE\runs\0000001.json
.\TINS.exe -batchmode -nographics -autoPlaytest -resume D:\TINS-QA\LOTE
```

Os campos públicos de `Experiment` também são argumentos. Escreva números decimais com ponto. `-speed 2.75` seleciona velocidade fixa. `-settings arquivo.json` aceita os blocos `search` e `limits` do Inspector. Os arquivos de configuração usam índices inteiros para os enums do Unity. Não passe `-quit`. A saída de processo é 0 para lote concluído, 2 para erro de configuração ou execução e 3 quando há falhas técnicas.

Para executar réplicas em paralelo, use uma configuração por processo, cada uma com seed própria. A ferramenta limita a concorrência pela memória livre e pela quantidade de CPUs. Reserve margem para o sistema, para a Unity e para outros programas. Cada worker tem um log próprio. Use `--timeout` maior que o tempo real esperado da partida mais longa. Ele mede o tempo sem gravação de uma partida completa e encerra somente o processo lançado por esse worker. Evite que dois otimizadores do mesmo contexto escrevam simultaneamente no mesmo modelo.

```powershell
python Tools\AutoPlaytest\run.py .\TINS.exe Tools\AutoPlaytest\presets\perfil-0.json Tools\AutoPlaytest\presets\perfil-1.json --out D:\TINS-QA --workers 2 --worker-mb 3200 --timeout 600
python Tools\AutoPlaytest\verify.py D:\TINS-QA\LOTE
python Tools\AutoPlaytest\verify.py D:\TINS-QA\1x D:\TINS-QA\2x D:\TINS-QA\5x --out tempos.csv
python Tools\AutoPlaytest\balance.py D:\TINS-QA\ANTES D:\TINS-QA\DEPOIS --out D:\TINS-QA\comparativo
```

## Estratégias, busca e controles

- **Random** sorteia entre opções válidas. **Weighted** usa pesos por categoria. **Heuristic** compara a arma equipada e as disponíveis com até dois níveis adicionais de dano em cópias do inventário. Estima o dano sustentado com cadência, pente e recarga. Para trocar de arma, exige uma melhora estimada superior a 10%. As compras restantes consideram o custo, as habilidades e o desempenho anterior dentro da sequência. As cartas usam a pressão observada e a vida da Fornalha.
- **Experimental** alterna focos de estresse e favorece opções pouco testadas. Inclui acúmulo de dano, crítico, recarga, cura, proteção, loot, ativações encadeadas, armas autônomas e dano contra chefes. Os dados permitem investigar possíveis abusos, sem forçar efeitos ou invulnerabilidade.
- **Optimized** reaproveita uma ordem de compra validada para o contexto. Se não existir uma, recorre à heurística. Para descobrir uma ordem, habilite **Evoluir** em Budget, Sequence ou Snapshot. As compras são preferências ordenadas. Genes inviáveis são descartados e a heurística completa o plano. Na sequência, as compras seguintes dependem dos recursos efetivamente ganhos.
- O número de tentativas de uma busca é `(população × repetições × gerações + validações) × comprimento`. Em partidas independentes o comprimento é 1. O melhor candidato observado fica em `best.json` e o processo em `checkpoint.json`. Retome com `-resume` na mesma build. `Models` recebe apenas a ordem que concluiu a validação. O melhor resultado encontrado vale para as condições testadas. Não há garantia de ótimo global.
- Para o controle **2×2**, preencha o par com `speed,gun-damage`. A build fixa pode conter pré-requisitos compartilhados. As duas habilidades investigadas devem estar ausentes da base e ser legalmente compráveis sozinhas e em conjunto. O número de partidas passa a significar blocos por amostra. São 4 grupos × 2 amostras × blocos. O orçamento inicial e a seed são iguais dentro do bloco. O restante não é gasto em outras compras. A diferença de custo realizado fica registrada.
- Para uma comparação de versões, rode o mesmo preset mudando apenas o rótulo de versão e o jogo sob teste. Passe as pastas em ordem cronológica a `balance.py`. A aba Versões mostra médias e diferenças pareadas. Pares ambíguos ficam fora do contraste. Compare também o modo, a versão da IA e os arquivos de pesos antes de atribuir causalidade ao balanceamento.

## Como interpretar

`runs.jsonl` guarda um resumo por tentativa. A pasta `runs` contém o estado inicial do perfil em memória e a seed de cada partida. Os tickets de Snapshot podem conter nomes personalizados do save. Mantenha os dados locais. Com Eventos ativo, o arquivo `.events.jsonl` registra decisões, ações e resultados no tempo de combate. `summary.csv`, `trials.csv`, `metrics.csv`, `choices.csv` e as tabelas de análise podem ser abertas em ferramentas externas.

- **Win** inclui a extração. **Loss** segue a condição de derrota do contrato. **Timeout** é uma tentativa censurada sem vitória. **Technical** e **Cancelled** ficam fora das médias de jogo. Não interprete o tempo observado até o limite como uma morte. A campanha não mata o avatar durante uma expedição. Os mapas mostram a perda do objetivo e os danos nas Fornalhas ou na mochila.
- A precisão é a fração dos disparos com pelo menos um acerto confirmado. O dano não excede a vida retirada. O DPS usa tempo de combate. O pico usa janela móvel. O tempo até o abate parte da ativação do inimigo. A pressão e a proximidade vêm da percepção do piloto, sujeita a alcance, oclusão e latência.
- A campanha não tem pontuação de arcade. A métrica **Score** vale abates + 100 × fração do objetivo + 200 por vitória. Não rende recursos. Economia considera o saldo creditado por minuto, com valor dos materiais ajustável. O desperdício é a diferença positiva entre almas coletadas e creditadas. Bônus podem mascarar perdas. As compras pré-missão acontecem em t=0. A janela posterior é de até 10 s. Um valor −1 indica que a janela não existe.
- **Balanced** combina métricas normalizadas pela soma dos pesos. A sobrevivência depende do avanço quando não há vitória. Speedrun pontua apenas conclusões. O limite de duração protege contra ciclos de pontuação. A fronteira de Pareto considera vitórias e DPS altos e investimento baixo.
- Os intervalos de 95% usam Wilson para proporções e t para médias. A análise de frequência usa ofertas e não atribui às cartas tardias todo o desempenho da partida. O efeito de uma compra inicial é exploratório, com comparação de custos semelhantes. As correlações de escolha são descritivas.
- O teste de interação usa AB − A − B + controle por seed. Só a métrica primária previamente escolhida pode obter o estado Confirmado. As fases de descoberta e validação devem ter seeds distintas, o tamanho mínimo configurado, o mesmo sinal e intervalos que excluam zero. Ao varrer muitos pares, faça nova validação e controle de comparações múltiplas. Os resultados não alteram os assets de balanceamento.

Consulte [as decisões de arquitetura](AutoPlaytest-Arquitetura.md) e [os testes e limitações](AutoPlaytest-Validacao.md).
