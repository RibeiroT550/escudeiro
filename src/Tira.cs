using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Escudeiro;

/// Junta os últimos momentos e a tela de agora numa imagem só: qualquer IA que vê imagem entende o que aconteceu.
public static class Tira
{
    /// Lado maior. Acima disso muitas IAs reduzem a imagem, e o texto do jogo se perde.
    public const int Lado = 1568;
    const int Colunas = 3, Vao = 6;
    public const int LadoDoQuadro = (Lado - 2 * Vao) / Colunas;

    public static string Ha(double s) { int n = Math.Max(1, (int)Math.Round(s)); return n < 60 ? Trf($"{n} s antes") : n % 60 == 0 ? Trf($"{n / 60} min antes") : Trf($"{n / 60} min {n % 60} s antes"); }

    static Bitmap Abrir(byte[] jpg)
    {
        using var m = new MemoryStream(jpg);
        using var b = new Bitmap(m);
        return new Bitmap(b); // solta o fluxo
    }

    static void Desenhar(Graphics g, Image i, Rectangle r)
    {
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using var bordas = new ImageAttributes();
        bordas.SetWrapMode(WrapMode.TileFlipXY); // sem isso a borda sai clara
        g.DrawImage(i, r, 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, bordas);
    }

    /// Quadro pequeno, para guardar na memória.
    public static byte[] Reduzir(byte[] jpg)
    {
        using var b = Abrir(jpg);
        int l = Math.Min(b.Width, LadoDoQuadro);
        using var p = new Bitmap(l, Math.Max(1, b.Height * l / b.Width), PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(p)) Desenhar(g, b, new(0, 0, p.Width, p.Height));
        return Nativo.Jpeg(p);
    }

    /// Do mais antigo ao mais novo, e a tela de agora embaixo, grande.
    public static byte[] Montar(IReadOnlyList<PrintGuardado> antes, byte[] agora, DateTime hora)
    {
        using var grande = Abrir(agora);
        int linhas = (antes.Count + Colunas - 1) / Colunas;
        double forma = (double)grande.Height / grande.Width;
        int l = Math.Min(Lado, grande.Width);
        (int L, int A) Quadro() { int q = (l - (Colunas - 1) * Vao) / Colunas; return (q, Math.Max(1, (int)(q * forma))); }
        int Alto() => linhas * (Quadro().A + Vao) + (int)(l * forma);
        if (Alto() > Lado) l = Math.Max(60, (int)((double)l * Lado / Alto()));
        var (ql, qa) = Quadro();
        using var t = new Bitmap(l, Alto(), PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(t);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var letra = new Font("Segoe UI", Math.Max(9, l / 80f), FontStyle.Bold, GraphicsUnit.Pixel);
        void Nome(string s, int x, int y)
        {
            var m = g.MeasureString(s, letra);
            g.FillRectangle(Brushes.Black, x, y, m.Width + 4, m.Height + 2);
            g.DrawString(s, letra, Brushes.White, x + 2, y + 1);
        }
        for (int i = 0; i < antes.Count; i++)
        {
            using var b = Abrir(antes[i].Jpg);
            int x = i % Colunas * (ql + Vao), y = i / Colunas * (qa + Vao);
            Desenhar(g, b, new(x, y, ql, qa));
            Nome($"{i + 1}: {Ha((hora - antes[i].Quando).TotalSeconds)}", x, y);
        }
        int topo = linhas * (qa + Vao);
        Desenhar(g, grande, new(0, topo, l, t.Height - topo));
        if (antes.Count > 0) Nome(Tr("AGORA"), 0, topo);
        return Nativo.Jpeg(t);
    }
}
