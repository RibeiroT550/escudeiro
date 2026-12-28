using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Escudeiro;

/// Pontos numerados sobre o print do jogador ou, sem print que sirva, sobre um esboço em escala.
public class DesenhoMapa : FrameworkElement
{
    static readonly Brush[] Cores = [Balao.Pincel(0xDC, 0xE9, 0x75), Balao.Pincel(0xFF, 0xB1, 0x5C), Balao.Pincel(0x8F, 0xC9, 0xFF), Balao.Pincel(0xFF, 0x8A, 0x80), Balao.Pincel(0xD7, 0xA8, 0xFF)];
    static readonly Brush Escuro = Balao.Pincel(0x12, 0x14, 0x17), Ref = Balao.Pincel(0x8F, 0xD3, 0xB2), Fundo = Balao.Pincel(0x14, 0x17, 0x1B, 0x99), FundoNome = Balao.Pincel(0x14, 0x17, 0x1B, 0xC0);
    static readonly Pen Borda = Balao.Caneta(Escuro, 2), Foco = Balao.Caneta(Balao.Letra, 3), Fio = Balao.Caneta(Balao.Letra, 1.2), Grade = Balao.Caneta(Balao.Pincel(0xFF, 0xFF, 0xFF, 0x14), 1), Azul = Balao.Caneta(Balao.Pincel(0x3D, 0x9B, 0xFF), 4);
    const double Raio = 12;

    readonly VistaMapa v;
    readonly BitmapSource? img;
    readonly List<string> tipos;
    readonly Rect area;
    (double Largura, Dictionary<Marca, Point> Onde)? lugares;
    Marca? apontada, marcada;

    public Marca? Apontada { get => apontada; set { if (apontada == value) return; apontada = value; InvalidateVisual(); Mudou?.Invoke(); } }
    public Marca? Marcada { get => marcada; set { marcada = value; InvalidateVisual(); Mudou?.Invoke(); } }
    public event Action? Mudou;
    public List<Marca> Marcas => v.Marcas;

    public DesenhoMapa(VistaMapa v, BitmapSource? img, Rect? limite = null)
    {
        this.v = v;
        this.img = img;
        tipos = [.. v.Marcas.Where(m => m.Numero > 0).Select(m => m.Ponto.Tipo ?? "").Distinct()];
        area = Enquadrar(v, img == null ? null : limite);
        Cursor = Cursors.Hand;
        ClipToBounds = true;
        MouseMove += (_, e) =>
        {
            var c = e.GetPosition(this);
            Apontada = v.Marcas.Select(m => (m, d: (Pino(m) - c).Length)).Where(t => t.d < Raio + 6).OrderBy(t => t.d).Select(t => t.m).FirstOrDefault();
        };
        MouseLeave += (_, _) => Apontada = null;
        MouseLeftButtonUp += (_, _) => Marcada = Marcada == Apontada || Apontada is { Numero: 0 } ? null : Apontada;
    }

    public bool Aparece(Marca m) => area.Contains(m.X, m.Y);

    /// Só o pedaço que interessa: print ultrawide inteiro numa telinha estreita não se lê.
    static Rect Enquadrar(VistaMapa v, Rect? limite)
    {
        var pts = v.Marcas.Where(m => limite == null || (m.Numero > 0 && limite.Value.Contains(m.X, m.Y))).Select(m => new Point(m.X, m.Y)).ToList();
        if (v.Voce is { } e && (limite == null || limite.Value.Contains(e.X, e.Y))) pts.Add(new Point(e.X, e.Y));
        if (pts.Count == 0) return limite ?? new Rect(0, 0, 1, 1);
        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        double l = Math.Max(x1 - x0, y1 - y0);
        l = limite == null ? Math.Max(l * 1.24, 1e-6) : Math.Max((x1 - x0) * 1.25 + 4, 30);
        double a = limite == null ? Math.Clamp((y1 - y0) * 1.28, l * 0.6, l * 1.1) : Math.Max((y1 - y0) * 1.25 + 4, l * 0.7);
        if (limite is { } t)
        {
            l = Math.Min(l, t.Width);
            a = Math.Min(a, t.Height);
            return new Rect(Math.Clamp((x0 + x1 - l) / 2, t.X, t.Right - l), Math.Clamp((y0 + y1 - a) / 2, t.Y, t.Bottom - a), l, a);
        }
        return new Rect((x0 + x1 - l) / 2, (y0 + y1 - a) / 2, l, a);
    }

    double Q => ActualWidth / area.Width;
    Point P(double x, double y) => new((x - area.X) * Q, (y - area.Y) * Q);

    /// Pinos muito próximos se afastam; uma linha liga cada um ao lugar exato.
    Point Pino(Marca m)
    {
        if (m.Numero == 0) return P(m.X, m.Y);
        if (lugares is { } g && g.Largura == ActualWidth) return g.Onde.GetValueOrDefault(m, P(m.X, m.Y));
        var ms = v.Marcas.Where(k => k.Numero > 0 && Aparece(k)).ToList();
        var pos = ms.Select(k => P(k.X, k.Y)).ToArray();
        const double min = Raio * 2 + 3;
        for (int volta = 0; volta < 200; volta++)
        {
            bool mexeu = false;
            for (int i = 0; i < pos.Length; i++)
                for (int j = i + 1; j < pos.Length; j++)
                {
                    var d = pos[j] - pos[i];
                    if (d.Length >= min - 0.1) continue;
                    if (d.Length < 0.01) d = new Vector(Math.Cos(j), Math.Sin(j));
                    var falta = (min - Math.Min(min, (pos[j] - pos[i]).Length)) / 2;
                    d.Normalize();
                    pos[i] -= d * falta;
                    pos[j] += d * falta;
                    mexeu = true;
                }
            if (!mexeu) break;
        }
        for (int i = 0; i < pos.Length; i++) pos[i] = new Point(Math.Clamp(pos[i].X, Raio, Math.Max(Raio, ActualWidth - Raio)), Math.Clamp(pos[i].Y, Raio, Math.Max(Raio, ActualHeight - Raio)));
        lugares = (ActualWidth, ms.Select((k, i) => (k, i)).ToDictionary(t => t.k, t => pos[t.i]));
        return lugares.Value.Onde.GetValueOrDefault(m, P(m.X, m.Y));
    }

    protected override Size MeasureOverride(Size d)
    {
        double l = double.IsInfinity(d.Width) ? 440 : d.Width;
        return new Size(l, l / area.Width * area.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var tudo = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(Fundo, null, tudo);
        if (img != null) dc.DrawImage(img, new Rect(P(0, 0), new Size(100 * Q, 100 * Q * img.PixelHeight / img.PixelWidth)));
        else for (double g = 40; g < Math.Max(ActualWidth, ActualHeight); g += 40)
            {
                dc.DrawLine(Grade, new(g, 0), new(g, ActualHeight));
                dc.DrawLine(Grade, new(0, g), new(ActualWidth, g));
            }

        var ocupado = v.Marcas.Where(m => m.Numero > 0).Select(m => { var p = Pino(m); return new Rect(p.X - Raio, p.Y - Raio, Raio * 2, Raio * 2); }).ToList();
        // O nome vai para o primeiro lado livre; sem lugar, fica só na lista e no cartão.
        void Nome(string s, Point p, double afasta, Brush cor, double tam)
        {
            var t = Balao.Texto(this, s, tam, true, cor);
            foreach (var o in new Point[] { new(p.X + afasta, p.Y - t.Height / 2), new(p.X - afasta - t.Width, p.Y - t.Height / 2), new(p.X - t.Width / 2, p.Y + afasta - 2), new(p.X - t.Width / 2, p.Y - afasta - t.Height + 2) })
            {
                var r = new Rect(o.X - 3, o.Y, t.Width + 6, t.Height);
                if (!tudo.Contains(r) || ocupado.Any(k => k.IntersectsWith(r))) continue;
                ocupado.Add(r);
                dc.DrawRoundedRectangle(FundoNome, null, r, 3, 3);
                dc.DrawText(t, o);
                return;
            }
        }

        if (v.Voce is { } e)
        {
            var p = P(e.X, e.Y);
            dc.DrawEllipse(Balao.Letra, Azul, p, 6, 6);
            ocupado.Add(new Rect(p.X - 9, p.Y - 9, 18, 18));
            Nome(Tr("Você"), p, 12, Balao.Letra, 12.5);
        }
        // Sobre o print, o próprio jogo já mostra as referências.
        if (img == null) foreach (var m in v.Marcas.Where(m => m.Numero == 0)) { var p = P(m.X, m.Y); dc.DrawRectangle(Ref, null, new Rect(p.X - 4, p.Y - 4, 8, 8)); }
        var pinos = v.Marcas.Where(m => m.Numero > 0 && Aparece(m)).ToList();
        foreach (var m in pinos)
        {
            Point p = Pino(m), alvo = P(m.X, m.Y);
            if ((p - alvo).Length < 4) continue;
            dc.DrawLine(Borda, p, alvo);
            dc.DrawLine(Fio, p, alvo);
            dc.DrawEllipse(Balao.Letra, Fio, alvo, 2.5, 2.5);
        }
        foreach (var m in pinos)
        {
            var p = Pino(m);
            dc.DrawEllipse(Cores[tipos.IndexOf(m.Ponto.Tipo ?? "") % Cores.Length], m == (apontada ?? marcada) ? Foco : Borda, p, Raio, Raio);
            var t = Balao.Texto(this, $"{m.Numero}", 12.5, true, Escuro);
            dc.DrawText(t, new Point(p.X - t.Width / 2, p.Y - t.Height / 2));
        }
        foreach (var m in pinos) Nome(m.Ponto.Nome, Pino(m), Raio + 5, Balao.Letra, 12);
        if (img == null) foreach (var m in v.Marcas.Where(m => m.Numero == 0)) Nome(m.Ponto.Nome, P(m.X, m.Y), 9, Ref, 11.5);

        if (apontada is { } a && Aparece(a))
        {
            var p = Pino(a);
            var l = new List<string>();
            if (v.Onde(a) is { Length: > 0 } onde) l.Add(char.ToUpper(onde[0]) + onde[1..]);
            if (!string.IsNullOrWhiteSpace(a.Ponto.Detalhe)) l.Add(a.Ponto.Detalhe.Trim());
            Balao.Desenhar(dc, this, tudo, a.Ponto.Nome, l, p, new Rect(p, new Size()));
        }
    }
}
