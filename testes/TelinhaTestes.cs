using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Escudeiro;

/// A telinha de verdade, fora da tela e sem foco, para não atrapalhar quem está usando o PC.
public class TelinhaTestes
{
    // Uma thread só: o WPF aceita um único Application por processo.
    static readonly System.Windows.Threading.Dispatcher tela = Ligar();

    static System.Windows.Threading.Dispatcher Ligar()
    {
        var pronto = new TaskCompletionSource<System.Windows.Threading.Dispatcher>();
        var t = new Thread(() =>
        {
            // Nunca "new App()": ele rodaria a inicialização de verdade, com a configuração de quem está testando.
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = new ResourceDictionary { Source = new Uri("/HudMate;component/Tema.xaml", UriKind.Relative) } };
            pronto.SetResult(System.Windows.Threading.Dispatcher.CurrentDispatcher);
            System.Windows.Threading.Dispatcher.Run();
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return pronto.Task.Result;
    }

    internal static void NaTela(Action a) => tela.Invoke(a);

    static Planta Casa() => new() { Largura = 40, Altura = 20, Areas = [new() { Nome = "Sala", Largura = 21, Altura = 20 }, new() { Nome = "Cozinha", X = 20, Largura = 20, Altura = 20 }] };

    /// Com janelas de verdade: o que o gravador e a NVIDIA põem por cima do jogo não pode contar como tampa.
    [Fact]
    public void So_tapa_o_jogo_o_que_aparece_por_cima() => NaTela(() =>
    {
        static Window Janela(Brush fundo) => new()
        {
            Left = -9000, Top = 0, Width = 400, Height = 300, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false,
            Background = fundo,
        };
        static IntPtr H(Window w) => new System.Windows.Interop.WindowInteropHelper(w).Handle;
        var jogo = Janela(Brushes.Green);
        // Recortada, e não com fundo transparente: fora da tela, o Windows não desenha esta última, e ela contaria inteira.
        using var moldura = new System.Windows.Forms.Form { FormBorderStyle = System.Windows.Forms.FormBorderStyle.None, StartPosition = System.Windows.Forms.FormStartPosition.Manual, ShowInTaskbar = false };
        var cheia = Janela(Brushes.Blue);
        using var apagada = new System.Windows.Forms.Form { ShowInTaskbar = false, Opacity = 0 };
        try
        {
            jogo.Show(); jogo.UpdateLayout();
            Nativo.GetWindowRect(H(jogo), out var r);
            Assert.Equal(0, Nativo.Parte(H(jogo), r, r));
            moldura.SetBounds(r.L, r.T, r.R - r.L, r.B - r.T);
            moldura.Region = new(new System.Drawing.Rectangle(0, 0, moldura.Width, 5));
            Nativo.NuncaAtiva(moldura.Handle);
            moldura.Show();
            moldura.SetBounds(r.L, r.T, r.R - r.L, r.B - r.T);
            Nativo.SetWindowPos(moldura.Handle, Nativo.NoTopo, 0, 0, 0, 0, 0x0013); // por cima, sem mexer nem ativar
            Nativo.SetWindowPos(H(jogo), Nativo.NoTopo, 0, 0, 0, 0, 0x0013);
            Nativo.SetWindowPos(moldura.Handle, Nativo.NoTopo, 0, 0, 0, 0, 0x0013);
            Assert.InRange(Nativo.Parte(H(jogo), r, r), 0, 0.05);
            cheia.Topmost = true;
            cheia.Show();
            Assert.Equal(1, Nativo.Parte(H(jogo), r, r));
            Assert.False(Nativo.SemImagem(H(cheia)));
            Nativo.ForaDaCaptura(H(cheia), true);
            Assert.True(Nativo.SemImagem(H(cheia)));
            Assert.True(Nativo.SemImagem(apagada.Handle));
        }
        finally { cheia.Close(); jogo.Close(); }
    });

    [Fact]
    public void Gestos_na_planta() => NaTela(() =>
    {
        var d = new DesenhoPlanta(Casa(), new Lente(40, 20));
        d.Measure(new Size(400, 400));
        d.Arrange(new Rect(0, 0, 400, 200));
        Point sala = new(50, 100), cozinha = new(300, 100);

        Assert.False(d.Rodar(sala, -120)); // inteira: a roda rola a resposta
        d.Descer(sala); d.Mexer(new(90, 100)); d.Soltar(new(90, 100));
        Assert.Equal(0, d.Marcada); // sem zoom não há o que arrastar
        Assert.True(d.Rodar(cozinha, 120));
        Assert.Equal((1, 1.25, 6), (d.Apontada, d.Lente.Z, d.Lente.X)); // (300 px = 30 quadrados) continua sob o mouse

        d.Descer(cozinha); d.Mexer(new(275, 100)); d.Soltar(new(275, 100));
        Assert.Equal((0, 8), (d.Marcada, d.Lente.X)); // arrastou 2 quadrados (até a borda) sem marcar
        d.Descer(cozinha); d.Mexer(new(302, 101)); d.Soltar(new(302, 101));
        Assert.Equal(1, d.Marcada); // mão tremida ainda é clique
        d.Descer(cozinha); d.Soltar(new(900, 900));
        Assert.Equal(1, d.Marcada); // soltar fora desiste
        d.Trazer(0);
        Assert.Equal(0, d.Lente.X);
        Assert.True(d.Rodar(cozinha, -120));
        Assert.True(d.Lente.Tudo);
    });

    static IEnumerable<T> Todos<T>(DependencyObject o) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var f = VisualTreeHelper.GetChild(o, i);
            if (f is T t) yield return t;
            foreach (var x in Todos<T>(f)) yield return x;
        }
    }

    [Fact]
    public void Aviso_de_comentario_cabe_mais_texto_que_o_de_resposta() => NaTela(() =>
    {
        var cfg = new Config();
        string Mostrado(string texto, string? quem)
        {
            var a = App.CriarAviso("Jogo X", texto, "F8", quem, cfg: cfg);
            try { return ((TextBlock)((StackPanel)((Border)a.Content).Child).Children[1]).Text; }
            finally { a.Close(); }
        }
        var analise = new string('a', 300);
        Assert.Equal(analise, Mostrado(analise, "Eva"));
        Assert.Equal(new string('a', 320) + "...", Mostrado(new string('a', 900), "Eva")); // a IA não enche a tela do jogo
        Assert.Equal(new string('a', 220) + "...", Mostrado(analise, null));
        // O nome do jogador não tira espaço da mensagem, no comentário e na resposta.
        cfg.NomeJogador = "Bia";
        foreach (var (limite, quem) in new[] { (320, "Eva"), (220, null) })
        {
            var cheia = "Bia, " + new string('a', limite);
            Assert.Equal(cheia, Mostrado(cheia, quem));
            Assert.EndsWith("...", Mostrado(new string('a', limite + 5), quem)); // sem o nome, vale o limite de sempre
        }
    });

    static T Achado<T>(Overlay o, string nome) where T : FrameworkElement { o.UpdateLayout(); return Todos<T>(o).First(b => AutomationProperties.GetName(b).StartsWith(nome) || (b as ContentControl)?.Content as string == nome); }
    static void Clicar(ButtonBase b) { if (b is CheckBox c) c.IsChecked = c.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }

    [Fact]
    public void Passos_se_marcam_no_clique_e_pelo_atalho() => ComTelinha((o, ponte, responder, pronto) =>
    {
        bool? fixada = null;
        o.Fixou += f => fixada = f;
        var id = responder("""{"texto":"Siga.","passos":["Abra a porta","Pegue a chave","Suba"]}""");
        o.Verificar();
        ((RadioButton)o.FindName("AbaPassos")).IsChecked = true;
        pronto();
        Clicar(Achado<CheckBox>(o, "1. Abra a porta"));
        o.ProximaEtapa(); // sem fixar, o atalho não é dele
        Clicar(Achado<Button>(o, "Fixar"));
        pronto();
        Assert.True(fixada);
        Assert.Contains("Passo 2 de 3", TextoNaTela(o));
        Assert.Empty(Todos<CheckBox>((DependencyObject)o.FindName("Conteudo"))); // fixada, não recebe clique
        o.ProximaEtapa(); pronto();
        Assert.Contains("Passo 3 de 3", TextoNaTela(o));
        o.ProximaEtapa(); pronto();
        Assert.Contains("Todos os passos feitos", TextoNaTela(o));
        o.ProximaEtapa(); // no fim, não faz nada
        o.Abrir(new Jogo("Jogo Z", IntPtr.Zero, null));
        pronto();
        Assert.False(fixada);
        Clicar(Achado<CheckBox>(o, "3. Suba"));
        // A IA fica sabendo até onde o jogador foi.
        var nova = responder("""{"texto":"oi"}""");
        var q = System.Text.Json.JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Path.Combine(ponte.Raiz, "Jogo Z", "perguntas", nova + ".json")), Ponte.Json)!;
        Assert.Contains("passos feitos: 1, 2, de 3", string.Join("|", q.Andamento!));
    });

    [Fact]
    public void Fixada_anda_pelas_abas_cheias_e_mostra_as_teclas() => ComTelinha((o, _, responder, pronto) =>
    {
        var cfg = (Config)typeof(Overlay).GetField("cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;
        cfg.ParticipaEm.Add("Jogo Z"); // aba visível, mas sem comentário: fixada, não há o que ler nela
        o.Fixou += f => (cfg.AtalhoProxima, cfg.AbaDepois, cfg.AbaAntes) = f ? ("Ctrl+Alt+N", "Ctrl+Shift+Right", "Shift+F7") : (null, null, null);
        responder("""{"texto":"Siga.","passos":["Abra a porta","Suba"],"tarefas":["Muro"]}""");
        o.Verificar(); pronto();
        string Linha() { pronto(); var t = (TextBlock)o.FindName("AbasFixada"); return t.IsVisible ? new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text.Replace('\u00A0', ' ') : ""; }
        bool Em(string aba) => ((RadioButton)o.FindName(aba)).IsChecked == true;
        ((RadioButton)o.FindName("AbaResposta")).IsChecked = true;
        o.MudarAba(1);
        Assert.True(Em("AbaResposta")); // sem fixar, o atalho não é dele
        Assert.Equal("", Linha());
        Clicar(Achado<Button>(o, "Fixar"));
        Assert.Equal("Resposta  1 de 3   Ctrl+Shift+→ Passo a passo   Shift+F7 Tarefas (1)", Linha());
        o.MudarAba(1);
        Assert.True(Em("AbaPassos"));
        Assert.StartsWith("Passo a passo  2 de 3", Linha());
        Assert.Contains("Ctrl+Alt+N: feito, próximo", Todos<TextBlock>((DependencyObject)o.FindName("Conteudo")).Select(t => t.Text));
        Assert.DoesNotContain("feito", ((TextBlock)o.FindName("TextoEstado")).Text); // uma vez só, ao lado do passo
        o.MudarAba(1);
        Assert.True(Em("AbaTarefas"));
        Assert.Contains("feito, próximo", ((TextBlock)o.FindName("TextoEstado")).Text);
        o.MudarAba(1);
        Assert.True(Em("AbaResposta")); // dá a volta, sem passar pelo Participativo vazio
        o.MudarAba(-1);
        Assert.True(Em("AbaTarefas"));
    });

    [Fact]
    public void Atalho_de_proxima_etapa_marca_a_tarefa_do_topo() => ComTelinha((o, ponte, responder, pronto) =>
    {
        responder("""{"texto":"oi","tarefas":["Muro","Poço"]}""");
        o.Verificar();
        ((RadioButton)o.FindName("AbaTarefas")).IsChecked = true;
        Clicar(Achado<Button>(o, "Fixar"));
        pronto();
        o.ProximaEtapa();
        Assert.Equal([true, false], ponte.Tarefas("Jogo Z").Select(t => t.Feita));
        o.ProximaEtapa();
        o.ProximaEtapa();
        Assert.All(ponte.Tarefas("Jogo Z"), t => Assert.True(t.Feita));
    });

    [Fact]
    public void Pista_esconde_a_solucao_ate_o_clique() => ComTelinha((o, _, responder, pronto) =>
    {
        responder("""{"texto":"Repare no sino.","solucao":"Empurre a pedra."}""");
        o.Verificar(); pronto();
        string Corpo() => string.Join("", Todos<TextBlock>((DependencyObject)o.FindName("Conteudo")).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));
        Assert.Contains("Repare no sino.", Corpo());
        Assert.DoesNotContain("Empurre", Corpo());
        Clicar(Achado<Button>(o, "Mostrar a solução"));
        pronto();
        Assert.Contains("Empurre a pedra.", Corpo());
    });

    [Fact]
    public void Tela_pedida_repete_a_pergunta() => ComTelinha((o, ponte, responder, pronto) =>
    {
        responder("""{"texto":"Falta ver.","pedir_telas":["Mochila aberta"]}""");
        o.Verificar(); pronto();
        Assert.Contains("Mochila aberta", TextoNaTela(o));
        var b = Achado<Button>(o, "Perguntar de novo");
        Clicar(b);
        var perguntas = Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo Z", "perguntas")).Order().ToList();
        Assert.Equal(2, perguntas.Count);
        var textos = perguntas.Select(f => System.Text.Json.JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(f), Ponte.Json)!.Texto);
        Assert.Single(textos.Distinct());
        Clicar(b); // já há uma a caminho
        Assert.Equal(2, Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo Z", "perguntas")).Length);
    });

    [Fact]
    public void Zoom_no_mapa_arrastar_nao_escolhe_ponto() => NaTela(() =>
    {
        var m = new Mapa { Pontos = [new() { Nome = "Poço", X = 10, Y = 10 }, new() { Nome = "Torre", X = 90, Y = 90 }, new() { Nome = "Ponte", X = 50, Y = 40 }] };
        var d = new DesenhoMapa(m.NoEsboco(null), null) { Width = 400 };
        d.Measure(new(400, 4000)); d.Arrange(new(d.DesiredSize));
        var escolhidos = new List<string>();
        d.Escolheu += k => escolhidos.Add(k.Ponto.Nome);
        // O meio do pino.
        Point Onde(string nome)
        {
            var l = new List<Point>();
            for (double y = 0; y < d.ActualHeight; y += 4) for (double x = 0; x < 400; x += 4) { d.Mexer(new(x, y)); if (d.Apontada?.Ponto.Nome == nome) l.Add(new(x, y)); }
            return l.Count == 0 ? default : new(l.Average(p => p.X), l.Average(p => p.Y));
        }

        var poco = Onde("Poço");
        Assert.NotEqual(default, poco);
        d.Descer(poco); d.Soltar(poco);
        Assert.Equal(["Poço"], escolhidos);
        Assert.False(d.Rodar(poco, -120)); // já inteiro: a roda continua rolando a resposta
        for (int i = 0; i < 5; i++) Assert.True(d.Rodar(poco, 120));
        Assert.False(d.Lente.Tudo);
        d.Mexer(poco);
        Assert.Equal("Poço", d.Apontada?.Ponto.Nome); // aproxima onde o mouse está
        Assert.Equal(default, Onde("Torre")); // fora do pedaço: nem aparece nem recebe o mouse
        poco = Onde("Poço");
        var antes = d.Lente.X;
        d.Descer(poco); d.Mexer(poco - new Vector(40, 40)); d.Soltar(poco - new Vector(40, 40));
        Assert.True(d.Lente.X > antes);
        Assert.Single(escolhidos); // arrastar não pergunta "como chego em"
        for (int i = 0; i < 30; i++) d.Mover(1, 1);
        Assert.NotEqual(default, Onde("Torre"));
        d.VerTudo();
        Assert.True(d.Lente.Tudo);
        d.Marcada = d.Marcas.Find(k => k.Ponto.Nome == "Poço");
        for (int i = 0; i < 6; i++) d.Aproximar(true);
        Assert.NotEqual(default, Onde("Poço")); // pelo botão, o ponto marcado continua no quadro
        d.VerTudo();
        Assert.Equal(new Size(400, d.ActualHeight), d.RenderSize); // o zoom não muda o tamanho do quadro
    });

    [Fact]
    public void Build_e_montagem_na_telinha() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var p = new Ponte(Path.Combine(dir, "pasta"));
            var cfg = Config.Abrir(Path.Combine(dir, "cfg"));
            var o = new Overlay(cfg, p) { Left = -9000, Top = 0, ShowActivated = false };
            FrameworkElement N(string n) => (FrameworkElement)o.FindName(n);
            string Texto() { o.UpdateLayout(); return string.Join("|", Todos<TextBlock>(N("Conteudo")).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text)); }
            void Tocar(string nome) { o.UpdateLayout(); Todos<ButtonBase>(N("Raiz")).First(b => AutomationProperties.GetName(b).StartsWith(nome)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
            string Perguntar(string s) { ((TextBox)N("Campo")).Text = s; ((Button)N("Enviar")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); return Path.GetFileNameWithoutExtension(Directory.GetFiles(Path.Combine(dir, "pasta", "Jogo", "perguntas")).Order().Last()); }
            void Responder(string id, string json) { File.WriteAllText(Path.Combine(dir, "pasta", "Jogo", "respostas", id + ".json"), json); o.Verificar(); }
            string Pergunta(string id) => File.ReadAllText(Path.Combine(dir, "pasta", "Jogo", "perguntas", id + ".json"));

            o.Abrir(new Jogo("Jogo", IntPtr.Zero, [1]));
            Assert.NotEqual(Visibility.Visible, N("AbaBuild").Visibility);
            var id = Perguntar("build?");
            Assert.DoesNotContain("andamento\": [", Pergunta(id));
            Responder(id, """{"texto":"ok","build":{"titulo":"Gelo","nivel":3,"etapas":[{"nivel":3,"faca":"Pegue Fireball"},{"nivel":5,"faca":"Pegue Hydra"}],"equipamento":[{"espaco":"Arma","procure":"gelo"},{"espaco":"Anel"}]}}""");
            Assert.True(((RadioButton)N("AbaBuild")).IsChecked);
            Assert.Contains("Pegue Fireball", Texto());
            Tocar("Aumentar nível"); Tocar("Aumentar nível");
            Assert.Contains("Agora: nível 5|Pegue Hydra", Texto());
            var arma = Todos<CheckBox>(N("Conteudo")).First();
            arma.IsChecked = true;
            arma.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Contains("1 de 2 prontos", Texto());
            Assert.Contains(Todos<Button>(N("Sugestoes")), b => AutomationProperties.GetName(b) == "Vale trocar este item?");

            // Fixada: só a faixa, sem cabeçalho.
            o.Preparar("build", true);
            Assert.Equal(Visibility.Collapsed, N("Cabecalho").Visibility);
            Assert.Contains("Nível 5", Texto());
            Assert.Contains("Procure: Anel", Texto());
            o.Preparar("build", false);
            Assert.Equal(Visibility.Visible, N("Cabecalho").Visibility);

            id = Perguntar("planta");
            Assert.Contains("build: nível 5", Pergunta(id));
            Assert.Contains("equipamento pronto: Arma", Pergunta(id));
            Responder(id, """{"texto":"ok","planta":{"unidade":"cubos","volumes":[{"nome":"Base","largura":4,"profundidade":4},{"nome":"Torre","x":1,"y":1,"z":1,"largura":2,"profundidade":2,"altura":3}]}}""");
            Assert.Contains("Separe 28 cubos", Texto());
            Tocar("Começar a montar"); Tocar("Próxima etapa");
            Assert.Contains("Etapa 2 de 2|Torre", Texto());
            Assert.Contains("Em cima de Base, na altura 1", Texto());
            Todos<RadioButton>(N("Conteudo")).First(b => (string)b.Content == "Frontal").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Contains("Vista de frente.", Texto());
            id = Perguntar("troca?");
            Assert.Contains("montando a etapa 2 de 2 (Torre)", Pergunta(id));
            Responder(id, """{"texto":"","veredito":{"trocar":true,"resumo":"Melhor","contra":["Pesa"]}}""");
            Assert.True(((RadioButton)N("AbaResposta")).IsChecked);
            Assert.Contains("Troque|Melhor", Texto());

            id = Perguntar("onde fico?");
            Assert.Contains("\"desenho_atual\": null", Pergunta(id));
            Responder(id, """{"texto":"ok","passos":["a"],"desenho":{"titulo":"Arena","formas":[{"tipo":"circulo","texto":"Chefe","x":40,"y":20,"largura":20,"altura":20},{"tipo":"seta","pontos":[[5,5],[5,5]]},{"tipo":"poligono","pontos":[[1,1],[9,1],[5,9]]}]}}""");
            Assert.True(((RadioButton)N("AbaDesenho")).IsChecked);
            Assert.Contains("Arena", Texto());
            Assert.True(Todos<DesenhoLivre>(N("Conteudo")).Single().ActualHeight > 100);
            Assert.Contains($"respostas/{id}.json", Pergunta(Perguntar("mude")).Split("desenho_atual")[1]);
            o.Close();

            // Fechou o app: continua de onde parou.
            o = new Overlay(Config.Abrir(Path.Combine(dir, "cfg")), p) { Left = -9000, Top = 0, ShowActivated = false };
            o.Abrir(new Jogo("Jogo", IntPtr.Zero, [1]));
            o.Preparar("planta", false);
            Assert.Contains("Etapa 2 de 2", Texto());
            o.Preparar("build", false);
            Assert.Contains("1 de 2 prontos", Texto());
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void Ajuda_zoom_e_miniatura_na_telinha() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            var id = ponte.Perguntar("Jogo X", "a", "planta", null);
            File.WriteAllText(Path.Combine(ponte.Raiz, "Jogo X", "respostas", id + ".json"), System.Text.Json.JsonSerializer.Serialize(new Resposta { Texto = "ok", Planta = Casa() }, Ponte.Json));
            using var s = Application.GetResourceStream(new Uri("/HudMate;component/Imagens/pix.png", UriKind.Relative)).Stream;
            var m = new MemoryStream();
            s.CopyTo(m);

            var o = new Overlay(Config.Abrir(dir), ponte) { Left = -9000, Top = 0, ShowActivated = false };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Button? B(string nome) => Todos<Button>(o).FirstOrDefault(b => b.IsVisible && ((b.Content as string) == nome || AutomationProperties.GetName(b).StartsWith(nome)));
            void Clicar(string nome) { B(nome)!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }

            o.Abrir(new Jogo("Jogo X", IntPtr.Zero, m.ToArray()));
            Pronto();
            // Com resposta na tela, as sugestões ocupam uma linha; o resto abre no botão.
            int Linhas() => ((WrapPanel)o.FindName("Sugestoes")).Children.Cast<Button>().Where(b => b.IsVisible).Select(b => b.TranslatePoint(new(), o).Y).Distinct().Count();
            Assert.Equal(1, Linhas());
            Clicar("Mais sugestões");
            Assert.True(Linhas() > 1);
            Clicar("Menos sugestões");
            Assert.Equal(1, Linhas());
            // Sem IA, só o quadro com o botão avisa.
            Assert.False(((UIElement)o.FindName("TextoEstado")).IsVisible);
            Assert.Contains("Nenhuma IA ouvindo", ((TextBlock)o.FindName("TextoAndamento")).Text);
            File.WriteAllText(Path.Combine(ponte.Raiz, ".escudeiro", "ia.txt"), "ouvindo");
            o.Verificar();
            Pronto();
            Assert.Contains("está ouvindo", ((TextBlock)o.FindName("TextoEstado")).Text);
            Assert.True(((UIElement)o.FindName("TextoEstado")).IsVisible);
            Assert.False(((UIElement)o.FindName("Andamento")).IsVisible);
            var mini = Todos<Image>(o).Single(i => i.IsVisible);
            Assert.NotNull(mini.Source);
            var enviar = Todos<CheckBox>(o).First(c => (c.Content as string) == "Enviar print");
            enviar.IsChecked = false;
            Assert.True(((Border)mini.Parent).Opacity < 0.5);

            Clicar("Ajuda");
            Assert.NotNull(B("Copiar chave Pix"));
            Assert.NotNull(B("Reportar problema"));
            Assert.Null(B("Perguntar"));
            o.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(o)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
            Pronto();
            Assert.True(o.IsVisible); // Esc na ajuda volta às perguntas, não fecha
            Assert.NotNull(B("Perguntar"));

            o.Preparar("planta", false);
            Pronto();
            Assert.False(B("Afastar")!.IsEnabled);
            Clicar("Aproximar");
            Clicar("Aproximar");
            Assert.True(B("Afastar")!.IsEnabled);
            Clicar("Ampliar");
            Assert.True(B("Afastar")!.IsEnabled); // ampliar a janela não perde o zoom
            Clicar("Voltar ao tamanho normal");
            o.Preparar("planta", true);
            Pronto();
            Assert.Null(B("Aproximar"));
            Assert.False(Todos<DesenhoPlanta>(o).Single().Lente.Tudo); // fixar também não
            o.Preparar("planta", false);
            Pronto();
            Clicar("Ver tudo");
            Assert.False(B("Afastar")!.IsEnabled);
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    static byte[] Tela(byte cor)
    {
        var e = new System.Windows.Media.Imaging.JpegBitmapEncoder();
        e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(16, 9, 96, 96, PixelFormats.Gray8, null, Enumerable.Repeat(cor, 144).ToArray(), 16)));
        var m = new MemoryStream();
        e.Save(m);
        return m.ToArray();
    }

    [Fact]
    public void Print_nunca_e_velho_e_junta_ate_cinco() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            byte[] menu = Tela(10), mapa = Tela(90), derrota = Tela(200);
            byte[]? naTela = menu;
            var o = new Overlay(Config.Abrir(dir), ponte) { Left = -9000, Top = 0, ShowActivated = false, Fotografar = _ => naTela };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Button? B(string nome) => Todos<Button>(o).FirstOrDefault(b => b.IsVisible && ((b.Content as string) == nome || AutomationProperties.GetName(b).StartsWith(nome)));
            void Clicar(string nome) { B(nome)!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }
            void Foco(string evento) { typeof(Window).GetMethod(evento, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(o, [EventArgs.Empty]); Pronto(); }
            var campo = (TextBox)o.FindName("Campo");
            var marcado = (CheckBox)o.FindName("ComPrint");
            var pastaPrints = Path.Combine(ponte.Raiz, "Jogo Y", "prints");
            // Pergunta, "responde" e devolve o que foi enviado.
            Pergunta Perguntar(string texto, bool responder = true)
            {
                campo.Text = texto;
                Clicar("Perguntar");
                var f = Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo Y", "perguntas")).Max()!;
                var p = System.Text.Json.JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(f), Ponte.Json)!;
                if (!responder) return p;
                File.WriteAllText(Path.Combine(ponte.Raiz, p.ResponderEm), """{"texto":"ok"}""");
                o.Verificar();
                Pronto();
                return p;
            }
            byte[] Enviado(string? arquivo) => File.ReadAllBytes(Path.Combine(ponte.Raiz, arquivo!));

            o.Abrir(new Jogo("Jogo Y", IntPtr.Zero, menu));
            Pronto();
            Assert.Equal(menu, Enviado(Perguntar("planeje a defesa").Print));

            // O erro do Defilade: telinha aberta, o jogador vai ao jogo e volta.
            naTela = mapa;
            Foco("OnDeactivated"); Foco("OnActivated");
            Assert.Equal(mapa, Enviado(Perguntar("já estou no mapa").Print));

            // Segunda pergunta sem sair da telinha, com o jogo andando atrás.
            naTela = derrota;
            Assert.Equal(derrota, Enviado(Perguntar("e agora?").Print));

            // Sem conseguir ver o jogo, vai sem print, e não com o antigo.
            naTela = null;
            Foco("OnDeactivated"); Foco("OnActivated");
            Assert.False(marcado.IsEnabled);
            Assert.Null(Perguntar("e então?").Print);

            // Desmarcar continua valendo depois de renovar.
            naTela = mapa;
            Foco("OnDeactivated"); Foco("OnActivated");
            Assert.True(marcado.IsChecked);
            marcado.IsChecked = false;
            Assert.Null(Perguntar("só texto").Print);
            marcado.IsChecked = true;

            // Junta cinco; o sexto entra e o mais antigo sai.
            for (byte i = 1; i <= 5; i++) { naTela = Tela((byte)(i * 20)); Clicar("Guardar este print"); Foco("OnDeactivated"); Foco("OnActivated"); }
            Assert.NotNull(B("Tirar o print 5"));
            naTela = Tela(120);
            Foco("OnDeactivated"); Foco("OnActivated");
            Clicar("Guardar este print");
            Assert.NotNull(B("Tirar o print 5"));
            Assert.Null(B("Tirar o print 6"));
            Assert.Empty(Directory.GetFiles(pastaPrints, "*-?.jpg")); // nada no disco antes de perguntar
            Clicar("Tirar o print 5");
            Assert.True(B("Guardar este print")!.IsEnabled);
            naTela = derrota;
            Foco("OnDeactivated"); Foco("OnActivated");

            // Cancelar devolve os guardados e apaga o que tinha ido.
            var c = Perguntar("compare", responder: false);
            Assert.Equal(4, c.PrintsGuardados!.Count);
            Assert.Null(B("Tirar o print 1"));
            Clicar("Cancelar");
            Assert.Empty(Directory.GetFiles(pastaPrints, c.Id + "*"));
            Assert.NotNull(B("Tirar o print 4"));

            var p = Perguntar("compare de novo");
            Assert.Equal(derrota, Enviado(p.Print));
            Assert.Equal([Tela(40), Tela(60), Tela(80), Tela(100)], p.PrintsGuardados!.Select(g => Enviado(g.Arquivo)));
            Assert.Null(Perguntar("e depois?").PrintsGuardados); // já foram
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void Partidas_na_telinha() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            var o = new Overlay(Config.Abrir(dir), ponte) { Left = -9000, Top = 0, ShowActivated = false, Fotografar = _ => Tela(10) };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Button? B(string nome) => Todos<Button>(o).FirstOrDefault(b => b.IsVisible && ((b.Content as string) == nome || AutomationProperties.GetName(b).StartsWith(nome)));
            void Clicar(string nome) { var b = B(nome)!; Assert.True(b.IsEnabled, nome); b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }
            string Texto() => string.Join("|", Todos<TextBlock>((DependencyObject)o.FindName("Conteudo")).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));
            string Perguntar(string texto)
            {
                ((TextBox)o.FindName("Campo")).Text = texto;
                Clicar("Perguntar");
                return Path.GetFileNameWithoutExtension(Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo P", "perguntas")).Max()!);
            }
            void Chega(string id, string json) { File.WriteAllText(Path.Combine(ponte.Raiz, "Jogo P", "respostas", id + ".json"), json); o.Verificar(); Pronto(); }

            var avisos = new List<string>();
            o.VaiTrocarPartida += avisos.Add;
            o.Abrir(new Jogo("Jogo P", IntPtr.Zero, Tela(10)));
            Pronto();
            var id = Perguntar("primeira");
            Clicar("Partidas");
            Assert.False(B("Nova partida")!.IsEnabled); // resposta a caminho
            Clicar("Partidas");
            Chega(id, """{"texto":"resposta antiga","parece_nova_partida":true}""");
            Assert.Contains("recomeçou", ((TextBlock)o.FindName("AvisoPartidas")).Text); // a IA percebeu e o painel abriu
            Assert.Equal("Partida 2", ((TextBox)o.FindName("CampoNova")).Text); // já com o nome sugerido
            Clicar("Voltar");
            Clicar("Nova partida");
            ((TextBox)o.FindName("CampoNova")).Text = "Colônia no gelo";
            Clicar("Começar");
            Assert.False(((UIElement)o.FindName("PainelPartidas")).IsVisible); // o menu fecha
            Assert.DoesNotContain("resposta antiga", Texto());
            Assert.Equal("Colônia no gelo", ((TextBlock)o.FindName("NomePartida")).Text);
            Clicar("Partidas");
            Assert.False(B("Nova partida")!.IsEnabled); // já está em branco
            Clicar("Partidas");
            Chega(Perguntar("segunda"), """{"texto":"resposta nova"}""");
            Assert.Contains("resposta nova", Texto());
            Clicar("Partidas");
            Clicar("Mudar o nome desta partida");
            var campo = Todos<TextBox>((DependencyObject)o.FindName("ListaPartidas")).Single();
            campo.Text = "Base no gelo";
            campo.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(o)!, 0, System.Windows.Input.Key.Enter) { RoutedEvent = UIElement.PreviewKeyDownEvent });
            Pronto();
            Assert.Equal("Base no gelo", ((TextBlock)o.FindName("NomePartida")).Text);
            Clicar("Continuar Partida 1");
            Assert.Contains("resposta antiga", Texto());
            Assert.DoesNotContain("resposta nova", Texto());
            Clicar("Partidas");
            Assert.NotNull(B("Continuar Base no gelo"));
            Assert.Equal(["Jogo P", "Jogo P"], avisos);
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);

    /// Uma telinha com pasta própria, sem jogo, sem foco e sem tocar na área de transferência de quem testa.
    static void ComTelinha(Action<Overlay, Ponte, Func<string, string>, Action> teste) => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            var o = new Overlay(Config.Abrir(dir), ponte) { Left = -9000, Top = 0, Width = 480, Height = 700, ShowActivated = false, Fotografar = _ => null, Copiar = _ => throw new InvalidOperationException("ninguém pediu para copiar") };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            o.Abrir(new Jogo("Jogo Z", IntPtr.Zero, null));
            Pronto();
            // Pergunta e grava a resposta; quem chama decide quando a telinha a lê.
            string Responder(string json)
            {
                ((TextBox)o.FindName("Campo")).Text = "oi";
                ((Button)o.FindName("Enviar")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var f = Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo Z", "perguntas")).Max()!;
                File.WriteAllText(f.Replace(@"\perguntas\", @"\respostas\"), json);
                return Path.GetFileNameWithoutExtension(f);
            }
            try { teste(o, ponte, Responder, Pronto); }
            finally { o.Close(); }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    });

    static string TextoNaTela(Overlay o) => string.Join("\n", Todos<TextBlock>(o).Where(t => t.IsVisible).Select(t => t.Text));

    [Fact]
    public void Codigo_abre_na_resposta_e_o_botao_copia_tudo() => ComTelinha((o, _, responder, pronto) =>
    {
        responder(System.Text.Json.JsonSerializer.Serialize(new { texto = "Cole no bloco.", passos = new[] { "Abra o bloco" }, codigo = new { titulo = "Portas", linhas = Enumerable.Range(1, 1200).Select(i => $"    linha {i};") } }));
        o.Verificar();
        pronto();
        Assert.True(((RadioButton)o.FindName("AbaResposta")).IsChecked); // com passos junto, o código ficava escondido
        Assert.Contains("1000 de 1200", TextoNaTela(o).Replace(".", "").Replace(",", ""));
        string? copiado = null;
        o.Copiar = s => { copiado = s; return true; };
        Button B() => Todos<Button>(o).Single(b => b.IsVisible && b.Content as string == "Copiar");
        B().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        pronto();
        Assert.StartsWith("    linha 1;\r\n    linha 2;", copiado);
        Assert.EndsWith("    linha 1200;", copiado);
        Assert.Contains("Cole só no jogo", TextoNaTela(o));
        o.Copiar = _ => false; // outro programa segurando a área de transferência
        B().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        pronto();
        Assert.Contains("Não consegui copiar", TextoNaTela(o));
        o.Preparar("resposta", true);
        pronto();
        Assert.DoesNotContain(Todos<Button>(o), b => b.IsVisible && b.Content as string == "Copiar"); // fixada, o clique vai para o jogo
    });

    [Fact]
    public void Pergunta_aceita_varias_linhas() => ComTelinha((o, ponte, responder, pronto) =>
    {
        var campo = (TextBox)o.FindName("Campo");
        campo.SelectedText = "void Main()\r\n{\r\n}"; // o mesmo caminho de colar
        ((Button)o.FindName("Enviar")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(campo.AcceptsReturn); // sem isto, colar guarda só a primeira linha
        var id = Path.GetFileNameWithoutExtension(Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo Z", "perguntas")).Single());
        Assert.Equal(3, ponte.TextoDaPergunta("Jogo Z", id).Split('\n').Length);
    });

    [Fact]
    public void Leitura_nao_volta_ao_topo_ao_fixar_ou_reabrir() => ComTelinha((o, _, responder, pronto) =>
    {
        string Longa(string t) => System.Text.Json.JsonSerializer.Serialize(new { texto = t, passos = Enumerable.Range(1, 60).Select(i => $"Passo comprido número {i}") });
        responder(Longa("a"));
        o.Verificar();
        pronto();
        var rolagem = (ScrollViewer)o.FindName("Rolagem");
        rolagem.ScrollToVerticalOffset(500);
        pronto();
        o.Preparar("passos", true);
        pronto();
        Assert.True(rolagem.VerticalOffset > 400, $"fixou em {rolagem.VerticalOffset}");
        o.Preparar("passos", false);
        pronto();
        Assert.Equal(500, rolagem.VerticalOffset, 1);
        o.Ocultar();
        pronto();
        o.Abrir(new Jogo("Jogo Z", IntPtr.Zero, null));
        pronto();
        Assert.Equal(500, rolagem.VerticalOffset, 1);
        responder(Longa("b"));
        o.Verificar();
        pronto();
        Assert.Equal(0, rolagem.VerticalOffset); // resposta nova começa do começo
    });

    [Fact]
    public void Resposta_aparece_mesmo_com_as_tarefas_presas() => ComTelinha((o, ponte, responder, pronto) =>
    {
        ponte.SalvarTarefas("Jogo Z", [new() { Texto = "um" }]);
        responder("""{"texto":"resposta importante","tarefas":["cercar a horta"],"tarefas_concluidas":["um"]}""");
        using (File.Open(Path.Combine(ponte.Raiz, "Jogo Z", "tarefas.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) o.Verificar();
        pronto();
        Assert.False(o.Esperando);
        var tela = string.Join("\n", Todos<TextBlock>(o).Where(t => t.IsVisible).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));
        Assert.Contains("resposta importante", tela);
        Assert.Contains("cercar a horta", tela); // o que não entrou na lista é dito
        Assert.Equal("um", Assert.Single(ponte.Tarefas("Jogo Z")).Texto);
    });

    [Fact]
    public void Pergunta_retomada_volta_a_esperar_e_avisa_se_a_IA_parou() => ComTelinha((o, ponte, _, pronto) =>
    {
        var id = ponte.Perguntar("Jogo Z", "a", "geral", null);
        o.Retomar(("Jogo Z", id, DateTime.Now.AddMinutes(-13)));
        var sinal = Path.Combine(ponte.Raiz, ".escudeiro", "ia.txt");
        File.WriteAllText(sinal, id);
        o.Verificar();
        Assert.Contains("está respondendo", ((TextBlock)o.FindName("TextoEstado")).Text);
        File.SetLastWriteTimeUtc(sinal, DateTime.UtcNow.AddMinutes(-13));
        o.Verificar();
        Assert.Contains("pode ter parado", ((TextBlock)o.FindName("TextoEstado")).Text);
        Assert.Contains("13 min sem resposta", ((TextBlock)o.FindName("TextoAndamento")).Text);
        File.WriteAllText(Path.Combine(ponte.Raiz, "Jogo Z", "respostas", id + ".json"), """{"texto":"cheguei"}""");
        o.Verificar();
        Assert.False(o.Esperando);
    });

    [Fact]
    public void Telinha_fica_fora_do_print() => ComTelinha((o, _, _, _) =>
    {
        var h = new System.Windows.Interop.WindowInteropHelper(o).Handle;
        uint durante = 0;
        o.Fotografar = _ => { GetWindowDisplayAffinity(h, out durante); return null; };
        o.FotografarJogo(IntPtr.Zero);
        Assert.Equal(0x11u, durante);
        GetWindowDisplayAffinity(h, out var depois);
        Assert.Equal(0u, depois); // continua na tela e em gravações do jogador
    });

    [Fact]
    public void Atualizacao_so_procura_no_clique_e_so_abre_a_pagina_fixa() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            int buscas = 0;
            var abertos = new List<string>();
            (string Aviso, string Botao) Clicar(Version? ultima, int vezes = 1)
            {
                var a = new Ajustes(Config.Abrir(dir), _ => null, _ => true, _ => true, (_, _) => null, () => ponte) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false, Procurar = () => { buscas++; return Task.FromResult(ultima); }, AbrirLink = abertos.Add };
                a.Show();
                a.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                Assert.Equal(0, buscas); // abrir as configurações não usa a internet
                var b = (Button)a.FindName("Atualizacao");
                for (int i = 0; i < vezes; i++) b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.True(b.IsEnabled);
                Assert.Equal(1, buscas);
                buscas = 0;
                var r = (((TextBlock)a.FindName("AvisoVersao")).Text, (string)b.Content);
                a.Close();
                return r;
            }
            Assert.Contains("mais nova", Clicar(Version.Parse(Apoio.Versao)).Aviso);
            Assert.Contains("mais nova", Clicar(new Version(0, 1, 0)).Aviso); // versão ainda não publicada
            Assert.Empty(abertos);
            var nova = Clicar(new Version(99, 0, 0), 2); // o segundo clique vai para a página
            Assert.Contains("99.0.0", nova.Aviso);
            Assert.Contains("baixar", nova.Botao);
            Assert.Equal([Apoio.LinkVersoes], abertos);
            Assert.Contains("Não consegui", Clicar(null).Aviso); // sem internet: abre a página para a pessoa ver
            Assert.Equal(2, abertos.Count);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    });

    [Fact]
    public void Janela_mostra_a_situacao_e_a_versao() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Ponte? ponte = null;
            var cfg = Config.Abrir(dir);
            Ajustes Nova() { var a = new Ajustes(cfg, _ => null, _ => true, _ => true, (_, _) => null, () => ponte) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false }; a.Show(); return a; }
            string T(Ajustes a, string n) => ((TextBlock)a.FindName(n)).Text;
            var j = Nova();
            Assert.False(((UIElement)j.FindName("Situacao")).IsVisible); // primeira vez: explica antes
            Assert.Contains(Apoio.Versao, T(j, "TextoVersao"));
            j.Close();
            cfg.Pasta = Path.Combine(dir, "pasta");
            ponte = new Ponte(cfg.Pasta);
            j = Nova();
            Assert.Contains("está ligado", T(j, "TextoSituacao"));
            Assert.Contains("ainda não", T(j, "TextoIA"));
            j.MaxHeight = 600; // notebook com zoom do Windows
            j.UpdateLayout();
            Assert.True(j.ActualHeight <= 600 && ((ScrollViewer)j.FindName("Rolagem")).ScrollableHeight > 0);
            j.Close();
            File.WriteAllText(Path.Combine(cfg.Pasta, ".escudeiro", "ia.txt"), "ouvindo");
            cfg.AtalhoOcupado = true;
            j = Nova();
            Assert.Contains("outro programa", T(j, "TextoSituacao"));
            Assert.Equal("Sua IA está conectada.", T(j, "TextoIA"));
            Assert.DoesNotContain("para de funcionar", T(j, "DicaAtalho"));
            j.Close();
            // Quem já está com um atalho que atrapalha é avisado ao abrir.
            cfg.Atalho = "Ctrl+A";
            j = Nova();
            Assert.Contains("Ctrl+A (selecionar tudo) para de funcionar", T(j, "DicaAtalho"));
            j.Close();
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    });

    [Fact]
    public void Painel_do_participativo_e_comentario_na_telinha() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            var cfg = Config.Abrir(dir);
            var o = new Overlay(cfg, ponte) { Left = -9000, Top = 0, ShowActivated = false, Fotografar = _ => Tela(10) };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Button? B(string nome) => Todos<Button>(o).FirstOrDefault(b => b.IsVisible && ((b.Content as string) == nome || AutomationProperties.GetName(b).StartsWith(nome)));
            void Clicar(string nome) { B(nome)!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }
            string Texto() => string.Join("|", Todos<TextBlock>((DependencyObject)o.FindName("Conteudo")).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));

            var id = ponte.Perguntar("Jogo Z", "minha pergunta", "geral", null);
            File.WriteAllText(Path.Combine(ponte.Raiz, "Jogo Z", "respostas", id + ".json"), """{"texto":"minha resposta"}""");
            o.Abrir(new Jogo("Jogo Z", IntPtr.Zero, Tela(10)));
            Pronto();
            Assert.Null(B("Ligar neste jogo"));
            Clicar("Modo Participativo");
            Clicar("Ligar neste jogo");
            Clicar("Comentar menos vezes");
            var salvo = Config.Abrir(dir);
            Assert.Equal((15, "Jogo Z"), (salvo.ParticipaMinutos, Assert.Single(salvo.ParticipaEm)));

            void Marcar(string nome) { var c = Todos<CheckBox>(o).First(x => (x.Content as string) == nome); c.IsChecked = !c.IsChecked; c.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }
            Marcar("Análise");
            Assert.Equal(["dica", "humor"], Config.Abrir(dir).ParticipaEstilos);
            Marcar("Dica");
            Marcar("Humor"); // o último não sai
            Assert.Equal(["humor"], Config.Abrir(dir).ParticipaEstilos);

            // Lendo a resposta quando o comentário chega: ela não some, e a aba avisa.
            var aba = (RadioButton)o.FindName("AbaComentarios");
            cfg.NomeEscudeiro = "Sancho";
            ((RadioButton)o.FindName("AbaResposta")).IsChecked = true;
            Pronto();
            var c1 = ponte.Perguntar("Jogo Z", "", "participativo", null, estilo: "humor");
            o.Comentario("Jogo Z", c1, new Resposta { Texto = "um comentário" });
            Pronto();
            Assert.Contains("minha resposta", Texto());
            Assert.Equal("Sancho (1)", aba.Content);
            aba.IsChecked = true;
            Pronto();
            Assert.True(o.VendoComentarios);
            Assert.Equal("Sancho", aba.Content);
            Assert.Contains("Sancho  Humor", Texto());
            Assert.Contains("um comentário", Texto());
            Assert.DoesNotContain("minha resposta", Texto());

            // "Comentar agora" mostra o motivo quando não dá.
            o.PedirComentario = _ => "Sua IA não está ouvindo agora.";
            Clicar("Comentar agora");
            Assert.Contains("não está ouvindo", ((TextBlock)o.FindName("TextoParticipa")).Text);

            Clicar("Desligar");
            Assert.Empty(Config.Abrir(dir).ParticipaEm);
            o.Abrir(new Jogo("Google Chrome", IntPtr.Zero, Tela(10)));
            Pronto();
            Assert.Null(B("Ligar neste jogo"));
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    static string Desenhar(string arquivo, int l, int a, System.Windows.Media.Imaging.BitmapEncoder e, System.Windows.Media.Imaging.BitmapMetadata? dados = null)
    {
        var b = System.Windows.Media.Imaging.BitmapSource.Create(l, a, 96, 96, PixelFormats.Bgr24, null, new byte[l * 3 * a], l * 3);
        e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b, null, dados, null));
        using var f = File.Create(arquivo);
        e.Save(f);
        return arquivo;
    }

    [Fact]
    public void Imagem_do_jogador_abre_e_so_vai_para_a_IA_se_ele_marcar() => NaTela(() =>
    {
        var dir = Path.Combine(Path.GetTempPath(), "escudeiro " + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var ponte = new Ponte(Path.Combine(dir, "pasta"));
            var o = new Overlay(Config.Abrir(dir), ponte) { Left = -9000, Top = 0, ShowActivated = false };
            void Pronto() => o.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            FrameworkElement N(string n) => (FrameworkElement)o.FindName(n);
            void Clicar(string nome) { Todos<ButtonBase>(o).First(b => b.IsVisible && ((b.Content as string) == nome || AutomationProperties.GetName(b).StartsWith(nome))).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pronto(); }
            CheckBox Enviar() => Todos<CheckBox>(N("Conteudo")).Single();
            string prints = Path.Combine(ponte.Raiz, "Jogo X", "prints");
            string Perguntar(string s) { ((TextBox)N("Campo")).Text = s; Clicar("Perguntar"); return File.ReadAllText(Directory.GetFiles(Path.Combine(ponte.Raiz, "Jogo X", "perguntas")).Order().Last()); }

            foreach (var n in new[] { "a", "b" }) File.WriteAllText(Path.Combine(ponte.Raiz, "Jogo X", "respostas", ponte.Perguntar("Jogo X", n, "geral", null) + ".json"), """{"texto":"ok"}""");
            o.Abrir(new Jogo("Jogo X", IntPtr.Zero, null));
            Pronto();
            Assert.False(N("AbaImagem").IsVisible);

            var dados = new System.Windows.Media.Imaging.BitmapMetadata("jpg");
            dados.SetQuery("/app1/ifd/{ushort=271}", "CAMERA-SECRETA");
            var foto = Desenhar(Path.Combine(dir, "mapa.jpg"), 300, 200, new System.Windows.Media.Imaging.JpegBitmapEncoder(), dados);
            Assert.Contains("CAMERA-SECRETA", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(foto)));
            Assert.Null(o.AbrirImagem(foto));
            File.Move(foto, foto = Path.Combine(dir, "movida.jpg")); // aberta, não prende o arquivo do jogador
            Pronto();
            Assert.True(((RadioButton)N("AbaImagem")).IsChecked);
            Assert.False(Enviar().IsChecked);
            Assert.DoesNotContain("2 de 2", Todos<TextBlock>(N("Conteudo")).Select(t => t.Text)); // versões são das respostas

            // Sem marcar, nada vai.
            Assert.Contains("\"imagem_do_jogador\": null", Perguntar("um"));
            Assert.False(Directory.Exists(prints));
            Clicar("Cancelar");

            // Marcada, vai uma cópia sem os dados escondidos, e só naquela pergunta.
            Enviar().IsChecked = true;
            Enviar().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.True(N("Guardados").IsVisible);
            Assert.Matches("\"imagem_do_jogador\": \"Jogo X/prints/.+-imagem.jpg\"", Perguntar("dois"));
            Assert.DoesNotContain("CAMERA-SECRETA", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(prints).Single())));
            Assert.False(Enviar().IsChecked);
            Clicar("Cancelar"); // desistiu: a cópia some e a marca volta
            Assert.Empty(Directory.GetFiles(prints));
            Assert.True(Enviar().IsChecked);

            // Arquivo ruim não derruba a telinha nem tira a imagem que estava aberta.
            File.WriteAllText(Path.Combine(dir, "falso.png"), "MZ isto é um programa");
            Assert.Contains("JPG e PNG", o.AbrirImagem(Path.Combine(dir, "falso.png")));
            Assert.Contains("JPG e PNG", o.AbrirImagem(Desenhar(Path.Combine(dir, "gif.jpg"), 10, 10, new System.Windows.Media.Imaging.GifBitmapEncoder())));
            Assert.Contains("Não consegui", o.AbrirImagem(Path.Combine(dir, "sumiu.png")));
            var cortado = Path.Combine(dir, "cortado.png");
            File.WriteAllBytes(cortado, File.ReadAllBytes(Desenhar(Path.Combine(dir, "bom.png"), 400, 400, new System.Windows.Media.Imaging.PngBitmapEncoder()))[..60]);
            Assert.NotNull(o.AbrirImagem(cortado));
            using (var f = File.Create(Path.Combine(dir, "pesado.png"))) f.SetLength(31L * 1024 * 1024);
            Assert.Contains("30 MB", o.AbrirImagem(Path.Combine(dir, "pesado.png")));
            Assert.Contains("mapa.jpg", Todos<TextBlock>(N("Conteudo")).Select(t => t.Text));

            // Guia comprido não passa da janela, aberto nem fixado.
            Assert.Null(o.AbrirImagem(Desenhar(Path.Combine(dir, "guia.png"), 200, 3000, new System.Windows.Media.Imaging.PngBitmapEncoder())));
            Pronto();
            Assert.InRange(Todos<VisaoImagem>(N("Conteudo")).Single().ActualHeight, 100, N("Rolagem").ActualHeight);
            o.Preparar("imagem", true);
            Pronto();
            Assert.InRange(N("Painel").ActualHeight, 200, o.ActualHeight);
            Assert.Empty(Todos<CheckBox>(N("Conteudo")));
            o.Preparar("imagem", false);
            Pronto();

            // Cada jogo tem a sua.
            o.Abrir(new Jogo("Outro", IntPtr.Zero, null));
            Pronto();
            Assert.False(N("AbaImagem").IsVisible);
            o.Abrir(new Jogo("Jogo X", IntPtr.Zero, null));
            o.Preparar("imagem", false);
            Pronto();
            Clicar("Tirar a imagem");
            Assert.False(N("AbaImagem").IsVisible);
            o.Close();
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void Gestos_na_imagem() => NaTela(() =>
    {
        var i = new ImagemDoJogador { Nome = "a", Img = System.Windows.Media.Imaging.BitmapSource.Create(1000, 1000, 96, 96, PixelFormats.Bgr24, null, new byte[3000 * 1000], 3000) };
        var v = new VisaoImagem(i) { AlturaMaxima = 200 };
        v.Measure(new Size(400, double.PositiveInfinity));
        v.Arrange(new Rect(0, 0, 400, 200));
        v.UpdateLayout();
        Assert.Equal((1, 0, 0), (i.Z, i.X, i.Y)); // largura inteira, começando do alto
        v.Arrastar(new(0, 40));
        Assert.Equal(100, i.Y, 3); // 40 px = 100 pontos
        v.Arrastar(new(0, 9999));
        Assert.Equal(500, i.Y, 3); // para na borda
        v.Arrastar(new(0, -9999));
        Assert.True(v.Rodar(new(100, 100), 120));
        Assert.Equal((1.25, 50, 50), (Math.Round(i.Z, 3), Math.Round(i.X, 3), Math.Round(i.Y, 3))); // o ponto sob o mouse ficou parado
        v.VerTudo();
        Assert.Equal((0.5, -500), (i.Z, i.X)); // inteira, no meio
        Assert.False(v.Rodar(new(100, 100), -120)); // a roda volta a rolar a telinha
        for (int n = 0; n < 50; n++) v.Aproximar(true);
        Assert.True(v.NoMaximo);
    });

    [Theory]
    [InlineData("Ctrl+Alt+G", "Ctrl+Alt+Shift+G")]
    [InlineData("Ctrl+Shift+G", "Ctrl+Shift+Alt+G")]
    [InlineData("Ctrl+OemBackslash", "Ctrl+Shift+OemBackslash")]
    [InlineData("F8", "Shift+F8")]
    [InlineData("Ctrl+Alt+Shift+G", null)]
    public void Atalho_do_print(string abrir, string? guardar) => Assert.Equal(guardar, Nativo.AtalhoDePrint(abrir));
}
