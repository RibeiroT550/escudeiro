# Próximas mudanças

Só acumular. Executar apenas quando o autor pedir.

- Participativo: tela de carregamento ainda é enviada à IA, que responde vazio e gasta quase o mesmo que um comentário (0,051 contra 0,057 dólar equivalente, em 2026-12-29). Ideia: se a cena ficou parada na maior parte do intervalo, adiar o pedido até ela mudar, sem chamar a IA. Cuidado com jogo pausado em que o jogador está lendo ou planejando: adiar, não cancelar.
- Participativo com o Screenpresso gravando: corrigido na 0.25.1, falta conferir com o gravador ligado.
- Modo leve: conversa nova sozinha ao trocar de jogo (ideia do autor, 2026-12-29). Só para o Claude que o próprio HudMate abriu; com outra IA, só um aviso sugerindo conversa nova.
  - Quando: no primeiro pedido em outro jogo (não ao alternar janelas), se a conversa já teve umas 8 respostas ou mais. Abrir uma conversa custa cerca de 0,12 dólar equivalente (29 mil tokens) e se paga em uns 5 comentários. Vale também no mesmo jogo, quando a conversa passar de umas 30 respostas.
  - Como: guardar o processo aberto pelo botão; com a IA ouvindo e nada pendente, fechar só ele e os filhos, abrir outro e só então entregar o pedido. Nunca fechar um Claude que o HudMate não abriu.
  - Testar antes: o terminal novo abrir minimizado, sem tirar o foco do jogo (o Windows Terminal pode ignorar isso); login vencido; HudMate reaberto no meio (perde o processo: não fecha nada, só avisa).
  - Opção nas configurações para desligar.
- Espanhol: o app já troca de idioma (0.24); falta `src/Idiomas/es.json`, o convite e o texto de `Escrita` em `Ponte.cs`.
- Nome HudMate: antes de publicar, conferir a marca (INPI e USPTO, classes 9 e 42) e renomear o repositório no GitHub, trocando `Apoio.Repositorio` e os links do README.
- Zoom também na aba Mapa.
- Ko-fi, para apoio de outros países.
- Assinatura do executável pela SignPath Foundation, depois das primeiras versões públicas (condições: signpath.org/terms).
- Atualização automática (Velopack) e winget: avaliar. Desde a 0.25 há um botão que só confere e abre a página; a automática faria o app acessar a internet sozinho.
- Voz (adiado a pedido em 2026-12-26): ler o comentário em voz alta com as vozes do Windows (Maria e Daniel, sem internet) e botão de microfone que abre o ditado do Windows (Win+H, precisa de internet).

## Propostas da avaliação de 2026-12-29

Vieram de quatro agentes (simulação de jogadores, interface e auditoria técnica). São candidatas: o autor ainda vai escolher. Os itens já anotados acima continuam valendo. O pacote 1 foi feito na 0.25; falta testar o Copiar colando num jogo de verdade.

### Pacote 2: usar sem parar o jogo (candidato à 0.26)

- Passos marcáveis; fixado, começar no primeiro não feito. Atalho "próxima etapa" com a telinha fixada.
- "Só uma pista": em chefe, enigma e exploração, a IA dá a dica antes, com um botão para a solução.
- A IA pedir a tela certa quando um print não basta, usando os prints guardados com Shift + atalho.
- **Tudo o que o jogador lê no terminal, no idioma que ele escolheu** (pedido do autor, 2026-12-29: "saber o que está escrito é crucial para não gerar insegurança").
  - Defeito achado: `Claude.Opcoes` é `static readonly`, então o `Tr(...)` do pedido roda uma vez só. Quem abre o modo leve em português, troca para inglês e abre de novo recebe o pedido em português até reiniciar o app. Conserto: montar a lista a cada abertura. Teste: trocar o idioma no meio e conferir o texto.
  - O pedido em inglês manda ler o `PROMPT.md`, que continua em português de propósito (veja `Escrita` em `Ponte.cs`). Falta uma versão em inglês dele, com teste que cobre os mesmos campos, valores fixos e seções nas duas. Rever também o `CONVITE.en.md`, que avisa que as instruções estão em português.
  - Também só em português: as mensagens de `esperar.ps1` e `entregar.ps1` e os avisos do `Conferidor.cs`, que aparecem no terminal.

### Só depois de ouvir jogadores

- Pergunta pronta por atalho, sem abrir a telinha (risco: aperto errado gasta do plano).
- Esquema de linha de produção com a conta conferida pelo app.
- Recortar a parte importante do print, letra maior, escolher o lado do aviso, atalho no controle.
- Ajustes de tela: altura mínima maior, tamanho salvo que caiba no monitor, dizer no primeiro uso que é preciso ter um programa de IA.

### Não fazer

- Gerar blueprint compactado, gravar na pasta do jogo, colar sozinho no jogo, editor de ruas curvas, formato para um jogo só, prometer ajuda durante a luta.
