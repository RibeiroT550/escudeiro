using System.Text.Json.Serialization;
using System.Windows;

namespace Escudeiro;

/// Uma peça de um projeto 3D. Visto de cima, x cresce para a direita e y para a frente (embaixo no desenho); z cresce para o alto.
public class Volume
{
    public string Nome { get; set; } = "";
    public string? Tipo { get; set; }
    public string? Detalhe { get; set; }
    /// #RRGGBB, a cor que a peça deve ter no jogo.
    public string? Cor { get; set; }
    /// "Blindagem branca", "Pedra lisa": o que separar antes de montar.
    public string? Material { get; set; }
    /// Casco ou sala: aparece só o contorno, sem esconder o que está dentro.
    public bool Oco { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double Largura { get; set; } = 1;
    public double Profundidade { get; set; } = 1;
    public double Altura { get; set; } = 1;
}

/// Algo que já existe no terreno e ajuda a achar o lugar: rio, montanha, estacionamento. Pode ficar fora da planta.
public class Referencia
{
    public string Nome { get; set; } = "";
    /// agua, rocha, vegetacao, via, construcao ou recurso; dá a cor.
    public string? Tipo { get; set; }
    public string? Detalhe { get; set; }
    /// A IA mediu no olho, pelo print.
    public bool Aproximado { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Largura { get; set; } = 1;
    public double Altura { get; set; } = 1;
}

public partial class Planta
{
    /// Quanto a parede ocupa da grade: 1 = um quadrado inteiro, 0 = fica na linha entre dois. null = a IA não disse.
    public double? Parede { get; set; }
    /// A regra de construção deste jogo, em uma frase, para o jogador conferir.
    public string? ComoFunciona { get; set; }
    public List<Referencia>? Referencias { get; set; }
    public List<Volume>? Volumes { get; set; }

    [JsonIgnore] public double Grossura => Math.Clamp(Parede ?? 1, 0, 5);
    /// Só nas vistas de volumes: do mais distante ao mais próximo de quem olha.
    [JsonIgnore] public List<int>? Ordem { get; set; }
    [JsonIgnore] public string? Dica { get; set; }
    [JsonIgnore] public string Un => string.IsNullOrWhiteSpace(Unidade) ? Tr("quadrados") : Unidade.Trim();

    [JsonIgnore] bool TemPiso => Largura is >= 1 and <= 500 && Altura is >= 1 and <= 500 && (Areas is { Count: > 0 } || Andares is { Count: > 0 } || Volumes is not { Count: > 0 });
    [JsonIgnore] public (double X, double Y, double Z, double L, double P, double A) Caixa
    {
        get
        {
            var v = Volumes!;
            double x = v.Min(k => k.X), y = v.Min(k => k.Y), z = v.Min(k => k.Z);
            return (x, y, z, v.Max(k => k.X + k.Largura) - x, v.Max(k => k.Y + k.Profundidade) - y, v.Max(k => k.Z + k.Altura) - z);
        }
    }
    [JsonIgnore] bool TemVolumes => Volumes is { Count: > 0 } && Caixa is { L: <= 500, P: <= 500, A: <= 500 };
    [JsonIgnore] public bool Valida => TemPiso || TemVolumes;

    [JsonIgnore] public string Tamanho => TemVolumes && !(TemPiso && Areas is { Count: > 0 })
        ? $"{Caixa.L:0.#}\u00A0x\u00A0{Caixa.P:0.#}\u00A0x\u00A0{Caixa.A:0.#}" : $"{Largura:0.#}\u00A0x\u00A0{Altura:0.#}";

    /// O que vira aba: os andares, se houver, e as vistas dos volumes. Com planta baixa, a vista de cima sobra.
    public List<(string Nome, Planta Planta)> Niveis()
    {
        var l = new List<(string, Planta)>();
        if (TemPiso)
        {
            if (Andares is { Count: > 0 } andares)
                foreach (var a in andares)
                    l.Add((a.Nome, new Planta { Largura = Largura, Altura = Altura, Unidade = Unidade, Parede = Parede, Referencias = Referencias, Areas = a.Areas, Portas = a.Portas, Itens = a.Itens }));
            else l.Add((TemVolumes ? Tr("Planta") : "", this));
        }
        if (!TemVolumes) return l;
        var c = Caixa;
        if (l.Count == 0)
        {
            var cima = Vista(c.L, c.P, Tr("Vista de cima. A frente fica embaixo."), v => new Rect(v.X - c.X, v.Y - c.Y, v.Largura, v.Profundidade), v => v.Z + v.Altura);
            cima.Referencias = Referencias?.Select(r => new Referencia { Nome = r.Nome, Tipo = r.Tipo, Detalhe = r.Detalhe, Aproximado = r.Aproximado, X = r.X - c.X, Y = r.Y - c.Y, Largura = r.Largura, Altura = r.Altura }).ToList();
            l.Add((Tr("Superior"), cima));
        }
        double topo = c.Z + c.A, frente = c.Y + c.P;
        l.Add((Tr("Frontal"), Vista(c.L, c.A, Tr("Vista de frente."), v => new Rect(v.X - c.X, topo - v.Z - v.Altura, v.Largura, v.Altura), v => v.Y + v.Profundidade)));
        l.Add((Tr("Lateral"), Vista(c.P, c.A, Tr("Vista do lado direito. A frente fica à esquerda."), v => new Rect(frente - v.Y - v.Profundidade, topo - v.Z - v.Altura, v.Profundidade, v.Altura), v => v.X + v.Largura)));
        return l;
    }

    Planta Vista(double l, double a, string dica, Func<Volume, Rect> onde, Func<Volume, double> perto) => new()
    {
        Largura = l, Altura = a, Unidade = Unidade, Dica = dica, Volumes = Volumes,
        Areas = [.. Volumes!.Select(v => { var r = onde(v); return new Area { Nome = v.Nome, Tipo = v.Tipo, Detalhe = v.Detalhe, Paredes = false, Volume = v, X = r.X, Y = r.Y, Largura = r.Width, Altura = r.Height }; })],
        // Ocos primeiro: um casco não pode tapar o reator que está dentro dele.
        Ordem = [.. Volumes!.Select((v, i) => (v, i)).OrderBy(t => t.v.Oco ? 0 : 1).ThenBy(t => perto(t.v)).Select(t => t.i)],
    };

    List<string> MedidasDoVolume(Area a, Volume v)
    {
        var l = new List<string> { $"{v.Largura:0.#} x {v.Profundidade:0.#} x {v.Altura:0.#} {Un}", Tr("Largura x profundidade x altura") };
        double base_ = v.Z - Caixa.Z;
        l.Add(base_ > 0 ? Trf($"Começa {base_:0.#} acima da base") : Tr("Começa na base"));
        if (!string.IsNullOrWhiteSpace(a.Detalhe)) l.Add(a.Detalhe.Trim());
        return l;
    }

    List<string> ProblemasDosVolumes()
    {
        var p = new List<string>();
        static double Comum(double a, double la, double b, double lb) => Math.Min(a + la, b + lb) - Math.Max(a, b);
        var s = Volumes!.Where(v => !v.Oco).ToList();
        for (int i = 0; i < s.Count; i++)
            for (int j = i + 1; j < s.Count; j++)
                if (Comum(s[i].X, s[i].Largura, s[j].X, s[j].Largura) > 0.01 && Comum(s[i].Y, s[i].Profundidade, s[j].Y, s[j].Profundidade) > 0.01 && Comum(s[i].Z, s[i].Altura, s[j].Z, s[j].Altura) > 0.01)
                    p.Add(Trf($"{s[i].Nome} e {s[j].Nome} ocupam o mesmo lugar"));
        p.AddRange(Soltas());
        return p;
    }

    // --- Portas ---

    /// Parede fina: a porta é um trecho da linha, no lado indicado do quadrado (x, y).
    public (Point A, Point B) Trecho(Porta d)
    {
        (Point, Point) S(char l) => l switch
        {
            'b' => (new(d.X, d.Y + 1), new(d.X + d.Largura, d.Y + 1)),
            'e' => (new(d.X, d.Y), new(d.X, d.Y + d.Largura)),
            'd' => (new(d.X + 1, d.Y), new(d.X + 1, d.Y + d.Largura)),
            _ => (new(d.X, d.Y), new(d.X + d.Largura, d.Y)),
        };
        if (d.Lado is { Length: > 0 } dito && "cbed".Contains(char.ToLowerInvariant(dito[0]))) return S(char.ToLowerInvariant(dito[0]));
        foreach (var l in "cbed") if ((Areas ?? []).Any(a => a.Paredes && NaParede(a, S(l)))) return S(l);
        return S('c');
    }

    bool NaParede(Area a, (Point A, Point B) t)
    {
        double folga = Grossura + 0.05;
        bool Perto(double v, double ini, double tam) => Math.Abs(v - ini) <= folga || Math.Abs(v - ini - tam) <= folga;
        return t.A.Y == t.B.Y
            ? Perto(t.A.Y, a.Y, a.Altura) && t.A.X >= a.X - folga && t.B.X <= a.X + a.Largura + folga
            : Perto(t.A.X, a.X, a.Largura) && t.A.Y >= a.Y - folga && t.B.Y <= a.Y + a.Altura + folga;
    }

    /// Parede grossa: a porta ocupa quadrados inteiros da parede.
    public static Rect Quadrados(Porta d) => d.Lado is { Length: > 0 } l && char.ToLowerInvariant(l[0]) is 'e' or 'd' ? new(d.X, d.Y, 1, d.Largura) : new(d.X, d.Y, d.Largura, 1);

    bool PortaEm(Area a, Porta d)
    {
        if (Grossura < 1) return NaParede(a, Trecho(d));
        double x = d.X + 0.5, y = d.Y + 0.5, g = Grossura;
        return x > a.X && x < a.X + a.Largura && y > a.Y && y < a.Y + a.Altura && !(x > a.X + g && x < a.X + a.Largura - g && y > a.Y + g && y < a.Y + a.Altura - g);
    }

    // --- Referências ---

    /// O retângulo que o desenho mostra: a planta, mais a beirada necessária para as referências de fora.
    [JsonIgnore] public Rect Quadro
    {
        get
        {
            double m = Math.Clamp(Math.Ceiling(Math.Max(Largura, Altura) * 0.35), 4, 14);
            // Só cresce para o lado em que a referência está fora, e só até aparecer um pedaço dela.
            double Beira(double distancia, double tam) => distancia < 0 ? 0 : Math.Min(m, Math.Ceiling(distancia + Math.Min(tam, 3)));
            double e = 0, c = 0, d = 0, b = 0;
            foreach (var r in Referencias ?? [])
            {
                e = Math.Max(e, Beira(-r.X - r.Largura, r.Largura));
                c = Math.Max(c, Beira(-r.Y - r.Altura, r.Altura));
                d = Math.Max(d, Beira(r.X - Largura, r.Largura));
                b = Math.Max(b, Beira(r.Y - Altura, r.Altura));
            }
            double l = Largura + e + d, a = Altura + c + b;
            // Torre estreita ou nave comprida: sem isto o desenho viraria uma tira.
            if (a > l * 1.4) { double f = Math.Ceiling((a / 1.4 - l) / 2); e += f; l += 2 * f; }
            else if (a < l * 0.35) { double f = Math.Ceiling((l * 0.35 - a) / 2); c += f; a += 2 * f; }
            return new Rect(-e, -c, l, a);
        }
    }

    /// Longe = não cabe em escala: vai para a beirada, e vale a distância escrita.
    public (Rect Onde, bool Longe) NoQuadro(Referencia r)
    {
        var q = Quadro;
        bool longe = false;
        (double, double) Eixo(double ini, double tam, double q0, double q1)
        {
            double faixa = Math.Min(1.5, tam);
            if (ini + tam <= q0 + 0.01) { longe = true; return (q0, faixa); }
            if (ini >= q1 - 0.01) { longe = true; return (q1 - faixa, faixa); }
            double a = Math.Max(ini, q0);
            return (a, Math.Min(ini + tam, q1) - a);
        }
        var (x, l) = Eixo(r.X, r.Largura, q.Left, q.Right);
        var (y, h) = Eixo(r.Y, r.Altura, q.Top, q.Bottom);
        return (new Rect(x, y, l, h), longe);
    }

    /// A distância sai daqui, da borda do que vai ser construído até a referência: é o que o jogador conta no jogo.
    public string Distancia(Referencia r)
    {
        double x0 = 0, y0 = 0, x1 = Largura, y1 = Altura;
        if (Areas is { Count: > 0 } l) (x0, y0, x1, y1) = (l.Min(a => a.X), l.Min(a => a.Y), l.Max(a => a.X + a.Largura), l.Max(a => a.Y + a.Altura));
        double direita = r.X - x1, esquerda = x0 - r.X - r.Largura, baixo = r.Y - y1, cima = y0 - r.Y - r.Altura;
        double h = Math.Max(direita, esquerda), v = Math.Max(baixo, cima);
        // Ao contrário de onde está a referência: diz onde a construção fica em relação a ela.
        string dv = baixo >= cima ? Tr("acima") : Tr("abaixo"), dh = direita >= esquerda ? Tr("à esquerda") : Tr("à direita");
        if (h < 0 && v < 0) return Tr("fica dentro da área da construção");
        if (h <= 0 && v <= 0) return Trf($"a construção encosta, logo {(v == 0 ? dv : dh)}");
        string N(double n) => (r.Aproximado ? Tr("uns ") : "") + $"{n:0.#}";
        var p = new List<string>();
        if (v > 0) p.Add($"{N(v)} {Un} {dv}");
        if (h > 0) p.Add($"{N(h)} {(v > 0 ? "" : Un + " ")}{dh}");
        return Tr("a construção fica ") + string.Join(Tr(" e "), p);
    }
}
