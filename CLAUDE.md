# HudMate

App de Windows (C#, WPF, .NET 10) que abre uma telinha sobre qualquer jogo. O jogador pergunta, o app grava a pergunta e o print numa pasta, e a IA que ele já usa responde gravando um arquivo na mesma pasta. O app não chama nenhuma IA nem acessa a internet por conta própria.

Código, telas, commits e documentos em português do Brasil. Simplicidade vem antes de recurso novo.

## Comandos

```bash
dotnet build testes                 # compila o app e os testes
dotnet test testes --no-build       # roda tudo
dotnet test testes --no-build --filter "FullyQualifiedName~TelinhaTestes"
./app-gerar.ps1                     # gera app/HudMate.exe (usa DOTNET_ROOT se o SDK não estiver no PATH)
HudMate.exe --dados <pasta> --amostras <saída>   # salva uma imagem de cada tela, sem abrir o app
```

- Se a compilação falhar, `--no-build` roda a versão antiga e diz "Aprovado". Confira os erros da compilação antes de acreditar no teste.
- `--dados` aponta para uma pasta com um `config.json` próprio (`{"pasta": "..."}`). Use sempre em teste, para não mexer na configuração de quem usa o app.
- `--amostras` precisa de pelo menos um jogo com conteúdo nessa pasta. Se faltar algo, o app não fecha: o erro fica em `erros.log`, na pasta de `--dados`.

## Onde fica cada coisa

- `src/Ponte.cs`: a pasta compartilhada, perguntas, respostas, memórias e permissões.
- `src/Pasta/`: o que o app grava na pasta do jogador. `PROMPT.md` são as instruções para a IA que joga junto, **não** para quem programa. `esperar.ps1` espera a pergunta; `entregar.ps1` passa a resposta pelo conferidor.
- `src/App.xaml.cs`: início, atalhos, ícone e avisos. `src/Overlay*.cs`: a telinha. `src/Ajustes.xaml*`: as configurações.
- `src/OverlayPassos.cs`: passos marcáveis, próxima etapa, pista e telas pedidas. `src/Claude.cs`: o modo leve e a troca de conversa.
- `src/Participativo.cs` e `src/Tira.cs`: comentários automáticos e a imagem única com os momentos.
- `src/Desenho*.cs`, `Projeto.cs`, `Montagem.cs`, `Mapa.cs`, `Build.cs`: plantas, mapas e builds. `src/Conferidor.cs`: aponta erros de medida para a IA.
- `src/Idioma.cs` e `src/Idiomas/en.json`: a tradução. O texto em português é a chave.
- `src/Nativo.cs`: tudo que chama o Windows diretamente.
- `docs/desenho.md`: decisões de cada versão e o porquê. `docs/proximas-mudancas.md`: o que está anotado, **não** autorizado.

## Nome

O app é o **HudMate**; até a 0.21 era Escudeiro. "Escudeiro", em minúscula, é o companheiro que o jogador batiza. `.escudeiro`, o namespace, o csproj, a trava e o valor no registro mantêm o nome antigo de propósito: veja a 0.22 em `docs/desenho.md` antes de trocar.

## Regras

- **Qualquer IA serve.** Nada pode exigir um modelo, um provedor ou uma chave. Recurso que só funciona em uma IA é opcional.
- **O que a IA grava não é confiável.** Limite tamanho, trate JSON quebrado e nunca execute nem abra o que veio dela. Links só de endereços fixos no código.
- **Arquivos do jogador são dele.** Não sobrescreva o que ele mudou. O app só atualiza o `.claude/settings.json` da pasta quando a marca bate com uma versão antiga nossa. Se mudar `src/Pasta/claude-settings.json`, acrescente a marca da versão anterior em `Ponte.cs` e ajuste `Permissoes_antigas_sem_mudancas_sao_atualizadas`.
- Mudar o texto do `PROMPT.md` muda a versão das instruções sozinho, e a IA relê. Cada linha nele é lida em toda partida: acrescente só o que muda a resposta. O `PROMPT.en.md` é a mesma coisa em inglês: mude os dois, e um teste compara campos, números e seções.
- Texto que o jogador lê passa por `Tr("...")` ou `Trf($"...")` e ganha a linha em `en.json`: um teste cobra. No XAML, basta a linha. Mudou o `README.pt-BR.md`? Mude o `README.md`, que é o inglês.
- Os arquivos usam CRLF.
- Mudança de comportamento leva teste. Mudança de tela leva uma olhada nas imagens de `--amostras`.
- Cada versão ganha uma seção em `docs/desenho.md` e o número em `src/Escudeiro.csproj`.

## GitHub

`main` só recebe mudança por pull request, com os testes aprovados. Uma etiqueta `vX.Y.Z` igual à versão do projeto gera um rascunho de release; quem publica é o autor. As Actions são fixadas pelo hash do commit.
