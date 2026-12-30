# Escudeiro: desenho da primeira versão (aprovado em 2026-12-25)

**Por quê:** ter um assistente a um atalho de distância em qualquer jogo, como o Win+G, sem minimizar o jogo.

**Caminhos avaliados**
- Só interface + pasta (**escolhido**): simples, serve para qualquer jogo e qualquer IA que leia pastas.
- Kits por jogo que geram arquivos importáveis (ex.: Blueprints do RimWorld): adiado.
- IA agindo dentro do jogo por mods: descartado nesta fase.

**Como funciona:** o app grava pergunta e print na pasta; a IA do usuário, aberta nessa pasta, espera com
`.escudeiro/esperar.ps1`, lê e grava a resposta; o app mostra. O app não faz login, não usa chave e não acessa a rede.

**Primeira versão:** atalho (Ctrl+Alt+G ou o próximo livre, configurável), print, telinha com Resposta / Passo a passo / Tarefas / Planta,
fixar na tela, escolha da pasta, prompt testado com o Claude Code.

**Fora desta versão:** Steam, outras IAs testadas, importação para dentro do jogo, tela cheia exclusiva garantida.

**Regras do código**
- Só o app grava `tarefas.json`; a IA propõe tarefas na resposta. Evita um apagar o que o outro escreveu.
- Nada é injetado no jogo: é uma janela comum do Windows, sempre no topo.
- O print só vai para o disco quando a pergunta é enviada.

## Versão 0.2 (2026-12-26): vários jogos e planta interativa

- **Sem perfil por jogo:** a IA descobre o jogo e devolve `sugestoes`, que viram os botões. Nada a configurar.
- **Formato pelo tipo de jogo:** planta (com andares e áreas abertas), passos, tabela ou só texto. Aba vazia não aparece.
- **Medidas vêm do código**, a partir das coordenadas, nunca do texto da IA.
- **Mouse mostra, clique age:** apontar (na planta ou na legenda) mostra medidas; clicar fixa e oferece "Pedir mudança".
- **Versões:** respostas e plantas antigas continuam acessíveis; a pergunta leva a planta que está na tela (`planta_atual`).
- **Transparência até 85%**, com sombra no texto para manter a leitura sobre cenário claro.
- **Pasta com outros arquivos ganha a subpasta `Escudeiro`**, para não misturar com saves.

## Versão 0.3 (2026-12-26): pasta própria e "Meus jogos"

- **Pasta padrão `C:\Users\<nome>\Escudeiro`**, só confirmar. Fora de Documentos por causa de saves e da sincronização com a nuvem.
- **Sem menu de criar pasta de jogo:** ela nasce na primeira pergunta. "Meus jogos" abre, renomeia, junta e apaga prints (vão para a Lixeira).
- **Nome errado se corrige clicando nele;** a correção vale para as próximas vezes (`nomes` no config).
- **Trocar de pasta leva os jogos junto**, tudo ou nada, e não toca no que não é do Escudeiro. Também por `--mudar-para <pasta>`.

## Versão 0.4 (2026-12-26): mapa, mouse e código

- **Mapa:** a IA manda pontos (posição na fonte, no print, ou nas duas) e o código alinha, enquadra e descreve a direção. Se o alinhamento errar mais de 3% da largura do print, os pontos da fonte não vão para o print. Sem `fonte`, a tela diz que é estimativa.
- **Sem HTML da IA:** dados estruturados desenham rápido e sempre com a mesma aparência.
- **Mouse:** se o jogo esconde o ponteiro, uma janela quase invisível cobre o jogo, o mouse é solto e levado à telinha. Se o ponteiro já aparece, nada muda e o jogo continua clicável. Clicar fora volta ao jogo.
- **Teclado:** Ctrl+número escolhe a sugestão (só o número atrapalharia perguntas como "10 colonos"). Com o campo vazio, setas trocam de aba e rolam.
- **Tela cheia exclusiva:** aviso por jogo, até "Entendi".
- **Código:** bloco com linhas numeradas e recuo.
- **Resposta parcialmente fora do formato:** o campo ruim é descartado e o resto aparece.

## Versão 0.5 (2026-12-26): zoom, ajuda e código aberto

- **Zoom na planta:** a roda aproxima no ponto do mouse, arrastar move, clicar continua marcando. Com a planta inteira, girar para trás volta a rolar a resposta. Nomes não crescem. Fixar ou ampliar mantém o zoom. Teclado: Ctrl e +, −, 0; Ctrl e setas andam.
- **Botão "?":** sugestão e problema abrem as Issues, só com as versões preenchidas. Pix por chave aleatória, com teste que lê o QR Code. Ko-fi fica para quando a página existir.
- **Miniatura do print:** o atalho captura a janela da frente, então o jogador vê o que vai junto antes de perguntar.
- **Permissões mínimas para o Claude Code** em `.claude/settings.json`, sem tocar em arquivo que já exista.
- **Respostas têm limite** de tamanho e de itens; vazios e números absurdos são descartados.
- **Publicação:** o executável sai do GitHub Actions, com SHA-256 e atestado de origem, como rascunho que o autor confere.

## Versão 0.6 (2026-12-26): print sempre atual e até 5 guardados

- **Erro corrigido:** o print só era tirado ao abrir a telinha. Quem a deixava aberta, ia ao jogo e voltava enviava a foto antiga (no Defilade, três perguntas em 21 minutos com o mesmo print do menu).
- **Agora** o print é refeito ao voltar para a telinha e antes de cada nova pergunta. A telinha fica fora da captura (`SetWindowDisplayAffinity`), sem piscar.
- **Nunca foto velha:** se o jogo estiver minimizado ou coberto por outra janela, a pergunta vai sem print e a telinha diz "Sem print". Camadas que deixam o clique passar, como contador de FPS, não contam.
- **Prints guardados:** até 5 por jogo, pelo botão + ou pelo atalho com Shift. Só na memória até perguntar; cancelar devolve. Vão em `prints_guardados`, com a hora.

## Versão 0.7 (2026-12-26): a planta segue a regra de cada jogo

- **Parede:** `parede` diz quanto da grade ela ocupa (1 = quadrado inteiro, 0 = na linha). Medidas, portas, sobreposição e desenho usam esse número. Sem o campo, vale 1, como nas respostas antigas, e a telinha avisa que é suposição.
- **A IA entende antes de desenhar:** o prompt manda descobrir grade, parede, porta, tamanhos e tipo de construção, guardar na memória do jogo e escrever a regra em `como_funciona`. Ela aparece com o botão "Corrigir".
- **Referências do terreno** usam as coordenadas da planta. O código escreve a distância até a construção; as muito distantes vão tracejadas para a beirada, sem encolher a planta. Listrado = já existe; cheio = a construir.
- **3D:** a IA descreve peças (`volumes`) uma vez e o código gera as três vistas, então elas nunca se contradizem. Peça `oco` mostra só o contorno. Sem corte por camadas: três vistas bastam para começar.

## Versão 0.8 (2026-12-26): prompt curto

- O jogador cola um texto de poucas linhas (`CONVITE.md`) com o endereço da pasta; as instruções completas ficam em `PROMPT.md`, na pasta de trabalho, e não junto do executável, porque é a pasta que a IA consegue abrir.
- `PROMPT.md` é regravado ao abrir o app e ao copiar o prompt.
- Cada pergunta leva `instrucoes`, um código calculado do texto. Se for diferente do que a IA leu, ela relê o arquivo: atualizar o Escudeiro não exige colar tudo de novo.

## Versão 0.9 (2026-12-26): modo Participativo

- **Ligado por jogo, desligado de início.** Só fotografa com aquele jogo na frente; navegadores são recusados, porque qualquer aba iria junto.
- **Conta tempo de jogo:** sair do jogo ou abrir a telinha pausa a contagem, e fazer uma pergunta zera.
- **Não gasta à toa:** sem IA ouvindo, com a cena igual à anterior ou com outra janela por cima, não pergunta. A IA pode responder vazio, e nada aparece.
- **Não atrapalha:** comentário com mais de 8 minutos é descartado; fora do jogo, só vai para o histórico. O id termina em `-c`, para 10 comentários no máximo ocuparem o histórico sem empurrar plantas.
- O print é apagado depois da resposta.

## Versão 0.10 (2026-12-26): partidas

- **Estrutura:** a partida atual fica direto em `<Jogo>/`, onde a IA sempre olhou; as outras esperam em `<Jogo>/partidas/<nome>/`. Trocar é mover pastas no mesmo disco: instantâneo, sem copiar prints, e quem já usava não precisa converter nada.
- **Duas memórias:** `jogo.md` (regras de construção, mods, preferências) vale para todas; `memoria.md` (fase, base, personagens) é da partida. Na primeira troca, mods e "Como se constrói" passam da memória antiga para `jogo.md`.
- **A conversa da IA também lembra:** cada pergunta leva `partida` (`id`, `nome`, `nova`), e as instruções mandam esquecer o resto quando o `id` muda. O id não muda ao renomear.
- **Seguro:** não troca com resposta a caminho; se um arquivo estiver preso, desfaz tudo; resposta sem pergunta correspondente não aparece no histórico.
- A IA pode mandar `parece_nova_partida`; isso só abre o painel, e quem decide é o jogador.

## Versão 0.11 (2026-12-26): abrir mostrando a janela

- **Aberto pelo jogador:** mostra a janela sempre, com atalho, estado da IA e versão. **Junto com o Windows** (`--quieto`): fica perto do relógio. Quem já usava essa opção ganha o argumento na primeira abertura.
- **Aberto de novo:** a segunda cópia sinaliza a primeira (evento `Local\Escudeiro.Mostrar`), que mostra a janela, e termina.
- A versão aparece na janela e na dica do ícone.
- **Revisão de segurança antes de publicar:** navegador renomeado continua bloqueado no Participativo; bibliotecas do Windows e o Explorer só são abertos da pasta do Windows; na geração de versões, os testes rodam sem permissão de escrita.

## Versão 0.12 (2026-12-26): pesquisa em fontes de jogador

- `PROMPT.md` diz **que tipo** de fonte procurar para cada pergunta (wiki, mods, builds, erros), sem listar jogo por jogo: a IA descobre as de cada um e guarda em `jogo.md`, na seção "Fontes".
- No Claude Code, sites conhecidos são lidos sem pedir permissão, para a resposta não parar no meio do jogo. É uma lista fechada de domínios em que terceiros não veem o que foi acessado; o resto continua pedindo.
- Teste em 2026-12-26: Steam, Fandom, Modrinth e Maxroll aceitam leitura automática; Nexus Mods, CurseForge, Icy Veins e PCGamingWiki responderam 403. Por isso a IA usa o resultado da busca e não tenta contornar.
- YouTube só por título e descrição, até 2 vídeos.
- **Participativo:** um ou mais estilos (análise, dica, humor), usados em rodízio na ordem da tela. O antigo "surpresa" virou todos marcados.

## Versão 0.13 (2026-12-26): Participativo visível e menu de partidas

- **Falha corrigida:** o Participativo parava de contar com a telinha aberta, mesmo com o jogo em foco. Quem joga com ela ao lado nunca recebia comentário, e o ícone verde não dizia nada. Agora conta sempre que o jogo está em foco.
- **Sem silêncio:** a aba diz quanto falta ou por que ainda não veio nada (IA desconectada, jogo coberto, cena parada). "Comentar agora" pede um na hora.
- **Aba própria:** comentários saíram de "Resposta". Ficam na aba, do mais novo ao mais antigo, com contagem de não lidos. O aviso sobre o jogo fica ao lado da telinha, não por cima.
- **Nome do escudeiro:** opcional, nas configurações. Só aparece na tela: aba, aviso e situação da IA. A IA não o recebe; quando recebia, chamava o jogador por ele.
- **Partidas:** menu que desce do nome, por cima do conteúdo. A atual vem marcada, as outras continuam com um clique, e a nova pede o nome na criação. A última pergunta ajuda a reconhecer cada uma.

## Versão 0.14 (2026-12-26): jogar sem mouse e sem trocar os nomes

- **Atalho de print próprio:** continua sendo o de abrir com Shift, agora visível nas configurações e trocável. Funciona com a telinha fechada e avisa na tela.
- **Sempre os 5 últimos:** o sexto print entra e o mais antigo sai. Antes o atalho recusava, e no meio do jogo não dá para escolher qual tirar.

## Versão 0.15 (2026-12-26): builds e montagem peça por peça

- **Por que:** no Diablo IV a resposta era boa, mas misturava rota, habilidades e todas as classes. No Space Engineers 2 a planta estava certa (sem peça solta nem sobreposta) e a construção saiu diferente: era difícil de ler, não de calcular.
- **O programa faz a conta, a IA dá o conteúdo.** Ordem de montagem, encaixe, soma de blocos, etapa do nível e o que mudou na barra saem do código, sempre iguais, sem gastar resposta da IA.
- **Montar:** cada etapa é uma peça (iguais, juntas) que encosta no que já está pronto. Frente e lado, o resto apagado, e o encaixe em palavras. Peça que não encosta em nada vira aviso.
- **Build:** uma aba própria, com o caminho inteiro numa resposta só. O jogador muda o nível e o app mostra a etapa; sem nível, anda por etapas com nome. Fixada, vira uma faixa.
- **Vale trocar?** O veredito vem primeiro, os motivos depois, com sinal além da cor.
- O ponto em que o jogador parou fica nas configurações do app e segue junto na próxima pergunta (`andamento`).
- **HTML feito pela IA:** avaliado e deixado de fora. Rodaria código da resposta no PC do jogador, com aparência diferente a cada vez, e o controle do Windows para isso não convive bem com janela transparente.

## Versão 0.16 (2026-12-26): ferramentas para a IA

- **Quadro livre (`desenho`):** caixa, círculo, linha, seta, polígono e texto numa grade, com cores por sentido. A IA escolhe as formas; letra, traço, contraste e o lugar dos nomes são do app. Substitui a ideia do HTML sem rodar nada que venha da resposta.
- **Conferidor:** a IA grava `ID.rascunho` e roda `entregar.ps1`, que pede ao app aberto para medir. Certo, o rascunho vira `ID.json` e aparece. Errado, volta a lista do que corrigir. A conta é a mesma que desenha a tela, então não há duas regras para manter.
- **O jogador nunca fica preso:** na terceira tentativa entrega com avisos, e sem o app aberto entrega sem conferir. Resposta só de texto vai direto, sem esse passo.
- **Só incomoda por erro que o jogador notaria.** Sugestão comprida ou cor faltando vão na lista apenas quando já há algo a corrigir. Nas 24 respostas reais guardadas até aqui, só apontou plantas feitas antes de existir o campo `parede`.
- O pedido aceita só um rascunho dentro de `respostas`: não serve para ler outro arquivo.

## Versão 0.17 (2026-12-26): Participativo vê os últimos 30 segundos

- **Tira de quadros:** nos 30 segundos antes do comentário, um quadro a cada 5 segundos, e depois a tela de agora, tudo numa imagem de até 1568 pontos. Funciona com qualquer IA que veja imagem, do mesmo jeito de antes: sem chave, sem vídeo e sem conversa à parte.
- **Não grava a partida:** fora desses 30 segundos nada é capturado, para não pesar no jogo. Os quadros ficam na memória; a imagem sai do disco depois do comentário.
- **Cena parada não se repete.** Se nada mudou, vai só um print, como antes.
- **"Comentar agora"** usa os quadros que houver; em geral, vai só a tela do momento.
- **Limpeza automática, ligada de fábrica:** 30 dias ou 500 MB, o que vier primeiro, para a Lixeira. Troca a opção antiga, que vinha desligada: quem a tinha recusado passa a ter a limpeza ligada e precisa desligar de novo. Imagens de comentário que sobraram de um fechamento são apagadas.

## Versão 0.18 (2026-12-26): melhores momentos e avisos legíveis

Veio do teste num jogo de muita ação: a IA levou de 13 a 15 segundos, o aviso sumia antes de ser lido, e os 30 segundos finais eram só 5% de um intervalo de 10 minutos.

- **Melhores momentos:** o intervalo inteiro é dividido em seis pedaços, e de cada um fica o quadro em que mais coisa mudou. Dividir garante começo, meio e fim; só escolher os maiores daria seis quadros da mesma explosão. A imagem tem o mesmo tamanho, então o custo é igual.
- **Uma olhada a cada 5 a 30 segundos,** conforme o intervalo, já reduzida.
- **Mostrar na calmaria:** quem espera é a resposta pronta, não o pedido, por no máximo 20 segundos. Calmaria é a tela mudar menos que o normal daquele jogo. É aproximação: câmera girando também conta como ação.
- **Comentário de até 100 letras** e sem ordem urgente, que sempre chegaria tarde.
- **Avisos:** tamanho, tempo e fundo. O padrão passou para grande, 20 segundos e fundo 30% transparente.

## Versão 0.19 (2026-12-26): gastar menos da IA

Medido numa partida real (Sonnet, 8 comentários): a sessão abriu com 108 mil tokens antes de ler o Escudeiro, e cada comentário fez 4 chamadas, todas relendo isso. Cerca de 66% do gasto vinha do que a pessoa tem instalado, não do Escudeiro.

- **Abrir o Claude Code leve (opcional):** terminal na pasta, só com as permissões do Escudeiro, sem MCPs e com 7 ferramentas. O começo da conversa cai de 167 mil para uns 42 mil caracteres no Claude do terminal, sem contar os conectores do app. O caminho de copiar o prompt continua igual para qualquer IA.
- No app do Claude, um arquivo na pasta não desliga conectores (limite do app, segundo a documentação).
- **Print num lugar fixo (`.escudeiro/print.jpg`):** a IA abre a pergunta e a imagem de uma vez. De 4 chamadas para 3. A cópia é apagada junto com o print.
- **Análises variadas** e **aviso de atalho comum**, como Ctrl+A.

## Versão 0.20 (2026-12-27): leitura e espaço para a resposta

Veio de uma revisão das 23 telas e de uma partida real de Space Haven.

- **Conferidor que não respondia:** o app conferia em 0,2 s, mas o Windows recusava a troca do `conferido.txt`, porque o script lia o antigo sem parar. A planta saiu sem conferência. O script agora apaga o antigo antes de pedir, e o app tenta de novo por até 0,2 s.
- **Fundo 20% transparente para quem instala agora** (era 55%). Sobre cenário claro, o texto secundário ficava com contraste perto de 2; o recomendado é 4,5. Quem já escolheu um valor continua com ele.
- **O controle de transparência fica no rodapé.** Pensou-se em levá-lo às configurações, mas na partida ele foi mexido no meio do jogo.
- **Sugestões em uma linha** quando há resposta na tela; as outras abrem na seta, e Ctrl+número continua valendo para todas.
- **Um aviso só quando não há IA ouvindo,** no quadro que tem o botão.
- **"Conectar a IA" enxuto:** botão primeiro e detalhes em "Saiba mais". O aviso de segurança continua sempre à vista.
- **Aviso sobre o jogo** sem traço solto no meio da frase, e **nome do cômodo** que não tapa o móvel na planta.
- **Exemplo das instruções corrigido:** a prisão ganhou porta e o mapa tem três referências que batem. A IA copia o exemplo.
- **Conversa nova por jogo:** virou dica em "Saiba mais". Com dois jogos na mesma conversa, a releitura passou de 108 mil para 232 mil tokens.

## Versão 0.21 (2026-12-27): abrir uma imagem do PC

- **O jogador baixa e escolhe; o app não busca nada na internet.** Vídeo e imagem da internet dentro da telinha foram avaliados e deixados de fora: exigiriam um navegador embutido ou acesso à internet.
- **Escolhe no app, não pedindo à IA:** abre na hora, sem gasto, sem IA conectada e sem dar a ela acesso a outras pastas.
- **Só JPG e PNG, conferidos pelo conteúdo,** até 30 MB e 100 milhões de pontos. WebP fica de fora porque depende de um componente que nem todo Windows tem.
- **Para a IA, só se marcar,** e vale para uma pergunta. Vai uma cópia redesenhada, sem os dados escondidos do arquivo, em `imagem_do_jogador`.
- **Uma imagem por jogo, só na memória:** fechar o Escudeiro a esquece; o arquivo continua onde estava.

## Versão 0.22 (2026-12-27): o app passa a se chamar HudMate

- **Por quê:** "Escudeiro" não funciona fora do Brasil. HUD é a palavra que jogadores de qualquer país usam para o que aparece na tela, e *mate* é parceiro.
- **"Escudeiro" continua sendo o companheiro** que o jogador batiza nas configurações. O app é o HudMate.
- **Nada do jogador muda de lugar:** quem já tem `%APPDATA%\Escudeiro` ou a pasta `Escudeiro` continua nelas; só instalações novas criam `HudMate`.
- **Repositório no GitHub:** virou `hudmate` em 2026-12-28, depois da 0.24.0. O endereço antigo redireciona enquanto ninguém criar outro repositório `escudeiro` na conta.
- **Continuam com o nome antigo, de propósito:** a pasta oculta `.escudeiro` (está nas permissões que as IAs já receberam), o registro de início do Windows e a trava de uma cópia só (assim a versão antiga e a nova não abrem juntas). O projeto, o namespace e o repositório também, até o autor decidir renomear o repositório.
- **Início com o Windows:** se o exe registrado não existe mais, passa a apontar para o que está aberto.

## Versão 0.23 (2026-12-28): análises e dicas com mais espaço

- **Análise e dica: até 220 letras** (eram 100), em uma ou duas frases, para caber o porquê ou o como. A piada continua em 100: comprida, perde a graça.
- **O aviso só corta o comentário depois de 320 letras,** com folga para a IA que passa um pouco. O resumo de uma resposta continua em 220, porque ela abre inteira na telinha.

## Versão 0.24 (2026-12-28): inglês

- **Português se o Windows estiver em português, inglês para o resto.** Os botões PT e EN, no alto das configurações, trocam na hora: as janelas são refeitas, para nada ficar no idioma anterior.
- **O texto em português é a chave da tradução** (`src/Idiomas/en.json`). O código continua legível e um idioma novo é um arquivo a mais. O que faltar aparece em português, e um teste acusa.
- **Um `PROMPT.md` só, em português,** com uma linha que manda a IA escrever no idioma do app. Duas versões das instruções acabariam diferentes. O idioma entra na versão das instruções, e a IA relê quando ele muda. O convite, que o jogador lê e cola, tem versão em inglês.
- **Continuam em português:** o conferidor e os scripts, que só a IA lê, os nomes de campos e o cabeçalho "Como se constrói" da memória.
- **Página do GitHub:** `README.md` em inglês e `README.pt-BR.md` em português. As imagens em inglês usam as mesmas respostas reais, traduzidas, e a legenda diz isso.

## Versão 0.25 (2026-12-29): copiar para o jogo e nada falha em silêncio

- **Copiar leva o código inteiro,** com o recuo, sem os números das linhas. Caracteres invisíveis saem na leitura, então o que se cola é o que se vê; e não há quebra de linha no fim, que num terminal executaria o texto. A tela mostra até 1.000 linhas e diz quando há mais. Ctrl+C só copia o código com o campo de pergunta vazio.
- **Resposta com código abre na aba Resposta,** mesmo que tenha passos.
- **A pergunta aceita várias linhas.** Antes, colar um script guardava só a primeira.
- **`esperar.ps1` olha só as 30 perguntas mais novas de cada jogo.** Ele roda durante a partida inteira, e o custo crescia com o histórico.
- **Arquivo preso não é arquivo vazio.** Tarefas e configuração tentam de novo antes de desistir, e quem vai gravar por cima recebe o erro. O que está ilegível fica guardado ao lado, com `.ruim`. Se a lista de tarefas não puder ser gravada, a resposta aparece e diz o que ficou de fora.
- **Campo repetido na resposta** não impede mais a telinha de abrir, e o conferidor o devolve para a IA corrigir em vez de cair.
- **Ao abrir, o app retoma a última pergunta com menos de 10 minutos e cancela as outras abertas,** inclusive todo comentário automático. Senão, a IA gastaria com o que ninguém mais espera.
- **Depois de 12 minutos com a mesma pergunta, a telinha diz que a IA pode ter parado.**
- **A regra "tem outra janela na frente do jogo" foi separada da chamada ao Windows** para ter teste. É ela que impede uma conversa de sair no print.
- **A leitura fica onde estava** ao fixar ou reabrir. Só volta ao topo quando o conteúdo muda.
- **Modo leve sem o `CLAUDE.md` pessoal** (`claudeMdExcludes`, por `--settings`). Numa chamada mínima, a abertura caiu de 10.610 para 7.157 tokens.
- **Procurar atualização só no clique** (pedido do autor). É a única vez que o app usa a internet: lê para onde `releases/latest` aponta, sem API e sem cookies, e compara o número. Não baixa nem instala; a página aberta é sempre a fixa no código. Se não conseguir, abre a página.

## Versão 0.25.1 (2026-12-29): o Participativo não emudece mais com algo na frente

Num vídeo do autor, com o Screenpresso gravando o American Truck Simulator, nenhum comentário saiu em 14 minutos: o app achava que havia uma janela por cima.

- **Só tapa o que aparece por cima.** Não conta janela toda transparente (a da NVIDIA fica sempre aberta), janela que se tirou da captura, nem moldura vazada: em 81 pontos, o app pergunta ao Windows qual janela está ali. Vale também para o print da pergunta.
- **Diz qual programa está na frente,** na aba, no `erros.log` e num aviso sobre o jogo, uma vez por programa. Antes, só sabia quem abria a aba.
- **Permissão para comentar com outra janela na frente** (pedido do autor), desligada de fábrica, na aba. A janela sai na imagem, então quem decide é o jogador. Vale só para o Participativo. Com o Discord em foco o tempo continua parado: só conta com o jogo em foco.
- **Versão de testes do autor** (`-p:Material=true`, ou `gerar.py --testes`): guarda em `Vídeos/HudMate-material` os momentos, a imagem enviada, o texto e a tela com o comentário aberto. Os momentos ficam grandes, em vez de reduzidos. A versão pública não tem a pasta, e um teste cobra isso.

## Versão 0.26 (2026-12-29): usar sem parar o jogo

- **Nome do jogador** (pedido do autor), opcional. Quem conta as vezes é o app: o campo `jogador` vai em um pedido a cada quatro, e sem ele a IA não chama por nome. Pedir "de vez em quando" à IA não funciona, porque ela perde a conta e repete. O nome soma ao limite de letras do aviso, em vez de gastar.
- **Tudo o que se lê no terminal, no idioma escolhido** (pedido do autor: não saber o que está escrito gera insegurança). O `PROMPT.md` tem versão em inglês, `PROMPT.en.md`, e um teste cobra que as duas peçam os mesmos campos, números e seções. Nomes de campos e arquivos continuam em português: são o contrato com o app. Os scripts marcam o que traduzir com `[[texto]]`. O pedido do modo leve é montado a cada abertura: antes, ficava no idioma em que o app foi aberto.
- **Participativo espera a tela parada.** Carregamento gastava quase o mesmo que um comentário para a IA responder vazio. Se a maior parte do intervalo ficou parada, ele espera a tela voltar a mudar, no máximo mais um intervalo: há jogo que quase não se mexe.
- **Conversa nova sozinha** (ideia do autor). A conversa é relida a cada resposta. Troca em outro jogo depois de 8 respostas, ou depois de 30 no mesmo: abrir uma custa uns cinco comentários. Só fecha o Claude que o próprio app abriu, só enquanto ele espera pergunta, e só depois de o novo abrir. Com outra IA, avisa uma vez. O terminal abre com `ShellExecuteEx` e "minimizado sem ativar": o minimizado do .NET tirou o foco em 25 de 25 leituras, este em nenhuma.
- **Passos marcáveis e atalho de próxima etapa.** O atalho só fica registrado com a telinha fixada, para não tirar a combinação dos outros programas. A IA recebe os passos feitos em `andamento`.
- **Só uma pista:** `solucao` fica atrás de um botão e não gasta outra pergunta. **Telas pedidas:** `pedir_telas` diz o que faltou ver, e um botão repete a pergunta com os prints guardados.
- **Zoom no mapa,** com os mesmos gestos da planta. Arrastar não escolhe ponto.
- **Ko-fi** na ajuda. Fora do português, vem antes do Pix.

## Versão 0.27 (2026-12-30): andar pela telinha fixada

Veio da partida de The Witcher 3 e Door Kickers 2 com a 0.26.

- **Teclas para mudar de aba com a telinha fixada** (pedido do autor), escritas na própria telinha com o nome da aba a que levam. Só passam por abas com conteúdo, e só ficam registradas com ela fixada. São duas teclas, e não uma por aba: menos para decorar e menos combinações tiradas do jogo.
- **A tecla do próximo passo fica embaixo do passo da vez.** Na linha de cima, passava despercebida.
- **Atalho sem Ctrl:** já era aceito, mas a tela não dizia. Agora diz, e avisa que a combinação deixa de chegar ao jogo.
- **Aviso quando a conversa troca sozinha.** O terminal fechar e outro abrir sem explicação pareceu defeito. A troca passou de 30 para 15 pedidos: refazendo a conta da partida (36 pedidos), sem troca dá US$ 3,18; a cada 30, 2,91; a cada 15, 2,60. O mínimo fica entre 10 e 12, mas interromperia mais. Com a IA que não é do app, a sugestão continua a cada 30.
- **Abertura do modo leve:** o Claude Code passou a carregar a memória e as instruções do Chrome em toda conversa. Com `--no-chrome` e `autoMemoryEnabled: false`, caiu de 26 mil para 12 mil tokens, medido em 2026-12-30 com a versão 2.1.358. O que a IA aprende do jogo fica na pasta, não na memória do Claude.
- **Tela preta por um instante** (carregamento) não vira mais aviso: ele tenta por meio minuto antes. Janela de outro programa na frente continua avisando na hora.
- **Silêncio em cena de história só se o intervalo todo for história.** Dos 8 silêncios da partida, 3 tinham luta, morte ou viagem nos quadros de antes.
