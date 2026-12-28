using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;
using static Escudeiro.Balao;

namespace Escudeiro;

/// A ordem de montar, onde encaixar e o que separar: tudo sai das peças, sem pedir nada a mais para a IA.
public partial class Planta
{
    const double Folga = 0.01;

    [JsonIgnore] public bool Montavel => TemVolumes && !TemPiso && Volumes!.Count > 1;

    List<List<int>>? etapas;
    /// De baixo para cima, sempre encostando no que já está pronto. Peças gêmeas (duas pernas) vão juntas.
    public List<List<int>> Etapas()
    {
        if (etapas != null) return etapas;
        var v = Volumes!;
        double chao = v.Min(k => k.Z);
        var falta = Enumerable.Range(0, v.Count).ToList();
        var pode = v.Select(k => k.Z <= chao + Folga).ToArray();
        var l = new List<List<int>>();
        while (falta.Count > 0)
        {
            var prontas = falta.Where(i => pode[i]).ToList();
            // Nada encosta: começa outra parte. O aviso de peça solta é dado à parte.
            int p = (prontas.Count > 0 ? prontas : falta).OrderBy(i => v[i].Z).ThenBy(i => i).First();
            var juntas = prontas.Where(i => i == p || Gemeas(v[i], v[p])).DefaultIfEmpty(p).ToList();
            l.Add(juntas);
            falta.RemoveAll(juntas.Contains);
            foreach (var i in falta) pode[i] |= juntas.Any(j => Toca(v[i], v[j]));
        }
        return etapas = l;
    }

    static bool Gemeas(Volume a, Volume b) => (a.Z, a.Largura, a.Profundidade, a.Altura, a.Tipo, a.Material, a.Cor, a.Oco) == (b.Z, b.Largura, b.Profundidade, b.Altura, b.Tipo, b.Material, b.Cor, b.Oco);

    /// Dividem uma face, não só uma quina. Peça dentro de um casco também conta.
    static bool Toca(Volume a, Volume b)
    {
        static double Comum(double a, double la, double b, double lb) => Math.Min(a + la, b + lb) - Math.Max(a, b);
        double[] c = [Comum(a.X, a.Largura, b.X, b.Largura), Comum(a.Y, a.Profundidade, b.Y, b.Profundidade), Comum(a.Z, a.Altura, b.Z, b.Altura)];
        return c.All(x => x > -Folga) && c.Count(x => x > Folga) >= 2;
    }

    /// Pedaços que não se ligam ao resto: no jogo, ficariam flutuando.
    List<string> Soltas()
    {
        var v = Volumes!;
        double chao = v.Min(k => k.Z);
        var preso = v.Select(k => k.Z <= chao + Folga).ToArray();
        var fila = new Queue<int>(Enumerable.Range(0, v.Count).Where(i => preso[i]));
        while (fila.TryDequeue(out var j))
            for (int i = 0; i < v.Count; i++)
                if (!preso[i] && Toca(v[i], v[j])) { preso[i] = true; fila.Enqueue(i); }
        return [.. v.Where((_, i) => !preso[i]).Select(k => Trf($"{k.Nome} não encosta em nada"))];
    }

    /// Em relação à peça vizinha, que é de onde o jogador conta no jogo.
    public List<string> Encaixe(int etapa, int peca)
    {
        var v = Volumes!;
        var a = v[peca];
        double altura = a.Z - Caixa.Z;
        var antes = Etapas().Take(etapa).SelectMany(e => e).Select(i => v[i]).Where(b => Toca(a, b)).ToList();
        if (antes.Count == 0) return [altura <= Folga ? Tr("Comece por aqui, na base") : Trf($"Na altura {altura:0.#}, sem encostar em nada")];
        bool Embaixo(Volume b) => Math.Abs(b.Z + b.Altura - a.Z) <= Folga;
        double Area(Volume b) => Math.Max(0, Math.Min(a.X + a.Largura, b.X + b.Largura) - Math.Max(a.X, b.X)) * Math.Max(0, Math.Min(a.Y + a.Profundidade, b.Y + b.Profundidade) - Math.Max(a.Y, b.Y));
        var r = antes.OrderByDescending(Embaixo).ThenBy(b => b.Oco).ThenByDescending(Area).First();

        double esq = a.X - r.X, dir = r.X + r.Largura - a.X - a.Largura, tras = a.Y - r.Y, frente = r.Y + r.Profundidade - a.Y - a.Profundidade;
        string lugar = Embaixo(r) ? "Em cima de" : Math.Abs(a.Z + a.Altura - r.Z) <= Folga ? "Embaixo de"
            : esq >= r.Largura - Folga ? "À direita de" : dir >= r.Largura - Folga ? "À esquerda de"
            : tras >= r.Profundidade - Folga ? "Na frente de" : frente >= r.Profundidade - Folga ? "Atrás de" : "Dentro de";
        var l = new List<string> { $"{Tr(lugar)} {r.Nome}, " + (altura <= Folga ? Tr("na base") : Trf($"na altura {altura:0.#}")) };
        if (lugar is not ("À direita de" or "À esquerda de")) l.Add(Bordas(esq, dir, "esquerda", "direita", "Mesma largura"));
        if (lugar is not ("Na frente de" or "Atrás de")) l.Add(Bordas(tras, frente, "de trás", "da frente", "Mesma profundidade"));
        return l;
    }

    /// Positivo = recuado da borda; negativo = passa dela.
    static string Bordas(double a, double b, string la, string lb, string igual)
    {
        static bool Zero(double n) => Math.Abs(n) <= Folga;
        string Um(double n, string lado) => Zero(n) ? Trf($"rente à borda {Tr(lado)}") : n > 0 ? Trf($"{n:0.#} para dentro da borda {Tr(lado)}") : Trf($"passa {-n:0.#} da borda {Tr(lado)}");
        var s = Zero(a) && Zero(b) ? Tr(igual)
            : Zero(a - b) ? a > 0 ? Trf($"No meio: sobram {a:0.#} {(la == "esquerda" ? Tr("de cada lado") : Tr("na frente e atrás"))}") : Trf($"No meio: passa {-a:0.#} {(la == "esquerda" ? Tr("de cada lado") : Tr("na frente e atrás"))}")
            : Zero(b) || !Zero(a) && Math.Abs(b) < Math.Abs(a) ? Um(b, lb) : Um(a, la);
        return char.ToUpper(s[0]) + s[1..];
    }

    /// Só dá para contar peças quando a unidade é um bloco; "metros" não se separa no inventário.
    [JsonIgnore] public bool ContaBlocos => new[] { "bloc", "cub", "vox" }.Any(s => Un.Contains(s, StringComparison.OrdinalIgnoreCase));

    static double Quantos(Volume v)
    {
        double tudo = v.Largura * v.Profundidade * v.Altura;
        return v.Oco ? tudo - Math.Max(0, v.Largura - 2) * Math.Max(0, v.Profundidade - 2) * Math.Max(0, v.Altura - 2) : tudo;
    }

    public double Blocos(IEnumerable<int> pecas) => pecas.Sum(i => Quantos(Volumes![i]));

    public List<(string Nome, Color Cor, double Quantos)> Materiais() =>
        [.. Volumes!.GroupBy(Rotulo).Select(g => (g.Key, CorDe(g.First()), g.Sum(Quantos))).OrderByDescending(t => t.Item3)];

    static string Rotulo(Volume v) => new[] { v.Material, v.Tipo, v.Nome }.First(s => !string.IsNullOrWhiteSpace(s) || s == v.Nome)!.Trim() is { Length: > 0 } s ? char.ToUpper(s[0]) + s[1..] : Tr("Peça");

    /// A cor do jogo, se a IA disse; senão, uma por tipo.
    public Color CorDe(Volume v) => LerCor(v.Cor) ?? DesenhoPlanta.CorDoTipo(Volumes!.Select(k => k.Tipo ?? k.Nome).Distinct().ToList().IndexOf(v.Tipo ?? v.Nome));

    /// Só #RRGGBB: o resto é ignorado, sem quebrar a planta.
    public static Color? LerCor(string? s) =>
        s?.Trim().TrimStart('#') is { Length: 6 } h && int.TryParse(h, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var n) ? Color.FromRgb((byte)(n >> 16), (byte)(n >> 8), (byte)n) : null;
}

/// Duas faces na mesma escala, com régua: o que já foi montado fica escuro e a peça da vez, acesa.
public class DesenhoMontagem : FrameworkElement
{
    record Face(string Nome, double L, double A, Func<Volume, Rect> Onde, Func<Volume, double> Perto, bool DeBaixo);

    static readonly Brush Chao = Pincel(0x0B, 0x0D, 0x10, 0xB0), Suave = Pincel(0xD5, 0xDA, 0xD3), Aceso = Pincel(0xDC, 0xE9, 0x75), Fundo = Pincel(0x14, 0x17, 0x1B, 0xF0);
    static readonly Pen Fina = Caneta(Pincel(0xFF, 0xFF, 0xFF, 0x14), 1), Forte = Caneta(Pincel(0xFF, 0xFF, 0xFF, 0x3C), 1), Quina = Caneta(Pincel(0x0B, 0x0D, 0x10), 1), Contorno = Caneta(Aceso, 3), Casco = Caneta(Suave, 1.4);
    const double Regua = 26, Titulo = 20, Pe = 20, Vao = 12, Teto = 440;

    readonly Planta p;
    readonly int etapa;
    readonly Face[] faces;
    readonly bool empilhadas;

    /// etapa 0 = tudo pronto, nas cores de verdade.
    public DesenhoMontagem(Planta p, int etapa)
    {
        (this.p, this.etapa) = (p, etapa);
        var c = p.Caixa;
        double topo = c.Z + c.A, frente = c.Y + c.P;
        var f = new Face(Tr("Frente"), c.L, c.A, v => new(v.X - c.X, topo - v.Z - v.Altura, v.Largura, v.Altura), v => v.Y + v.Profundidade, true);
        // Baixo e largo (nave, base): de cima se entende melhor do que de lado.
        empilhadas = c.A < Math.Min(c.L, c.P);
        faces = empilhadas ? [new(Tr("De cima, a frente embaixo"), c.L, c.P, v => new(v.X - c.X, v.Y - c.Y, v.Largura, v.Profundidade), v => v.Z + v.Altura, false), f]
            : [f, new(Tr("Lado, a frente à esquerda"), c.P, c.A, v => new(frente - v.Y - v.Profundidade, topo - v.Z - v.Altura, v.Profundidade, v.Altura), v => v.X + v.Largura, true)];
        System.Windows.Automation.AutomationProperties.SetName(this, etapa == 0 ? Tr("Como fica pronto") : Trf($"Etapa {etapa}"));
    }

    double Escala(double largura) => empilhadas
        ? Math.Min((largura - Regua) / faces[0].L, Teto / (faces[0].A + faces[1].A))
        : Math.Min((largura - 2 * Regua - Vao) / (faces[0].L + faces[1].L), Teto / faces[0].A);

    protected override Size MeasureOverride(Size d)
    {
        double l = double.IsInfinity(d.Width) ? 440 : d.Width, q = Escala(l);
        return new Size(l, empilhadas ? faces.Sum(f => f.A * q + Titulo + Pe) + Vao : faces[0].A * q + Titulo + Pe);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double q = Escala(ActualWidth), x = 0, y = 0;
        // Sobra de largura fica dos dois lados.
        if (!empilhadas) x = Math.Max(0, (ActualWidth - 2 * Regua - Vao - (faces[0].L + faces[1].L) * q) / 2);
        else x = Math.Max(0, (ActualWidth - Regua - faces[0].L * q) / 2);
        foreach (var f in faces)
        {
            Desenhar(dc, f, new Point(x + Regua, y + Titulo), q);
            if (empilhadas) y += f.A * q + Titulo + Pe + Vao; else x += f.L * q + Regua + Vao;
        }
    }

    void Desenhar(DrawingContext dc, Face f, Point o, double q)
    {
        var v = p.Volumes!;
        var quadro = new Rect(o.X, o.Y, f.L * q, f.A * q);
        var nome = Texto(this, f.Nome, 12, false, Suave);
        nome.MaxTextWidth = Math.Max(30, quadro.Width);
        nome.MaxLineCount = 1;
        nome.Trimming = TextTrimming.CharacterEllipsis;
        dc.DrawText(nome, new(o.X, o.Y - Titulo));
        dc.DrawRectangle(Chao, null, quadro);
        Rect R(Volume k) { var r = f.Onde(k); return new(o.X + r.X * q, o.Y + r.Y * q, r.Width * q, r.Height * q); }

        double passo = new double[] { 1, 2, 5, 10, 20, 50, 100, 200 }.First(n => n * q >= 22 || n == 200);
        var etapas = p.Etapas();
        var agora = etapa == 0 ? [] : etapas[etapa - 1];
        var feitas = (etapa == 0 ? Enumerable.Range(0, v.Count) : etapas.Take(etapa - 1).SelectMany(e => e)).OrderBy(i => v[i].Oco ? 0 : 1).ThenBy(i => f.Perto(v[i]));
        foreach (var i in feitas) Peca(i, etapa != 0);
        foreach (var i in agora) Peca(i, false);

        void Peca(int i, bool apagada)
        {
            var c = p.CorDe(v[i]);
            if (apagada) c = Color.FromRgb((byte)(c.R * 0.42 + 12), (byte)(c.G * 0.42 + 13), (byte)(c.B * 0.42 + 14));
            dc.DrawRectangle(new SolidColorBrush(c) { Opacity = v[i].Oco ? 0.2 : 1 }, v[i].Oco ? Casco : Quina, R(v[i]));
        }

        for (double n = 0; n <= f.L + 0.01; n++) if (q >= 4 || n % passo == 0) dc.DrawLine(n % passo == 0 ? Forte : Fina, new(o.X + n * q, o.Y), new(o.X + n * q, quadro.Bottom));
        for (double n = 0; n <= f.A + 0.01; n++)
        {
            double yy = f.DeBaixo ? quadro.Bottom - n * q : o.Y + n * q;
            if (q >= 4 || n % passo == 0) dc.DrawLine(n % passo == 0 ? Forte : Fina, new(o.X, yy), new(quadro.Right, yy));
        }
        for (double n = 0; n <= f.L + 0.01; n += passo) { var t = Texto(this, $"{n:0}", 11, false, Suave); dc.DrawText(t, new(o.X + n * q - t.Width / 2, quadro.Bottom + 2)); }
        for (double n = 0; n <= f.A + 0.01; n += passo) { var t = Texto(this, $"{n:0}", 11, false, Suave); dc.DrawText(t, new(o.X - t.Width - 5, (f.DeBaixo ? quadro.Bottom - n * q : o.Y + n * q) - t.Height / 2)); }

        foreach (var i in agora) dc.DrawRectangle(null, Contorno, R(v[i]));
        foreach (var i in agora)
        {
            var r = R(v[i]);
            var m = f.Onde(v[i]);
            Medida(m.Width, new(r.X + r.Width / 2, r.Y >= o.Y + 20 ? r.Y - 12 : r.Bottom + 12));
            Medida(m.Height, new(r.Right + 32 <= quadro.Right ? r.Right + 16 : r.X - 32 >= o.X ? r.X - 16 : r.Right - 16, r.Y + r.Height / 2));
        }
        void Medida(double n, Point c)
        {
            var t = Texto(this, $"{n:0.#}", 13, true, Aceso);
            dc.DrawRoundedRectangle(Fundo, null, new(c.X - t.Width / 2 - 5, c.Y - t.Height / 2, t.Width + 10, t.Height), 4, 4);
            dc.DrawText(t, new(c.X - t.Width / 2, c.Y - t.Height / 2));
        }
    }
}
