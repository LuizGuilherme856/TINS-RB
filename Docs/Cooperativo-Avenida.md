# Cooperativo na nave e na Avenida

## Dupla local

1. Entre na nave. Com teclado e mouse para P1, pressione **Start** no controle de P2. Com dois controles, use **Start** no segundo. Se P1 já usou o controle e deseja voltar para o teclado, segure **Shift** e pressione **Start** no controle de P2.
2. O astronauta azul é P2. Os dois podem se mover, fazer carinho nos gatos e visitar o arsenal. Cada jogador abre o arsenal com sua própria interação e escolhe sua arma. Enquanto um painel estiver aberto, ele pertence ao jogador que o abriu.
3. P2 confirma ou cancela o preparo com **Start** ou interagindo na mesa de missões. Trocar a arma de P2 exige nova confirmação. Quando P2 estiver pronto, P1 inicia a Avenida pela mesa ou com **F2**.
4. Para desfazer a dupla na nave, segure **Select / View / Create** no controle de P2 por um segundo ou use **F3** no teclado. O controle que está movimentando P1 em solo mantém **Start** para pausa.

O arsenal de teste empresta as armas à dupla. Os dois recebem Flash e dash na Avenida. O inventário e os ganhos dessa missão são temporários. A árvore de habilidades da nave continua ligada à campanha de P1. Ao voltar para a nave com os mesmos dispositivos conectados, a dupla mantém as escolhas de armas. Voltar ao título encerra a dupla.

## Duas instâncias no mesmo PC

Use uma **Development Build** para Windows com `CampaignTitle` como primeira cena, `CampaignBase` e `Velaria - Avenida`. A conexão usa UDP em 127.0.0.1 e porta 38641 por padrão. A opção `-tins-port` permite escolher a mesma porta nas duas instâncias. Esses argumentos de rede ficam desativados no Editor e na versão de distribuição.

Para repetir o teste automatizado, execute no PowerShell a partir da raiz do projeto e ajuste o caminho da build.

```powershell
.\Tools\Test-AvenueLoopback.ps1 -Player '.\Builds\AvenueLoopback\Test01\TINS.exe'
```

O script abre dois processos, um com `-tins-host` e outro com `-tins-guest`. Ambos recebem `-tins-probe` e iniciam diretamente na Avenida. O convidado envia comandos de movimento, disparo e Flash. Cada processo observa o deslocamento, a munição, as cargas e os inimigos. O cliente também confere se consegue associar os inimigos a sprites locais. O teste interrompe o envio de comandos de P2 por 3,5 segundos e verifica se o host pausa e retoma a simulação. A munição de P1 deve permanecer intacta. O teste é silencioso em ambas as instâncias. Ele verifica se a música antiga está desligada e se só o host inicializou a trilha da partida. Os logs e as capturas da câmera ficam junto ao executável, identificados pelo horário e pelo papel de cada instância.

Para entrada manual, abra as mesmas duas instâncias sem `-tins-probe`. P1 usa teclado e mouse no host. O convidado usa um controle conectado ao iniciar ou teclado e mouse quando a janela dele estiver em foco. O host controla a simulação e reproduz o áudio para os dois jogadores. A instância convidada permanece silenciosa. As posições, a vida, a munição, as cargas, os inimigos, os projéteis e as almas chegam ao cliente em quadros de estado. A simulação aguarda o convidado ao iniciar e pausa se a conexão cair.

Este ensaio cobre o combate na Avenida. A nave é cooperativa local. A conexão entre processos ainda não oferece convites, acesso pela internet ou reprodução completa dos menus, áudio, efeitos e transições no convidado.
