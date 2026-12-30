using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Escudeiro;

public partial class Overlay : Window
{
    enum Modo { Oculto, Aberto, Fixado }

    readonly Config cfg;
    readonly DispatcherTimer relogio = new() { Interval = TimeSpan.FromMilliseconds(600) };
    readonly IntPtr hwnd;
    readonly DispatcherTimer guarda = new() { Interval = TimeSpan.FromMilliseconds(120) };
    /// Cobre o jogo que esconde o mouse: o ponteiro volta a aparecer e o clique não chega no jogo.
    Window? veu;
    (int X, int Y)? mouseAntes;
    Ponte ponte;
    Modo modo;
    Jogo jogo = new("", IntPtr.Zero, null);
    string tipo = "geral";
    List<Conversa> historico = [];
    /// Quantas versões para trás o jogador está vendo; zera quando chega resposta nova.
    int recuo, andar;
    int[]? antesDeAmpliar;
    /// O zoom sobrevive a ampliar, fixar e trocar de aba; muda a planta ou o andar, volta a ver tudo.
    (Planta De, int Andar, Lente Lente)? vista;
    (string Jogo, string Id, DateTime Desde)? pendente;

    const int MaxGuardados = 5;
    /// Por jogo, só na memória: nada vai para o disco antes da pergunta.
    readonly Dictionary<string, List<PrintGuardado>> guardados = [];
    List<PrintGuardado> enviados = [];
    /// O print já foi numa pergunta / o jogador saiu da telinha aberta e voltou: nos dois casos ele ficou velho.
    bool usado, saiu;
    /// Trocado nos testes, que não têm um jogo na tela.
    public Func<IntPtr, byte[]?> Fotografar { get; set; } = Nativo.Fotografar;

    /// Trocado nos testes, para não mexer no que a pessoa copiou.
    public Func<string, bool> Copiar { get; set; } = Nativo.Copiar;

    public event Action? PedirConfiguracao;
    public Func<string, string, string?>? PedirRenomear;
    public bool Esperando => pendente != null;
    /// Chegou resposta com a telinha fechada.
    public event Action<string, string>? RespostaEscondida;

    static (string Rotulo, string Texto, string Tipo)[] Fixas =>
    [
        (Tr("O que eu faço agora?"), Tr("O que eu faço agora?"), "geral"),
        (Tr("Não entendi esta tela"), Tr("Não entendi o que devo fazer nesta tela. Me explique."), "geral"),
    ];
    /// Só até a IA conhecer o jogo e sugerir as dela. "..." = o jogador completa a frase.
    static (string Rotulo, string Texto, string Tipo)[] Iniciais =>
    [
        (Tr("Passo a passo"), Tr("Me dê um passo a passo do que fazer a partir daqui."), "passos"),
        (Tr("Lista de tarefas"), Tr("Monte uma lista de tarefas para esta fase do jogo."), "tarefas"),
        (Tr("Me ajude a planejar..."), Tr("Me ajude a planejar..."), "geral"),
    ];
    /// Aparece quando há uma build com equipamento.
    static (string Rotulo, string Texto, string Tipo) Trocar => (Tr("Vale trocar este item?"), Tr("Vale trocar o que uso agora pelo item que aparece no print?"), "troca");

    public Overlay(Config cfg, Ponte ponte)
    {
        this.cfg = cfg;
        this.ponte = ponte;
        InitializeComponent();
        Traduzir(this);
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        Transparencia.Value = cfg.Transparencia;
        AplicarTransparencia();
        KeyDown += (_, e) => { if (e.Key != Key.Escape) return; if (NaAjuda) MostrarAjuda(false); else if (PainelPartidas.IsVisible) { AbrirPartidas(false, ""); Campo.Focus(); } else Ocultar(); };
        PreviewMouseDown += AoClicarFora;
        ChavePix.Text = Apoio.ChavePix;
        Recebedor.Inlines.Add(new Run(Tr("Antes de pagar, confira o nome no banco: ")));
        Recebedor.Inlines.Add(new Run(Apoio.Recebedor) { FontWeight = FontWeights.SemiBold });
        Recebedor.Inlines.Add(new Run(Tr(". Se aparecer outro, não pague.")));
        Sobre.Text = Trf($"HudMate {Apoio.Versao}. Código aberto, licença GPL-3.0.");
        // Fora do português, quase ninguém tem Pix: o Ko-fi vem primeiro.
        if (Idioma.Atual != "pt") { Apoios.Children.Remove(PainelKoFi); Apoios.Children.Insert(0, PainelKoFi); BotaoKoFi.Style = (Style)FindResource("Principal"); }
        PreviewKeyDown += AoTeclarJanela;
        Deactivated += (_, _) => { if (!escolhendo) saiu = modo == Modo.Aberto; };
        Activated += (_, _) => { if (!escolhendo && saiu && modo == Modo.Aberto) RenovarPrint(); };
        guarda.Tick += (_, _) => GuardarMouse();
        relogio.Tick += (_, _) => Verificar();
        Closed += (_, _) => { relogio.Stop(); guarda.Stop(); };
        Rolagem.SizeChanged += (_, _) => AjustarImagem();
        AbaResposta.IsChecked = true;
    }

    void MontarSugestoes()
    {
        Sugestoes.Children.Clear();
        var daIA = historico.LastOrDefault(c => c.Resposta.Sugestoes is { Count: > 0 })?.Resposta.Sugestoes!
            .Where(x => !string.IsNullOrWhiteSpace(x)).Take(3).Select(x => (x.Trim(), x.Trim(), "geral"));
        foreach (var (rotulo, texto, tipoDela) in (daIA == null ? Fixas : Fixas.Take(1)).Concat(historico.LastOrDefault(c => c.Resposta.Build != null)?.Resposta.Build!.Equipamento is { Count: > 0 } ? [Trocar] : []).Concat(daIA ?? Iniciais))
        {
            var nome = new TextBlock { TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 245 };
            nome.Inlines.Add(new Run($"{Sugestoes.Children.Count + 1}  ") { Foreground = Cor("Texto2"), FontSize = 11.5 });
            nome.Inlines.Add(new Run(rotulo));
            var b = new Button { Content = nome, ToolTip = $"{rotulo} (Ctrl+{Sugestoes.Children.Count + 1})", Margin = new Thickness(0, 0, 6, 6) };
            System.Windows.Automation.AutomationProperties.SetName(b, rotulo);
            b.Click += (_, _) => { if (texto.EndsWith("...")) Completar(texto[..^3].TrimEnd() + " ", tipoDela); else { tipo = tipoDela; Perguntar(texto); } };
            Sugestoes.Children.Add(b);
        }
        todasSugestoes = false;
        AjustarSugestoes();
    }

    bool todasSugestoes;
    void AoMudarSugestoes(object s, SizeChangedEventArgs e) { if (e.WidthChanged) AjustarSugestoes(); }
    void AoMaisSugestoes(object s, RoutedEventArgs e) { todasSugestoes = !todasSugestoes; AjustarSugestoes(); }

    /// Com resposta na tela, as sugestões ficam numa linha só: o espaço é da resposta. Ctrl+número vale também para as escondidas.
    void AjustarSugestoes()
    {
        bool curta = historico.Count > 0 && LinhaSugestoes.ActualWidth > 0;
        double sobra = LinhaSugestoes.ActualWidth - 30;
        int escondidas = 0;
        foreach (UIElement b in Sugestoes.Children)
        {
            b.Visibility = Visibility.Visible;
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            sobra -= b.DesiredSize.Width;
            if (!curta || sobra >= 0 || b == Sugestoes.Children[0]) continue;
            escondidas++;
            if (!todasSugestoes) b.Visibility = Visibility.Collapsed;
        }
        MaisSugestoes.Visibility = Ver(escondidas > 0);
        MaisSugestoes.Content = todasSugestoes ? "\uE70E" : "\uE70D";
        var nome = todasSugestoes ? Tr("Menos sugestões") : Tr("Mais sugestões");
        MaisSugestoes.ToolTip = nome;
        System.Windows.Automation.AutomationProperties.SetName(MaisSugestoes, nome);
    }

    void Completar(string inicio, string tipoDela)
    {
        Campo.Text = inicio;
        tipo = tipoDela;
        Campo.CaretIndex = inicio.Length;
        Campo.Focus();
    }

    public void TrocarPonte(Ponte p) { ponte = p; pendente = null; if (jogo.Nome != "") Carregar(jogo.Nome); }

    /// Pergunta feita antes de o app fechar e que ainda vale esperar.
    public void Retomar((string Jogo, string Id, DateTime Desde) p) { pendente = p; relogio.Start(); }

    public void Atalho()
    {
        if (escolhendo) return;
        if (modo == Modo.Aberto) { Ocultar(); return; }
        var (escondido, mx, my) = Nativo.Mouse(); // tudo isto antes de aparecer, enquanto o jogo ainda está na frente
        bool exclusiva = Nativo.TelaCheiaExclusiva();
        var atual = JogoNaFrente();
        Abrir(atual);
        // ponytail: só o monitor do jogo importa; várias telas com DPI diferente usam o DPI do monitor do jogo
        Posicionar();
        Activate();
        Campo.Focus();
        AvisoTela.Visibility = Ver(exclusiva && !cfg.SemAvisoTela.Contains(jogo.Nome));
        if (escondido) Cobrir(mx, my);
        guarda.Start();
    }

    void Cobrir(int x, int y)
    {
        if (veu != null) return;
        mouseAntes = (x, y);
        // Quase invisível, mas não totalmente: janela 100% transparente não recebe o mouse.
        veu = new Window { Title = Tr("HudMate: fundo"), WindowStyle = WindowStyle.None, AllowsTransparency = true, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Cursor = Cursors.Arrow, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
        veu.MouseLeftButtonUp += (_, _) => Ocultar();
        var h = new WindowInteropHelper(veu).EnsureHandle();
        Nativo.NuncaAtiva(h);
        var t = Nativo.TelaInteira(jogo.Janela);
        veu.Show();
        Nativo.SetWindowPos(h, hwnd, t.L, t.T, t.R - t.L, t.B - t.T, 0x0010); // logo atrás da telinha
        Nativo.SoltarMouse(hwnd);
        if (Nativo.GetWindowRect(hwnd, out var r)) Nativo.SetCursorPos((r.L + r.R) / 2, r.T + (r.B - r.T) / 4);
    }

    void Descobrir()
    {
        guarda.Stop();
        if (veu == null) return;
        veu.Close();
        veu = null;
        if (mouseAntes is var (x, y)) Nativo.SetCursorPos(x, y);
        mouseAntes = null;
    }

    /// Alguns jogos prendem ou escondem o mouse de novo, mesmo sem o foco.
    void GuardarMouse()
    {
        if (modo != Modo.Aberto || !IsActive) return;
        Nativo.SoltarMouse(hwnd);
        if (veu == null && Nativo.Mouse() is (true, var x, var y)) Cobrir(x, y);
    }

    void AoEntenderTela(object s, RoutedEventArgs e)
    {
        cfg.SemAvisoTela.Add(jogo.Nome);
        cfg.Salvar();
        AvisoTela.Visibility = Visibility.Collapsed;
        Campo.Focus();
    }

    /// Ctrl+número escolhe a sugestão; com o campo vazio, setas trocam de aba e rolam a resposta.
    void AoTeclarJanela(object s, KeyEventArgs e)
    {
        if (modo != Modo.Aberto || NaAjuda) return;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && (TeclaDeEtapa(e.Key) || TeclaDeZoom(e.Key))) { e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { e.Handled = true; AoFixar(this, e); return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C && Campo.Text == "" && (Campo.IsKeyboardFocused || Keyboard.FocusedElement is not TextBox) && copiarCodigo is { } copiar) { e.Handled = true; copiar(); return; }
        int n = e.Key is >= Key.D1 and <= Key.D9 ? e.Key - Key.D1 : e.Key is >= Key.NumPad1 and <= Key.NumPad9 ? e.Key - Key.NumPad1 : -1;
        if (Keyboard.Modifiers == ModifierKeys.Control && n >= 0)
        {
            e.Handled = true;
            if (n < Sugestoes.Children.Count && Sugestoes.IsEnabled) ((Button)Sugestoes.Children[n]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None || !Campo.IsKeyboardFocused || Campo.Text != "") return;
        double tela = Rolagem.ViewportHeight * 0.8;
        double? rolar = e.Key switch { Key.Up => -50, Key.Down => 50, Key.PageUp => -tela, Key.PageDown => tela, _ => null };
        if (rolar is { } d) { e.Handled = true; Rolagem.ScrollToVerticalOffset(Rolagem.VerticalOffset + d); return; }
        if (e.Key is not (Key.Left or Key.Right) || Abas.Visibility != Visibility.Visible) return;
        e.Handled = true;
        var abas = Abas.Children.OfType<RadioButton>().Where(a => a.Visibility == Visibility.Visible).ToList();
        abas[(abas.FindIndex(a => a.IsChecked == true) + (e.Key == Key.Right ? 1 : -1) + abas.Count) % abas.Count].IsChecked = true;
    }

    /// Ctrl e +, - ou 0; com a planta aproximada e o campo vazio, Ctrl e setas andam por ela.
    bool TeclaDeZoom(Key k)
    {
        if (AbaImagem.IsChecked == true && imagemAtual is { } v)
        {
            switch (k)
            {
                case Key.OemPlus or Key.Add: v.Aproximar(true); return true;
                case Key.OemMinus or Key.Subtract: v.Aproximar(false); return true;
                case Key.D0 or Key.NumPad0: v.VerTudo(); return true;
            }
            if (v.Inteira || Campo.Text != "" || k is not (Key.Left or Key.Right or Key.Up or Key.Down)) return false;
            v.Mover(k == Key.Left ? -1 : k == Key.Right ? 1 : 0, k == Key.Up ? -1 : k == Key.Down ? 1 : 0);
            return true;
        }
        if (AbaMapa.IsChecked == true && mapaAtual is { } mp)
        {
            switch (k)
            {
                case Key.OemPlus or Key.Add: mp.Aproximar(true); return true;
                case Key.OemMinus or Key.Subtract: mp.Aproximar(false); return true;
                case Key.D0 or Key.NumPad0: mp.VerTudo(); return true;
            }
            if (mp.Lente.Tudo || Campo.Text != "" || k is not (Key.Left or Key.Right or Key.Up or Key.Down)) return false;
            mp.Mover(k == Key.Left ? -1 : k == Key.Right ? 1 : 0, k == Key.Up ? -1 : k == Key.Down ? 1 : 0);
            return true;
        }
        if (AbaPlanta.IsChecked != true || desenhoAtual is not { } d) return false; // montando, não há o que aproximar
        switch (k)
        {
            case Key.OemPlus or Key.Add: d.Aproximar(true); return true;
            case Key.OemMinus or Key.Subtract: d.Aproximar(false); return true;
            case Key.D0 or Key.NumPad0: d.VerTudo(); return true;
        }
        if (d.Lente.Tudo || Campo.Text != "" || k is not (Key.Left or Key.Right or Key.Up or Key.Down)) return false;
        d.Mover(k == Key.Left ? -1 : k == Key.Right ? 1 : 0, k == Key.Up ? -1 : k == Key.Down ? 1 : 0);
        return true;
    }

    bool NaAjuda => Ajuda.Visibility == Visibility.Visible;

    void MostrarAjuda(bool sim)
    {
        Ajuda.Visibility = Ver(sim);
        Corpo.Visibility = Ver(!sim);
        AvisoPix.Text = "";
        Ajuda.ScrollToTop();
        if (sim) VoltarAjuda.Focus(); else Campo.Focus();
    }

    void AoAjuda(object s, RoutedEventArgs e) => MostrarAjuda(!NaAjuda);
    void AoSugerir(object s, RoutedEventArgs e) => AbrirNoNavegador(Apoio.LinkSugestao);
    void AoReportar(object s, RoutedEventArgs e) => AbrirNoNavegador(Apoio.LinkProblema);
    void AoKoFi(object s, RoutedEventArgs e) => AbrirNoNavegador(Apoio.KoFi);
    void AoVerCodigo(object s, RoutedEventArgs e) => AbrirNoNavegador(Apoio.Repositorio);

    /// Fecha sem devolver o foco ao jogo, senão o navegador abre atrás dele.
    void AbrirNoNavegador(string link)
    {
        GuardarPosicao();
        MudarModo(Modo.Oculto);
        Apoio.Abrir(link);
    }

    void AoCopiarPix(object s, RoutedEventArgs e)
    {
        if (Copiar(Apoio.ChavePix)) AvisoPix.Text = Tr("Chave copiada. Cole na área Pix do seu banco e confira o nome. Obrigado!");
        else { ChavePix.Focus(); ChavePix.SelectAll(); AvisoPix.Text = Tr("Não consegui copiar. A chave está selecionada: aperte Ctrl+C."); }
    }

    /// O atalho captura a janela que estiver na frente; o jogador precisa ver o que vai junto.
    void MostrarPrint()
    {
        var jpg = jogo.Print;
        ComPrint.IsEnabled = jpg != null;
        ComPrint.Content = jpg != null ? Tr("Enviar print") : Tr("Sem print");
        ComPrint.ToolTip = jpg != null ? Tr("A IA vê a tela do jogo de quando você abriu ou voltou para a telinha") : Tr("Não consegui ver o jogo. Deixe-o na frente, em tela cheia sem bordas ou janela.");
        ToolTipService.SetShowOnDisabled(ComPrint, true);
        Miniatura.Source = Previa(jpg, out var dica, Tr("É isto que a sua IA vai receber. Desmarque para não enviar."));
        CaixaPrint.ToolTip = dica;
        CaixaPrint.Visibility = Ver(Miniatura.Source != null);
        AoMarcarPrint(this, new RoutedEventArgs());
        MostrarGuardados();
    }

    static ImageSource? Previa(byte[]? jpg, out object? dica, string texto)
    {
        dica = null;
        if (jpg == null || Imagem(b => b.StreamSource = new System.IO.MemoryStream(jpg), 840) is not { } img) return null;
        dica = new StackPanel { Children = { new Image { Source = img, MaxWidth = 560, MaxHeight = 400 }, new TextBlock { Text = texto, Margin = new Thickness(0, 6, 0, 2) } } };
        return img;
    }

    // --- Partidas ---

    /// Antes de mexer nas pastas do jogo.
    public event Action<string>? VaiTrocarPartida;

    void AoPartidas(object s, RoutedEventArgs e) => AbrirPartidas(!PainelPartidas.IsVisible, "");

    bool criando, renomeando;

    void AbrirPartidas(bool sim, string aviso, bool nova = false)
    {
        if (NaAjuda) MostrarAjuda(false);
        criando = nova;
        renomeando = false;
        PainelPartidas.Visibility = Ver(sim);
        MostrarPartidas(aviso);
        if (sim && criando) FocarNova();
    }

    void FocarNova()
    {
        CampoNova.Text = ponte.ProximoNome(jogo.Nome);
        CampoNova.Focus();
        CampoNova.SelectAll();
    }

    void MostrarPartidas(string aviso)
    {
        NomePartida.Text = jogo.Nome == "" ? "" : ponte.PartidaAtual(jogo.Nome).Nome;
        if (PainelPartidas.Visibility != Visibility.Visible) return;
        bool vazia = ponte.PartidaVazia(jogo.Nome), espera = pendente != null;
        if (aviso == "" && espera) aviso = Tr("Espere a resposta chegar para trocar de partida.");
        AvisoPartidas.Text = aviso;
        AvisoPartidas.Visibility = Ver(aviso != "");
        ListaPartidas.Children.Clear();
        ListaPartidas.Children.Add(LinhaAtual(ponte.ResumoDaAtual(jogo.Nome), vazia));
        foreach (var p in ponte.Partidas(jogo.Nome))
        {
            var b = new Button { Content = Descrever(p, false), IsEnabled = !espera, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Padding = new Thickness(34, 7, 8, 7), HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = Trf($"Continuar {p.Nome}") };
            System.Windows.Automation.AutomationProperties.SetName(b, Tr("Continuar ") + p.Nome);
            b.Click += (_, _) => TrocarPartida(() => ponte.ContinuarPartida(jogo.Nome, p.Pasta));
            ListaPartidas.Children.Add(b);
        }
        AbrirNova.Visibility = Ver(!criando);
        FormNova.Visibility = Ver(criando);
        AbrirNova.IsEnabled = !vazia && !espera;
        AbrirNova.ToolTip = vazia ? Tr("A partida atual já está em branco") : null;
        ExplicaNova.Text = Trf($"Começa em branco: sem respostas, plantas nem tarefas. {NomePartida.Text} fica guardada aqui. O que a IA sabe sobre o jogo e os seus mods continua valendo.");
    }

    StackPanel Descrever(PartidaGuardada p, bool vazia)
    {
        TextBlock T(string s, double tamanho, string cor) => new() { Text = s, FontSize = tamanho, Foreground = Cor(cor), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        var l = new StackPanel { Children = { T(p.Nome, 14, "Texto"), T(vazia ? Tr("Em branco") : p.Perguntas == 0 ? Ajustes.Quando(p.Ultima) : $"{p.Perguntas} {(p.Perguntas == 1 ? Tr("pergunta") : Tr("perguntas"))}, {Ajustes.Quando(p.Ultima)}" + (p.UltimaPergunta == "" ? "" : Trf($". Última: {p.UltimaPergunta.ReplaceLineEndings(" ")}")), 12.5, "Texto2") } };
        ((TextBlock)l.Children[0]).FontWeight = FontWeights.SemiBold;
        ((TextBlock)l.Children[1]).Margin = new Thickness(0, 2, 0, 0);
        return l;
    }

    Border LinhaAtual(PartidaGuardada p, bool vazia)
    {
        var d = new DockPanel();
        var marca = new TextBlock { Text = "\uE73E", FontFamily = (FontFamily)FindResource("Icones"), FontSize = 13, Foreground = Cor("Acento"), Width = 26, VerticalAlignment = VerticalAlignment.Center, ToolTip = Tr("Partida atual") };
        d.Children.Add(marca);
        if (renomeando)
        {
            var campo = new TextBox { Text = p.Nome, MaxLength = 40, ToolTip = Tr("Enter salva, Esc cancela") };
            System.Windows.Automation.AutomationProperties.SetName(campo, Tr("Nome da partida atual"));
            void Fechar(bool salvar)
            {
                if (!renomeando) return;
                renomeando = false;
                var erro = "";
                if (salvar && campo.Text.Trim() is { Length: > 0 } novo && novo != p.Nome)
                    try { ponte.NomearPartida(jogo.Nome, novo); }
                    catch (Exception x) when (x is System.IO.IOException or UnauthorizedAccessException) { erro = Tr("Não consegui salvar o nome. Tente de novo."); }
                MostrarPartidas(erro);
            }
            campo.PreviewKeyDown += (_, e) => { if (e.Key is not (Key.Enter or Key.Escape)) return; e.Handled = true; Fechar(e.Key == Key.Enter); };
            campo.LostKeyboardFocus += (_, _) => Fechar(true);
            campo.Loaded += (_, _) => { campo.Focus(); campo.SelectAll(); };
            d.Children.Add(campo);
        }
        else
        {
            var lapis = Icone("\uE70F", Tr("Mudar o nome desta partida"), true, () => { renomeando = true; MostrarPartidas(""); });
            DockPanel.SetDock(lapis, Dock.Right);
            d.Children.Add(lapis);
            d.Children.Add(Descrever(p, vazia));
        }
        return new Border { Background = Cor("CampoLinha"), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 7, 4, 7), Margin = new Thickness(0, 0, 0, 2), Child = d };
    }

    void AoAbrirNova(object s, RoutedEventArgs e) { criando = true; MostrarPartidas(""); FocarNova(); }
    void AoDesistirNova(object s, RoutedEventArgs e) { criando = false; MostrarPartidas(""); }
    void AoNovaPartida(object s, RoutedEventArgs e) { var nome = CampoNova.Text; TrocarPartida(() => ponte.NovaPartida(jogo.Nome, nome)); }

    void AoTeclarNova(object s, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        e.Handled = true;
        if (e.Key == Key.Enter) AoNovaPartida(s, e); else AoDesistirNova(s, e);
    }

    void TrocarPartida(Action troca)
    {
        if (pendente != null) return;
        VaiTrocarPartida?.Invoke(jogo.Nome);
        try { troca(); }
        catch (Exception x) when (x is System.IO.IOException or UnauthorizedAccessException)
        {
            MostrarPartidas(Tr("Não consegui trocar agora, e nada foi mudado. Feche arquivos abertos deste jogo e tente de novo."));
            return;
        }
        // Os prints guardados eram da outra partida.
        DoJogo(jogo.Nome).Clear();
        MostrarGuardados();
        vista = null;
        Carregar(jogo.Nome);
        AbrirPartidas(false, "");
        Campo.Focus();
    }

    /// Menu fecha ao clicar fora, como qualquer outro.
    void AoClicarFora(object s, MouseButtonEventArgs e)
    {
        if (PainelPartidas.IsVisible && !PainelPartidas.IsMouseOver && !BotaoPartida.IsMouseOver) AbrirPartidas(false, "");
    }

    // --- Modo Participativo ---

    List<Conversa> comentarios = [];
    int novos;
    DateTime ultimo;
    public Func<string, string>? SituacaoParticipa;
    /// null = pedido feito; senão, o motivo.
    public Func<Jogo, string?>? PedirComentario;

    /// Quem fala nos comentários.
    public string NomeDoComentarista => cfg.NomeEscudeiro == "" ? Tr("Participativo") : cfg.NomeEscudeiro;
    string SuaIA => cfg.NomeEscudeiro == "" ? Tr("Sua IA") : cfg.NomeEscudeiro;
    public bool VendoComentarios => modo != Modo.Oculto && !NaAjuda && AbaComentarios.IsChecked == true;

    void AoParticipa(object s, RoutedEventArgs e)
    {
        bool ja = VendoComentarios;
        if (NaAjuda) MostrarAjuda(false);
        AbrirPartidas(false, "");
        (ja ? AbaResposta : AbaComentarios).IsChecked = true;
    }

    void AoLigarParticipa(object s, RoutedEventArgs e)
    {
        if (!cfg.ParticipaEm.Remove(jogo.Nome)) cfg.ParticipaEm.Add(jogo.Nome);
        cfg.Salvar();
        Mostrar();
    }

    void AoComJanelas(object s, RoutedEventArgs e)
    {
        cfg.ParticipaComJanelas = ComJanelas.IsChecked == true;
        cfg.Salvar();
        recado = default;
        MostrarSituacao();
    }

    /// Um aviso mandou o jogador para a aba: se ele abrir a telinha logo depois, é ela que aparece.
    bool chamado;
    public void ChamarParaAba() => (chamado, ultimo) = (true, DateTime.Now);

    void AoComentarAgora(object s, RoutedEventArgs e)
    {
        var motivo = PedirComentario?.Invoke(jogo);
        if (motivo == null) MostrarSituacao();
        else { TextoParticipa.Text = motivo; recado = DateTime.Now; }
    }

    /// O motivo de uma recusa fica na tela tempo bastante para ser lido.
    DateTime recado;

    void MostrarSituacao()
    {
        bool sim = cfg.ParticipaEm.Contains(jogo.Nome);
        if (!PainelParticipa.IsVisible || Participativo.Navegador(cfg, jogo.Nome) || (DateTime.Now - recado).TotalSeconds < 8) return;
        var agora = sim ? SituacaoParticipa?.Invoke(jogo.Nome) ?? "" : Tr("De tempos em tempos, sua IA vê o jogo e comenta sozinha.");
        if (TextoParticipa.Text != agora) TextoParticipa.Text = agora;
    }

    /// A aba existe com o modo ligado ou com algo já dito.
    void ContarComentarios()
    {
        AbaComentarios.Content = novos == 0 ? NomeDoComentarista : $"{NomeDoComentarista} ({novos})";
        AbaComentarios.Visibility = Ver(comentarios.Count > 0 || cfg.ParticipaEm.Contains(jogo.Nome) || AbaComentarios.IsChecked == true);
        if (modo != Modo.Fixado) Abas.Visibility = Ver(historico.Count > 0 || AbaTarefas.Visibility == Visibility.Visible || AbaComentarios.Visibility == Visibility.Visible);
    }

    void MostrarComentarios()
    {
        if (modo != Modo.Oculto) novos = 0;
        ContarComentarios();
        MostrarParticipa();
        if (comentarios.Count == 0)
        {
            if (cfg.ParticipaEm.Contains(jogo.Nome)) Vazio(Tr("Os comentários desta partida aparecem aqui."));
            return;
        }
        foreach (var c in Enumerable.Reverse(comentarios)) // o mais novo primeiro
        {
            var t = new TextBlock { FontSize = 13, Margin = new Thickness(0, 0, 0, 3) };
            t.Inlines.Add(new Run(NomeDoComentarista) { FontWeight = FontWeights.SemiBold, Foreground = Cor("Acento") });
            var estilo = Participativo.Estilos.FirstOrDefault(e => e.Id == c.Estilo).Nome;
            var hora = DateTime.TryParseExact(c.Id.Length >= 15 ? c.Id[..15] : "", "yyyyMMdd-HHmmss", null, System.Globalization.DateTimeStyles.None, out var q) ? (q.Date == DateTime.Today ? $"{q:HH:mm}" : Trf($"{q:dd/MM HH:mm}")) : null;
            t.Inlines.Add(new Run("  " + string.Join(", ", new[] { estilo, hora }.Where(x => x != null))) { Foreground = Cor("Texto2") });
            Conteudo.Children.Add(t);
            Rico(c.Resposta.Texto, 0);
            ((FrameworkElement)Conteudo.Children[^1]).Margin = new Thickness(0, 0, 0, 16);
        }
    }

    void MostrarParticipa()
    {
        bool sim = cfg.ParticipaEm.Contains(jogo.Nome), navegador = Participativo.Navegador(cfg, jogo.Nome);
        BotaoParticipa.Foreground = Cor(sim ? "Acento" : "Texto");
        if (PainelParticipa.Visibility != Visibility.Visible) return;
        BotoesParticipa.Visibility = OpcoesParticipa.Visibility = CustoParticipa.Visibility = Ver(!navegador);
        ComentarAgora.Visibility = Ver(sim);
        PainelJanelas.Visibility = Ver(sim && !navegador);
        ComJanelas.IsChecked = cfg.ParticipaComJanelas;
        if (navegador) { TextoParticipa.Text = Tr("O modo Participativo não funciona em navegadores, porque mandaria para a IA qualquer página aberta."); return; }
        LigarParticipa.Content = sim ? Tr("Desligar") : Tr("Ligar neste jogo");
        LigarParticipa.Style = (Style)FindResource(sim ? "Botao" : "Principal");
        recado = default;
        MostrarSituacao();
        int min = cfg.ParticipaMinutos, i = Math.Max(0, Array.FindLastIndex(Participativo.Minutos, m => m <= min));
        void Trocar(int n) { cfg.ParticipaMinutos = Participativo.Minutos[n]; cfg.Salvar(); MostrarParticipa(); }
        OpcoesParticipa.Children.Clear();
        OpcoesParticipa.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0),
            Children =
            {
                Icone("\uE738", Tr("Comentar mais vezes"), i > 0, () => Trocar(i - 1)),
                new TextBlock { Text = Trf($"a cada {min} min"), FontSize = 13, Foreground = Cor("Texto"), VerticalAlignment = VerticalAlignment.Center, MinWidth = 86, TextAlignment = TextAlignment.Center },
                Icone("\uE710", Tr("Comentar menos vezes"), i < Participativo.Minutos.Length - 1, () => Trocar(i + 1)),
            }
        });
        foreach (var (id, nome) in Participativo.Estilos)
        {
            var b = new CheckBox { Content = nome, FontSize = 13, IsChecked = cfg.ParticipaEstilos.Contains(id), Margin = new Thickness(0, 6, 16, 6), VerticalAlignment = VerticalAlignment.Center, ToolTip = Tr("Marque quantos quiser: a IA usa um em cada comentário") };
            b.Click += (_, _) =>
            {
                if (b.IsChecked == true) cfg.ParticipaEstilos.Add(id);
                else if (cfg.ParticipaEstilos.Count > 1) cfg.ParticipaEstilos.Remove(id);
                else { b.IsChecked = true; return; } // sem nenhum, não haveria o que comentar
                cfg.Salvar();
                MostrarCusto();
            };
            OpcoesParticipa.Children.Add(b);
        }
        MostrarCusto();
        void MostrarCusto() => CustoParticipa.Text = (cfg.ParticipaEstilos.Count > 1 ? Tr("Os estilos marcados se revezam. ") : "")
            + Trf($"Até {60.0 / min:0.#} por hora de jogo. Cada um envia uma imagem com os momentos mais movimentados de {jogo.Nome} e gasta um pouco da sua IA.");
    }

    /// Entra no histórico sem tirar o jogador da aba em que ele estava.
    public void Comentario(string nome, string id, Resposta r)
    {
        if (nome != jogo.Nome) return;
        comentarios.Add(new Conversa(id, "", r, ponte.EstiloDaPergunta(nome, id)));
        novos++;
        ultimo = DateTime.Now;
        if (VendoComentarios) Mostrar(); else ContarComentarios();
    }

    public bool Aberta => modo == Modo.Aberto;

    public byte[]? FotografarJogo(IntPtr h) => SemTelinha(() => cfg.ParticipaComJanelas ? Nativo.Fotografar(h, true) : Fotografar(h));

    public byte[]? FotografarQuadro(IntPtr h) => SemTelinha(() => Nativo.Fotografar(h, cfg.ParticipaComJanelas, Tira.LadoDoQuadro));

    /// A telinha pode estar na frente: some do print, não da tela.
    T SemTelinha<T>(Func<T> f)
    {
        if (!IsVisible) return f();
        Nativo.ForaDaCaptura(hwnd, true);
        try { return f(); }
        finally { Nativo.ForaDaCaptura(hwnd, false); }
    }

    Jogo JogoNaFrente()
    {
        var j = SemTelinha(Nativo.JogoAtual);
        return j with { Nome = cfg.NomeDe(j.Nome) };
    }

    /// Nunca reaproveita foto velha: se não der para tirar outra, fica sem print e a telinha diz.
    void RenovarPrint()
    {
        usado = saiu = false;
        bool tinha = jogo.Print != null;
        jogo = jogo with { Print = SemTelinha(() => Fotografar(jogo.Janela)) };
        if (jogo.Print == null) ComPrint.IsChecked = false;
        else if (!tinha) ComPrint.IsChecked = true;
        MostrarPrint();
    }

    List<PrintGuardado> DoJogo(string nome) => guardados.TryGetValue(nome, out var l) ? l : guardados[nome] = [];

    void AoGuardar(object s, RoutedEventArgs e) { GuardarAberta(); Campo.Focus(); }

    string GuardarAberta()
    {
        // Tocar de novo com o jogo andando guarda a tela de agora, não a mesma foto.
        if (usado || DoJogo(jogo.Nome).Any(g => g.Jpg == jogo.Print)) RenovarPrint();
        return Guarda(jogo);
    }

    /// Pelo atalho, sem abrir a telinha nem tirar o foco do jogo. Devolve o que dizer ao jogador.
    public string GuardarPrint() => modo == Modo.Aberto && IsActive ? GuardarAberta() : Guarda(JogoNaFrente());

    string Guarda(Jogo j)
    {
        var l = DoJogo(j.Nome);
        if (j.Print == null) return Tr("Não consegui ver o jogo. Use tela cheia sem bordas ou janela.");
        l.Add(new PrintGuardado(j.Print, DateTime.Now));
        bool cheio = l.Count > MaxGuardados;
        if (cheio) l.RemoveRange(0, l.Count - MaxGuardados); // vale o mais recente: no meio do jogo não dá para escolher qual tirar
        if (j.Nome == jogo.Nome) MostrarGuardados();
        return cheio ? Trf($"Print guardado. O mais antigo saiu: ficam os {MaxGuardados} últimos.") : Trf($"Print {l.Count} de {MaxGuardados} guardado. Vai com a próxima pergunta.");
    }

    void MostrarGuardados()
    {
        var l = DoJogo(jogo.Nome);
        var minha = ImagemDaqui is { Enviar: true } m ? m : null;
        Guardados.Children.Clear();
        Guardados.Visibility = Ver(l.Count > 0 || minha != null);
        Guardar.IsEnabled = jogo.Print != null;
        Guardar.ToolTip = (l.Count >= MaxGuardados ? Trf($"Guardar este print. Já são {MaxGuardados}: o mais antigo sai")
            : Trf($"Guardar este print para enviar junto com outros, até {MaxGuardados}")) + (cfg.AtalhoPrint is { } a ? Trf($". No jogo: {Nativo.NomeAtalho(a)}") : "");
        if (l.Count == 0 && minha == null) return;
        Guardados.Children.Add(new TextBlock { Text = l.Count + (minha == null ? 0 : 1) == 1 ? Tr("Vai junto:") : Tr("Vão juntos:"), FontSize = 12.5, Foreground = Cor("Texto2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        for (int i = 0; i < l.Count; i++)
        {
            var g = l[i];
            var img = Previa(g.Jpg, out var dica, Trf($"Guardado às {g.Quando:HH:mm:ss}. Vai com a próxima pergunta."));
            Junto(img, dica, Trf($"Tirar o print {i + 1}"), () => { l.Remove(g); MostrarGuardados(); Campo.Focus(); });
        }
        if (minha != null) Junto(minha.Img, Trf($"{minha.Nome}. Vai com a próxima pergunta."), Tr("Não enviar a imagem"), () => { minha.Enviar = false; MostrarGuardados(); if (AbaImagem.IsChecked == true) Mostrar(); Campo.Focus(); });

        void Junto(ImageSource? img, object? dica, string nome, Action acao)
        {
            var tirar = Icone("\uE711", nome, true, acao);
            tirar.FontSize = 10;
            tirar.Padding = new Thickness(5);
            var caixa = new Border { BorderBrush = Cor("Linha"), BorderThickness = new Thickness(1), Background = Cor("Fundo"), Width = 50, Height = 30, ToolTip = dica, Child = new Image { Source = img } };
            ToolTipService.SetInitialShowDelay(caixa, 150);
            ToolTipService.SetShowDuration(caixa, 60000);
            Guardados.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 2, 0), Children = { caixa, tirar } });
        }
    }

    // --- Imagem do jogador ---

    /// Uma por jogo, só na memória.
    readonly Dictionary<string, ImagemDoJogador> imagens = [];
    ImagemDoJogador? ImagemDaqui => imagens.GetValueOrDefault(jogo.Nome);
    ImagemDoJogador? imagemEnviada;
    VisaoImagem? imagemAtual;
    /// Com a janela de escolher arquivo aberta, a telinha perde o foco sem o jogador ter voltado ao jogo.
    bool escolhendo;

    void AoAbrirImagem(object s, RoutedEventArgs e)
    {
        if (escolhendo) return;
        escolhendo = true;
        try
        {
            var d = new Microsoft.Win32.OpenFileDialog
            {
                Title = Tr("Abrir uma imagem"), Filter = Tr("Imagens JPG e PNG|*.jpg;*.jpeg;*.png|Todos os arquivos|*.*"),
                DefaultDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            };
            if (d.ShowDialog(this) == true && AbrirImagem(d.FileName) is { } erro) MessageBox.Show(this, erro, "HudMate");
        }
        finally { escolhendo = false; }
        Campo.Focus();
    }

    /// null = abriu; senão, o que dizer ao jogador. A imagem que já estava aberta fica.
    public string? AbrirImagem(string arquivo)
    {
        var (nova, erro) = ImagemDoJogador.Ler(arquivo);
        if (nova == null) return erro;
        imagens[jogo.Nome] = nova;
        MostrarGuardados();
        if (AbaImagem.IsChecked == true) Mostrar(); else AbaImagem.IsChecked = true;
        return null;
    }

    void MostrarImagem(ImagemDoJogador i)
    {
        var visao = new VisaoImagem(i);
        if (modo != Modo.Fixado)
        {
            Topo(new TextBlock { Text = i.Nome, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto"), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = i.Nome }, AbaImagem,
                Icone(antesDeAmpliar == null ? "\uE740" : "\uE73F", antesDeAmpliar == null ? Tr("Ampliar") : Tr("Voltar ao tamanho normal"), true, Ampliar),
                Icone("\uE711", Tr("Tirar a imagem"), true, () => { imagens.Remove(jogo.Nome); AbaResposta.IsChecked = true; MostrarGuardados(); Campo.Focus(); }));
            var menos = Icone("\uE71F", Tr("Afastar (Ctrl e -)"), true, () => visao.Aproximar(false));
            var mais = Icone("\uE8A3", Tr("Aproximar (Ctrl e +, ou a roda do mouse)"), true, () => visao.Aproximar(true));
            var tudo = Icone("\uE9A6", Tr("Ver tudo (Ctrl e 0)"), true, visao.VerTudo);
            var lupa = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, -6, 0), Children = { menos, mais, tudo } };
            DockPanel.SetDock(lupa, Dock.Right);
            var enviar = new CheckBox { Content = Tr("Enviar junto com a próxima pergunta"), FontSize = 12.5, IsChecked = i.Enviar, VerticalAlignment = VerticalAlignment.Center, ToolTip = Tr("Desmarcado, só você vê esta imagem") };
            enviar.Click += (_, _) => { i.Enviar = enviar.IsChecked == true; MostrarGuardados(); };
            Conteudo.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { lupa, enviar } });
            visao.Mudou += () => { menos.IsEnabled = tudo.IsEnabled = !visao.Inteira; mais.IsEnabled = !visao.NoMaximo; };
        }
        imagemAtual = visao;
        AjustarImagem();
        Conteudo.Children.Add(visao);
    }

    /// Aberta, a imagem usa o espaço da aba; fixada, a telinha encolhe até ela, então o limite é a janela.
    void AjustarImagem()
    {
        if (imagemAtual is { } v) v.AlturaMaxima = modo == Modo.Fixado ? ActualHeight - 90 : Rolagem.ActualHeight - 90;
    }

    void AoMarcarPrint(object s, RoutedEventArgs e) { if (CaixaPrint != null) CaixaPrint.Opacity = ComPrint.IsChecked == true ? 1 : 0.35; }

    public void Abrir(Jogo novo)
    {
        bool mudou = novo.Nome != jogo.Nome;
        jogo = novo;
        FecharNome();
        NomeJogo.Text = novo.Nome;
        MostrarParticipa();
        if (mudou) PainelPartidas.Visibility = Visibility.Collapsed;
        MostrarPartidas("");
        usado = saiu = false;
        ComPrint.IsChecked = novo.Print != null;
        MostrarPrint();
        if (mudou) Carregar(novo.Nome);
        // Acabou de aparecer um comentário por cima do jogo: quem abre agora quer lê-lo.
        if ((novos > 0 || chamado) && (DateTime.Now - ultimo).TotalSeconds < Math.Max(20, cfg.AvisoSegundos)) AbaComentarios.IsChecked = true;
        chamado = false;
        MudarModo(Modo.Aberto);
        Verificar();
    }

    void Carregar(string nome)
    {
        var tudo = ponte.Historico(nome);
        historico = tudo.FindAll(c => !c.Comentario);
        comentarios = tudo.FindAll(c => c.Comentario && !string.IsNullOrWhiteSpace(c.Resposta.Texto));
        novos = 0;
        recuo = andar = 0;
        MontarSugestoes();
        AbaResposta.IsChecked = true;
        Mostrar();
    }

    void MudarModo(Modo m)
    {
        if (modo == Modo.Aberto) lugar = (naTela, Rolagem.VerticalOffset);
        modo = m;
        if (NaAjuda) MostrarAjuda(false);
        if (m != Modo.Aberto) Descobrir();
        var fixo = m == Modo.Fixado;
        var ver = fixo ? Visibility.Collapsed : Visibility.Visible;
        if (fixo) PainelPartidas.Visibility = Visibility.Collapsed;
        BotaoPartida.Visibility = ver;
        Botoes.Visibility = Entrada.Visibility = Rodape.Visibility = Abas.Visibility = PontoEstado.Visibility = ver;
        // A faixa da build já diz como voltar, e precisa ocupar pouco.
        Cabecalho.Visibility = Ver(!(fixo && AbaBuild.IsChecked == true));
        TextoEstado.Visibility = Visibility.Visible;
        Fixou?.Invoke(fixo); // antes do texto, que diz o atalho que valer
        if (fixo) TextoEstado.Text = ComoMexer();
        if (fixo) Andamento.Visibility = Visibility.Collapsed;
        Mostrar();
        // Fixado encolhe até o conteúdo; o resto da janela fica invisível e atravessável.
        Painel.VerticalAlignment = fixo ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        Nativo.Atravessavel(hwnd, fixo);
        if (m == Modo.Oculto) Hide(); else Show();
        // Fixada, a telinha mostra mais de uma vez e a rolagem encurta: na volta, vale o lugar de antes.
        if (m == Modo.Aberto && lugar.Tela == naTela) Rolagem.ScrollToVerticalOffset(lugar.Y);
        relogio.IsEnabled = m != Modo.Oculto || pendente != null;
    }

    /// true = ficou fixada; false = deixou de ficar.
    public event Action<bool>? Fixou;

    /// Fixada, a telinha não recebe clique: quem ensina o que fazer é esta linha.
    string ComoMexer() => Trf($"{Nativo.NomeAtalho(cfg.Atalho)} para voltar a mexer") + (cfg.AtalhoProxima is { } a && TemProxima ? Trf($". {Nativo.NomeAtalho(a)}: feito, próximo") : "");

    void Posicionar()
    {
        var (t, escala) = Nativo.Monitor(jogo.Janela);
        antesDeAmpliar = null;
        int[] p = cfg.Janela is { Length: 4 } c && c[0] >= t.L - 40 && c[1] >= t.T - 40 && c[0] + 120 < t.R && c[1] + 120 < t.B ? c : [];
        if (p.Length == 0)
        {
            int l = (int)(480 * escala), a = Math.Min((int)(720 * escala), t.B - t.T - 48), m = (int)(24 * escala);
            p = [t.R - l - m, t.T + m, l, a];
        }
        Nativo.SetWindowPos(hwnd, Nativo.NoTopo, p[0], p[1], p[2], p[3], 0x0010);
    }

    void GuardarPosicao()
    {
        if (!Nativo.GetWindowRect(hwnd, out var r)) return;
        cfg.Janela = antesDeAmpliar ?? [r.L, r.T, r.R - r.L, r.B - r.T];
        try { cfg.Salvar(); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { } // guardar a posição não pode impedir a telinha de fechar
    }

    /// Planta grande precisa de espaço: dobra a janela e volta com o mesmo botão.
    void Ampliar()
    {
        if (antesDeAmpliar is { } v) { antesDeAmpliar = null; Nativo.SetWindowPos(hwnd, Nativo.NoTopo, v[0], v[1], v[2], v[3], 0x0010); }
        else if (Nativo.GetWindowRect(hwnd, out var r))
        {
            antesDeAmpliar = [r.L, r.T, r.R - r.L, r.B - r.T];
            var (t, _) = Nativo.Monitor(hwnd);
            int l = Math.Min((r.R - r.L) * 2, t.R - t.L), x = Math.Clamp(r.R - l, t.L, t.R - l);
            Nativo.SetWindowPos(hwnd, Nativo.NoTopo, x, t.T + 12, l, t.B - t.T - 24, 0x0010);
        }
        Mostrar();
    }

    public void Ocultar()
    {
        if (escolhendo) return; // a janela de escolher arquivo depende da telinha
        GuardarPosicao();
        MudarModo(Modo.Oculto);
        Nativo.SetForegroundWindow(jogo.Janela);
    }

    void AoFixar(object s, RoutedEventArgs e)
    {
        GuardarPosicao();
        MudarModo(Modo.Fixado);
        Nativo.SetForegroundWindow(jogo.Janela);
    }

    void AoFechar(object s, RoutedEventArgs e) => Ocultar();
    void AoConfigurar(object s, RoutedEventArgs e) { Ocultar(); PedirConfiguracao?.Invoke(); }
    void Arrastar(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }

    void Redimensionar(object s, DragDeltaEventArgs e)
    {
        Width = Math.Max(MinWidth, ActualWidth + e.HorizontalChange);
        Height = Math.Max(MinHeight, ActualHeight + e.VerticalChange);
    }

    void AoMudarTransparencia(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        cfg.Transparencia = e.NewValue;
        AplicarTransparencia();
    }

    void AplicarTransparencia()
    {
        FundoPainel.Opacity = 1 - cfg.Transparencia;
        // Com pouco fundo, quem garante a leitura sobre cenário claro é a sombra do texto.
        // Bem transparente, uma sombra só não basta: a segunda, no painel, reforça a primeira.
        Miolo.Effect = cfg.Transparencia < 0.25 ? null : Sombra(Math.Min(1, 0.5 + cfg.Transparencia));
        Painel.Effect = cfg.Transparencia < 0.6 ? null : Sombra(1);
    }

    static System.Windows.Media.Effects.DropShadowEffect Sombra(double forca) => new()
    { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 1, Direction = 270, Opacity = forca, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };

    void AoEditarNome(object s, RoutedEventArgs e)
    {
        CampoNome.Text = jogo.Nome;
        BotaoNome.Visibility = Visibility.Collapsed;
        CampoNome.Visibility = Visibility.Visible;
        CampoNome.Focus();
        CampoNome.SelectAll();
    }

    void FecharNome()
    {
        CampoNome.Visibility = Visibility.Collapsed;
        BotaoNome.Visibility = Visibility.Visible;
    }

    void AoTeclarNome(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; FecharNome(); Campo.Focus(); }
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        var erro = string.IsNullOrWhiteSpace(CampoNome.Text) ? null : PedirRenomear?.Invoke(jogo.Nome, CampoNome.Text);
        FecharNome();
        Campo.Focus();
        if (erro != null) MessageBox.Show(this, erro, "HudMate");
    }

    void AoSairDoNome(object s, KeyboardFocusChangedEventArgs e) => FecharNome();

    public void Renomeado(string de, string para)
    {
        if (de != para && guardados.Remove(de, out var g)) DoJogo(para).AddRange(g.TakeLast(MaxGuardados - DoJogo(para).Count));
        if (de != para && imagens.Remove(de, out var i)) imagens[para] = i;
        if (jogo.Nome != de && jogo.Nome != para) return;
        jogo = jogo with { Nome = para };
        NomeJogo.Text = para;
        MostrarParticipa();
        MostrarPartidas("");
        MostrarGuardados();
        Carregar(para);
    }

    void AoTeclar(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers == ModifierKeys.Shift) return;
        e.Handled = true;
        Perguntar(Campo.Text);
    }

    void AoDigitar(object s, TextChangedEventArgs e)
    {
        Dica.Visibility = Campo.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        if (Campo.Text == "") tipo = "geral";
        else if (usado) RenovarPrint(); // pergunta nova começa com a tela de agora
    }

    void AoEnviar(object s, RoutedEventArgs e) => Perguntar(Campo.Text);

    /// Chamado antes de cada pergunta.
    public Action<string>? VaiPedir { get; set; }
    /// Por que ninguém está ouvindo, se for porque a conversa acabou de ser trocada. null = não é isso.
    public Func<string?>? RecadoDaConversa { get; set; }

    void Perguntar(string texto)
    {
        if (pendente != null || string.IsNullOrWhiteSpace(texto)) return;
        if (usado) RenovarPrint();
        try
        {
            var atual = ComPrint.IsChecked == true ? jogo.Print : null;
            var juntos = DoJogo(jogo.Nome);
            VaiPedir?.Invoke(jogo.Nome);
            var id = ponte.Perguntar(jogo.Nome, texto.Trim(), tipo, atual, PlantaNaTela()?.Id, Atual(AbaMapa)?.Id, [.. juntos.Where(g => g.Jpg != atual)], idDaBuild: Atual(AbaBuild)?.Id, andamento: Andou(), idDoDesenho: Atual(AbaDesenho)?.Id, imagem: ImagemDaqui is { Enviar: true } i ? i.ParaIA() : null, jogador: cfg.Chamar());
            pendente = (jogo.Nome, id, DateTime.Now);
            usado = true;
            enviados = [.. juntos];
            juntos.Clear();
            // A IA já viu: mandar de novo a cada pergunta só gastaria mais.
            imagemEnviada = ImagemDaqui is { Enviar: true } foi ? foi : null;
            if (imagemEnviada != null) { imagemEnviada.Enviar = false; if (AbaImagem.IsChecked == true) Mostrar(); }
            MostrarGuardados();
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            historico.Add(new Conversa("", texto, new Resposta { Texto = Trf($"Não consegui gravar na pasta **{ponte.Raiz}**. Confira se ela existe e se você pode gravar nela.\n\n{e.Message}") }));
            recuo = 0;
            AbaResposta.IsChecked = true;
            Mostrar();
            return;
        }
        Campo.Clear();
        tipo = "geral";
        Verificar();
    }

    void AoAcaoAndamento(object s, RoutedEventArgs e)
    {
        if (pendente is not { } p) { TextoAndamento.Text = Copiar(ponte.Convite()) ? Tr("Prompt copiado. Cole na sua IA, aberta na pasta escolhida.") : Tr("Não consegui copiar. Tente de novo."); return; }
        ponte.Cancelar(p.Jogo, p.Id);
        pendente = null;
        // Quem cancela quer perguntar de outro jeito: os prints voltam.
        var volta = DoJogo(p.Jogo);
        volta.InsertRange(0, enviados.TakeLast(MaxGuardados - volta.Count));
        if (imagemEnviada != null) { imagemEnviada.Enviar = true; if (AbaImagem.IsChecked == true) Mostrar(); }
        MostrarGuardados();
        Verificar();
    }

    public void Verificar()
    {
        if (pendente is { } p && ponte.LerResposta(p.Jogo, p.Id) is { } r)
        {
            pendente = null;
            bool guardou = true;
            try { ponte.Mesclar(p.Jogo, r); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                guardou = false;
                r.Texto += Tr("\n\nNão consegui mexer na sua lista de tarefas, porque o arquivo estava em uso. Ficou de fora:") + string.Concat((r.Tarefas ?? []).Concat((r.TarefasConcluidas ?? []).Select(t => Trf($"{t} (pronta)"))).Select(t => "\n- " + t));
            }
            if (p.Jogo == jogo.Nome)
            {
                if (r.PareceNovaPartida) AbrirPartidas(true, Tr("Parece que você recomeçou o jogo. Quer guardar a partida anterior e começar outra?"), nova: true);
                else MostrarPartidas("");
                historico.Add(new Conversa(p.Id, ponte.TextoDaPergunta(p.Jogo, p.Id), r));
                recuo = andar = 0;
                esboco = null;
                montando = true;
                MontarSugestoes();
                (r.Veredito != null || r.Solucao != null || r.PedirTelas is { Count: > 0 } || !guardou ? AbaResposta : r.Planta is { Valida: true } ? AbaPlanta : r.Build is { Valida: true } ? AbaBuild : r.Mapa is { Valido: true } ? AbaMapa : r.Desenho is { Valido: true } ? AbaDesenho : r.Codigo is { Linhas.Count: > 0 } ? AbaResposta : r.Passos is { Count: > 0 } ? AbaPassos : r.Tarefas is { Count: > 0 } ? AbaTarefas : AbaResposta).IsChecked = true;
                Mostrar();
            }
            if (modo == Modo.Oculto) RespostaEscondida?.Invoke(p.Jogo, r.Aviso);
        }
        relogio.IsEnabled = modo != Modo.Oculto || pendente != null;
        if (modo != Modo.Aberto) return;

        ContarComentarios();
        MostrarSituacao();
        var estado = ponte.Estado(pendente?.Id);
        PontoEstado.Fill = (Brush)FindResource(estado is EstadoIA.Desconectada or EstadoIA.Parada ? "Alerta" : "Acento");
        TextoEstado.Text = estado switch
        {
            EstadoIA.Lendo => Trf($"{SuaIA} está respondendo"),
            EstadoIA.Ouvindo => Trf($"{SuaIA} está ouvindo"),
            EstadoIA.Parada => Trf($"{SuaIA} pode ter parado"),
            _ => ""
        };
        // Sem IA, quem avisa é o quadro logo abaixo, que tem o botão: repetir aqui só confunde.
        PontoEstado.Visibility = TextoEstado.Visibility = Ver(estado != EstadoIA.Desconectada);
        Sugestoes.IsEnabled = Enviar.IsEnabled = pendente == null;
        var recadoDela = estado == EstadoIA.Desconectada ? RecadoDaConversa?.Invoke() : null;
        if (pendente is { } q)
        {
            var seg = (int)(DateTime.Now - q.Desde).TotalSeconds;
            TextoAndamento.Text = estado switch
            {
                EstadoIA.Desconectada when recadoDela != null => Tr("Pergunta salva. ") + recadoDela,
                EstadoIA.Desconectada => Tr("Pergunta salva. Abra sua IA na pasta e cole o prompt para ela responder."),
                EstadoIA.Parada => Trf($"Já são {seg / 60} min sem resposta. Veja se sua IA pede alguma permissão. Se ela fechou, abra de novo na pasta: a pergunta continua salva."),
                _ when seg > 360 => Trf($"Já são {seg / 60} min. Vale conferir se sua IA está pedindo alguma permissão."),
                _ => Trf($"Aguardando a resposta, {seg / 60}:{seg % 60:00}. Pode voltar ao jogo que eu aviso.")
            };
            AcaoAndamento.Content = Tr("Cancelar");
            Andamento.Visibility = Visibility.Visible;
        }
        else if (estado == EstadoIA.Desconectada)
        {
            if (recadoDela != null) TextoAndamento.Text = recadoDela;
            else if (TextoAndamento.Text == recadoAntes || Andamento.Visibility != Visibility.Visible || (string)AcaoAndamento.Content == Tr("Cancelar"))
                TextoAndamento.Text = Tr("Nenhuma IA ouvindo. Abra a sua na pasta e cole o prompt.");
            recadoAntes = recadoDela;
            AcaoAndamento.Content = Tr("Copiar prompt");
            Andamento.Visibility = Visibility.Visible;
        }
        else Andamento.Visibility = Visibility.Collapsed;
    }

    string? recadoAntes;

    void AoTrocarAba(object s, RoutedEventArgs e) { recuo = andar = 0; esboco = null; Mostrar(); }

    List<Conversa> Versoes(RadioButton aba) =>
        aba == AbaImagem ? [] : // é do jogador, não de uma resposta
        aba == AbaPassos ? historico.FindAll(c => c.Resposta.Passos is { Count: > 0 }) :
        aba == AbaBuild ? historico.FindAll(c => c.Resposta.Build is { Valida: true }) :
        aba == AbaPlanta ? historico.FindAll(c => c.Resposta.Planta is { Valida: true }) :
        aba == AbaDesenho ? historico.FindAll(c => c.Resposta.Desenho is { Valido: true }) :
        aba == AbaMapa ? historico.FindAll(c => c.Resposta.Mapa is { Valido: true }) : historico;

    Conversa? Atual(RadioButton aba)
    {
        var v = Versoes(aba);
        return v.Count == 0 ? null : v[^(Math.Min(aba.IsChecked == true ? recuo : 0, v.Count - 1) + 1)];
    }

    Conversa? PlantaNaTela() => Atual(AbaPlanta);

    string naTela = "";
    (string Tela, double Y) lugar = ("", 0);
    /// Do código que está na tela; Ctrl+C também chama.
    Action? copiarCodigo;

    void Mostrar()
    {
        if (Conteudo == null) return;
        Conteudo.Children.Clear();
        copiarCodigo = null;
        // Volta ao topo só quando muda o que se lê: fixar, reabrir ou marcar algo não tira a pessoa do lugar.
        var marcada = Abas.Children.OfType<RadioButton>().FirstOrDefault(a => a.IsChecked == true);
        var agora = $"{jogo.Nome}|{marcada?.Name}|{(marcada == AbaComentarios ? comentarios.Count.ToString() : marcada == null || marcada == AbaTarefas ? "" : Atual(marcada)?.Id)}|{andar}|{esboco}";
        if (agora != naTela) Rolagem.ScrollToTop();
        naTela = agora;
        var tarefas = jogo.Nome == "" ? [] : ponte.Tarefas(jogo.Nome);
        ContarTarefas(tarefas);
        // Só aparece a aba que tem algo: jogo de luta não precisa ver "Planta".
        AbaPassos.Visibility = Ver(Versoes(AbaPassos).Count > 0);
        AbaBuild.Visibility = Ver(Versoes(AbaBuild).Count > 0);
        AbaPlanta.Visibility = Ver(Versoes(AbaPlanta).Count > 0);
        AbaMapa.Visibility = Ver(Versoes(AbaMapa).Count > 0);
        AbaDesenho.Visibility = Ver(Versoes(AbaDesenho).Count > 0);
        AbaTarefas.Visibility = Ver(tarefas.Count > 0);
        AbaImagem.Visibility = Ver(ImagemDaqui != null);
        imagemAtual = null;
        mapaAtual = null;
        PainelParticipa.Visibility = Ver(AbaComentarios.IsChecked == true && modo != Modo.Fixado);
        ContarComentarios();
        if (AbaComentarios.IsChecked == true) { MostrarComentarios(); return; }

        if (AbaImagem.IsChecked == true && ImagemDaqui is { } minha) { MostrarImagem(minha); return; }
        if (AbaTarefas.IsChecked == true) { foreach (var t in modo == Modo.Fixado ? tarefas.OrderBy(t => t.Feita) : tarefas.AsEnumerable()) Conteudo.Children.Add(LinhaTarefa(t, tarefas)); return; }
        var aba = AbaPassos.IsChecked == true ? AbaPassos : AbaBuild.IsChecked == true ? AbaBuild : AbaPlanta.IsChecked == true ? AbaPlanta : AbaMapa.IsChecked == true ? AbaMapa : AbaDesenho.IsChecked == true ? AbaDesenho : AbaResposta;
        if (Atual(aba) is not { } c) { Vazio(Tr("Escreva sua dúvida ou toque em uma sugestão. Sua IA vê a tela do jogo e responde aqui.")); return; }

        if (aba == AbaMapa) { MostrarMapa(c); return; }
        if (aba == AbaDesenho) { MostrarDesenho(c.Resposta.Desenho!); return; }
        if (aba == AbaPlanta) { MostrarPlanta(c.Resposta.Planta!, c.Id); return; }
        if (aba == AbaBuild) { MostrarBuild(c); return; }
        Topo(new TextBlock { Text = c.Pergunta, FontSize = 13, Foreground = Cor("Texto2"), MaxHeight = 56, TextTrimming = TextTrimming.WordEllipsis, ToolTip = c.Pergunta.Length > 150 ? new TextBlock { Text = c.Pergunta, MaxWidth = 420 } : null }, aba);
        if (aba == AbaResposta) { if (c.Resposta.Veredito is { } ver) MostrarVeredito(ver); Rico(c.Resposta.Texto, 0); MostrarSolucao(c.Resposta); MostrarTelas(c); if (c.Resposta.Codigo is { Linhas.Count: > 0 } cod) MostrarCodigo(cod); if (c.Resposta.Tabela is { } tab) MostrarTabela(tab); return; }
        MostrarPassos(c);
    }

    static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

    /// Título à esquerda; à direita, voltar às versões anteriores quando houver mais de uma.
    void Topo(FrameworkElement titulo, RadioButton aba, params UIElement[] extras)
    {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        int total = Versoes(aba).Count;
        if (modo != Modo.Fixado && (total > 1 || extras.Length > 0))
        {
            var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, -5, -6, 0) };
            DockPanel.SetDock(nav, Dock.Right);
            if (total > 1)
            {
                int vendo = total - Math.Min(recuo, total - 1);
                nav.Children.Add(Icone("\uE76B", Tr("Versão anterior"), vendo > 1, () => { recuo++; andar = 0; esboco = null; Mostrar(); }));
                nav.Children.Add(new TextBlock { Text = Trf($"{vendo} de {total}"), FontSize = 12.5, Foreground = Cor("Texto2"), VerticalAlignment = VerticalAlignment.Center });
                nav.Children.Add(Icone("\uE76C", Tr("Versão seguinte"), vendo < total, () => { recuo--; andar = 0; esboco = null; Mostrar(); }));
            }
            foreach (var x in extras) nav.Children.Add(x);
            d.Children.Add(nav);
        }
        d.Children.Add(titulo);
        Conteudo.Children.Add(d);
    }

    Button Icone(string glifo, string nome, bool ativo, Action acao)
    {
        var b = new Button { Style = (Style)FindResource("BotaoIcone"), Content = glifo, ToolTip = nome, IsEnabled = ativo };
        System.Windows.Automation.AutomationProperties.SetName(b, nome);
        b.Click += (_, _) => acao();
        return b;
    }

    void MostrarPlanta(Planta inteira, string id)
    {
        var titulo = new TextBlock { FontSize = 15, Foreground = Cor("Texto") };
        titulo.Inlines.Add(new Run(inteira.Titulo ?? Tr("Planta")) { FontWeight = FontWeights.SemiBold });
        titulo.Inlines.Add(new Run($"  {inteira.Tamanho}") { Foreground = Cor("Texto2") });
        Topo(titulo, AbaPlanta, Icone(antesDeAmpliar == null ? "\uE740" : "\uE73F", antesDeAmpliar == null ? Tr("Ampliar") : Tr("Voltar ao tamanho normal"), true, Ampliar));

        var niveis = inteira.Niveis();
        bool montar = inteira.Montavel && montando;
        if (niveis.Count > 1 && !(montar && modo == Modo.Fixado))
        {
            var linha = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            for (int i = inteira.Montavel ? -1 : 0; i < niveis.Count; i++)
            {
                int n = i;
                var b = new RadioButton { Style = (Style)FindResource("Aba"), Content = i < 0 ? Tr("Montar") : niveis[i].Nome, IsChecked = i == (montar ? -1 : andar), GroupName = "andar" };
                b.Click += (_, _) => { montando = n < 0; andar = Math.Max(0, n); Mostrar(); };
                linha.Children.Add(b);
            }
            Conteudo.Children.Add(linha);
        }
        int nivel = Math.Min(andar, niveis.Count - 1);
        var planta = niveis[nivel].Planta;
        if (montar) { desenhoAtual = null; MostrarMontagem(inteira, id); if (modo == Modo.Fixado) return; Avisos(inteira, planta); return; }
        var areas = planta.Areas ?? [];
        if (vista is not { } v || v.De != inteira || v.Andar != nivel) vista = v = (inteira, nivel, new Lente(planta.Quadro.Width, planta.Quadro.Height));
        var desenho = new DesenhoPlanta(planta, v.Lente);

        // Altura reservada: apontar um cômodo não pode fazer a planta pular.
        var info = new TextBlock { FontSize = 13, Foreground = Cor("Texto2"), VerticalAlignment = VerticalAlignment.Center };
        var mudar = new Button { Content = Tr("Pedir mudança"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Visibility = Visibility.Collapsed };
        DockPanel.SetDock(mudar, Dock.Right);
        var barra = new DockPanel { MinHeight = 38, Margin = new Thickness(0, 0, 0, 6), Visibility = Ver(modo != Modo.Fixado) };
        var menos = Icone("\uE71F", Tr("Afastar (Ctrl e -)"), true, () => desenho.Aproximar(false));
        var mais = Icone("\uE8A3", Tr("Aproximar (Ctrl e +, ou a roda do mouse)"), true, () => desenho.Aproximar(true));
        var tudo = Icone("\uE9A6", Tr("Ver tudo (Ctrl e 0)"), true, desenho.VerTudo);
        var lupa = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, -6, 0), Children = { menos, mais, tudo } };
        DockPanel.SetDock(lupa, Dock.Right);
        barra.Children.Add(lupa);
        barra.Children.Add(mudar);
        barra.Children.Add(info);
        Conteudo.Children.Add(barra);
        Conteudo.Children.Add(desenho);

        var legenda = new WrapPanel { Margin = new Thickness(-6, 8, 0, 0) };
        var linhas = new List<Button>();
        for (int i = 0; i < areas.Count; i++)
        {
            int n = i;
            var b = new Button { Content = $"{i + 1}. {areas[i].Nome}", FontSize = 12.5, Padding = new Thickness(6, 3, 6, 3), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Foreground = Cor("Texto2") };
            b.MouseEnter += (_, _) => desenho.Apontada = n;
            b.MouseLeave += (_, _) => desenho.Apontada = null;
            b.GotKeyboardFocus += (_, _) => { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) desenho.Apontada = n; };
            b.LostKeyboardFocus += (_, _) => desenho.Apontada = null;
            b.Click += (_, _) => { desenho.Marcada = desenho.Marcada == n ? null : n; if (desenho.Marcada != null) desenho.Trazer(n); };
            linhas.Add(b);
            legenda.Children.Add(b);
        }
        Conteudo.Children.Add(legenda);

        void Atualizar()
        {
            for (int i = 0; i < linhas.Count; i++)
            {
                bool aqui = i == (desenho.Apontada ?? desenho.Marcada);
                linhas[i].BorderBrush = aqui ? Cor("Acento") : Brushes.Transparent;
                linhas[i].Foreground = Cor(aqui ? "Texto" : "Texto2");
            }
            var m = desenho.Marcada is { } x && x < areas.Count ? areas[x] : null;
            mudar.Visibility = Ver(m != null);
            menos.IsEnabled = tudo.IsEnabled = !v.Lente.Tudo;
            mais.IsEnabled = !v.Lente.NoMaximo;
            info.Text = m == null ? v.Lente.Tudo ? planta.Dica ?? Tr("Passe o mouse para ver as medidas. Clique num espaço para pedir mudança.") : Tr("Arraste para andar pela planta. Clique num espaço para pedir mudança.") : $"{m.Nome}: {planta.Medidas(m)[0]}";
            info.Foreground = Cor(m == null ? "Texto2" : "Texto");
        }
        desenho.Mudou += Atualizar;
        mudar.Click += (_, _) => { if (desenho.Marcada is { } x) Completar(Trf($"Na planta, mude {areas[x].Nome}: "), "planta"); };
        Atualizar();
        desenhoAtual = desenho;

        if (planta.Referencias is { Count: > 0 } refs)
        {
            Conteudo.Children.Add(new TextBlock { Text = Tr("Para achar o lugar"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto"), Margin = new Thickness(0, 8, 0, 2) });
            for (int i = 0; i < refs.Count; i++)
                Conteudo.Children.Add(new TextBlock { Text = $"{(char)('A' + i)}. {refs[i].Nome}: {planta.Distancia(refs[i])}", FontSize = 13, Foreground = Cor("Texto2"), Margin = new Thickness(0, 1, 0, 1) });
        }

        Avisos(inteira, planta);
    }

    void Avisos(Planta inteira, Planta planta)
    {
        var areas = planta.Areas ?? [];
        var erros = planta.Problemas();
        if (erros.Count > 0)
            Conteudo.Children.Add(new TextBlock { Text = Tr("Confira antes de construir: ") + string.Join("; ", erros.Take(5)) + (erros.Count > 5 ? Trf($"; e mais {erros.Count - 5}") : "") + ".", FontSize = 13, Foreground = Cor("Alerta"), Margin = new Thickness(0, 8, 0, 0) });
        // A regra fica à vista: é nela que a IA mais erra de um jogo para o outro.
        var regra = !string.IsNullOrWhiteSpace(inteira.ComoFunciona) ? Tr("Regra do jogo: ") + inteira.ComoFunciona.Trim()
            : inteira.Parede == null && areas.Any(a => a.Paredes) ? Tr("A IA não disse como é a parede neste jogo. Esta planta supõe que ela ocupa 1 quadrado inteiro.") : null;
        if (regra != null)
        {
            var corrigir = new Button { Content = Tr("Corrigir"), FontSize = 12.5, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Ver(modo != Modo.Fixado) };
            corrigir.Click += (_, _) => Completar(Tr("Refaça a planta. Neste jogo, a regra é: "), "planta");
            DockPanel.SetDock(corrigir, Dock.Right);
            Conteudo.Children.Add(new DockPanel { Margin = new Thickness(0, 10, 0, 0), Children = { corrigir, new TextBlock { Text = regra, FontSize = 13, Foreground = Cor("Texto2") } } });
        }
        if (!string.IsNullOrWhiteSpace(inteira.Notas)) Rico(inteira.Notas, 10);
    }

    DesenhoPlanta? desenhoAtual;
    DesenhoMapa? mapaAtual;
    /// Como na planta: o zoom sobrevive a fixar, ampliar e trocar de aba.
    (Mapa De, bool Esboco, Lente Lente)? vistaMapa;
    /// null = o app escolhe a vista que mostra mais pontos.
    bool? esboco;

    static System.Windows.Media.Imaging.BitmapSource? Imagem(string? arquivo) => arquivo == null ? null : Imagem(b => b.UriSource = new Uri(arquivo));

    static System.Windows.Media.Imaging.BitmapSource? Imagem(Action<System.Windows.Media.Imaging.BitmapImage> origem, int largura = 0)
    {
        try
        {
            var b = new System.Windows.Media.Imaging.BitmapImage();
            b.BeginInit();
            b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // não prende o arquivo
            b.DecodePixelWidth = largura;
            origem(b);
            b.EndInit();
            b.Freeze();
            return b;
        }
        catch (Exception e) when (e is System.IO.IOException or NotSupportedException or System.IO.FileFormatException) { return null; }
    }

    void MostrarDesenho(Desenho d)
    {
        Topo(new TextBlock { Text = d.Titulo ?? Tr("Desenho"), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto") }, AbaDesenho,
            Icone(antesDeAmpliar == null ? "\uE740" : "\uE73F", antesDeAmpliar == null ? Tr("Ampliar") : Tr("Voltar ao tamanho normal"), true, Ampliar));
        Conteudo.Children.Add(new DesenhoLivre(d));
        if (!string.IsNullOrWhiteSpace(d.Notas)) Rico(d.Notas, 10);
    }

    void MostrarMapa(Conversa c)
    {
        var m = c.Resposta.Mapa!;
        var img = Imagem(ponte.PrintDe(jogo.Nome, m.Print ?? c.Id));
        double? prop = img == null ? null : (double)img.PixelHeight / img.PixelWidth;
        var print = prop is { } q ? m.NoPrint(q) : new VistaMapa();
        var desenhado = m.NoEsboco(prop);
        int procurados = (m.Pontos ?? []).Count(p => !p.Referencia);
        var (lx, ly, ll, la) = m.Limite(prop ?? 1);
        var limite = new Rect(lx, ly, ll, la);
        int dentro = print.Marcas.Count(k => k.Numero > 0 && limite.Contains(k.X, k.Y));
        bool temPrint = dentro > 0, temEsboco = desenhado.Marcas.Count > 1 && desenhado.Marcas.Any(k => k.Numero > 0);

        Topo(new TextBlock { Text = m.Titulo ?? Tr("Mapa"), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto") }, AbaMapa,
            Icone(antesDeAmpliar == null ? "\uE740" : "\uE73F", antesDeAmpliar == null ? Tr("Ampliar") : Tr("Voltar ao tamanho normal"), true, Ampliar));
        if (!temPrint && !temEsboco) { Vazio(Tr("O print deste mapa foi apagado. Pergunte de novo com o mapa do jogo aberto.")); return; }
        bool usarEsboco = temEsboco && (!temPrint || (esboco ?? dentro * 2 < procurados));
        var vista = usarEsboco ? desenhado : print;
        if (vistaMapa is not { } vm || vm.De != m || vm.Esboco != usarEsboco) vistaMapa = vm = (m, usarEsboco, DesenhoMapa.NovaLente(vista, !usarEsboco, limite));
        var d = new DesenhoMapa(vista, usarEsboco ? null : img, limite, vm.Lente);
        var menos = Icone("\uE71F", Tr("Afastar (Ctrl e -)"), true, () => d.Aproximar(false));
        var mais = Icone("\uE8A3", Tr("Aproximar (Ctrl e +, ou a roda do mouse)"), true, () => d.Aproximar(true));
        var tudo = Icone("\uE9A6", Tr("Ver tudo (Ctrl e 0)"), true, d.VerTudo);
        void Lupa() { menos.IsEnabled = tudo.IsEnabled = !vm.Lente.Tudo; mais.IsEnabled = !vm.Lente.NoMaximo; }
        Lupa();
        d.Mudou += Lupa;

        if (modo != Modo.Fixado)
        {
            var lupa = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, -6, 0), Children = { menos, mais, tudo } };
            DockPanel.SetDock(lupa, Dock.Right);
            var linha = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            if (temPrint && temEsboco)
            foreach (var (nome, e) in new[] { (Tr("No seu print"), false), (Tr("Esboço"), true) })
            {
                var b = new RadioButton { Style = (Style)FindResource("Aba"), Content = nome, IsChecked = e == usarEsboco, GroupName = "vista" };
                b.Click += (_, _) => { esboco = e; Mostrar(); };
                linha.Children.Add(b);
            }
            Conteudo.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 4), Children = { lupa, linha } });
        }
        Conteudo.Children.Add(d);

        var alinhado = prop is { } q2 ? m.Alinhar(q2) : null;
        string aviso = string.IsNullOrWhiteSpace(m.Fonte) ? Tr("Posições estimadas pela sua IA. Podem não ser exatas.") : Trf($"Posições: {m.Fonte.Trim().TrimEnd('.')}.");
        if (alinhado != null && !Mapa.Serve(alinhado)) aviso += Tr(" Elas não bateram com o seu print, então use só como direção.");
        Conteudo.Children.Add(new TextBlock { Text = aviso, FontSize = 12.5, Foreground = Cor("Texto2"), Margin = new Thickness(0, 6, 0, 6) });

        var linhas = new Dictionary<PontoMapa, Button>();
        int n = 0;
        foreach (var p in (m.Pontos ?? []).Where(p => !p.Referencia))
        {
            n++;
            var marca = vista.Marcas.Find(k => k.Ponto == p);
            bool aparece = marca != null && d.Aparece(marca);
            // Fora do print, a direção ainda sai do cálculo.
            var onde = marca != null ? vista.Onde(marca) : "";
            if (!aparece && usarEsboco) onde = Tr("sem posição conhecida");
            else if (!aparece) onde = (onde == "" ? "" : onde + ", ") + Tr("fora deste print");
            var t = new TextBlock { FontSize = 13.5, LineHeight = 19 };
            t.Inlines.Add(new Run($"{n}. {p.Nome}") { FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto") });
            if (onde != "") t.Inlines.Add(new Run($"  {onde}") { Foreground = Cor("Texto2") });
            if (!string.IsNullOrWhiteSpace(p.Detalhe)) { t.Inlines.Add(new LineBreak()); t.Inlines.Add(new Run(p.Detalhe.Trim()) { Foreground = Cor("Texto2") }); }
            var b = new Button { Content = t, HorizontalContentAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(-8, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(b, $"{n}. {p.Nome}");
            linhas[p] = b;
            if (marca != null)
            {
                b.MouseEnter += (_, _) => d.Apontada = marca;
                b.MouseLeave += (_, _) => d.Apontada = null;
                b.GotKeyboardFocus += (_, _) => { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) d.Apontada = marca; };
                b.LostKeyboardFocus += (_, _) => d.Apontada = null;
            }
            b.Click += (_, _) => Completar(Trf($"Como chego em {p.Nome}? "), "geral");
            b.ToolTip = Tr("Clique para perguntar como chegar");
            Conteudo.Children.Add(b);
        }
        d.Mudou += () => { foreach (var (p, b) in linhas) b.BorderBrush = p == (d.Apontada ?? d.Marcada)?.Ponto ? Cor("Acento") : Brushes.Transparent; };
        d.Escolheu += x => Completar(Trf($"Como chego em {x.Ponto.Nome}? "), "geral");
        mapaAtual = d;
        if (!string.IsNullOrWhiteSpace(m.Notas)) Rico(m.Notas, 10);
    }

    void MostrarCodigo(Codigo c)
    {
        var topo = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
        var dica = new TextBlock { FontSize = 12.5, Foreground = Cor("Texto2"), Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
        System.Windows.Automation.AutomationProperties.SetLiveSetting(dica, System.Windows.Automation.AutomationLiveSetting.Polite);
        int total = c.Linhas!.Count, vistas = Math.Min(total, Codigo.NaTela);
        if (total > vistas) { dica.Text = Trf($"Aparecem {vistas} de {total} linhas. Copiar leva todas."); dica.Visibility = Visibility.Visible; }
        if (modo != Modo.Fixado) // fixada, a telinha não recebe clique
        {
            var b = new Button { Content = Tr("Copiar"), ToolTip = Tr("Copiar o código inteiro (Ctrl+C)"), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            DockPanel.SetDock(b, Dock.Right);
            copiarCodigo = () =>
            {
                dica.Text = Copiar(c.ParaColar()) ? Trf($"Copiado, {total} {(total == 1 ? Tr("linha") : Tr("linhas"))}. Cole só no jogo.") : Tr("Não consegui copiar. Tente de novo.");
                dica.Visibility = Visibility.Visible;
                Campo.Focus();
            };
            b.Click += (_, _) => copiarCodigo?.Invoke();
            topo.Children.Add(b);
        }
        topo.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(c.Titulo) ? Tr("Código") : c.Titulo, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto"), VerticalAlignment = VerticalAlignment.Center });
        Conteudo.Children.Add(topo);
        Conteudo.Children.Add(dica);
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new());
        for (int i = 0; i < vistas; i++)
        {
            var linha = c.Linhas[i].Replace("\t", "    ").TrimEnd();
            int recuoDela = linha.Length - linha.TrimStart().Length;
            g.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var num = new TextBlock { Text = $"{i + 1:00}", Foreground = Cor("Texto2"), Margin = new Thickness(0, 0, 12, 0) };
            // O recuo vira margem: linha longa quebra alinhada, sem perder a estrutura.
            var t = new TextBlock { Text = linha.TrimStart(), Foreground = Cor("Texto"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(Math.Min(recuoDela, 24) * 6, 0, 0, 0) };
            foreach (var x in new[] { num, t }) { x.FontFamily = new FontFamily("Cascadia Mono, Consolas"); x.FontSize = 13; x.LineHeight = 21; Grid.SetRow(x, i); g.Children.Add(x); }
            Grid.SetColumn(t, 1);
        }
        Conteudo.Children.Add(new Border { Background = Cor("Campo"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 10), Child = g });
    }

    void MostrarTabela(Tabela t)
    {
        var linhas = t.Linhas ?? [];
        int n = Math.Min(6, Math.Max(t.Colunas?.Count ?? 0, linhas.Select(l => l.Count).DefaultIfEmpty().Max()));
        if (n == 0) return;
        if (!string.IsNullOrWhiteSpace(t.Titulo)) Conteudo.Children.Add(new TextBlock { Text = t.Titulo, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto"), Margin = new Thickness(0, 8, 0, 6) });
        var g = new Grid();
        for (int c = 0; c < n; c++) g.ColumnDefinitions.Add(new() { Width = new GridLength(c == 0 ? 1.6 : 1, GridUnitType.Star) });
        void Linha(IEnumerable<string> celulas, bool cabeca)
        {
            g.RowDefinitions.Add(new() { Height = GridLength.Auto });
            int y = g.RowDefinitions.Count - 1, c = 0;
            var risco = new Border { BorderBrush = Cor("Linha"), BorderThickness = new Thickness(0, 0, 0, cabeca ? 1.5 : 0.5) };
            Grid.SetRow(risco, y);
            Grid.SetColumnSpan(risco, n);
            g.Children.Add(risco);
            foreach (var s in celulas.Take(n))
            {
                var x = Paragrafo(s);
                x.FontSize = 13;
                x.LineHeight = 18;
                x.Margin = new Thickness(0, 6, 10, 6);
                if (cabeca) x.Foreground = Cor("Texto2");
                Grid.SetRow(x, y);
                Grid.SetColumn(x, c++);
                g.Children.Add(x);
            }
        }
        if (t.Colunas is { Count: > 0 }) Linha(t.Colunas, true);
        foreach (var l in linhas) Linha(l.Select(v => v.ToString()), false);
        Conteudo.Children.Add(g);
    }

    void ContarTarefas(List<Tarefa> t)
    {
        int n = t.Count(x => !x.Feita);
        AbaTarefas.Content = n == 0 ? Tr("Tarefas") : Trf($"Tarefas ({n})");
    }

    Brush Cor(string nome) => (Brush)FindResource(nome);
    void Vazio(string s) => Conteudo.Children.Add(new TextBlock { Text = s, FontSize = 14, Foreground = Cor("Texto2") });

    CheckBox LinhaTarefa(Tarefa t, List<Tarefa> todas)
    {
        var texto = new TextBlock { Text = t.Texto };
        void Pintar()
        {
            texto.TextDecorations = t.Feita ? TextDecorations.Strikethrough : null;
            texto.Foreground = Cor(t.Feita ? "Texto2" : "Texto");
        }
        Pintar();
        var c = new CheckBox { Content = texto, IsChecked = t.Feita, Margin = new Thickness(0, 0, 0, 10) };
        c.Click += (_, _) =>
        {
            t.Feita = c.IsChecked == true;
            Pintar();
            ponte.SalvarTarefas(jogo.Nome, todas);
            ContarTarefas(todas);
        };
        return c;
    }

    void Rico(string texto, double topo)
    {
        foreach (var linha in texto.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var l = linha.Trim();
            bool item = l.StartsWith("- ") || l.StartsWith("* ");
            var t = Paragrafo(item ? "•  " + l[2..] : l.TrimStart('#', ' '));
            t.Margin = new Thickness(item ? 6 : 0, topo, 0, item ? 5 : 9);
            topo = 0;
            Conteudo.Children.Add(t);
        }
    }

    TextBlock Paragrafo(string s)
    {
        var t = new TextBlock { FontSize = 14, LineHeight = 21, Foreground = Cor("Texto") };
        var partes = s.Split("**");
        for (int i = 0; i < partes.Length; i++)
            if (partes[i] != "") t.Inlines.Add(i % 2 == 1 ? new Bold(new Run(partes[i])) : new Run(partes[i]));
        return t;
    }

    /// Usado pelas capturas de teste.
    public void PrepararMapa(bool? comEsboco, int apontar)
    {
        esboco = comEsboco;
        Mostrar();
        if (mapaAtual != null && VistaDe(mapaAtual, apontar) is { } k) mapaAtual.Apontada = k;
    }

    static Marca? VistaDe(DesenhoMapa d, int numero) => d.Marcas.Find(k => k.Numero == numero);

    public void PrepararZoomNoMapa(int vezes) { if (mapaAtual is { } m) m.Marcada = m.Marcas.Find(k => k.Numero > 0 && m.Aparece(k)); for (int i = 0; i < vezes; i++) mapaAtual?.Aproximar(true); }

    public void PrepararPassos(int feitos) { if (Atual(AbaPassos) is { } c) for (int i = 0; i < c.Resposta.Passos!.Count; i++) cfg.Marcar(c.Id, i, i < feitos); Mostrar(); }

    public void PrepararSolucao() { if (Atual(AbaResposta) is { } c) reveladas.Add(c.Resposta); Mostrar(); }

    public void PrepararGuardados(int n) { for (int i = 0; i < n; i++) Guarda(jogo); }

    public void PrepararAjuda(bool sim) => MostrarAjuda(sim);

    public void PrepararZoom(int vezes) { for (int i = 0; i < vezes; i++) desenhoAtual?.Aproximar(true); }

    public void PrepararParticipa(bool sim) => (sim ? AbaComentarios : AbaResposta).IsChecked = true;

    public void PrepararPartidas(bool sim, bool nova = false) => AbrirPartidas(sim, "", nova);

    public void PrepararResposta(Resposta r) { historico.Add(new Conversa("", Tr("O que eu faço agora?"), r)); Preparar("resposta", false); }

    /// Só o aviso, sem tocar no que a pessoa copiou.
    public void PrepararCopia() { var antes = Copiar; Copiar = _ => true; copiarCodigo?.Invoke(); Copiar = antes; }

    public void PrepararFim() => Rolagem.ScrollToEnd();

    public void PrepararNivel(int n) { montando = false; andar = n; vista = null; Mostrar(); }

    public void Preparar(string aba, bool fixo, int? area = null)
    {
        (aba switch { "passos" => AbaPassos, "tarefas" => AbaTarefas, "planta" => AbaPlanta, "build" => AbaBuild, "mapa" => AbaMapa, "desenho" => AbaDesenho, "imagem" => AbaImagem, _ => AbaResposta }).IsChecked = true;
        MudarModo(fixo ? Modo.Fixado : Modo.Aberto);
        Verificar();
        if (area != null && desenhoAtual != null) { desenhoAtual.Marcada = area; desenhoAtual.Apontada = area; }
    }
}
