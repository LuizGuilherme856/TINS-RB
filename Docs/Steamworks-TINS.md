# Steamworks para Windows

O pacote Steamworks.NET 2025.165.0 está fixado pelo Unity Package Manager. A versão para Windows lê Assets/TINS - New Mechanics/Campaign/Resources/TinsSteamAppId.txt. O valor 0 mantém a integração desligada enquanto o jogo não tem um identificador informado. Usar apenas o App ID próprio de There Is No Sun, autorizado pela equipe. O código confere a identidade do aplicativo, ignora o Editor, o modo em lote e a demonstração e mantém a gravação local quando o cliente estiver ausente. A Steam precisa iniciar a execução para fornecer o contexto do aplicativo.

## Conquistas

Os vinte nomes de API em Steam-achievements.tsv refletem CampaignAchievements.All. Os títulos e as descrições vêm das tabelas Campaign nos dez idiomas do jogo. Criar as entradas correspondentes com permissão de desbloqueio pelo cliente no painel do jogo. A arte em cores e em cinza ainda precisa ser produzida. A publicação no Steamworks e o teste com duas contas e uma versão de homologação continuam pendentes.

SteamProgress oferece ao cliente apenas conquistas já salvas. Filtra as conhecidas, aguarda a confirmação, agrupa novas tentativas e reapresenta o progresso local ao carregar. Uma campanha nova não revoga conquistas no perfil Steam.

## Steam Auto-Cloud

Configurar as cotas de arquivos e armazenamento no painel da aplicação. Na configuração Windows, usar a raiz WinAppDataLocalLow, a subpasta TechBooh/There Is No Sun e duas regras de nome exato para tins-campaign.json e tins-campaign.json.bak. Não incluir arquivos temporários, cópias de ciclos, dados de dispositivo ou pastas de testes. A aplicação atual usa o perfil do Windows. Contas Steam diferentes no mesmo usuário do Windows compartilham a pasta local. Validar o isolamento de contas antes do lançamento.

Testar primeiro com a opção restrita aos desenvolvedores. Fazer uma missão, fechar normalmente, aguardar a sincronização, abrir em outro computador e conferir habilidades, gatos e recordes. Repetir desconectado e verificar o diálogo de conflito ao reconectar. Conferir uma conquista nova e outra já concedida. A homologação requer App ID, publicação das configurações e acesso às contas e aos dois PCs.

Documentação de [Steam Cloud](https://partner.steamgames.com/doc/features/cloud), [ISteamUserStats](https://partner.steamgames.com/doc/api/ISteamUserStats) e [instalação do Steamworks.NET](https://steamworks.github.io/installation/).
