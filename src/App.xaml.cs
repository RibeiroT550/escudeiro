using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Escudeiro;

public partial class App : Application
{
    Config cfg = null!;
    Ponte? ponte;
    Overlay? overlay;
    Ajustes? ajustes;
    HwndSource? janelaAtalho;
    WF.NotifyIcon? bandeja;
    Mutex? unico;
    Window? aviso;
    Participativo? participativo;
    readonly ConversaLeve conversa;
    public App() => conversa = new(() => cfg, () => ponte);
    string dados = "";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string? Arg(string n) { int i = Array.IndexOf(e.Args, n); return i >= 0 && i + 1 < e.Args.Length ? e.Args[i + 1] : null; }
        dados = Arg("--dados") ?? Ponte.Propria(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "config.json");
        DispatcherUnhandledException += (_, x) =>
        {
            try { File.AppendAllText(Path.Combine(dados, "erros.log"), $"{DateTime.Now:s} {x.Exception}\n\n"); } catch (IOException) { }
            x.Handled = true; // um erro na telinha não pode derrubar o app no meio do jogo
        };
        cfg = Config.Abrir(dados);
        Usar(cfg.Idioma);
        Directory.CreateDirectory(dados);

        if (Arg("--amostras") is { } saida) { Amostras.Gerar(cfg.Pasta!, saida, dados); Shutdown(); return; }

        // Nome antigo de propósito: impede que o HudMate e um Escudeiro (até a 0.21) usem a mesma pasta juntos.
        unico = new Mutex(true, @"Local\Escudeiro", out bool primeiro);
        bool quieto = e.Args.Contains(Quieto);
        if (!primeiro && Arg("--dados") == null)
        {
            // Quem abriu de novo quer ver a janela: pede ao que já está rodando.
            if (!quieto && !Chamar(NomeDoChamado)) MessageBox.Show(Tr("O HudMate já está aberto. Procure o ícone perto do relógio."), "HudMate");
            Shutdown();
            return;
        }
        if (primeiro)
        {
            chamado = Atender(NomeDoChamado, () => Dispatcher.BeginInvoke(AbrirAjustes));
            Ajustes.AtualizarInicio();
        }

        janelaAtalho = new HwndSource(new HwndSourceParameters("EscudeiroAtalho") { ParentWindow = new IntPtr(-3) });
        janelaAtalho.AddHook((IntPtr _, int msg, IntPtr w, IntPtr _, ref bool tratado) =>
        {
            if (msg == 0x0312) { tratado = true; if (w == 3) overlay?.ProximaEtapa(); else if (w == 4) overlay?.MudarAba(1); else if (w == 5) overlay?.MudarAba(-1); else if (w == 2) AoGuardarPrint(); else AoAtalho(); }
            return IntPtr.Zero;
        });
        CriarBandeja();
        // Sem isto, o jogador vê o terminal fechar e outro abrir, e parece defeito.
        conversa.Trocou += () =>
        {
            aviso?.Close();
            Mostrar(CriarAvisoCurto(Tr("Comecei uma conversa nova com a sua IA, para gastar menos: o terminal antigo fechou e outro abriu. O que ela anotou do jogo continua. A próxima resposta demora um pouco mais.")), 12);
        };
        conversa.Sugerir += () =>
        {
            aviso?.Close();
            Mostrar(CriarAvisoCurto(Tr("A conversa com a sua IA já está comprida, e cada resposta gasta mais. Quando puder, comece uma nova: o que ela anotou do jogo continua na pasta.")), 12);
        };
        participativo = new Participativo(cfg, () => ponte) { Fotografar = h => overlay?.FotografarJogo(h), Quadro = h => Material.Pasta != null ? overlay?.FotografarJogo(h) : overlay?.FotografarQuadro(h), VaiPedir = conversa.Preparar };
        var material = Material.Pasta is { } pm ? new Material(pm) : null;
        participativo.Enviou += e => material?.Enviou(e);
        participativo.Travou += (jogo, motivo) =>
        {
            try { File.AppendAllText(Path.Combine(dados, "erros.log"), $"{DateTime.Now:s} {jogo}: {motivo}\n\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (overlay == null || overlay.VendoComentarios) return;
            overlay.ChamarParaAba();
            aviso?.Close();
            Mostrar(CriarAviso(jogo, motivo, Nativo.NomeAtalho(cfg.Atalho), overlay.NomeDoComentarista, overlay.Aberta, cfg), cfg.AvisoSegundos);
        };
        participativo.Comentou += (jogo, id, r, noJogo) =>
        {
            overlay?.Comentario(jogo, id, r);
            if (material != null) GuardarMaterial(material, jogo, id, r.Texto, noJogo);
            if (!noJogo || overlay?.VendoComentarios != false) return; // já apareceu na aba
            aviso?.Close();
            Mostrar(CriarAviso(jogo, r.Texto, Nativo.NomeAtalho(cfg.Atalho), overlay.NomeDoComentarista, overlay.Aberta, cfg), cfg.AvisoSegundos);
        };
        var ritmo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        ritmo.Tick += (_, _) => participativo.Passo(5, overlay?.Esperando == true);
        ritmo.Start();
        // A IA espera esta resposta com o jogador esperando a dela: por isso o passo curto.
        var conferir = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        conferir.Tick += (_, _) => ponte?.AtenderPedido();
        conferir.Start();
        if (Arg("--mudar-para") is { } novaPasta && cfg.Pasta != null && MudarPasta(cfg.Pasta) && LevarPara(novaPasta) is { } motivo) MessageBox.Show(motivo, "HudMate");
        bool pastaOk = cfg.Pasta != null && MudarPasta(cfg.Pasta);
        if (pastaOk && ponte!.RetomarPendente() is { } aberta) overlay!.Retomar(aberta);
        bool atalhoOk = Registrar(cfg.Atalho);
        // Primeira vez: se o padrão já tem dono, fica com o próximo livre em vez de pedir ao usuário.
        if (!atalhoOk && cfg.Atalho == new Config().Atalho)
            atalhoOk = new[] { "Ctrl+Alt+J", "Ctrl+Shift+G", "Ctrl+Alt+H", "F8" }.Any(MudarAtalho);
        void Limpar() { if (ponte is { } p) Task.Run(() => { p.ApagarRestos(); if (cfg.LimpezaAutomatica) LimparPrints(p); }); }
        Limpar();
        var faxina = new DispatcherTimer { Interval = TimeSpan.FromHours(3) }; // há quem deixe o PC ligado por semanas
        faxina.Tick += (_, _) => Limpar();
        faxina.Start();
        cfg.AtalhoOcupado = !atalhoOk;
        if (quieto && pastaOk && atalhoOk) return;
        AbrirAjustes();
        if (cfg.Ilegivel) MessageBox.Show(Tr("Não consegui ler suas configurações, e elas voltaram ao padrão. Escolha de novo a pasta do HudMate: seus jogos continuam nela. O arquivo antigo ficou guardado como config.json.ruim."), "HudMate");
    }

    /// Veio do início do Windows: ninguém pediu para ver nada.
    public const string Quieto = "--quieto";
    const string NomeDoChamado = @"Local\Escudeiro.Mostrar";
    EventWaitHandle? chamado;

    public static EventWaitHandle Atender(string nome, Action mostrar)
    {
        var chamado = new EventWaitHandle(false, EventResetMode.AutoReset, nome);
        ThreadPool.RegisterWaitForSingleObject(chamado, (_, _) => mostrar(), null, Timeout.Infinite, false);
        return chamado;
    }

    /// false = o que está rodando é de uma versão que não sabe atender.
    public static bool Chamar(string nome)
    {
        if (!EventWaitHandle.TryOpenExisting(nome, out var c)) return false;
        Nativo.AllowSetForegroundWindow(-1); // sem isso a janela só piscaria na barra
        using (c) return c.Set();
    }

    /// Quantos foram para a Lixeira.
    public static int LimparPrints(Ponte p)
    {
        int n = 0;
        try
        {
            foreach (var f in p.PrintsDemais(Config.DiasDosPrints, Config.MegasDosPrints * 1048576L))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                n++;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { } // tenta de novo na próxima vez
        return n;
    }

    bool Registrar(string atalho)
    {
        var h = janelaAtalho!.Handle;
        bool Pega(int id, string a) { var (mod, vk) = Nativo.LerAtalho(a); return Nativo.RegisterHotKey(h, id, mod, vk); }
        void PegarPrint(string a) => cfg.AtalhoPrint = new[] { cfg.AtalhoGuardar, Nativo.AtalhoDePrint(a) }.FirstOrDefault(p => p != null && Pega(2, p));
        Nativo.UnregisterHotKey(h, 1);
        Nativo.UnregisterHotKey(h, 2);
        if (Pega(1, atalho)) { PegarPrint(atalho); return true; }
        if (atalho != cfg.Atalho && Pega(1, cfg.Atalho)) PegarPrint(cfg.Atalho);
        return false;
    }

    bool MudarAtalhoPrint(string novo)
    {
        var h = janelaAtalho!.Handle;
        bool Pega(string a) { var (mod, vk) = Nativo.LerAtalho(a); return Nativo.RegisterHotKey(h, 2, mod, vk); }
        Nativo.UnregisterHotKey(h, 2);
        if (!Pega(novo))
        {
            if (cfg.AtalhoPrint is { } antes && !Pega(antes)) cfg.AtalhoPrint = null;
            return false;
        }
        cfg.AtalhoPrint = cfg.AtalhoGuardar = novo;
        cfg.Salvar();
        return true;
    }

    /// Só com a telinha fixada: no resto do tempo a combinação é dos outros programas. 0x4000: segurar a tecla não pula vários passos.
    void ValerProxima(bool fixada)
    {
        var h = janelaAtalho!.Handle;
        string? Valer(int id, string a) { Nativo.UnregisterHotKey(h, id); return fixada && Pega(h, id, a) ? a : null; }
        cfg.AtalhoProxima = Valer(3, cfg.AtalhoEtapa);
        cfg.AbaDepois = Valer(4, cfg.AtalhoAbaDepois);
        cfg.AbaAntes = Valer(5, cfg.AtalhoAbaAntes);
    }

    static bool Pega(IntPtr h, int id, string a)
    {
        try { var (mod, vk) = Nativo.LerAtalho(a); return Nativo.RegisterHotKey(h, id, mod | 0x4000, vk); }
        catch (FormatException) { return false; } // configuração editada à mão
    }

    /// 3 = próximo passo, 4 = próxima aba, 5 = aba anterior.
    bool MudarAtalhoFixada(int id, string novo)
    {
        var h = janelaAtalho!.Handle;
        bool fixada = (cfg.AtalhoProxima ?? cfg.AbaDepois ?? cfg.AbaAntes) != null;
        Nativo.UnregisterHotKey(h, id);
        bool livre = Pega(h, id, novo);
        Nativo.UnregisterHotKey(h, id);
        if (livre)
        {
            if (id == 3) cfg.AtalhoEtapa = novo; else if (id == 4) cfg.AtalhoAbaDepois = novo; else cfg.AtalhoAbaAntes = novo;
            cfg.Salvar();
        }
        if (fixada) ValerProxima(true);
        return livre;
    }

    bool MudarAtalho(string novo)
    {
        if (!Registrar(novo)) return false;
        cfg.Atalho = novo;
        cfg.AtalhoOcupado = false;
        cfg.Salvar();
        return true;
    }

    bool MudarPasta(string pasta)
    {
        try { ponte = new Ponte(pasta); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        if (cfg.Pasta != pasta) conversa.Esquecer();
        cfg.Pasta = pasta;
        cfg.Salvar();
        if (overlay != null) { overlay.TrocarPonte(ponte); return true; }
        overlay = new Overlay(cfg, ponte);
        overlay.PedirConfiguracao += AbrirAjustes;
        overlay.RespostaEscondida += Avisar;
        overlay.PedirRenomear = Renomear;
        overlay.SituacaoParticipa = j => participativo?.Situacao(j) ?? "";
        overlay.PedirComentario = j => participativo?.Comentar(j);
        overlay.VaiPedir = conversa.Preparar;
        overlay.RecadoDaConversa = () => conversa.Recado;
        overlay.Fixou += ValerProxima;
        overlay.VaiTrocarPartida += j => participativo?.Esquecer(j);
        return true;
    }

    /// null = deu certo; senão, o motivo para mostrar ao jogador.
    string? Renomear(string de, string para)
    {
        para = Ponte.NomeDePasta(para);
        if (para == de) return null;
        if (overlay!.Esperando) return Tr("Espere a resposta chegar para renomear.");
        try { ponte!.Renomear(de, para); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Tr("Não consegui renomear. Feche arquivos abertos desse jogo e tente de novo."); }
        cfg.Corrigir(de, para);
        cfg.Salvar();
        participativo?.Renomeado(de, para);
        conversa.Renomeado(de, para);
        overlay.Renomeado(de, para);
        return null;
    }

    /// Troca de pasta levando os jogos junto.
    string? LevarPara(string nova)
    {
        if (ponte == null) return MudarPasta(nova) ? null : Tr("Não consegui gravar nessa pasta. Escolha outra.");
        if (overlay!.Esperando) return Tr("Espere a resposta chegar para trocar de pasta.");
        try { ponte.MudarPara(nova); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Tr("Não consegui mover tudo. Feche a sua IA e tente de novo. ") + e.Message; }
        return MudarPasta(nova) ? null : Tr("Não consegui gravar nessa pasta. Escolha outra.");
    }

    void AoAtalho()
    {
        aviso?.Close();
        if (overlay == null) AbrirAjustes(); else overlay.Atalho();
    }

    void AoGuardarPrint()
    {
        if (overlay == null) { AbrirAjustes(); return; }
        aviso?.Close();
        Mostrar(CriarAvisoCurto(overlay.GuardarPrint()), 2.5);
    }

    void AbrirAjustes()
    {
        if (ajustes == null)
        {
            ajustes = new Ajustes(cfg, LevarPara, MudarAtalho, MudarAtalhoPrint, Renomear, () => ponte) { MostrarExemplo = () => { aviso?.Close(); Mostrar(CriarAviso(Tr("seu jogo"), Tr("Quatro chefes caíram e só te custaram um arranhão. Estou quase impressionado."), Nativo.NomeAtalho(cfg.Atalho), cfg.NomeEscudeiro == "" ? "HudMate" : cfg.NomeEscudeiro, cfg: cfg), cfg.AvisoSegundos); }, MudarIdioma = MudarIdioma, MudarAtalhoFixada = MudarAtalhoFixada, AbrirClaude = conversa.Comecar };
            ajustes.Closed += (_, _) => ajustes = null;
            ajustes.Show();
        }
        if (ajustes.WindowState == WindowState.Minimized) ajustes.WindowState = WindowState.Normal;
        ajustes.Activate();
    }

    /// Refaz as janelas: é raro, e assim nada fica com texto do idioma anterior.
    string? MudarIdioma(string id)
    {
        if (overlay?.Esperando == true) return Tr("Espere a resposta chegar para trocar de idioma.");
        cfg.Idioma = id;
        cfg.Salvar();
        Usar(id);
        CriarBandeja();
        if (overlay is { } antiga)
        {
            overlay = null;
            antiga.Ocultar();
            if (MudarPasta(cfg.Pasta!)) antiga.Close(); // também regrava o PROMPT.md
            else overlay = antiga;
        }
        ajustes?.Close();
        AbrirAjustes();
        return null;
    }

    void CriarBandeja()
    {
        bandeja?.Dispose();
        var menu = new WF.ContextMenuStrip();
        menu.Items.Add(Tr("Configurações"), null, (_, _) => AbrirAjustes());
        menu.Items.Add(Tr("Abrir a pasta"), null, (_, _) => { if (cfg.Pasta != null) Ajustes.AbrirNoExplorer(cfg.Pasta); });
        menu.Items.Add(Tr("Sair"), null, (_, _) => { bandeja!.Visible = false; Shutdown(); });
        bandeja = new WF.NotifyIcon { Text = $"HudMate {Apoio.Versao}", Icon = Icone(), ContextMenuStrip = menu, Visible = true };
        bandeja.DoubleClick += (_, _) => AbrirAjustes();
    }

    static System.Drawing.Icon Icone()
    {
        using var b = new System.Drawing.Bitmap(32, 32);
        using (var g = System.Drawing.Graphics.FromImage(b))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var fundo = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0xDC, 0xE9, 0x75));
            using var tinta = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0x1B, 0x1E, 0x0C), 3.5f);
            g.FillPolygon(fundo, new System.Drawing.PointF[] { new(3, 3), new(29, 3), new(29, 17), new(16, 30), new(3, 17) });
            g.DrawLine(tinta, 10, 10, 22, 10);
            g.DrawLine(tinta, 10, 16, 18, 16);
        }
        return System.Drawing.Icon.FromHandle(b.GetHicon());
    }

    /// Pop-up curto quando a resposta chega com a telinha fechada. Não rouba o foco do jogo.
    void Avisar(string jogo, string texto)
    {
        aviso?.Close();
        Mostrar(CriarAviso(jogo, texto, Nativo.NomeAtalho(cfg.Atalho), cfg: cfg), cfg.AvisoSegundos);
    }

    /// A foto espera o aviso, que ainda vai abrir, aparecer por inteiro.
    void GuardarMaterial(Material m, string jogo, string id, string texto, bool noJogo)
    {
        var frente = Nativo.GetForegroundWindow();
        var espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        espera.Tick += (_, _) =>
        {
            espera.Stop();
            var tela = noJogo && Nativo.GetForegroundWindow() == frente ? Nativo.FotografarTela(frente, aviso is { } a ? new WindowInteropHelper(a).Handle : IntPtr.Zero) : null;
            Task.Run(() =>
            {
                using var t = tela;
                try { if (m.Chegou(jogo, id, texto) is { } d && t != null) File.WriteAllBytes(Path.Combine(d, "na-tela.jpg"), Nativo.Jpeg(t, 95)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // o material nunca atrapalha a partida
            });
        };
        espera.Start();
    }

    void Mostrar(Window w, double segundos)
    {
        aviso = w;
        var h = new WindowInteropHelper(w).EnsureHandle();
        Nativo.Atravessavel(h, true);
        Nativo.ForaDaCaptura(h, true); // não pode sair no próximo print
        w.Show();
        var (t, escala) = Nativo.Monitor(Nativo.GetForegroundWindow());
        int l = (int)(w.Width * escala), m = (int)(24 * escala), x = t.R - l - m;
        // Com a telinha à vista, o aviso fica ao lado dela, não por cima.
        if (overlay?.IsVisible == true && Nativo.GetWindowRect(new WindowInteropHelper(overlay).Handle, out var o) && x < o.R && x + l > o.L && o.T < t.T + 8 * m)
            x = o.L - l - m >= t.L ? o.L - l - m : o.R + l + m <= t.R ? o.R + m : t.L + m;
        Nativo.SetWindowPos(h, Nativo.NoTopo, x, t.T + (int)(24 * escala), 0, 0, 0x0011);
        var fim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Clamp(segundos, 2, 60)) };
        fim.Tick += (_, _) => { fim.Stop(); w.Close(); };
        w.Closed += (_, _) => { fim.Stop(); if (aviso == w) aviso = null; };
        fim.Start();
    }

    public static Window CriarAviso(string jogo, string texto, string atalho, string? comentarista = null, bool aberta = false, Config? cfg = null)
    {
        cfg ??= new Config();
        var (largura, letra) = Math.Clamp(cfg.AvisoTamanho, 0, 2) switch { 0 => (400, 14.0), 1 => (520, 19.0), _ => (680, 26.0) };
        Brush C(string n) => (Brush)Current.FindResource(n);
        texto = NumaLinha(texto);
        // O comentário só existe aqui e na aba; a resposta a uma pergunta o jogador abre inteira na telinha.
        int maximo = comentarista == null ? 220 : 320;
        // Chamar o jogador pelo nome não tira espaço do que a mensagem tem a dizer.
        if (cfg.NomeJogador.Trim() is { Length: > 0 } nome && texto.Contains(nome, StringComparison.CurrentCultureIgnoreCase)) maximo += nome.Length + 2;
        if (texto.Length > maximo) texto = texto[..maximo].TrimEnd() + "...";
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = comentarista != null ? Trf($"{comentarista} em {jogo}") : Trf($"Resposta sobre {jogo}"), FontSize = Math.Max(13, letra * 0.72), FontWeight = FontWeights.SemiBold, Foreground = C("Acento") });
        p.Children.Add(new TextBlock { Text = texto, FontSize = letra, LineHeight = Math.Round(letra * 1.42), FontWeight = letra > 14 ? FontWeights.Medium : FontWeights.Normal, Foreground = C("Texto"), Margin = new Thickness(0, 5, 0, 8) });
        p.Children.Add(new TextBlock { Text = aberta ? Trf($"Fica guardado na aba {comentarista}") : comentarista != null ? Trf($"{atalho} para ver na aba e responder") : Trf($"{atalho} para ver tudo"), FontSize = 12.5, Foreground = C("Texto2") });
        return Cartao(p, largura, cfg.AvisoFundo);
    }

    /// O aviso é curto e corrido: cada item de lista vira uma frase, sem o traço solto no meio.
    public static string NumaLinha(string texto)
    {
        var s = "";
        foreach (var l in texto.Replace("**", "").Split('\n').Select(l => l.Trim()))
        {
            bool item = l.StartsWith("- ") || l.StartsWith("• ");
            var t = item ? l[2..].Trim() : l;
            if (t == "") continue;
            s += s == "" ? t : (item && !".:;!?,".Contains(s[^1]) ? "; " : " ") + t;
        }
        return s;
    }

    public static Window CriarAvisoCurto(string texto) =>
        Cartao(new TextBlock { Text = texto, FontSize = 14, LineHeight = 20, Foreground = (Brush)Current.FindResource("Texto") });

    static Window Cartao(UIElement p, double largura = 400, double opaco = 1)
    {
        Brush C(string n) => (Brush)Current.FindResource(n);
        var fundo = C("Fundo").Clone();
        fundo.Opacity = Math.Clamp(opaco, 0.2, 1);
        // Com o jogo aparecendo atrás, a sombra segura a leitura até em cena clara.
        if (opaco < 1) p.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 0, Opacity = 1 };
        return new Window
        {
            Title = Tr("HudMate: aviso"), WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
            ShowInTaskbar = false, ShowActivated = false, Width = largura, SizeToContent = SizeToContent.Height, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
            Content = new Border { Background = fundo, BorderBrush = C("Linha"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 13, 16, 13), Child = p }
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        bandeja?.Dispose();
        base.OnExit(e);
    }
}

/// Gera imagens da interface fora da tela, para conferir o visual sem atrapalhar quem está usando o PC.
static class Amostras
{
    public static void Gerar(string pasta, string saida, string dados)
    {
        Directory.CreateDirectory(saida);
        var ponte = new Ponte(pasta);
        var cfg = Config.Abrir(dados);
        var o = new Overlay(cfg, ponte) { Left = -9000, Top = 0, ShowActivated = false };
        var nome = Directory.GetDirectories(pasta).Select(Path.GetFileName).First(n => !n!.StartsWith('.'))!;
        o.Abrir(new Jogo(nome, IntPtr.Zero, Directory.GetFiles(pasta, "*.jpg", SearchOption.AllDirectories).FirstOrDefault() is { } j ? File.ReadAllBytes(j) : [1]));
        foreach (var aba in new[] { "resposta", "passos", "tarefas", "planta" }) { o.Preparar(aba, false); Foto(o.Raiz, Path.Combine(saida, aba + ".png")); }
        o.Preparar("mapa", false);
        foreach (var (e, nomeFoto) in new[] { (false, "mapa-print"), (true, "mapa-esboco") }) { o.PrepararMapa(e, 1); Foto(o.Raiz, Path.Combine(saida, nomeFoto + ".png")); }
        o.PrepararMapa(false, 0);
        o.PrepararZoomNoMapa(3);
        Foto(o.Raiz, Path.Combine(saida, "mapa-zoom.png"));
        o.Preparar("passos", false);
        o.PrepararPassos(2);
        Foto(o.Raiz, Path.Combine(saida, "passos-marcados.png"));
        (cfg.AtalhoProxima, cfg.AbaDepois, cfg.AbaAntes) = (cfg.AtalhoEtapa, cfg.AtalhoAbaDepois, cfg.AtalhoAbaAntes);
        foreach (var aba in new[] { "passos", "resposta", "planta", "mapa", "build" }) { o.Preparar(aba, true); Foto(o.Raiz, Path.Combine(saida, aba + "-fixado.png")); }
        o.Preparar("planta", false, 5);
        Foto(o.Raiz, Path.Combine(saida, "planta-area.png"));
        o.PrepararZoom(4);
        Foto(o.Raiz, Path.Combine(saida, "planta-zoom.png"));
        for (int nv = 0; nv < (ponte.Historico(nome).LastOrDefault(c => c.Resposta.Planta != null)?.Resposta.Planta?.Niveis().Count ?? 0); nv++) { o.PrepararNivel(nv); Foto(o.Raiz, Path.Combine(saida, $"nivel-{nv}.png")); o.PrepararFim(); Foto(o.Raiz, Path.Combine(saida, $"nivel-{nv}-fim.png")); }
        o.PrepararGuardados(5);
        Foto(o.Raiz, Path.Combine(saida, "guardados.png"));
        cfg.ParticipaEm.Add(nome);
        cfg.NomeEscudeiro = "Sancho";
        var teste = new Participativo(cfg, () => ponte);
        o.SituacaoParticipa = teste.Situacao;
        o.PrepararParticipa(true);
        Foto(o.Raiz, Path.Combine(saida, "participativo-vazio.png"));
        foreach (var (estilo, dito) in new[] { ("analise", Tr("A horta cobre o verão, mas o depósito enche em dois dias. O inverno é o seu maior risco.")), ("humor", Tr("Três canteiros plantados e nenhuma cerca. Os coelhos do vale agradecem o banquete.")) })
            o.Comentario(nome, ponte.Perguntar(nome, "", "participativo", null, estilo: estilo), new Resposta { Texto = dito });
        Foto(o.Raiz, Path.Combine(saida, "participativo.png"));
        o.PrepararParticipa(false);
        o.PrepararPartidas(true);
        Foto(o.Raiz, Path.Combine(saida, "partidas.png"));
        o.PrepararPartidas(true, nova: true);
        Foto(o.Raiz, Path.Combine(saida, "partidas-nova.png"));
        o.PrepararPartidas(false);
        o.PrepararAjuda(true);
        Foto(o.Raiz, Path.Combine(saida, "ajuda.png"));
        o.PrepararAjuda(false);
        if (Directory.GetFiles(pasta, "*.png", SearchOption.AllDirectories).FirstOrDefault() is { } guia && o.AbrirImagem(guia) == null)
        {
            Foto(o.Raiz, Path.Combine(saida, "imagem.png"));
            o.Preparar("imagem", true);
            Foto(o.Raiz, Path.Combine(saida, "imagem-fixada.png"));
            o.Preparar("imagem", false);
        }
        o.PrepararResposta(new Resposta { Texto = Tr("Repare no sino da capela: ele toca sempre na mesma hora. O que mais muda na vila nesse momento?"), Solucao = Tr("- Espere o sino do meio-dia.\n- A sombra da torre aponta para a pedra solta.\n- Empurre a pedra: a passagem fica atrás dela.") });
        Foto(o.Raiz, Path.Combine(saida, "pista.png"));
        o.PrepararSolucao();
        Foto(o.Raiz, Path.Combine(saida, "solucao.png"));
        o.PrepararResposta(new Resposta { Texto = Tr("Pelo print, dá para plantar mais trigo. Para dizer quanto, preciso ver o que você tem guardado."), PedirTelas = [Tr("Depósito aberto"), Tr("Lista de moradores")] });
        Foto(o.Raiz, Path.Combine(saida, "pedir-telas.png"));
        o.PrepararResposta(new Resposta { Texto = "Cole no bloco programável e clique em **Check Code**.", Passos = ["a"], Codigo = new() { Titulo = "Portas do hangar", Linhas = ["public void Main(string argument)", "{", "    var portas = new List<IMyDoor>();", "    GridTerminalSystem.GetBlocksOfType(portas);", "    foreach (var p in portas)", "        p.OpenDoor();", "}"] } });
        Foto(o.Raiz, Path.Combine(saida, "codigo.png"));
        o.PrepararCopia();
        Foto(o.Raiz, Path.Combine(saida, "codigo-copiado.png"));
        o.Preparar("tarefas", true);
        Foto(o.Raiz, Path.Combine(saida, "fixado.png"));
        o.Hide();
        var a = new Ajustes(cfg, _ => null, _ => true, _ => true, (_, _) => null, () => ponte) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false };
        a.Show();
        Foto(a.Raiz, Path.Combine(saida, "ajustes.png"));
        a.AbrirDetalhes(true);
        Foto(a.Raiz, Path.Combine(saida, "ajustes-detalhes.png"));
        a.AbrirDetalhes(false);
        a.AbrirJogos();
        Foto(a.Raiz, Path.Combine(saida, "jogos.png"));
        a.AbrirAvisos();
        Foto(a.Raiz, Path.Combine(saida, "avisos.png"));
        a.Close();
        var n = new Ajustes(new Config(), _ => null, _ => true, _ => true, (_, _) => null, () => null) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false };
        n.Show();
        Foto(n.Raiz, Path.Combine(saida, "primeira-vez.png"));
        var v = App.CriarAviso(nome, ponte.Historico(nome).LastOrDefault()?.Resposta.Texto ?? "", cfg.Atalho);
        v.Left = -9000;
        v.Show();
        Foto((FrameworkElement)v.Content, Path.Combine(saida, "aviso.png"));
        v = App.CriarAviso(nome, Tr("Três canteiros plantados e nenhuma cerca. Os coelhos do vale agradecem o banquete."), cfg.Atalho, "Sancho");
        v.Left = -9000;
        v.Show();
        Foto((FrameworkElement)v.Content, Path.Combine(saida, "aviso-participativo.png"));
        // O pior caso: a análise mais comprida, com a letra maior.
        v = App.CriarAviso(nome, Tr("A horta cobre o verão, mas o depósito enche em dois dias e o que sobra estraga no sol. Faça um segundo depósito coberto ao lado da cozinha antes do outono: a colheita grande chega junto com o frio, e ali ninguém anda à toa."), cfg.Atalho, "Sancho", cfg: new Config { AvisoTamanho = 2 });
        v.Left = -9000;
        v.Show();
        Foto((FrameworkElement)v.Content, Path.Combine(saida, "aviso-participativo-grande.png"));
    }

    static void Foto(FrameworkElement e, string arquivo)
    {
        e.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        double l = e.ActualWidth, a = e.ActualHeight;
        var d = new DrawingVisual();
        using (var c = d.RenderOpen())
        {
            // Fundo claro e movimentado: o pior caso para ler texto sobre um jogo.
            c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xE8, 0xE0, 0xC8), Color.FromRgb(0x5E, 0x86, 0x4B), 60), null, new Rect(0, 0, l + 40, a + 40));
            c.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, l, a) }, null, new Rect(20, 20, l, a));
        }
        var b = new RenderTargetBitmap((int)((l + 40) * 1.5), (int)((a + 40) * 1.5), 144, 144, PixelFormats.Pbgra32);
        b.Render(d);
        var p = new PngBitmapEncoder();
        p.Frames.Add(BitmapFrame.Create(b));
        using var f = File.Create(arquivo);
        p.Save(f);
    }
}
