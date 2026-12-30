using System.Globalization;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;

namespace Escudeiro;

/// Uma forma do quadro livre. Caixa e círculo usam x, y, largura e altura; linha, seta e polígono usam pontos; texto fica centrado em x, y.
public class Forma
{
    public string Tipo { get; set; } = "";
    public string? Texto { get; set; }
    /// destaque, aviso, perigo, azul, verde, roxo ou cinza; também aceita #RRGGBB.
    public string? Cor { get; set; }
    public bool Tracejado { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Largura { get; set; }
    public double Altura { get; set; }
    public List<List<double>>? Pontos { get; set; }

    [JsonIgnore] public bool Fechada => Tipo is "caixa" or "circulo";
    [JsonIgnore] public bool PorPontos => Tipo is "linha" or "seta" or "poligono";
    [JsonIgnore] public bool Vale => Fechada ? Largura > 0 && Altura > 0 : PorPontos ? Pontos is { Count: >= 2 } && (Tipo != "poligono" || Pontos.Count > 2) : Tipo == "texto" && !string.IsNullOrWhiteSpace(Texto);
    [JsonIgnore] public string Nome => string.IsNullOrWhiteSpace(Texto) ? $"{Tipo} sem texto" : $"\"{Texto.Trim()}\"";

    [JsonIgnore] public Rect Caixa => PorPontos
        ? new(new Point(Pontos!.Min(p => p[0]), Pontos!.Min(p => p[1])), new Point(Pontos!.Max(p => p[0]), Pontos!.Max(p => p[1])))
        : new(X, Y, Math.Max(0, Largura), Math.Max(0, Altura));

    public void Arrumar()
    {
        Tipo = (Tipo ?? "").Trim().ToLowerInvariant().Replace('í', 'i').Replace('ó', 'o');
        if (Texto is { Length: > 120 }) Texto = Texto[..120] + "...";
        Pontos = Pontos?.Where(p => p is { Count: >= 2 } && Math.Abs(p[0]) < 1e6 && Math.Abs(p[1]) < 1e6).Take(60).ToList();
    }
}

/// O que não cabe nas telas prontas: a IA diz as formas, e o app desenha com as cores e as letras dele.
public class Desenho
{
    public string? Titulo { get; set; }
    public double Largura { get; set; } = 100;
    public double Altura { get; set; } = 60;
    public List<Forma>? Formas { get; set; }
    public string? Notas { get; set; }

    [JsonIgnore] public bool Valido => Largura is >= 1 and <= 100000 && Altura is >= 1 and <= 100000 && Formas is { Count: > 0 };
    /// Tira comprida ou torre: o quadro cresce para continuar legível.
    [JsonIgnore] public double Proporcao => Math.Clamp(Altura / Largura, 0.25, 1.5);

    public void Arrumar()
    {
        Formas = Formas?.Where(f => f != null && new[] { f.X, f.Y, f.Largura, f.Altura }.All(n => Math.Abs(n) < 1e6)).Take(150).ToList();
        foreach (var f in Formas ?? []) f.Arrumar();
        Formas = Formas?.FindAll(f => f.Vale);
    }

    /// Onde fica cada texto num quadro desta largura. O desenho e o conferidor usam a mesma conta.
    public List<Rotulo> Rotulos(double largura, double ppd = 1)
    {
        double q = Escala(largura);
        var o = Origem(largura);
        var tudo = new Rect(0, 0, largura, largura * Proporcao);
        var l = new List<Rotulo>();
        Rect R(Rect r) => new(o.X + r.X * q, o.Y + r.Y * q, r.Width * q, r.Height * q);
        foreach (var f in Formas!.Where(f => !string.IsNullOrWhiteSpace(f.Texto)))
        {
            FormattedText T(double tam) => new(f.Texto!.Trim(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), tam, Balao.Letra, ppd) { TextAlignment = TextAlignment.Center };
            var caixa = R(f.Caixa);
            if (f.Fechada)
            {
                double f0 = f.Tipo == "circulo" ? 0.74 : 1, w = Math.Max(8, caixa.Width * f0 - 8), h = Math.Max(8, caixa.Height * f0 - 4);
                FormattedText t = null!;
                bool cabe = false;
                foreach (var tam in new[] { 13.5, 12, 11 })
                {
                    t = T(tam);
                    cabe = t.MinWidth <= w;
                    t.MaxTextWidth = w;
                    cabe &= t.Height <= h;
                    if (cabe) break;
                }
                if (!cabe) { t.MaxTextHeight = Math.Max(h, 16); t.Trimming = TextTrimming.CharacterEllipsis; }
                // Com outras formas dentro, o nome sobe para não ficar em cima delas.
                bool temDentro = Formas!.Any(g => g != f && f.Caixa.Contains(g.Tipo == "texto" ? new Rect(g.X, g.Y, 0, 0) : g.Caixa));
                double y = temDentro ? caixa.Y + (caixa.Height * (1 - f0)) / 2 + 2 : caixa.Y + (caixa.Height - t.Height) / 2;
                l.Add(new(f, t, new Rect(caixa.X + (caixa.Width - t.Width) / 2, y, t.Width, t.Height), cabe));
                continue;
            }
            var s = T(13);
            bool inteiro = s.MinWidth <= largura * 0.6;
            s.MaxTextWidth = largura * 0.6;
            Point c = f.Tipo == "texto" ? new(o.X + f.X * q, o.Y + f.Y * q) : f.Tipo == "poligono" ? new(caixa.X + caixa.Width / 2, caixa.Y + caixa.Height / 2) : Meio(f, o, q);
            var r = new Rect(c.X - s.Width / 2, c.Y - s.Height / 2, s.Width, s.Height);
            r.X = Math.Clamp(r.X, 4, Math.Max(4, tudo.Width - r.Width - 4));
            r.Y = Math.Clamp(r.Y, 2, Math.Max(2, tudo.Height - r.Height - 2));
            l.Add(new(f, s, r, inteiro));
        }
        return l;
    }

    public double Escala(double largura) => Math.Min(largura / Largura, largura * Proporcao / Altura);
    public Point Origem(double largura) { double q = Escala(largura); return new((largura - Largura * q) / 2, (largura * Proporcao - Altura * q) / 2); }

    /// O meio do trecho mais longo, onde o nome de uma seta atrapalha menos.
    static Point Meio(Forma f, Point o, double q)
    {
        var p = f.Pontos!.Select(k => new Point(o.X + k[0] * q, o.Y + k[1] * q)).ToList();
        int i = Enumerable.Range(0, p.Count - 1).MaxBy(n => (p[n + 1] - p[n]).Length);
        return p[i] + (p[i + 1] - p[i]) / 2;
    }

    /// O que o jogador não conseguiria ler, medido com a letra de verdade na largura normal da telinha.
    public List<string> Problemas(double largura = 430)
    {
        var l = new List<string>();
        foreach (var f in Formas!)
        {
            var r = f.Caixa;
            if (r.X < -0.01 || r.Y < -0.01 || r.Right > Largura + 0.01 || r.Bottom > Altura + 0.01) l.Add(Trf($"{f.Nome} passa do quadro de {Largura:0.#} x {Altura:0.#}"));
        }
        double q = Escala(largura);
        var o = Origem(largura);
        var rs = Rotulos(largura);
        foreach (var r in rs.Where(r => !r.Cabe)) l.Add(Trf($"o texto {r.Forma.Nome} não cabe na forma: aumente a forma, encurte o texto ou use uma forma do tipo texto ao lado"));
        for (int i = 0; i < rs.Count; i++)
            for (int j = i + 1; j < rs.Count; j++)
                if (Rect.Intersect(rs[i].Onde, rs[j].Onde) is { IsEmpty: false, Width: > 2, Height: > 3 }) l.Add(Trf($"os textos {rs[i].Forma.Nome} e {rs[j].Forma.Nome} ficam um sobre o outro"));
        foreach (var s in Formas!.Where(f => f.Tipo is "seta" or "linha"))
            foreach (var r in rs.Where(r => r.Forma != s && Cruza(s, r.Onde)))
            {
                var qual = string.IsNullOrWhiteSpace(s.Texto) ? Trf($"que começa em ({s.Pontos![0][0]:0.#}, {s.Pontos[0][1]:0.#})") : s.Nome;
                l.Add(Trf($"a {s.Tipo} {qual} passa por cima do texto {r.Forma.Nome}: termine na borda da forma ou desvie com mais pontos"));
            }
        return l;

        bool Cruza(Forma s, Rect r)
        {
            r.Inflate(-2, -3);
            for (int i = 0; i + 1 < s.Pontos!.Count; i++)
            {
                Point a = new(o.X + s.Pontos[i][0] * q, o.Y + s.Pontos[i][1] * q), b = new(o.X + s.Pontos[i + 1][0] * q, o.Y + s.Pontos[i + 1][1] * q);
                int n = (int)Math.Clamp((b - a).Length / 3, 1, 1000);
                for (int k = 0; k <= n; k++) if (r.Contains(a + (b - a) * k / n)) return true;
            }
            return false;
        }
    }
}

public record Rotulo(Forma Forma, FormattedText Texto, Rect Onde, bool Cabe);

public class DesenhoLivre : FrameworkElement
{
    static readonly Brush Fundo = Balao.Pincel(0x0B, 0x0D, 0x10, 0xB0), FundoNome = Balao.Pincel(0x14, 0x17, 0x1B, 0xE0);
    static readonly Dictionary<string, Color> Cores = new(StringComparer.OrdinalIgnoreCase)
    {
        ["destaque"] = Color.FromRgb(0xDC, 0xE9, 0x75), ["aviso"] = Color.FromRgb(0xFF, 0xB1, 0x5C), ["perigo"] = Color.FromRgb(0xFF, 0x8A, 0x80), ["azul"] = Color.FromRgb(0x8F, 0xC9, 0xFF),
        ["verde"] = Color.FromRgb(0x8F, 0xD3, 0xB2), ["roxo"] = Color.FromRgb(0xD7, 0xA8, 0xFF), ["cinza"] = Color.FromRgb(0xC4, 0xCA, 0xC2),
    };

    public static bool Conhece(string? cor) => string.IsNullOrWhiteSpace(cor) || Cores.ContainsKey(cor.Trim()) || Planta.LerCor(cor) != null;
    static Color CorDe(Forma f) => f.Cor is { } c && Cores.TryGetValue(c.Trim(), out var k) ? k : Planta.LerCor(f.Cor) ?? Cores["cinza"];

    readonly Desenho d;
    public DesenhoLivre(Desenho d)
    {
        this.d = d;
        ClipToBounds = true;
        System.Windows.Automation.AutomationProperties.SetName(this, d.Titulo ?? Tr("Desenho"));
        // Quem usa leitor de tela recebe os textos, na ordem.
        System.Windows.Automation.AutomationProperties.SetHelpText(this, string.Join("; ", d.Formas!.Where(f => !string.IsNullOrWhiteSpace(f.Texto)).Select(f => f.Texto!.Trim())));
    }

    protected override Size MeasureOverride(Size t) { double l = double.IsInfinity(t.Width) ? 440 : t.Width; return new(l, l * d.Proporcao); }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth < 1) return;
        double q = d.Escala(ActualWidth);
        var o = d.Origem(ActualWidth);
        Point P(List<double> p) => new(o.X + p[0] * q, o.Y + p[1] * q);
        dc.DrawRoundedRectangle(Fundo, null, new Rect(0, 0, ActualWidth, ActualHeight), 6, 6);

        // Linhas por cima das áreas, seja qual for a ordem em que a IA mandou.
        foreach (var f in d.Formas!.OrderBy(f => f.Tipo is "linha" or "seta"))
        {
            var c = CorDe(f);
            var tinta = new SolidColorBrush(c);
            var caneta = new Pen(tinta, f.Tipo is "seta" or "linha" ? 2.5 : 1.8) { LineJoin = PenLineJoin.Round, DashStyle = f.Tracejado ? new DashStyle([3, 2.5], 0) : DashStyles.Solid };
            var leve = new SolidColorBrush(c) { Opacity = 0.2 };
            var r = f.Tipo == "texto" ? default : new Rect(o.X + f.Caixa.X * q, o.Y + f.Caixa.Y * q, f.Caixa.Width * q, f.Caixa.Height * q);
            switch (f.Tipo)
            {
                case "caixa": dc.DrawRoundedRectangle(leve, caneta, r, 4, 4); break;
                case "circulo": dc.DrawEllipse(leve, caneta, new(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2); break;
                case "linha" or "seta" or "poligono":
                    var p = f.Pontos!.Select(P).ToList();
                    if (f.Tipo == "seta") Ponta(p, tinta);
                    var g = new StreamGeometry();
                    using (var x = g.Open()) { x.BeginFigure(p[0], f.Tipo == "poligono", f.Tipo == "poligono"); x.PolyLineTo(p.Skip(1).ToList(), true, true); }
                    dc.DrawGeometry(leve, caneta, g);
                    break;
            }
        }
        foreach (var r in d.Rotulos(ActualWidth, VisualTreeHelper.GetDpi(this).PixelsPerDip))
        {
            if (!r.Forma.Fechada) { var f = r.Onde; f.Inflate(5, 1); dc.DrawRoundedRectangle(FundoNome, null, f, 4, 4); }
            if (r.Forma.Tipo == "texto" && r.Forma.Cor != null) r.Texto.SetForegroundBrush(new SolidColorBrush(CorDe(r.Forma)));
            // Centralizado: o texto usa a largura máxima dele, e não a ocupada.
            dc.DrawText(r.Texto, new(r.Onde.X + r.Onde.Width / 2 - r.Texto.MaxTextWidth / 2, r.Onde.Y));
        }

        void Ponta(List<Point> p, Brush b)
        {
            int de = p.FindLastIndex(p.Count - 1, k => (p[^1] - k).Length > 0.5);
            if (de < 0) return;
            var v = p[^1] - p[de];
            double tam = Math.Min(12, v.Length);
            v.Normalize();
            var n = new Vector(-v.Y, v.X);
            Point fim = p[^1], tras = fim - v * tam;
            var g = new StreamGeometry();
            using (var x = g.Open()) { x.BeginFigure(fim, true, true); x.PolyLineTo([tras + n * tam * 0.55, tras - n * tam * 0.55], false, false); }
            dc.DrawGeometry(b, null, g);
            p[^1] = fim - v * tam * 0.7; // a linha não passa da ponta
        }
    }
}
