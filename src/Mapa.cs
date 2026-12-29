using System.Text.Json.Serialization;

namespace Escudeiro;

/// Um lugar pode ter posição na fonte (x, y) e/ou no print (em % da largura e da altura).
/// Quem tem as duas serve para alinhar a fonte ao print.
public class PontoMapa
{
    public string Nome { get; set; } = "";
    public string? Tipo { get; set; }
    public string? Detalhe { get; set; }
    /// Lugar conhecido que só ajuda a se localizar; não é o que o jogador procura.
    public bool Referencia { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public double? PrintX { get; set; }
    public double? PrintY { get; set; }

    [JsonIgnore] public bool NaFonte => X is { } x && Y is { } y && double.IsFinite(x) && double.IsFinite(y);
    [JsonIgnore] public bool NoPrint => PrintX is >= 0 and <= 100 && PrintY is >= 0 and <= 100;
}

public record Alinhamento(double Escala, double Dx, double Dy, double Erro, int Usados);

/// Posições prontas para desenhar, com y para baixo. Numero 0 = referência.
public record Marca(PontoMapa Ponto, int Numero, double X, double Y);

public class VistaMapa
{
    public List<Marca> Marcas { get; init; } = [];
    public (double X, double Y)? Voce { get; init; }
    /// Diagrama, menu e painel não têm norte: só fala em direção quem veio de coordenadas de um mapa.
    public bool TemNorte { get; init; }

    static readonly string[] Rumos = ["a leste", "a sudeste", "ao sul", "a sudoeste", "a oeste", "a noroeste", "ao norte", "a nordeste"];

    /// "ao norte de você, perto de Moinho". Calculado aqui para nunca contradizer o desenho.
    public string Onde(Marca m)
    {
        var p = new List<string>();
        if (!TemNorte || Marcas.Count == 0) return "";
        double lado = Math.Max(Marcas.Max(k => k.X) - Marcas.Min(k => k.X), Marcas.Max(k => k.Y) - Marcas.Min(k => k.Y));
        if (Voce is { } v)
        {
            double dx = m.X - v.X, dy = m.Y - v.Y;
            p.Add(Math.Sqrt(dx * dx + dy * dy) < lado * 0.04 ? Tr("bem perto de você") : Tr(Rumos[((int)Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) + 8) % 8]) + Tr(" de você"));
        }
        double D(Marca k) => Math.Sqrt((k.X - m.X) * (k.X - m.X) + (k.Y - m.Y) * (k.Y - m.Y));
        if (Marcas.Where(k => k.Ponto.Referencia && k != m).MinBy(D) is { } r && D(r) < lado * 0.2) p.Add(Tr("perto de ") + r.Ponto.Nome);
        return string.Join(", ", p);
    }
}

public class Mapa
{
    /// Acima disso (em % da largura do print) o alinhamento não merece confiança.
    const double ErroMaximo = 3;

    public string? Titulo { get; set; }
    /// De onde vieram as posições. Vazio = estimativa da IA, e o jogador é avisado.
    public string? Fonte { get; set; }
    public bool YParaCima { get; set; }
    public PontoMapa? Voce { get; set; }
    public List<PontoMapa>? Pontos { get; set; }
    /// Id de outra pergunta, quando o print a marcar não é o desta.
    public string? Print { get; set; }
    public string? Notas { get; set; }
    /// Onde o mapa aparece no print, sem os menus: esquerda, topo, direita e base, em %.
    public List<double>? Area { get; set; }

    /// x, y, largura e altura na mesma medida das marcas (largura do print = 100).
    public (double X, double Y, double L, double A) Limite(double proporcao) =>
        Area is [>= 0 and var x0, >= 0 and var y0, <= 100 and var x1, <= 100 and var y1] && x1 - x0 >= 10 && y1 - y0 >= 10
            ? (x0, y0 * proporcao, x1 - x0, (y1 - y0) * proporcao) : (0, 0, 100, 100 * proporcao);

    [JsonIgnore] public bool Valido => (Pontos ?? []).Any(p => !p.Referencia && (p.NaFonte || p.NoPrint));

    IEnumerable<PontoMapa> Todos => Voce == null ? Pontos ?? [] : (Pontos ?? []).Append(Voce);
    double Fy(PontoMapa p) => YParaCima ? -p.Y!.Value : p.Y!.Value;

    /// Uma escala só e um deslocamento, por mínimos quadrados. A largura do print vale 100; proporcao = altura / largura.
    public Alinhamento? Alinhar(double proporcao)
    {
        var a = Todos.Where(p => p.NaFonte && p.NoPrint).Select(p => (X: p.X!.Value, Y: Fy(p), U: p.PrintX!.Value, V: p.PrintY!.Value * proporcao)).ToList();
        if (a.Count < 2) return null;
        double mx = a.Average(p => p.X), my = a.Average(p => p.Y), mu = a.Average(p => p.U), mv = a.Average(p => p.V);
        double d = a.Sum(p => (p.X - mx) * (p.X - mx) + (p.Y - my) * (p.Y - my));
        if (d < 1e-9) return null;
        double s = a.Sum(p => (p.X - mx) * (p.U - mu) + (p.Y - my) * (p.V - mv)) / d;
        double dx = mu - s * mx, dy = mv - s * my;
        double erro = a.Max(p => Math.Sqrt(Math.Pow(s * p.X + dx - p.U, 2) + Math.Pow(s * p.Y + dy - p.V, 2)));
        return new Alinhamento(s, dx, dy, erro, a.Count);
    }

    public static bool Serve(Alinhamento? a) => a is { Escala: > 0, Erro: <= ErroMaximo };

    VistaMapa Vista(Func<PontoMapa, (double, double)?> onde)
    {
        var l = new List<Marca>();
        int n = 0;
        foreach (var p in Pontos ?? [])
        {
            int num = p.Referencia ? 0 : ++n; // o número é o mesmo nas duas vistas
            if (onde(p) is var (x, y)) l.Add(new Marca(p, num, x, y));
        }
        return new VistaMapa { TemNorte = (Pontos ?? []).Any(p => p.NaFonte), Marcas = l, Voce = Voce == null ? null : onde(Voce) };
    }

    /// Largura do print = 100. Pontos podem cair fora dele.
    public VistaMapa NoPrint(double proporcao)
    {
        var a = Alinhar(proporcao);
        return Vista(p => p.NoPrint ? (p.PrintX!.Value, p.PrintY!.Value * proporcao)
            : p.NaFonte && Serve(a) ? (a!.Escala * p.X!.Value + a.Dx, a.Escala * Fy(p) + a.Dy) : null);
    }

    public VistaMapa NoEsboco(double? proporcao)
    {
        var a = proporcao is { } q ? Alinhar(q) : null;
        return Vista(p => p.NaFonte ? (p.X!.Value, Fy(p))
            : p.NoPrint && Serve(a) ? ((p.PrintX!.Value - a!.Dx) / a.Escala, (p.PrintY!.Value * proporcao!.Value - a.Dy) / a.Escala) : null);
    }
}

public class Codigo
{
    public string? Titulo { get; set; }
    public List<string>? Linhas { get; set; }

    /// Mais que isso pesa na telinha. Copiar leva todas.
    public const int NaTela = 1000;

    /// O jogador vai colar isto: nada pode estar ali sem aparecer na tela. Tabulação fica.
    public static IEnumerable<string> Limpar(string linha) => linha.ReplaceLineEndings("\n").Split('\n')
        .Select(l => string.Concat(l.EnumerateRunes().Where(r => r.Value == '\t' || System.Text.Rune.GetUnicodeCategory(r) is not (System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format)).Select(r => r.ToString())));

    /// Sem quebra no fim: num terminal, ela executaria a última linha sozinha.
    public string ParaColar() => string.Join("\r\n", Linhas ?? []).TrimEnd('\r', '\n');
}
