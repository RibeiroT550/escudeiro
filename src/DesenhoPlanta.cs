using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static Escudeiro.Balao;

namespace Escudeiro;

/// O pedaço do desenho que está à vista. X e Y são o canto de cima à esquerda, em quadrados, a partir do canto do quadro.
public class Lente(double largura, double altura)
{
    /// Até caberem uns 12 quadrados na largura: planta enorme aproxima mais que planta pequena.
    readonly double maximo = Math.Max(4, largura / 12);
    public double Z { get; private set; } = 1;
    public double X { get; private set; }
    public double Y { get; private set; }
    public bool Tudo => Z <= 1;
    public bool NoMaximo => Z >= maximo;

    /// O ponto (x, y) da planta fica parado debaixo do mouse.
    public void Aproximar(double fator, double x, double y)
    {
        var novo = Math.Clamp(Z * fator, 1, maximo);
        if (novo < 1.02) novo = 1; // arredondamento não pode deixar a planta quase inteira
        X = x - (x - X) * Z / novo;
        Y = y - (y - Y) * Z / novo;
        Z = novo;
        Limitar();
    }

    /// No centro do que está à vista.
    public void Aproximar(double fator) => Aproximar(fator, X + largura / Z / 2, Y + altura / Z / 2);

    public void Mover(double dx, double dy) { X += dx; Y += dy; Limitar(); }

    /// Anda só o necessário para a área aparecer; se ela não couber, mostra o meio dela.
    public void Trazer(double x, double y, double l, double a)
    {
        double vl = largura / Z, va = altura / Z;
        X = l > vl ? x + (l - vl) / 2 : Math.Clamp(X, x + l - vl, x);
        Y = a > va ? y + (a - va) / 2 : Math.Clamp(Y, y + a - va, y);
        Limitar();
    }

    public void VerTudo() { Z = 1; X = Y = 0; }

    void Limitar()
    {
        X = Math.Clamp(X, 0, largura - largura / Z);
        Y = Math.Clamp(Y, 0, altura - altura / Z);
    }
}

/// Desenha a planta em escala: a IA decide os cômodos e a regra do jogo, o código cuida de paredes, portas, vistas e medidas.
public class DesenhoPlanta : FrameworkElement
{
    static readonly Color[] Cores =
    [
        Color.FromRgb(0x3E, 0x5C, 0x76), Color.FromRgb(0x6B, 0x4F, 0x3A), Color.FromRgb(0x3F, 0x66, 0x50), Color.FromRgb(0x73, 0x45, 0x52),
        Color.FromRgb(0x5A, 0x5F, 0x35), Color.FromRgb(0x54, 0x4C, 0x78), Color.FromRgb(0x2F, 0x67, 0x6B), Color.FromRgb(0x7A, 0x5A, 0x24),
    ];
    static readonly Brush Parede = Pincel(0xD8, 0xDC, 0xD2), Porta = Pincel(0xDC, 0xE9, 0x75), Item = Pincel(0xF2, 0xF4, 0xEF, 0x50),
        Chao = Pincel(0x14, 0x17, 0x1B, 0x66), Veu = Pincel(0x0B, 0x0D, 0x10, 0x8C), FundoNome = Pincel(0x14, 0x17, 0x1B, 0xC0);
    static readonly Pen Grade = Caneta(Pincel(0xFF, 0xFF, 0xFF, 0x16), 1), Contorno = Caneta(Porta, 2.5),
        Limite = Tracejada(Pincel(0xFF, 0xFF, 0xFF, 0x90), 1.2), Quina = Caneta(Pincel(0x0B, 0x0D, 0x10, 0xB0), 1), Casco = Caneta(Parede, 1.6);

    public static Color CorDoTipo(int n) => Cores[Math.Max(0, n) % Cores.Length];

    const double Passo = 1.25;

    readonly Planta p;
    readonly Lente lente;
    readonly Rect quadro;
    /// Nas vistas 3D: onde cada peça aparece de verdade, atrás das outras. Sem lugar, sem nome.
    readonly Dictionary<int, Point> rotulos = [];
    /// Onde o botão desceu, e se já virou arrasto: clicar marca, arrastar só move.
    Point? desceu;
    Point ultimo;
    bool arrastando;
    int? apontada, marcada;
    string? itemApontado;
    Referencia? refApontada;
    Point? cursor;

    /// Área sob o mouse, na planta ou na legenda. O cartão de medidas a acompanha.
    public int? Apontada { get => apontada; set { if (apontada == value) return; apontada = value; cursor = null; itemApontado = null; refApontada = null; InvalidateVisual(); Mudou?.Invoke(); } }
    /// Área fixada por clique.
    public int? Marcada { get => marcada; set { marcada = value; InvalidateVisual(); Mudou?.Invoke(); } }
    public event Action? Mudou;

    double Q => ActualWidth / quadro.Width * lente.Z;
    /// O canto do que está à vista, em coordenadas da planta.
    double Ox => lente.X + quadro.X;
    double Oy => lente.Y + quadro.Y;
    public Lente Lente => lente;

    public DesenhoPlanta(Planta p, Lente lente)
    {
        this.p = p;
        this.lente = lente;
        quadro = p.Quadro;
        if (p.Ordem != null) AcharRotulos();
        Cursor = Cursors.Hand;
        ClipToBounds = true;
        MouseMove += (_, e) => Mexer(e.GetPosition(this));
        MouseLeave += (_, _) => Apontada = null;
        MouseLeftButtonDown += (_, e) => { Descer(e.GetPosition(this)); CaptureMouse(); };
        MouseLeftButtonUp += (_, e) => { Soltar(e.GetPosition(this)); ReleaseMouseCapture(); };
        LostMouseCapture += (_, _) => Largar();
        MouseWheel += (_, e) => e.Handled = Rodar(e.GetPosition(this), e.Delta);
    }

    public void Descer(Point m) => desceu = ultimo = m;

    public void Mexer(Point m)
    {
        if (desceu is not { } d || lente.Tudo || !arrastando && (m - d).Length <= 4) { Apontar(m); return; }
        arrastando = true;
        Cursor = Cursors.SizeAll;
        Apontada = null;
        lente.Mover((ultimo.X - m.X) / Q, (ultimo.Y - m.Y) / Q);
        ultimo = m;
        Redesenhar();
    }

    public void Soltar(Point m)
    {
        bool clique = desceu != null && !arrastando && new Rect(RenderSize).Contains(m);
        Largar();
        Apontar(m);
        if (clique) Marcada = Marcada == Apontada ? null : Apontada;
    }

    void Largar() { desceu = null; arrastando = false; Cursor = Cursors.Hand; }

    /// false = já inteira e afastando: a roda volta a rolar a resposta.
    public bool Rodar(Point m, int delta)
    {
        if (delta < 0 && lente.Tudo) return false;
        lente.Aproximar(Math.Pow(Passo, delta / 120.0), lente.X + m.X / Q, lente.Y + m.Y / Q);
        Redesenhar();
        Apontar(m);
        return true;
    }

    void Apontar(Point m)
    {
        if (!new Rect(RenderSize).Contains(m)) { Apontada = null; return; }
        double x = Ox + m.X / Q, y = Oy + m.Y / Q;
        Apontada = p.AreaEm(x, y);
        refApontada = apontada != null ? null : (p.Referencias ?? []).LastOrDefault(r => p.NoQuadro(r).Onde.Contains(x, y));
        cursor = m;
        itemApontado = (p.Itens ?? []).Where(t => x >= t.X && x < t.X + t.Largura && y >= t.Y && y < t.Y + t.Altura)
            .Select(t => $"{t.Nome}: {t.Largura:0.#} x {t.Altura:0.#}").FirstOrDefault();
        InvalidateVisual();
    }

    void Redesenhar() { InvalidateVisual(); Mudou?.Invoke(); }

    /// Pelos botões e pelo teclado: parte da área marcada, se houver, ou do meio.
    public void Aproximar(bool mais)
    {
        if (mais && lente.Tudo && marcada is { } n && p.Areas is { } l && n < l.Count) lente.Aproximar(Passo, l[n].X + l[n].Largura / 2 - quadro.X, l[n].Y + l[n].Altura / 2 - quadro.Y);
        else lente.Aproximar(mais ? Passo : 1 / Passo);
        Redesenhar();
    }

    public void VerTudo() { lente.VerTudo(); Redesenhar(); }

    /// Um quinto da vista por toque.
    public void Mover(int x, int y) { lente.Mover(x * quadro.Width / lente.Z / 5, y * quadro.Height / lente.Z / 5); Redesenhar(); }

    /// Escolhida pela legenda: pode estar fora do pedaço à vista.
    public void Trazer(int area) { var a = p.Areas![area]; lente.Trazer(a.X - quadro.X, a.Y - quadro.Y, a.Largura, a.Altura); Redesenhar(); }

    protected override Size MeasureOverride(Size d)
    {
        double l = double.IsInfinity(d.Width) ? 440 : d.Width;
        return new Size(l, l / quadro.Width * quadro.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double q = Q;
        double ox = Ox, oy = Oy, g = p.Grossura;
        var tudo = new Rect(0, 0, ActualWidth, ActualWidth / quadro.Width * quadro.Height);
        dc.DrawRectangle(Chao, null, tudo);

        var areas = p.Areas ?? [];
        var tipos = areas.Select(a => a.Tipo ?? a.Nome).Distinct().ToList();
        Rect E(double x, double y, double l, double a) => new((x - ox) * q, (y - oy) * q, Math.Max(0, l) * q, Math.Max(0, a) * q);
        Rect R(Area a) => E(a.X, a.Y, a.Largura, a.Altura);
        SolidColorBrush Tinta(Area a, double opaco) => new(Planta.LerCor(a.Volume?.Cor) ?? CorDoTipo(tipos.IndexOf(a.Tipo ?? a.Nome))) { Opacity = opaco };

        var refs = (p.Referencias ?? []).Select(r => (r, p.NoQuadro(r))).ToList();
        foreach (var (r, (onde, longe)) in refs)
        {
            var c = CorDe(r);
            dc.DrawRectangle(Hachura(c), longe ? Tracejada(Pincel(c.R, c.G, c.B), 1.5) : Caneta(Pincel(c.R, c.G, c.B), 1.5), E(onde.X, onde.Y, onde.Width, onde.Height));
        }
        // Onde a construção começa e termina, quando o desenho mostra também o que está em volta.
        if (refs.Count > 0 && p.Ordem == null) dc.DrawRectangle(null, Limite, E(0, 0, p.Largura, p.Altura));

        if (p.Ordem is { } ordem)
            foreach (var a in ordem.Select(i => areas[i])) dc.DrawRectangle(Tinta(a, a.Volume!.Oco ? 0.25 : 1), a.Volume.Oco ? Casco : Quina, R(a));
        else foreach (var a in areas) dc.DrawRectangle(Tinta(a, a.Paredes ? 0.92 : 0.6), null, R(a));
        if (q >= 5)
        {
            for (double x = Math.Ceiling(ox); (x - ox) * q < tudo.Width; x++) dc.DrawLine(Grade, new((x - ox) * q, 0), new((x - ox) * q, tudo.Height));
            for (double y = Math.Ceiling(oy); (y - oy) * q < tudo.Height; y++) dc.DrawLine(Grade, new(0, (y - oy) * q), new(tudo.Width, (y - oy) * q));
        }
        // Parede que não ocupa quadrado vira um risco na linha da grade, em vez de comer espaço da sala.
        bool fina = g * q < 2;
        double traco = Math.Clamp(q * 0.16, 2, 5);
        var risco = Caneta(Parede, traco);
        foreach (var a in areas.Where(a => a.Paredes))
        {
            var r = R(a);
            if (fina) { dc.DrawRectangle(null, risco, r); continue; }
            var dentro = new Rect(r.X + g * q, r.Y + g * q, Math.Max(0, r.Width - 2 * g * q), Math.Max(0, r.Height - 2 * g * q));
            dc.DrawGeometry(Parede, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(r), new RectangleGeometry(dentro)));
        }
        foreach (var i in p.Itens ?? [])
        {
            var r = R(i);
            dc.DrawRoundedRectangle(Item, null, r, 2, 2);
            var t = Texto(i.Nome, 10);
            if (t.Width < r.Width - 2 && t.Height < r.Height) dc.DrawText(t, Centro(r, t));
        }
        foreach (var d in p.Portas ?? [])
        {
            if (g >= 1) { var k = Planta.Quadrados(d); dc.DrawRectangle(Porta, null, E(k.X, k.Y, k.Width, k.Height)); continue; }
            var (a, b) = p.Trecho(d);
            dc.DrawLine(Caneta(Porta, Math.Max(traco, g * q) + 2), new((a.X - ox) * q, (a.Y - oy) * q), new((b.X - ox) * q, (b.Y - oy) * q));
        }

        var foco = apontada ?? marcada;
        if (foco is { } f && f < areas.Count)
        {
            dc.DrawGeometry(Veu, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(tudo), new RectangleGeometry(R(areas[f]))));
            dc.DrawRectangle(null, Contorno, R(areas[f]));
        }
        for (int n = 0; n < areas.Count; n++)
        {
            var r = R(areas[n]);
            double borda = areas[n].Paredes ? Math.Max(2 * g * q, 4) : 0;
            Point? meio = null;
            if (p.Ordem != null)
            {
                if (!rotulos.TryGetValue(n, out var m)) continue;
                if (m != new Point(areas[n].X + areas[n].Largura / 2, areas[n].Y + areas[n].Altura / 2)) meio = new((m.X - ox) * q, (m.Y - oy) * q);
            }
            // Aproximada, o nome fica no meio do pedaço que dá para ver.
            r.Intersect(tudo);
            if (r.IsEmpty || !lente.Tudo && (r.Width < 14 || r.Height < 14)) continue;
            var t = Texto($"{n + 1}. {areas[n].Nome}", 12);
            if (meio != null || t.Width > r.Width - borda - 4 || t.Height > r.Height - borda) t = Texto($"{n + 1}", 12);
            var o = meio is { } k ? new Point(k.X - t.Width / 2, k.Y - t.Height / 2)
                : p.Ordem != null ? Centro(r, t) : LugarDoNome(r, new(t.Width + 8, t.Height + 2), borda / 2 + 3, (p.Itens ?? []).Select(R)) + new Vector(4, 1);
            // Fundo próprio: o nome continua legível sobre itens e grade.
            dc.DrawRoundedRectangle(FundoNome, null, new Rect(o.X - 4, o.Y - 1, t.Width + 8, t.Height + 2), 3, 3);
            dc.DrawText(t, o);
        }
        for (int n = 0; n < refs.Count; n++)
        {
            var o = refs[n].Item2.Onde;
            var r = Rect.Intersect(E(o.X, o.Y, o.Width, o.Height), tudo);
            if (r.IsEmpty) continue;
            var t = Texto($"{(char)('A' + n)}. {refs[n].r.Nome}", 12);
            if (t.Width > r.Width - 8) t = Texto($"{(char)('A' + n)}", 12);
            var c = Centro(r, t);
            // Perto da borda, o nome não pode sair do desenho.
            c = new(Math.Clamp(c.X, 5, Math.Max(5, tudo.Width - t.Width - 5)), Math.Clamp(c.Y, 2, Math.Max(2, tudo.Height - t.Height - 2)));
            // Referência embaixo da construção: a área que está por cima tem a vez.
            if (p.AreaEm(ox + (c.X + t.Width / 2) / q, oy + (c.Y + t.Height / 2) / q) != null) continue;
            dc.DrawRoundedRectangle(FundoNome, null, new Rect(c.X - 4, c.Y - 1, t.Width + 8, t.Height + 2), 3, 3);
            dc.DrawText(t, c);
        }
        if (refApontada is { } ra)
        {
            var o = p.NoQuadro(ra).Onde;
            var frase = p.Distancia(ra);
            Balao.Desenhar(dc, this, tudo, ra.Nome, string.IsNullOrWhiteSpace(ra.Detalhe) ? [Frase(frase)] : [Frase(frase), ra.Detalhe.Trim()], cursor, E(o.X, o.Y, o.Width, o.Height));
        }
        if (apontada is { } ap && ap < areas.Count) Cartao(dc, tudo, areas[ap], R(areas[ap]));
    }

    /// No meio, se couber sem tapar um item; senão em cima ou embaixo. Sem lugar livre, onde tapar menos.
    public static Point LugarDoNome(Rect area, Size nome, double folga, IEnumerable<Rect> itens)
    {
        double x = area.X + (area.Width - nome.Width) / 2, meio = area.Y + (area.Height - nome.Height) / 2;
        double alto = Math.Min(meio, area.Y + folga), baixo = Math.Max(meio, area.Bottom - folga - nome.Height);
        var l = itens.ToList();
        double Tapa(double y) => l.Sum(i => { var c = Rect.Intersect(i, new(new(x, y), nome)); return c.IsEmpty ? 0 : c.Width * c.Height; });
        return new(x, new[] { meio, alto, baixo }.MinBy(Tapa));
    }

    static string Frase(string s) => char.ToUpper(s[0]) + s[1..];

    /// Procura, em cada peça, o ponto à vista mais perto do meio.
    void AcharRotulos()
    {
        const int k = 7;
        for (int n = 0; n < p.Areas!.Count; n++)
        {
            var a = p.Areas[n];
            var meio = new Point(a.X + a.Largura / 2, a.Y + a.Altura / 2);
            Point? melhor = null;
            for (int i = 0; i < k * k; i++)
            {
                var o = new Point(a.X + a.Largura * (i % k + 0.5) / k, a.Y + a.Altura * (i / k + 0.5) / k);
                if (p.AreaEm(o.X, o.Y) == n && (melhor is not { } j || (o - meio).Length < (j - meio).Length)) melhor = o;
            }
            if (melhor is { } r) rotulos[n] = (r - meio).Length < 1e-6 ? meio : r;
        }
    }

    static Color CorDe(Referencia r) => (r.Tipo ?? "").ToLowerInvariant().Replace('á', 'a').Replace('ç', 'c') switch
    {
        ['a', 'g', 'u', 'a', ..] => Color.FromRgb(0x4F, 0xA3, 0xE3),
        ['r', 'o', 'c', 'h', 'a', ..] => Color.FromRgb(0xA8, 0x9A, 0x8C),
        ['v', 'e', 'g', ..] => Color.FromRgb(0x6F, 0xB0, 0x5E),
        ['v', 'i', 'a', ..] => Color.FromRgb(0xB4, 0xB8, 0xC0),
        ['r', 'e', 'c', 'u', ..] => Color.FromRgb(0xE8, 0xB4, 0x4C),
        _ => Color.FromRgb(0xC9, 0x9C, 0xE0),
    };

    /// Listrado = já existe no terreno; cheio = o que vai ser construído.
    static Brush Hachura(Color c)
    {
        var g = new DrawingGroup();
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(c) { Opacity = 0.22 }, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        g.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(c) { Opacity = 0.55 }, 1.4), Geometry.Parse("M0,8 L8,0 M-2,2 L2,-2 M6,10 L10,6")));
        var b = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 8, 8), ViewboxUnits = BrushMappingMode.Absolute };
        b.Freeze();
        return b;
    }

    static Pen Tracejada(Brush b, double l) { var c = new Pen(b, l) { DashStyle = new DashStyle([4, 3], 0) }; c.Freeze(); return c; }

    void Cartao(DrawingContext dc, Rect tudo, Area a, Rect r)
    {
        var linhas = p.Medidas(a);
        if (itemApontado != null) linhas.Add(Tr("Aqui: ") + itemApontado);
        Balao.Desenhar(dc, this, tudo, a.Nome, linhas, cursor, r);
    }

    static Point Centro(Rect r, FormattedText t) => new(r.X + (r.Width - t.Width) / 2, r.Y + (r.Height - t.Height) / 2);

    FormattedText Texto(string s, double tam) => Balao.Texto(this, s, tam);
}

/// O que a planta e o mapa desenham igual: textos e o cartão junto ao cursor.
static class Balao
{
    public static readonly Brush Letra = Pincel(0xFF, 0xFF, 0xFF);
    static readonly Brush Fundo = Pincel(0x14, 0x17, 0x1B, 0xF4);
    static readonly Pen Borda = Caneta(Pincel(0xFF, 0xFF, 0xFF, 0x55), 1);

    public static SolidColorBrush Pincel(byte r, byte g, byte b, byte a = 255) { var s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
    public static Pen Caneta(Brush b, double l) { var p = new Pen(b, l); p.Freeze(); return p; }

    public static FormattedText Texto(Visual v, string s, double tam, bool forte = true, Brush? cor = null) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, forte ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), tam, cor ?? Letra, VisualTreeHelper.GetDpi(v).PixelsPerDip);

    /// O pedaço do desenho que não está escondido pela rolagem.
    static Rect Visivel(Visual v, Rect tudo)
    {
        DependencyObject? d = v;
        while (d != null && d is not System.Windows.Controls.ScrollViewer) d = VisualTreeHelper.GetParent(d);
        if (d is not System.Windows.Controls.ScrollViewer s) return tudo;
        var topo = s.TransformToDescendant(v)?.Transform(new Point(0, 0)).Y ?? 0;
        var r = Rect.Intersect(tudo, new Rect(0, topo, tudo.Width, s.ActualHeight));
        return r.IsEmpty ? tudo : r;
    }

    /// Ao lado do cursor, sem cobrir o alvo; sem cursor (veio da legenda), logo abaixo dele.
    public static void Desenhar(DrawingContext dc, Visual v, Rect tudo, string titulo, List<string> textos, Point? cursor, Rect alvo)
    {
        tudo = Visivel(v, tudo);
        var linhas = new List<FormattedText> { Texto(v, titulo, 14) };
        linhas.AddRange(textos.Select(s => Texto(v, s, 12.5, false)));
        foreach (var t in linhas) t.MaxTextWidth = Math.Max(60, Math.Min(250, tudo.Width - 30));
        double l = linhas.Max(t => t.Width) + 22, h = linhas.Sum(t => t.Height + 2) + 15;
        var o = cursor is { } c ? new Point(c.X + 16, c.Y + 18) : new Point(alvo.X, alvo.Bottom + 6);
        if (o.X + l > tudo.Width) o.X = cursor is { } c2 ? c2.X - l - 10 : tudo.Width - l - 2;
        if (o.Y + h > tudo.Bottom) o.Y = (cursor?.Y ?? alvo.Y) - h - 8;
        o.X = Math.Max(2, o.X);
        // O alvo pode estar fora do pedaço à vista, quando vem da legenda.
        o.Y = Math.Max(tudo.Top + 2, Math.Min(o.Y, tudo.Bottom - h - 2));
        dc.DrawRoundedRectangle(Fundo, Borda, new Rect(o.X, o.Y, l, h), 6, 6);
        double y = o.Y + 7;
        foreach (var t in linhas) { dc.DrawText(t, new Point(o.X + 11, y)); y += t.Height + 2; }
    }
}
