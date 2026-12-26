using System.IO;

namespace Escudeiro;

/// De tempos em tempos manda um print e pede um comentário. Só no jogo em que foi ligado, e só com ele na frente.
public class Participativo(Config cfg, Func<Ponte?> ponte)
{
    public static readonly int[] Minutos = [2, 3, 5, 10, 15, 20, 30, 45, 60];
    public static readonly (string Id, string Nome)[] Estilos = [("analise", "Análise"), ("dica", "Dica"), ("humor", "Humor")];
    /// Ligado num navegador, mandaria qualquer página aberta para a IA.
    static readonly string[] navegadores = ["browser", "navegador", "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "chromium", "waterfox", "librewolf", "yandex", "duckduckgo", "floorp", "thorium"];
    public static bool Navegador(string nome) => nome.ToLowerInvariant().Split(' ', '-', '_').Any(navegadores.Contains);
    /// Vale também para o navegador que o jogador renomeou: o que conta é o nome detectado.
    public static bool Navegador(Config cfg, string nome) => Navegador(nome) || cfg.Nomes.Any(n => n.Value == nome && Navegador(n.Key));

    /// Nome já corrigido pelo jogador; sem print.
    public Func<Jogo> NaFrente { get; init; } = () => { var j = Nativo.JanelaNaFrente(); return j with { Nome = cfg.NomeDe(j.Nome) }; };
    public Func<IntPtr, byte[]?> Fotografar { get; init; } = Nativo.Fotografar;
    public Func<DateTime> Agora { get; init; } = () => DateTime.Now;

    /// Jogo, id, resposta e se o jogador ainda está nele (senão, só fica no histórico).
    public event Action<string, string, Resposta, bool>? Comentou;

    string? ultimoEstilo;

    /// O escolhido que vem depois do último, dando a volta. Lista vazia ou estranha vale como todos.
    public static string Proximo(List<string>? escolhidos, string? ultimo)
    {
        var fila = Estilos.Select(e => e.Id).ToList();
        int i = ultimo == null ? -1 : fila.IndexOf(ultimo);
        var daqui = fila.Skip(i + 1).Concat(fila.Take(i + 1)).ToList();
        return daqui.Find(e => escolhidos?.Contains(e) == true) ?? daqui[0];
    }

    string atual = "";
    double jogado;
    byte[]? anterior;
    (string Jogo, string Id, DateTime Desde)? esperando;
    readonly Dictionary<string, List<string>> ditos = [];

    /// aberta = telinha em uso; perguntou = o jogador espera uma resposta, e ela vem primeiro.
    public void Passo(double segundos, bool aberta, bool perguntou)
    {
        if (ponte() is not { } p) return;
        if (esperando is { } e) { Receber(p, e); return; }
        if (perguntou) { jogado = 0; return; } // acabou de conversar: não emenda um comentário
        if (aberta || cfg.ParticipaEm.Count == 0) return;
        var j = NaFrente();
        if (!cfg.ParticipaEm.Contains(j.Nome) || Navegador(cfg, j.Nome)) return;
        if (j.Nome != atual) (atual, jogado, anterior) = (j.Nome, 0, null);
        // Conta tempo de jogo, não de relógio: sair para o navegador para a contagem.
        jogado += segundos;
        double alvo = Math.Clamp(cfg.ParticipaMinutos, 2, 120) * 60;
        if (jogado < alvo || p.Estado(null) != EstadoIA.Ouvindo) return;
        var jpg = Fotografar(j.Janela);
        if (jpg == null) { jogado = alvo - 60; return; } // coberto ou preto: tenta daqui a um minuto
        jogado = 0;
        var marca = Nativo.Assinatura(jpg);
        // Pausado ou parado no menu: não há nada novo para comentar, e cada comentário gasta da IA do jogador.
        if (anterior != null && Nativo.Diferenca(anterior, marca) < 1) return;
        anterior = marca;
        try
        {
            var estilo = Proximo(cfg.ParticipaEstilos, ultimoEstilo);
            var id = p.Perguntar(j.Nome, $"Comentário automático das {Agora():HH:mm}", "participativo", jpg, estilo: estilo, comentarios: ditos.GetValueOrDefault(j.Nome));
            ultimoEstilo = estilo;
            esperando = (j.Nome, id, Agora());
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } // tenta no próximo intervalo
    }

    void Receber(Ponte p, (string Jogo, string Id, DateTime Desde) e)
    {
        if (p.LerResposta(e.Jogo, e.Id) is not { } r)
        {
            // Comentário atrasado não serve: a cena já mudou.
            if ((Agora() - e.Desde).TotalMinutes > 8) { esperando = null; p.Cancelar(e.Jogo, e.Id); }
            return;
        }
        esperando = null;
        p.ApagarPrint(e.Jogo, e.Id); // já foi visto; não acumula no disco
        if (string.IsNullOrWhiteSpace(r.Texto)) return; // a IA achou melhor ficar quieta
        if (!ditos.TryGetValue(e.Jogo, out var l)) ditos[e.Jogo] = l = [];
        l.Add(r.Texto.Length > 200 ? r.Texto[..200] : r.Texto);
        if (l.Count > 6) l.RemoveAt(0);
        Comentou?.Invoke(e.Jogo, e.Id, r, NaFrente().Nome == e.Jogo);
    }

    /// Vai trocar de partida: o comentário a caminho é da outra.
    public void Esquecer(string jogo)
    {
        if (esperando is { } e && e.Jogo == jogo) { esperando = null; ponte()?.Cancelar(e.Jogo, e.Id); }
        ditos.Remove(jogo);
        if (atual == jogo) (jogado, anterior) = (0, null);
    }

    public void Renomeado(string de, string para)
    {
        if (esperando is { } e && e.Jogo == de) esperando = e with { Jogo = para };
        if (ditos.Remove(de, out var l)) ditos[para] = l;
        if (atual == de) atual = para;
    }
}
