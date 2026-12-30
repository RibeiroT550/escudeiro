using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Escudeiro;

public partial class Ajustes : Window
{
    const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Config cfg;
    readonly Func<string, string?> levarPara;
    readonly Func<string, bool> mudarAtalho, mudarAtalhoPrint;
    readonly Func<string, string, string?> renomear;
    readonly Func<Ponte?> ponte;

    public Ajustes(Config cfg, Func<string, string?> levarPara, Func<string, bool> mudarAtalho, Func<string, bool> mudarAtalhoPrint, Func<string, string, string?> renomear, Func<Ponte?> ponte)
    {
        this.cfg = cfg;
        this.levarPara = levarPara;
        this.mudarAtalho = mudarAtalho;
        this.mudarAtalhoPrint = mudarAtalhoPrint;
        this.renomear = renomear;
        this.ponte = ponte;
        InitializeComponent();
        Traduzir(this);
        foreach (var (id, nome) in Idioma.Todos)
        {
            bool este = id == Idioma.Atual;
            var b = new Button { Content = id.ToUpper(), ToolTip = nome, FontSize = 12.5, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(4, 0, 0, 0), Style = (Style)FindResource(este ? "Principal" : typeof(Button)) };
            System.Windows.Automation.AutomationProperties.SetName(b, nome);
            b.Click += (_, _) => { if (!este && MudarIdioma?.Invoke(id) is { } motivo) MessageBox.Show(this, motivo, "HudMate"); };
            Idiomas.Children.Add(b);
        }
        MaxHeight = SystemParameters.WorkArea.Height; // tela pequena ou com zoom do Windows: rola
        TextoVersao.Text = Tr("Versão ") + Apoio.Versao;
        CampoAtalho.Text = Nativo.NomeAtalho(cfg.Atalho);
        CampoEscudeiro.Text = cfg.NomeEscudeiro;
        CampoJogador.Text = cfg.NomeJogador;
        MostrarAtalhosFixada();
        ConversaNova.IsChecked = cfg.ConversaNova;
        MostrarDicaPrint();
        AvisarUsoComum();
        bool leve = Claude.Achar() != null;
        ModoLeve.Visibility = TextoClaude.Visibility = Ver(leve);
        if (leve) TituloIA.Text = Tr("2. Conecte a sua IA (escolha um jeito)");
        using var k = Registry.CurrentUser.OpenSubKey(Chave);
        Iniciar.IsChecked = k?.GetValue("Escudeiro") != null;
        Limpeza.IsChecked = cfg.LimpezaAutomatica;
        for (int i = 0; i < 3; i++)
        {
            int t = i;
            var b = new Button { Content = new[] { Tr("Normal"), Tr("Grande"), Tr("Enorme") }[i], Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0) };
            b.Click += (_, _) => { cfg.AvisoTamanho = t; cfg.Salvar(); MostrarAvisos(); };
            Tamanhos.Children.Add(b);
        }
        var (tempo, fundo) = (cfg.AvisoSegundos, cfg.AvisoFundo); // mexer num controle grava os dois
        carregando = true;
        Tempo.Value = tempo;
        Fundo.Value = Math.Round((1 - fundo) * 100);
        carregando = false;
        MostrarAvisos();
        Atualizar();
        var ritmo = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        ritmo.Tick += (_, _) => MostrarSituacao();
        ritmo.Start();
        Closed += (_, _) => ritmo.Stop();
    }

    bool carregando;
    public Action? MostrarExemplo { get; init; }
    /// null = trocou; senão, o motivo.
    public Func<string, string?>? MudarIdioma { get; init; }
    /// Número do atalho (veja App) e a combinação.
    public Func<int, string, bool>? MudarAtalhoFixada { get; init; }
    /// null = abriu; senão, o que dizer.
    public Func<string?>? AbrirClaude { get; init; }

    void AoConversaNova(object s, RoutedEventArgs e) { cfg.ConversaNova = ConversaNova.IsChecked == true; cfg.Salvar(); }

    void MostrarAvisos()
    {
        for (int i = 0; i < 3; i++)
        {
            var b = (Button)Tamanhos.Children[i];
            bool este = i == Math.Clamp(cfg.AvisoTamanho, 0, 2);
            b.Style = (Style)FindResource(este ? "Principal" : typeof(Button));
            System.Windows.Automation.AutomationProperties.SetItemStatus(b, este ? "Escolhido" : "");
        }
        TextoTempo.Text = Trf($"{Tempo.Value:0} segundos");
        TextoFundo.Text = $"{Fundo.Value:0}%";
    }

    void AoMudarAviso(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (carregando || !IsInitialized || cfg == null) return;
        cfg.AvisoSegundos = (int)Tempo.Value;
        cfg.AvisoFundo = 1 - Fundo.Value / 100;
        cfg.Salvar();
        MostrarAvisos();
    }

    void AoExemplo(object s, RoutedEventArgs e) => MostrarExemplo?.Invoke();

    void MostrarSituacao()
    {
        var p = ponte();
        Situacao.Visibility = p == null ? Visibility.Collapsed : Visibility.Visible;
        Apresentacao.Visibility = p == null ? Visibility.Visible : Visibility.Collapsed;
        Passo1.Margin = new Thickness(0, p == null ? 22 : 4, 0, 8);
        if (p == null) return;
        var atalho = Nativo.NomeAtalho(cfg.Atalho);
        TextoSituacao.Text = cfg.AtalhoOcupado ? Trf($"{atalho} já é usado por outro programa. Escolha outro no passo 3.") : Trf($"O HudMate está ligado. No jogo, aperte {atalho}.");
        TextoSituacao.Foreground = (Brush)FindResource(cfg.AtalhoOcupado ? "Alerta" : "Texto");
        bool ia = p.Estado(null) != EstadoIA.Desconectada;
        PontoIA.Fill = (Brush)FindResource(ia ? "Acento" : "Alerta");
        TextoIA.Text = ia ? Tr("Sua IA está conectada.") : Tr("Sua IA ainda não está conectada. Siga o passo 2.");
    }

    void Atualizar()
    {
        MostrarSituacao();
        bool pronta = cfg.Pasta != null;
        CampoPasta.Text = cfg.Pasta ?? Ponte.PastaPadrao;
        Usar.Visibility = pronta ? Visibility.Collapsed : Visibility.Visible;
        Abrir.Visibility = AbaJogos.Visibility = AbaAvisos.Visibility = pronta ? Visibility.Visible : Visibility.Collapsed;
        // Um passo de cada vez: o resto só aparece depois que existe uma pasta.
        Depois.Visibility = Abrir.Visibility;
        if (Ponte.Compartilhada(CampoPasta.Text)) AvisarPasta(Tr("Esta pasta parece estar na nuvem ou na rede. Seus prints podem sair do PC, e quem grava nela pode mudar o que a sua IA executa. Prefira uma pasta só deste PC."), false);
        else AvisarPasta(pronta ? "" : Tr("Só o HudMate e a sua IA usam esta pasta. Ela será criada agora."), true);
    }

    void AvisarPasta(string s, bool ok)
    {
        AvisoPasta.Text = s;
        AvisoPasta.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible;
        AvisoPasta.Foreground = (Brush)FindResource(ok ? "Texto2" : "Alerta");
    }

    void Escolhida(string pasta)
    {
        bool tinha = cfg.Pasta != null;
        if (levarPara(pasta) is { } erro) { AvisarPasta(erro, false); return; }
        Atualizar();
        if (tinha && !Ponte.Compartilhada(pasta)) AvisarPasta(Tr("Seus jogos foram junto. Abra sua IA na pasta nova e cole o prompt de novo."), true);
    }

    void AoUsar(object s, RoutedEventArgs e) => Escolhida(Ponte.PastaPadrao);

    void AoAbrir(object s, RoutedEventArgs e) => AbrirNoExplorer(cfg.Pasta!);

    internal static void AbrirNoExplorer(string pasta) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { ArgumentList = { pasta } });

    void AoEscolher(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = Tr("Onde guardar a pasta do HudMate") };
        if (d.ShowDialog(this) == true) Escolhida(Ponte.PastaDeTrabalho(d.FolderName));
    }

    public void AbrirJogos() => AbaJogos.IsChecked = true;
    public void AbrirAvisos() => AbaAvisos.IsChecked = true;

    void AoTrocarAba(object s, RoutedEventArgs e)
    {
        if (PainelJogos == null) return;
        bool jogos = AbaJogos.IsChecked == true, avisos = AbaAvisos.IsChecked == true;
        PainelAvisos.Visibility = avisos ? Visibility.Visible : Visibility.Collapsed;
        PainelJogos.Visibility = jogos ? Visibility.Visible : Visibility.Collapsed;
        Conexao.Visibility = jogos || avisos ? Visibility.Collapsed : Visibility.Visible;
        if (jogos) ListarJogos("");
    }

    void ListarJogos(string aviso)
    {
        AvisoJogos.Text = aviso;
        ListaJogos.Children.Clear();
        var jogos = ponte()?.Jogos() ?? [];
        if (jogos.Count == 0) AvisoJogos.Text = Tr("Nenhum jogo ainda. Abra um jogo, aperte o atalho e faça a primeira pergunta.");
        foreach (var j in jogos) ListaJogos.Children.Add(Linha(j));
        TextoLimpeza.Text = Trf($"Vão para a Lixeira os prints com mais de {Config.DiasDosPrints} dias e, se passarem de {Config.MegasDosPrints} MB, os mais antigos. Respostas, plantas e tarefas ficam. Hoje os prints ocupam {jogos.Sum(j => j.BytesPrints) / 1048576.0:0.0} MB.");
    }

    internal static string Quando(DateTime d) => (DateTime.Today - d.Date).Days switch { <= 0 => Tr("hoje"), 1 => Tr("ontem"), < 30 and var n => Trf($"há {n} dias"), _ => d.ToString(Tr("dd/MM/yyyy")) };

    Border Linha(ResumoJogo j)
    {
        var nome = new TextBlock { Text = j.Nome, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Texto"), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
        var campo = new TextBox { Text = j.Nome, MaxLength = 60, Visibility = Visibility.Collapsed };
        System.Windows.Automation.AutomationProperties.SetName(campo, Tr("Novo nome de ") + j.Nome);
        var dados = new TextBlock { FontSize = 13, Foreground = (Brush)FindResource("Texto2"), Margin = new Thickness(0, 2, 0, 0),
            Text = $"{j.Perguntas} {(j.Perguntas == 1 ? Tr("pergunta") : Tr("perguntas"))}, {Quando(j.Ultima)}" + (j.Partidas > 1 ? Trf($". {j.Partidas} partidas") : "") + (j.Prints == 0 ? "" : $". {j.Prints} {(j.Prints == 1 ? Tr("print") : Tr("prints"))}, {j.BytesPrints / 1048576.0:0.0} MB") };
        var botoes = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        Button B(string t, Action a, bool ativo = true)
        {
            var b = new Button { Content = t, Margin = new Thickness(0, 0, 6, 0), IsEnabled = ativo };
            System.Windows.Automation.AutomationProperties.SetName(b, $"{t}: {j.Nome}");
            b.Click += (_, _) => a();
            botoes.Children.Add(b);
            return b;
        }
        void Editar(bool sim)
        {
            campo.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
            nome.Visibility = sim ? Visibility.Collapsed : Visibility.Visible;
            if (sim) { campo.Focus(); campo.SelectAll(); AvisoJogos.Text = Tr("Enter salva, Esc cancela. Use o nome de outro jogo da lista para juntar os dois."); }
        }
        B(Tr("Abrir pasta"), () => AbrirNoExplorer(ponte()!.PastaDoJogo(j.Nome)));
        B(Tr("Renomear"), () => Editar(true));
        B(Tr("Apagar prints"), () =>
        {
            if (MessageBox.Show(this, Trf($"Mandar {j.Prints} prints de {j.Nome} para a Lixeira? As perguntas, respostas e tarefas continuam."), "HudMate", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try
            {
                foreach (var pasta in ponte()!.PastasDePrints(j.Nome)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(pasta,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                ListarJogos(Tr("Prints na Lixeira."));
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or OperationCanceledException) { ListarJogos(Tr("Não consegui apagar os prints. Tente de novo.")); }
        }, j.Prints > 0);
        campo.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Editar(false); AvisoJogos.Text = ""; }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (string.IsNullOrWhiteSpace(campo.Text)) return;
            var erro = renomear(j.Nome, campo.Text);
            ListarJogos(erro ?? Tr("Nome salvo. O HudMate vai lembrar dele."));
        };
        return new Border { BorderBrush = (Brush)FindResource("CampoLinha"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 12, 0, 14),
            Child = new StackPanel { Children = { nome, campo, dados, botoes } } };
    }

    void Avisar(string s, bool ok) { Aviso.Text = s; Aviso.Foreground = (Brush)FindResource(ok ? "Acento" : "Alerta"); }

    void AoCopiar(object s, RoutedEventArgs e) { bool ok = Nativo.Copiar(ponte()?.Convite() ?? ""); Avisar(ok ? Tr("Copiado. Cole na sua IA.") : Tr("Não consegui copiar. Tente de novo."), ok); }

    void AoSaibaMais(object s, RoutedEventArgs e) => AbrirDetalhes(Detalhes.Visibility != Visibility.Visible);

    public void AbrirDetalhes(bool sim)
    {
        Detalhes.Visibility = Ver(sim);
        SaibaMais.Content = sim ? Tr("Mostrar menos") : Tr("Saiba mais");
    }

    bool AvisarUsoComum()
    {
        var l = new[] { cfg.Atalho, cfg.AtalhoPrint, cfg.AtalhoEtapa, cfg.AtalhoAbaDepois, cfg.AtalhoAbaAntes }.Where(a => Nativo.UsoComum(a) != null).Select(a => $"{Nativo.NomeAtalho(a!)} ({Nativo.UsoComum(a)})").ToList();
        if (l.Count == 0) return false;
        Dica(Trf($"Com o HudMate aberto, {string.Join(Tr(" e "), l)} {(l.Count == 1 ? Tr("para") : Tr("param"))} de funcionar no jogo e nos outros programas. Prefira algo como Ctrl+Alt+G ou F8."), false);
        return true;
    }

    void AoAbrirClaude(object s, RoutedEventArgs e)
    {
        if (ponte() is not { } p) return;
        p.Convite(); // regrava as instruções, caso tenham sido mexidas
        var motivo = AbrirClaude == null ? Tr("Não consegui abrir. Use Copiar prompt.") : AbrirClaude();
        AvisoLeve.Text = motivo ?? Tr("Aberto. Se ele perguntar, confie na pasta.");
        AvisoLeve.Foreground = (Brush)FindResource(motivo == null ? "Acento" : "Alerta");
    }

    /// Trocados nos testes, para não usar a internet nem abrir o navegador.
    public Func<Task<Version?>> Procurar { get; init; } = Apoio.UltimaVersao;
    public Action<string> AbrirLink { get; init; } = Apoio.Abrir;
    bool haNova;

    async void AoProcurarAtualizacao(object s, RoutedEventArgs e)
    {
        if (haNova) { IrParaVersoes(); return; }
        Atualizacao.IsEnabled = false;
        AvisoVersao.Text = Tr("Procurando...");
        var ultima = await Procurar();
        Atualizacao.IsEnabled = true;
        haNova = ultima > Version.Parse(Apoio.Versao);
        if (haNova)
        {
            AvisoVersao.Text = Trf($"Saiu a versão {ultima}. A sua é a {Apoio.Versao}.");
            AvisoVersao.Foreground = (Brush)FindResource("Acento");
            Atualizacao.Content = Tr("Abrir página para baixar");
        }
        else if (ultima != null) AvisoVersao.Text = Trf($"Você já tem a versão mais nova ({Apoio.Versao}).");
        else if (IsLoaded && IrParaVersoes()) AvisoVersao.Text = Trf($"Não consegui conferir daqui. Abri a página: a sua versão é a {Apoio.Versao}.");
    }

    bool IrParaVersoes()
    {
        try { AbrirLink(Apoio.LinkVersoes); return true; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { AvisoVersao.Text = Tr("Não consegui abrir o navegador. Procure por hudmate no GitHub."); return false; }
    }

    static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

    void AoGravarAtalho(object s, KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k is Key.Tab or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        e.Handled = true;
        var m = Keyboard.Modifiers;
        if (m == ModifierKeys.None && k is < Key.F1 or > Key.F24) { Dica(Tr("Use Ctrl, Alt ou Shift junto, ou uma tecla F."), false); return; }
        var texto = (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + k;
        bool Fixada(int id) => MudarAtalhoFixada?.Invoke(id, texto) == true;
        var todos = new (object Campo, string? Atual, Func<bool> Mudar)[]
        {
            (CampoAtalho, cfg.Atalho, () => mudarAtalho(texto)), (CampoAtalhoPrint, cfg.AtalhoPrint, () => mudarAtalhoPrint(texto)),
            (CampoAtalhoEtapa, cfg.AtalhoEtapa, () => Fixada(3)), (CampoAbaDepois, cfg.AtalhoAbaDepois, () => Fixada(4)), (CampoAbaAntes, cfg.AtalhoAbaAntes, () => Fixada(5)),
        };
        // Apertar a combinação que o próprio HudMate já usa no outro campo não é "outro programa".
        if (todos.Any(t => t.Campo != s && t.Atual == texto)) { Dica(Tr("Esse já é o outro atalho do HudMate."), false); return; }
        if (todos.First(t => t.Campo == s).Mudar()) { MostrarAtalhosFixada(); CampoAtalho.Text = Nativo.NomeAtalho(cfg.Atalho); MostrarDicaPrint(); MostrarSituacao(); if (!AvisarUsoComum()) Dica(Tr("Atalho trocado."), true); }
        else Dica(Trf($"{Nativo.NomeAtalho(texto)} já é usado por outro programa."), false);
    }

    void MostrarAtalhosFixada()
    {
        CampoAtalhoEtapa.Text = Nativo.NomeAtalho(cfg.AtalhoEtapa);
        CampoAbaDepois.Text = Nativo.NomeAtalho(cfg.AtalhoAbaDepois);
        CampoAbaAntes.Text = Nativo.NomeAtalho(cfg.AtalhoAbaAntes);
    }

    void MostrarDicaPrint() => CampoAtalhoPrint.Text = cfg.AtalhoPrint is { } a ? Nativo.NomeAtalho(a) : Tr("Escolha um");

    public void Dica(string s, bool ok) { DicaAtalho.Text = s; DicaAtalho.Foreground = (Brush)FindResource(ok ? "Acento" : "Alerta"); }

    void AoIniciar(object s, RoutedEventArgs e)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Chave);
        if (Iniciar.IsChecked == true) k.SetValue("Escudeiro", Comando($"\"{Environment.ProcessPath}\""));
        else k.DeleteValue("Escudeiro", false);
    }

    /// O comando de início, sem abrir a janela. Até a 0.10 ele não tinha o argumento.
    public static string Comando(string atual) => atual.EndsWith(" " + App.Quieto) ? atual : atual + " " + App.Quieto;

    /// Quem trocou o exe por outro com nome novo não pode ficar com o início apontando para um arquivo que sumiu.
    public static string Inicio(string atual, string exe) =>
        Comando(atual.Split('"') is [_, var alvo, ..] && !System.IO.File.Exists(alvo) ? $"\"{exe}\"" : atual);

    // O valor no Windows continua "Escudeiro": assim quem veio de antes não abre dois.
    public static void AtualizarInicio()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(Chave, true);
            if (k?.GetValue("Escudeiro") is string s && Inicio(s, Environment.ProcessPath!) is var novo && novo != s) k.SetValue("Escudeiro", novo);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException) { } // só abriria a janela junto com o Windows
    }

    void AoLimpeza(object s, RoutedEventArgs e)
    {
        cfg.LimpezaAutomatica = Limpeza.IsChecked == true;
        cfg.Salvar();
        if (!cfg.LimpezaAutomatica || ponte() is not { } p) return;
        int n = App.LimparPrints(p);
        ListarJogos(n == 0 ? Tr("Nada para limpar por enquanto.") : Trf($"{n} {(n == 1 ? Tr("print foi") : Tr("prints foram"))} para a Lixeira."));
    }

    void AoNomear(object s, TextChangedEventArgs e)
    {
        if (!IsInitialized || cfg == null) return;
        var (dela, meu) = (CampoEscudeiro.Text.Trim(), CampoJogador.Text.Trim());
        if ((s == CampoEscudeiro ? dela == cfg.NomeEscudeiro : meu == cfg.NomeJogador)) return;
        if (s == CampoEscudeiro) cfg.NomeEscudeiro = dela; else cfg.NomeJogador = meu;
        cfg.Salvar();
    }

    void AoFechar(object s, RoutedEventArgs e) => Close();
}
