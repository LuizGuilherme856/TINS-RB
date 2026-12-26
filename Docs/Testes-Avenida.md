# Cooperativo de teste na Avenida

O perfil Playtest do Windows traz a campanha e o modo experimental para duas pessoas. A integração da Steam pode permanecer desligada. O anfitrião controla a simulação da Avenida. O perfil usado na partida de teste é temporário.

## No mesmo PC

Na nave, use Start ou Options no segundo controle. Pode-se jogar com teclado e mouse mais um controle, ou com dois controles. O convidado confirma que está pronto com Start ou Options e o anfitrião abre o mapa da nave. F2 também permite iniciar diretamente o teste da Avenida. Para sair da dupla na nave, segure Select por um segundo ou pressione F3.

## Dois PCs em uma rede privada

1. Copie a **mesma pasta Playtest inteira** para os dois computadores Windows. Mantenha o executável, TINS_Data, as bibliotecas e Start-AvenueOnline.ps1 juntos.
2. Entrem na mesma rede privada do Radmin VPN. Também é possível indicar um adaptador de LAN com o parâmetro `-Adapter`. Cada jogador deve usar o IP do outro computador nessa rede.
3. Abra o PowerShell na pasta da build e execute `.\Start-AvenueOnline.ps1`. O programa mostra o seu próprio endereço. Um jogador escolhe **1** e o outro escolhe **2**.
4. O anfitrião informa o IP do convidado e recebe um código temporário. Compartilhe-o somente com o convidado, por um canal privado. O convidado informa o IP do anfitrião e esse código.
5. A partida abre direto na Avenida. Façam um disparo e um Flash em cada PC, testem o afastamento, a pausa e a reconexão. O modo usa UDP 38641 por padrão. Verifiquem se o Windows permite ao jogo usar essa rede privada. Mantenham o firewall ativo.

Os controles remotos enviam comandos. A tela do convidado recebe a posição, os inimigos e outros estados do anfitrião. As mensagens são autenticadas e fragmentadas. A privacidade do tráfego depende da VPN. Não exponha a porta diretamente à internet. A conexão direta por rede privada dispensa servidor público e ainda não oferece pareamento público, convite pela Steam nem migração do anfitrião.

## Verificações automatizadas

Os scripts Test-AvenueLoopback.ps1 e Test-AvenuePrivate.ps1 recebem `-Player` com o caminho do executável. Abrem dois processos na mesma máquina, simulam perda e retorno de pacotes e conferem movimento, tiro, Flash e efeitos sobre o outro personagem. O segundo também exige autenticação do canal. O teste externo entre duas máquinas e a medição da latência real continuam pendentes.
