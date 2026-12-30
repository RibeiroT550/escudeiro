[English](README.md) | **Português**

# HudMate

Um assistente de IA sobre qualquer jogo do Windows, a um atalho de distância. Você aperta o atalho, pergunta, e a resposta aparece numa telinha transparente, sem sair do jogo.

O HudMate não tem IA própria. Ele grava a pergunta e o print numa pasta, e a IA que você já usa, aberta nessa pasta, responde ali mesmo.

![RimWorld: a planta de uma base para 10 colonos na telinha e, ao lado, a ala dos quartos já construída no jogo](docs/rimworld-planta.jpg)

| Space Engineers 2: um totem em 3D, montado peça por peça | Diablo IV: a build para o seu nível |
|---|---|
| ![Etapa de montagem do totem na telinha e, ao lado, o totem já construído no espaço](docs/space-engineers-2.jpg) | ![Build de Mago de Nevasca, com o que pegar no nível 5, a barra e os equipamentos, ao lado da árvore de habilidades](docs/diablo-4.jpg) |
| **The Witcher 3: "tem algum item secreto próximo de onde estou?"** | **Space Haven: a planta da nave inicial** |
| ![Resposta sobre o mapa de The Witcher 3, indicando onde achar dois diagramas de espadas](docs/witcher-3.jpg) | ![Planta de uma nave para quatro tripulantes, com dormitório, refeitório, oficina e corredor central](docs/space-haven.jpg) |
| **7 Billion Humans: "não consigo passar desta tela"** | **Iron Nest: "acabei de começar, o que eu faço?"** |
| ![Passo a passo com o programa corrigido em 7 Billion Humans](docs/7-billion-humans.jpg) | ![Explicação dos primeiros passos em Iron Nest Heavy Turret Simulator](docs/iron-nest.jpg) |

A IA também pode comentar a partida sozinha, se você ligar. Aqui ela ganhou o nome de Eva:

![Comentário da Eva sobre a colônia de RimWorld: falta defesa e pouca gente na ativa](docs/rimworld-comentario.jpg)

<sub>Perguntas e respostas reais, dadas por IA durante o desenvolvimento, que podem conter erros. As imagens juntam a telinha do HudMate a prints das partidas, nem sempre do mesmo instante. Os jogos e suas marcas pertencem aos respectivos donos, sem ligação com este projeto.</sub>

A planta segue a regra de construção de cada jogo (parede que ocupa um bloco ou que fica na linha), mostra a distância até rios, montanhas e estradas, e tem vistas superior, frontal e lateral para jogos em 3D. Quando você pergunta onde fica algo, a resposta pode vir com um mapa marcado.

Construções em 3D também têm o modo **Montar**: uma peça por vez, na ordem em que ela encosta no que já está pronto, com medidas, lugar do encaixe e a soma dos blocos a separar.

Em jogos com nível, habilidades e equipamento, a aba **Build** mostra só o que fazer no seu nível e o que vem depois. Fixada, vira uma faixa pequena sobre o jogo. Com o item na tela, pergunte **Vale trocar este item?** e a resposta começa por "Troque" ou "Fique com o seu".

Quando ver explica melhor que ler (onde ficar numa luta, um circuito, uma linha de produção), a IA monta um **desenho** com caixas, setas e textos, sempre no visual do HudMate.

Antes de uma planta, mapa, build, tabela ou desenho aparecer, o HudMate mede o resultado e devolve à IA o que está errado: peça solta, item atravessando parede, texto que não cabe. Ele confere medidas e formato, não se a informação está certa.

Em chefe, enigma ou segredo, a resposta vem como **pista**, e a solução fica atrás de um botão. Se faltou ver alguma tela do jogo, a IA diz qual abrir, e um botão repete a pergunta com os prints novos.

Também mostra passo a passo, que você marca conforme faz, lista de tarefas, tabelas e código. O botão **Copiar** leva o código inteiro para colar no jogo, se ele aceitar.

Baixou um mapa ou guia? O botão de imagem, no rodapé da telinha, abre um arquivo JPG ou PNG do seu PC, com zoom, e ele pode ficar fixado sobre o jogo. Funciona sem IA. Ela só recebe a imagem se você marcar **Enviar junto com a próxima pergunta**.

O HudMate se chamava **Escudeiro** até a versão 0.21. Quem já usava continua com a mesma pasta, as mesmas partidas e as mesmas configurações.

## Como usar

1. Baixe `HudMate.exe` na [página de versões](https://github.com/RibeiroT550/hudmate/releases). Não precisa instalar.
2. Abra e confirme a pasta sugerida.
3. Abra sua IA nessa pasta e cole o prompt (botão "Copiar prompt"). É um texto curto, que manda a IA ler as instruções completas em `PROMPT.md`, na mesma pasta.
4. No jogo, aperte o atalho mostrado na janela. Ao fechá-la, o HudMate continua ligado, no ícone perto do relógio.

**Idioma:** o HudMate segue o do Windows: português se ele estiver em português, inglês nos outros casos. Para trocar, use os botões **PT** e **EN** no alto das configurações. A IA recebe as instruções e responde no mesmo idioma.

**Qual modelo usar?** Um rápido já basta, como o Claude Sonnet: responde antes e gasta menos do seu plano. No Claude Code, digite `/model sonnet`. Para gastar o mínimo, tente o Haiku nos comentários; deixe o Opus para plantas 3D e builds difíceis.

**Gastando menos com o Claude Code:** suas skills, plugins e conectores entram em toda conversa e são relidos a cada comentário. O botão opcional **Abrir o Claude no modo leve**, nas configurações, abre um terminal já conectado, com o Sonnet e sem eles nem suas regras pessoais. As permissões da pasta continuam valendo.

**Conversa nova ao trocar de jogo:** conversa comprida gasta mais, porque é relida a cada comentário. No modo leve, ao trocar de jogo depois de algumas respostas, ou quando a conversa fica longa, o HudMate fecha o terminal que ele mesmo abriu e abre outro, minimizado. Com outra IA, ele só avisa. O que a IA anotou do jogo continua na pasta. Dá para desligar nas configurações.

Os avisos sobre o jogo têm tamanho, tempo e transparência do fundo ajustáveis, na aba **Avisos** das configurações.

Para mostrar vários momentos numa pergunta só, aperte o mesmo atalho com Shift durante o jogo: ele guarda o print sem abrir a telinha, avisa na tela e mantém os 5 últimos. Dá para trocar essa combinação nas configurações. O botão + ao lado do print faz o mesmo.

### Partidas

Começou o jogo de novo? Clique no nome da partida, abaixo do nome do jogo, escolha **Nova partida** e dê um nome a ela. Respostas, plantas, tarefas e a memória da partida anterior ficam guardadas, e você continua de onde parou quando quiser. As regras do jogo e os seus mods valem para todas.

### Modo Participativo

No botão de balão da telinha fica a aba do Participativo. Nela você pode ligar comentários automáticos naquele jogo: a cada 2 a 60 minutos de partida, a IA vê os momentos em que mais coisa mudou desde o último comentário, juntos numa imagem só, e solta uma análise, uma dica ou uma piada. Marque os estilos que quiser, e eles se revezam. Os comentários aparecem sobre o jogo, de preferência quando a ação baixa, e ficam guardados na aba, com o nome que você der ao seu escudeiro nas configurações. Lá você também pode dizer como quer ser chamado, e a IA usa de vez em quando. A aba mostra quanto falta para o próximo, e **Comentar agora** pede um na hora. Com a tela parada, como num carregamento, ele espera ela voltar a mudar. Vem desligado, vale por jogo, não funciona em navegadores e só tira print com o jogo na frente. O print é apagado depois do comentário. Cada comentário gasta da sua IA.

Dica opcional: quem tem uma placa de vídeo forte pode tentar uma IA rodando no próprio PC, para não gastar do plano. Ela precisa ler e gravar arquivos na pasta e enxergar imagens. Ainda não testamos esse caminho.

Com a telinha **fixada**, `Ctrl+Alt+N` marca o passo como feito e mostra o próximo, sem parar o jogo. Vale para passos, tarefas, build e montagem. `Ctrl+Shift+→` e `Ctrl+Shift+←` andam pelas abas, e a telinha mostra para onde cada tecla leva. Dá para trocar as combinações nas configurações, até por uma tecla F sozinha.

Para o funcionamento ideal, configure seu jogo em tela cheia sem bordas ou janela.

| IA | Funciona? |
|---|---|
| Claude Code | Sim |
| Antigravity | Sim |
| App do Gemini | Não |

Outras IAs que leem, gravam e rodam comandos numa pasta devem funcionar. Conte nas issues se testar alguma.

### Onde a IA pesquisa

As instruções mandam a IA procurar nas fontes de quem joga: a wiki do jogo, guias, discussões e Oficina da Steam, Nexus Mods e outros sites de mods, sites de builds, PCGamingWiki e notas de atualização. Ela diz de onde tirou a resposta e guarda as melhores fontes de cada jogo. Quem baixa e instala mods é sempre você.

### O Windows mostrou um alerta

O programa ainda não tem assinatura digital, então o SmartScreen pode avisar que o editor é desconhecido. Baixe **só pela página de versões deste repositório**: cópias enviadas em grupos podem ter sido alteradas. Para conferir o arquivo:

```powershell
Get-FileHash .\HudMate.exe -Algorithm SHA256
```

O resultado precisa ser igual ao do arquivo `HudMate.exe.sha256` da mesma versão. Com o [GitHub CLI](https://cli.github.com), você também confirma que o arquivo saiu deste código:

```powershell
gh attestation verify .\HudMate.exe --repo RibeiroT550/hudmate
```

A versão 0.24.0 foi assinada antes de o repositório mudar de nome: nela, use `--repo RibeiroT550/escudeiro`.

## Privacidade

- O HudMate não envia nada para a internet, a menos que você peça: os botões da ajuda abrem o GitHub no navegador, só com a versão do app e a do Windows preenchidas, e **Procurar atualização**, nas configurações, pergunta ao GitHub o número da última versão. Não envia nada sobre você e não baixa nada.
- Os botões de apoio e de página abrem o navegador, e só quando você clica.
- O nome que você escolher para ser chamado é opcional, vai para a sua IA em algumas perguntas e pode ser um apelido.
- Perguntas, prints e respostas ficam na pasta que você escolheu. **A IA que você usa recebe os prints que você enviar**, e vale a política de privacidade dela.
- O atalho captura a janela que estiver na frente, e o print é renovado quando você volta para a telinha ou faz outra pergunta. Os guardados ficam só na memória até você perguntar. Confira a miniatura antes de perguntar e desmarque "Enviar print" se não quiser mandar.
- A imagem que você abrir do PC fica só na memória. Se marcar para enviar, vai uma cópia sem os dados escondidos do arquivo, como o local de uma foto.
- O modo Participativo, se você ligar, olha a tela daquele jogo de tempos em tempos (a cada 5 a 30 segundos) e envia para a sua IA uma imagem com alguns desses momentos. Os quadros ficam só na memória, e a imagem é apagada depois do comentário. Com outra janela na frente do jogo, ele não olha e avisa, a menos que você permita na aba: aí essa janela sai na imagem. Evite em jogos com chat aberto ou dados pessoais na tela.
- **Limpeza automática:** vão para a Lixeira os prints com mais de 30 dias e, se passarem de 500 MB no total, os mais antigos. Já vem ligada, e dá para desligar em "Meus jogos". Respostas, plantas e tarefas ficam.

## Segurança

- **Não use a IA no modo que aprova tudo sozinho.** Um texto no chat do jogo ou num site pode tentar dar ordens a ela. O prompt manda ignorar, mas a proteção de verdade é a sua IA pedir permissão.
- Para o Claude Code, o HudMate cria `.claude/settings.json` na pasta. Ele libera só os dois comandos do HudMate (esperar perguntas e conferir a resposta), a gravação de respostas e memória, a pesquisa na internet e a leitura de alguns sites conhecidos de jogos (Steam, Fandom, Nexus Mods e outros, listados no arquivo). O resto continua pedindo sua permissão. Se já existir um arquivo seu, ou se você mudar o dele, o HudMate não mexe.
- Use uma pasta só deste PC. Se ela estiver na nuvem ou na rede, quem grava nela pode mudar o que a sua IA executa.
- Achou uma falha? Veja [SECURITY.md](SECURITY.md).

## Jogos online

O HudMate é uma janela comum do Windows: não lê a memória do jogo e não injeta nada nele. Mesmo assim, não há garantia de que todo anti-cheat aceite, e alguns jogos proíbem ajuda externa. Confira as regras antes de usar em partidas competitivas.

## Apoie

O HudMate é gratuito. Se quiser contribuir de fora do Brasil, ou com cartão, use o [Ko-fi](https://ko-fi.com/hudmate). No Brasil, a chave Pix (aleatória) é:

`3a09424f-7d7c-437e-a66a-9ac87b8001da`

Recebedor: **Thiago Augusto Ribeiro**. Se o seu banco mostrar outro nome, não pague.

## Desinstalar

Desmarque "Abrir junto com o Windows" nas configurações, feche o app pelo ícone perto do relógio e apague `HudMate.exe`, a pasta escolhida e `%APPDATA%\HudMate` (ou `%APPDATA%\Escudeiro`, se você usava uma versão até a 0.21).

## Para quem programa

Exige o SDK do .NET 10 no Windows.

- Testes: `dotnet test testes`
- Gerar o executável: `.\app-gerar.ps1`
- Ver a interface sem abrir na tela: `HudMate.exe --dados <pasta com config.json> --amostras <saída>`
- Desenho e decisões: [docs/desenho.md](docs/desenho.md)

## Licença

[GPL-3.0](LICENSE). Quem distribuir uma versão modificada precisa abrir o código dela também. Os nomes de jogos citados pertencem aos seus donos; este projeto não tem ligação com eles.
