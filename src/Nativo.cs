using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;

namespace Escudeiro;

public record Jogo(string Nome, IntPtr Janela, byte[]? Print);

public static class Nativo
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int processo);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore")] static extern int GetDpiForMonitor(IntPtr m, int tipo, out uint x, out uint y);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int l, int a, uint f);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint acesso, bool herda, uint pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint f, StringBuilder s, ref int n);

    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [DllImport("user32")] static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32")] static extern bool GetClipCursor(out RECT r);
    [DllImport("user32")] static extern bool ClipCursor(IntPtr r);
    [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("shell32")] static extern int SHQueryUserNotificationState(out int estado);

    // ponytail: jogo que usa um cursor transparente em vez de escondê-lo passa despercebido; resta o teclado
    public static (bool Escondido, int X, int Y) Mouse()
    {
        var c = new CURSORINFO { Size = Marshal.SizeOf<CURSORINFO>() };
        return GetCursorInfo(ref c) ? (c.Flags == 0 || (c.Flags == 1 && c.Cursor == IntPtr.Zero), c.X, c.Y) : (false, 0, 0);
    }

    /// Jogos prendem o mouse no centro da tela. Solta só se a área presa não deixa alcançar a janela.
    public static void SoltarMouse(IntPtr janela)
    {
        if (GetClipCursor(out var p) && GetWindowRect(janela, out var j) && (p.L > j.L || p.T > j.T || p.R < j.R || p.B < j.B)) ClipCursor(IntPtr.Zero);
    }

    public static bool TelaCheiaExclusiva() => SHQueryUserNotificationState(out int e) == 0 && e == 3;

    public static RECT TelaInteira(IntPtr h)
    {
        var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(MonitorFromWindow(h, 2), ref i);
        return i.Monitor;
    }

    public static void NuncaAtiva(IntPtr h) => SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() | 0x08000000 | 0x80)); // e fora do Alt+Tab

    public static readonly IntPtr NoTopo = new(-1);

    /// Deixa cliques e foco passarem direto para o jogo.
    public static void Atravessavel(IntPtr h, bool sim)
    {
        const long f = 0x20 | 0x08000000; // WS_EX_TRANSPARENT | WS_EX_NOACTIVATE
        long v = GetLong(h, -20).ToInt64();
        SetLong(h, -20, new IntPtr(sim ? v | f : v & ~f));
    }

    public static (RECT Area, double Escala) Monitor(IntPtr h)
    {
        var m = MonitorFromWindow(h, 2);
        var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(m, ref i);
        GetDpiForMonitor(m, 0, out var d, out _);
        return (i.Work, d == 0 ? 1 : d / 96.0);
    }

    public static (uint Mod, uint Vk) LerAtalho(string s)
    {
        uint mod = 0x4000; // sem repetição ao segurar
        uint vk = 0;
        foreach (var p in s.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            switch (p.ToLowerInvariant())
            {
                case "alt": mod |= 1; break;
                case "ctrl": mod |= 2; break;
                case "shift": mod |= 4; break;
                case "win": mod |= 8; break;
                default:
                    if (!Enum.TryParse<Key>(p, true, out var k)) throw new FormatException(p);
                    vk = (uint)KeyInterop.VirtualKeyFromKey(k);
                    break;
            }
        if (vk == 0) throw new FormatException(s);
        return (mod, vk);
    }

    public static Jogo JogoAtual() { var j = JanelaNaFrente(); return j with { Print = Capturar(j.Janela) }; }

    /// A imagem reduzida a 32 x 18 pontos: o bastante para saber se a cena mudou.
    public static byte[] Assinatura(byte[] jpg)
    {
        using var m = new MemoryStream(jpg);
        using var b = new Bitmap(m);
        using var p = new Bitmap(32, 18, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(p)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, 0, 0, 32, 18); }
        return [.. Enumerable.Range(0, 32 * 18).SelectMany(i => p.GetPixel(i % 32, i / 32) is var c ? new[] { c.R, c.G, c.B } : [])];
    }

    /// Média da diferença por ponto, de 0 a 255.
    public static double Diferenca(byte[] a, byte[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Average();

    public static Jogo JanelaNaFrente()
    {
        var h = GetForegroundWindow();
        GetWindowThreadProcessId(h, out var pid);
        var sb = new StringBuilder(512);
        GetWindowText(h, sb, sb.Capacity);
        return new Jogo(NomeDoJogo(Caminho(pid), sb.ToString()), h, null);
    }

    static string Caminho(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid); // consulta limitada: não lê a memória do jogo
        if (p == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024);
            int n = sb.Capacity;
            return QueryFullProcessImageName(p, 0, sb, ref n) ? sb.ToString() : "";
        }
        finally { CloseHandle(p); }
    }

    /// Precisa ser estável: é o nome da pasta com a memória do jogo.
    public static string NomeDoJogo(string exe, string titulo)
    {
        // As lojas instalam cada jogo numa pasta com o nome dele.
        foreach (var loja in new[] { @"steamapps\common", "Epic Games", "XboxGames", @"GOG Galaxy\Games", "GOG Games", "EA Games", @"Ubisoft Game Launcher\games", "Riot Games" })
        {
            int i = exe.IndexOf($@"\{loja}\", StringComparison.OrdinalIgnoreCase);
            if (i < 0) continue;
            var resto = exe[(i + loja.Length + 2)..].Split('\\');
            if (resto.Length > 1) return resto[0];
        }
        if (titulo.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase)) return "Minecraft";
        try
        {
            var produto = exe == "" ? null : FileVersionInfo.GetVersionInfo(exe).ProductName;
            // Motores e sistemas assinam o executável com o nome deles, não o do jogo.
            string[] genericos = ["Microsoft", "Unity", "Unreal", "Bootstrap", "Java", "OpenJDK", "Electron", "Godot"];
            if (!string.IsNullOrWhiteSpace(produto) && !genericos.Any(g => produto.Contains(g, StringComparison.OrdinalIgnoreCase))) return Ponte.NomeDePasta(produto);
        }
        catch (IOException) { }
        var nome = Path.GetFileNameWithoutExtension(exe);
        return Ponte.NomeDePasta(nome != "" ? nome : titulo);
    }

    [DllImport("user32", EntryPoint = "MapVirtualKeyW")] static extern uint MapVirtualKey(uint c, uint tipo);

    /// "Ctrl+OemBackslash" vira "Ctrl+\\", conforme o teclado do usuário.
    public static string NomeAtalho(string s)
    {
        int i = s.LastIndexOf('+') + 1;
        if (s[i..] is "Left" or "Right" or "Up" or "Down") return s[..i] + s[i..] switch { "Left" => "←", "Right" => "→", "Up" => "↑", _ => "↓" };
        if (!s[i..].StartsWith("Oem") || !Enum.TryParse<Key>(s[i..], out var k)) return s;
        var c = (char)(MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(k), 2) & 0x7FFF);
        return c > ' ' ? s[..i] + c : s;
    }

    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi")] static extern int DwmFlush();
    [DllImport("user32")] static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmAtributo(IntPtr h, int a, out int v, int n);

    /// Continua na tela do jogador, mas não sai em prints.
    public static void ForaDaCaptura(IntPtr h, bool sim)
    {
        SetWindowDisplayAffinity(h, sim ? 0x11u : 0);
        if (!sim) return;
        DwmFlush(); // a mudança só vale depois que o Windows redesenha
        DwmFlush();
    }

    /// null também quando outra janela cobre o jogo: o print é da tela, e sairia o que estiver por cima.
    public static byte[]? Fotografar(IntPtr h) => Fotografar(h, false);
    /// comJanelas = o jogador deixou que saia o que estiver por cima.
    public static byte[]? Fotografar(IntPtr h, bool comJanelas, int max = 2560) => ForaDaTela(h, out var j) || !comJanelas && QuemTapa(j, NaFrenteDe(h, j)) != null ? null : Capturar(h, max);

    /// O programa que está tapando o jogo; null = nenhum.
    public static string? NaFrenteDoJogo(IntPtr h)
    {
        if (ForaDaTela(h, out var j) || QuemTapa(j, NaFrenteDe(h, j)) is not { } a) return null;
        GetWindowThreadProcessId(a.Janela, out var pid);
        var sb = new StringBuilder(512);
        GetWindowText(a.Janela, sb, sb.Capacity);
        return NomeDoJogo(Caminho(pid), sb.ToString());
    }

    /// O que importa de uma janela que está na frente do jogo.
    public record struct Acima(RECT R, bool Nossa = false, bool Visivel = true, bool Minimizada = false, bool Atravessavel = false, bool Escondida = false, bool SemImagem = false, double Parte = 1, IntPtr Janela = default);

    static bool ForaDaTela(IntPtr jogo, out RECT j) { j = default; return !IsWindowVisible(jogo) || IsIconic(jogo) || !GetWindowRect(jogo, out j); }

    [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint cor, out byte alfa, out uint f);
    [StructLayout(LayoutKind.Sequential)] struct PONTO { public int X, Y; }
    [DllImport("user32")] static extern IntPtr WindowFromPoint(PONTO p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);

    /// Não sai no print: a janela se tirou da captura, como fazem os gravadores, ou é toda transparente, como a da NVIDIA.
    public static bool SemImagem(IntPtr h) => GetWindowDisplayAffinity(h, out var a) && a == 0x11 || GetLayeredWindowAttributes(h, out _, out var alfa, out var f) && (f & 2) != 0 && alfa == 0;

    /// Quanto da área em comum está mesmo tapada, de 0 a 1. Uma moldura vazada ocupa a tela inteira e não tapa quase nada: nos vãos, o Windows acha o jogo.
    public static double Parte(IntPtr jogo, RECT j, RECT r)
    {
        const int Lados = 9;
        int l = Math.Max(j.L, r.L), t = Math.Max(j.T, r.T), larg = Math.Min(j.R, r.R) - l, alt = Math.Min(j.B, r.B) - t, tapados = 0;
        if (larg <= 0 || alt <= 0) return 0;
        for (int y = 0; y < Lados; y++)
            for (int x = 0; x < Lados; x++)
                if (GetAncestor(WindowFromPoint(new() { X = l + (2 * x + 1) * larg / (2 * Lados), Y = t + (2 * y + 1) * alt / (2 * Lados) }), 2) != jogo) tapados++;
        return tapados / (double)(Lados * Lados);
    }

    static IEnumerable<Acima> NaFrenteDe(IntPtr jogo, RECT j)
    {
        for (var h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero && h != jogo; h = GetWindow(h, 2))
        {
            GetWindowThreadProcessId(h, out var pid);
            if (GetWindowRect(h, out var r))
                yield return new(r, pid == Environment.ProcessId, IsWindowVisible(h), IsIconic(h), (GetLong(h, -20).ToInt64() & 0x20) != 0, DwmAtributo(h, 14, out int escondida, 4) == 0 && escondida != 0, SemImagem(h), IsWindowVisible(h) ? Parte(jogo, j, r) : 1, h);
        }
    }

    /// As nossas não contam, nem camadas que deixam o clique passar (contador de FPS, gravador), que não têm imagem ou que o Windows esconde.
    public static Acima? QuemTapa(RECT j, IEnumerable<Acima> janelas)
    {
        double area = Math.Max(1.0, (double)(j.R - j.L) * (j.B - j.T));
        foreach (var x in janelas)
        {
            if (x.Nossa || !x.Visivel || x.Minimizada || x.Atravessavel || x.Escondida || x.SemImagem) continue;
            var r = x.R;
            double l = Math.Min(j.R, r.R) - Math.Max(j.L, r.L), a = Math.Min(j.B, r.B) - Math.Max(j.T, r.T);
            if (l > 0 && a > 0 && l * a * x.Parte / area > 0.1) return x;
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ABRIR { public int Tamanho; public uint Opcoes; public IntPtr Dono; public string? Verbo; public string Arquivo; public string? Argumentos, Pasta; public int Mostrar; public IntPtr Instancia, Lista; public string? Classe; public IntPtr Chave; public uint Tecla; public IntPtr Icone, Processo; }
    [DllImport("shell32", EntryPoint = "ShellExecuteExW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ShellExecuteEx(ref ABRIR i);
    [DllImport("kernel32")] static extern int GetProcessId(IntPtr h);

    /// Minimizado e sem ativar (7). O "minimizado" do .NET ativa a janela, e o jogo em tela cheia perde o foco.
    public static Process? AbrirSemFoco(string exe, string argumentos, string pasta)
    {
        var i = new ABRIR { Tamanho = Marshal.SizeOf<ABRIR>(), Opcoes = 0x440, Arquivo = exe, Argumentos = argumentos, Pasta = pasta, Mostrar = 7 };
        if (!ShellExecuteEx(ref i) || i.Processo == IntPtr.Zero) return null;
        try { var p = Process.GetProcessById(GetProcessId(i.Processo)); _ = p.Handle; return p; } // prende o processo: o número dele não passa para outro
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
        finally { CloseHandle(i.Processo); }
    }

    /// false = outro programa está usando a área de transferência.
    public static bool Copiar(string texto)
    {
        try { System.Windows.Clipboard.SetText(texto); return true; }
        catch (ExternalException) { return false; }
    }

    /// O que deixa de funcionar nos outros programas se o HudMate pegar essa combinação; null = nada conhecido.
    public static string? UsoComum(string? s)
    {
        if (s == null) return null;
        int i = s.LastIndexOf('+') + 1;
        var (mods, k) = (s[..i], s[i..]);
        if (mods == "Shift+" && !(k.Length > 1 && k[0] == 'F' && char.IsDigit(k[1]))) return Tr("digitar com Shift");
        if (s == "Alt+F4") return Tr("fechar janelas");
        if (mods != "Ctrl+" || k.Length != 1) return null;
        return k switch
        {
            "A" => Tr("selecionar tudo"), "C" => Tr("copiar"), "V" => Tr("colar"), "X" => Tr("recortar"), "Z" => Tr("desfazer"), "Y" => Tr("refazer"), "S" => Tr("salvar"), "F" => Tr("procurar"),
            "P" => Tr("imprimir"), "N" => Tr("abrir um novo"), "O" => Tr("abrir arquivos"), "W" => Tr("fechar abas"), "T" => Tr("abrir abas"), "R" => Tr("recarregar"), _ => Tr("um comando de vários programas"),
        };
    }

    /// O mesmo atalho com Shift (ou Alt, se já tiver Shift) guarda um print sem abrir a telinha.
    public static string? AtalhoDePrint(string s)
    {
        int i = s.LastIndexOf('+') + 1;
        var mods = s[..i];
        return !mods.Contains("Shift") ? $"{mods}Shift+{s[i..]}" : !mods.Contains("Alt") ? $"{mods}Alt+{s[i..]}" : null;
    }

    static byte[]? Capturar(IntPtr h, int max = 2560)
    {
        if (DwmGetWindowAttribute(h, 9, out var r, Marshal.SizeOf<RECT>()) != 0 && !GetWindowRect(h, out r)) return null;
        int l = r.R - r.L, a = r.B - r.T;
        if (l < 50 || a < 50) return null;
        try
        {
            using var tela = new Bitmap(l, a, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(tela)) g.CopyFromScreen(r.L, r.T, 0, 0, tela.Size);
            if (TudoPreto(tela)) return null;
            if (l <= max) return Jpeg(tela);
            using var menor = new Bitmap(max, a * max / l, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(menor))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(tela, 0, 0, menor.Width, menor.Height);
            }
            return Jpeg(menor);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or ExternalException or ArgumentException) { return null; }
    }

    // Tela cheia exclusiva costuma devolver uma imagem toda preta.
    static bool TudoPreto(Bitmap b)
    {
        for (int y = 1; y < 24; y++)
            for (int x = 1; x < 24; x++)
            {
                var c = b.GetPixel(b.Width * x / 24, b.Height * y / 24);
                if (c.R + c.G + c.B > 12) return false;
            }
        return true;
    }

    /// O monitor inteiro, com este aviso incluído. Só para o material de divulgação.
    public static Bitmap? FotografarTela(IntPtr janela, IntPtr aviso)
    {
        var r = System.Windows.Forms.Screen.FromHandle(janela).Bounds;
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        if (aviso != IntPtr.Zero) { ForaDaCaptura(aviso, false); DwmFlush(); DwmFlush(); }
        try { using var g = Graphics.FromImage(b); g.CopyFromScreen(r.Left, r.Top, 0, 0, b.Size); return b; }
        catch (System.ComponentModel.Win32Exception) { b.Dispose(); return null; }
        finally { if (aviso != IntPtr.Zero) ForaDaCaptura(aviso, true); }
    }

    internal static byte[] Jpeg(Bitmap b, long qualidade = 88)
    {
        using var m = new MemoryStream();
        using var p = new EncoderParameters(1);
        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, qualidade);
        b.Save(m, ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid), p);
        return m.ToArray();
    }
}
