using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Escudeiro;

/// Um mapa ou guia que o próprio jogador baixou e escolheu. Fica só na memória, e só vai para a IA se ele marcar.
public class ImagemDoJogador
{
    const long MaxBytes = 30L * 1024 * 1024, MaxPontos = 100_000_000;
    const int MaxLado = 4096, MaxLadoParaIA = 2560;
    static readonly Brush Fundo = Balao.Pincel(0x14, 0x17, 0x1B);

    public required BitmapSource Img { get; init; }
    public required string Nome { get; init; }
    public bool Enviar { get; set; }
    /// Zoom (1 = largura inteira) e canto à vista, em pontos da imagem. Sobrevive a fixar, ampliar e trocar de aba.
    public double Z { get; set; } = 1;
    public double X { get; set; }
    public double Y { get; set; }

    /// O arquivo veio da internet: confere tamanho e formato pelo conteúdo, não pelo nome, antes de carregar os pontos.
    public static (ImagemDoJogador? Imagem, string Erro) Ler(string arquivo)
    {
        string formato = Tr("Só consigo abrir imagens JPG e PNG. Se for de outro tipo, como WebP, abra no Paint e salve como PNG.");
        try
        {
            using var s = File.OpenRead(arquivo);
            if (s.Length > MaxBytes) return (null, Tr("Essa imagem passa de 30 MB. Salve uma versão menor e tente de novo."));
            var d = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            if (d is not (JpegBitmapDecoder or PngBitmapDecoder)) return (null, formato);
            int l = d.Frames[0].PixelWidth, a = d.Frames[0].PixelHeight;
            if ((long)l * a > MaxPontos) return (null, Tr("Essa imagem é grande demais para mostrar sobre o jogo. Salve uma versão menor e tente de novo."));
            s.Position = 0;
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad; // não prende o arquivo
            b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (l >= a && l > MaxLado) b.DecodePixelWidth = MaxLado;
            else if (a > MaxLado) b.DecodePixelHeight = MaxLado;
            b.StreamSource = s;
            b.EndInit();
            b.Freeze();
            return (new() { Img = b, Nome = Path.GetFileName(arquivo) }, "");
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException) { return (null, formato); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or OverflowException or InvalidOperationException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        { return (null, Tr("Não consegui abrir essa imagem. Confira se o arquivo existe e não está danificado.")); }
    }

    /// Redesenhada: não leva junto os dados escondidos do arquivo, como local e aparelho de uma foto.
    public byte[] ParaIA()
    {
        double e = Math.Min(1, (double)MaxLadoParaIA / Math.Max(Img.PixelWidth, Img.PixelHeight));
        int l = Math.Max(1, (int)(Img.PixelWidth * e)), a = Math.Max(1, (int)(Img.PixelHeight * e));
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen()) { dc.DrawRectangle(Fundo, null, new Rect(0, 0, l, a)); dc.DrawImage(Img, new Rect(0, 0, l, a)); }
        var r = new RenderTargetBitmap(l, a, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        var p = new JpegBitmapEncoder { QualityLevel = 88 };
        p.Frames.Add(BitmapFrame.Create(r));
        using var m = new MemoryStream();
        p.Save(m);
        return m.ToArray();
    }
}

/// Mostra a imagem na largura da telinha: a roda aproxima, arrastar anda.
public class VisaoImagem : FrameworkElement
{
    const double Passo = 1.25;
    static readonly Brush Chao = Balao.Pincel(0x14, 0x17, 0x1B);

    readonly ImagemDoJogador i;
    Point? ultimo;
    double alturaMaxima = 480;

    public event Action? Mudou;
    /// Guia comprido não estica a telinha: aparece um pedaço, e o resto vem arrastando.
    public double AlturaMaxima { get => alturaMaxima; set { value = Math.Max(120, value); if (value == alturaMaxima) return; alturaMaxima = value; InvalidateMeasure(); InvalidateVisual(); } }

    double Largura => i.Img.PixelWidth;
    double Altura => i.Img.PixelHeight;
    double Escala => ActualWidth / Largura * i.Z;
    /// O zoom em que a imagem inteira cabe.
    double Menor => ActualWidth <= 0 ? 1 : Math.Min(1, ActualHeight / (ActualWidth / Largura * Altura));
    double Maior => Math.Max(4, ActualWidth <= 0 ? 4 : 3 * Largura / ActualWidth);
    public bool Inteira => i.Z <= Menor + 0.001;
    public bool NoMaximo => i.Z >= Maior - 0.001;

    public VisaoImagem(ImagemDoJogador i)
    {
        this.i = i;
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        MouseLeftButtonDown += (_, e) => { ultimo = e.GetPosition(this); CaptureMouse(); };
        MouseMove += (_, e) => { if (ultimo is { } u) { var p = e.GetPosition(this); Arrastar(u - p); ultimo = p; } };
        MouseLeftButtonUp += (_, _) => ReleaseMouseCapture();
        LostMouseCapture += (_, _) => ultimo = null;
        MouseWheel += (_, e) => e.Handled = Rodar(e.GetPosition(this), e.Delta);
        SizeChanged += (_, _) => Redesenhar();
    }

    /// false = já inteira e afastando: a roda volta a rolar a telinha.
    public bool Rodar(Point m, int delta)
    {
        if (delta < 0 && Inteira) return false;
        Aproximar(Math.Pow(Passo, delta / 120.0), m);
        return true;
    }

    public void Aproximar(bool mais) => Aproximar(mais ? Passo : 1 / Passo, new(ActualWidth / 2, ActualHeight / 2));

    /// O ponto debaixo do mouse fica parado.
    void Aproximar(double fator, Point m)
    {
        double x = i.X + m.X / Escala, y = i.Y + m.Y / Escala;
        i.Z = Math.Clamp(i.Z * fator, Menor, Maior);
        i.X = x - m.X / Escala;
        i.Y = y - m.Y / Escala;
        Redesenhar();
    }

    public void VerTudo() { i.Z = Menor; Redesenhar(); }

    /// Um quinto da vista por toque.
    public void Mover(int x, int y) => Arrastar(new(x * ActualWidth / 5, y * ActualHeight / 5));

    public void Arrastar(Vector v) { i.X += v.X / Escala; i.Y += v.Y / Escala; Redesenhar(); }

    void Redesenhar()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        i.Z = Math.Clamp(i.Z, Menor, Maior);
        i.X = Canto(i.X, Largura, ActualWidth / Escala);
        i.Y = Canto(i.Y, Altura, ActualHeight / Escala);
        Cursor = Inteira ? Cursors.Arrow : Cursors.SizeAll;
        InvalidateVisual();
        Mudou?.Invoke();
    }

    /// Não deixa sair da borda; o que cabe com folga fica no meio.
    static double Canto(double c, double total, double vista) => vista >= total ? (total - vista) / 2 : Math.Clamp(c, 0, total - vista);

    protected override Size MeasureOverride(Size d)
    {
        double l = double.IsInfinity(d.Width) ? 440 : d.Width;
        return new Size(l, Math.Min(l / Largura * Altura, AlturaMaxima));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Chao, null, new Rect(RenderSize));
        dc.DrawImage(i.Img, new Rect(-i.X * Escala, -i.Y * Escala, Largura * Escala, Altura * Escala));
    }
}
