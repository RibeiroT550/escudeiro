using System.IO;

namespace Escudeiro;

/// De tempos em tempos manda os últimos momentos da partida, numa imagem só, e pede um comentário. Só no jogo em que foi ligado, e só com ele na frente.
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

    /// Quantos segundos antes do comentário ele começa a olhar. Antes disso não captura nada: não pesa no jogo.
    const int Olhar = 30;
    /// Só na memória, e só os últimos 30 segundos.
    readonly List<PrintGuardado> quadros = [];

    void GuardarQuadro(Jogo j)
    {
        if (Fotografar(j.Janela) is not { } jpg) return;
        quadros.Add(new(Tira.Reduzir(jpg), Agora()));
        if (quadros.Count > 6) quadros.RemoveAt(0);
    }

    /// Só os recentes, e sem repetir cena parada: quadro igual não conta nada e gasta da IA.
    List<PrintGuardado> UltimosQuadros(byte[] atual)
    {
        var l = new List<PrintGuardado>();
        byte[]? marca = null;
        foreach (var q in quadros.Where(q => (Agora() - q.Quando).TotalSeconds <= Olhar + 5))
        {
            var m = Nativo.Assinatura(q.Jpg);
            if (marca == null || Nativo.Diferenca(marca, m) >= 1) l.Add(q);
            marca = m;
        }
        if (marca != null && l.Count == 1 && Nativo.Diferenca(marca, atual) < 1) l.Clear();
        return l;
    }
    (string Jogo, string Id, DateTime Desde)? esperando;
    readonly Dictionary<string, List<string>> ditos = [];

    string nota = "";
    double Alvo => Math.Clamp(cfg.ParticipaMinutos, 2, 120) * 60;

    /// Para o jogador saber por que ainda não veio nada.
    public string Situacao(string jogo)
    {
        if (ponte() is not { } p) return "";
        if (esperando is { } e) return e.Jogo == jogo ? "Olhando a partida. O comentário já vem." : $"Olhando {e.Jogo} primeiro.";
        var estado = p.Estado(null);
        if (estado == EstadoIA.Desconectada) return "Esperando sua IA se conectar. Abra-a na pasta e cole o prompt.";
        int s = (int)Math.Ceiling(Alvo - (atual == jogo ? jogado : 0));
        return nota + (s <= 0 ? "Esperando sua IA terminar o que está fazendo." : $"Próximo comentário em {s / 60}:{s % 60:00}. O tempo só conta enquanto você joga.");
    }

    /// perguntou = o jogador espera uma resposta, e ela vem primeiro.
    public void Passo(double segundos, bool perguntou)
    {
        if (ponte() is not { } p) return;
        if (esperando is { } e) { Receber(p, e); return; }
        if (perguntou) { jogado = 0; return; } // acabou de conversar: não emenda um comentário
        if (cfg.ParticipaEm.Count == 0) return;
        // Só vale o jogo em foco. A telinha pode estar aberta ao lado: muita gente joga assim.
        var j = NaFrente();
        if (!cfg.ParticipaEm.Contains(j.Nome) || Navegador(cfg, j.Nome)) return;
        if (j.Nome != atual) { (atual, jogado, anterior, nota) = (j.Nome, 0, null, ""); quadros.Clear(); }
        // Conta tempo de jogo, não de relógio: sair para o navegador para a contagem.
        jogado += segundos;
        if (jogado < Alvo - Olhar || p.Estado(null) != EstadoIA.Ouvindo) return;
        if (jogado < Alvo) { GuardarQuadro(j); return; }
        Pedir(p, j, false);
    }

    /// O jogador pediu um comentário já. null = pedido feito; senão, o motivo.
    public string? Comentar(Jogo j)
    {
        if (ponte() is not { } p || !cfg.ParticipaEm.Contains(j.Nome) || Navegador(cfg, j.Nome)) return "Ligue o Participativo neste jogo primeiro.";
        if (esperando != null) return "Já pedi um comentário. Ele está a caminho.";
        if (p.Estado(null) != EstadoIA.Ouvindo) return "Sua IA não está ouvindo agora. Confira se ela está aberta na pasta e se terminou a resposta anterior.";
        if (j.Nome != atual) { (atual, anterior) = (j.Nome, null); quadros.Clear(); }
        return Pedir(p, j, true) ? null : nota.Trim();
    }

    bool Pedir(Ponte p, Jogo j, bool pedido)
    {
        var jpg = Fotografar(j.Janela);
        if (jpg == null) // coberto ou preto: tenta daqui a um minuto
        {
            jogado = Alvo - 60;
            nota = "Não consegui ver o jogo. Deixe-o em tela cheia sem bordas e sem janelas na frente. ";
            return false;
        }
        jogado = 0;
        var marca = Nativo.Assinatura(jpg);
        // Pausado ou parado no menu: não há nada novo para comentar, e cada comentário gasta da IA do jogador.
        if (!pedido && anterior != null && Nativo.Diferenca(anterior, marca) < 1) { nota = "A cena não mudou, então pulei uma vez. "; quadros.Clear(); return false; }
        anterior = marca;
        var antes = UltimosQuadros(marca);
        quadros.Clear();
        if (antes.Count > 0) jpg = Tira.Montar(antes, jpg, Agora());
        try
        {
            var estilo = Proximo(cfg.ParticipaEstilos, ultimoEstilo);
            var id = p.Perguntar(j.Nome, $"Comentário automático das {Agora():HH:mm}", "participativo", jpg, estilo: estilo, comentarios: ditos.GetValueOrDefault(j.Nome), quadros: antes.Count);
            ultimoEstilo = estilo;
            esperando = (j.Nome, id, Agora());
            nota = "";
            return true;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { nota = "Não consegui gravar na pasta. "; return false; } // tenta no próximo intervalo
    }

    void Receber(Ponte p, (string Jogo, string Id, DateTime Desde) e)
    {
        if (p.LerResposta(e.Jogo, e.Id) is not { } r)
        {
            // Comentário atrasado não serve: a cena já mudou.
            if ((Agora() - e.Desde).TotalMinutes > 8) { esperando = null; p.Cancelar(e.Jogo, e.Id); nota = "Sua IA não respondeu a tempo da última vez. "; }
            return;
        }
        esperando = null;
        p.ApagarPrint(e.Jogo, e.Id); // já foi visto; não acumula no disco
        if (string.IsNullOrWhiteSpace(r.Texto)) { nota = "Da última vez, sua IA achou melhor ficar quieta. "; return; } // a IA achou melhor ficar quieta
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
        if (atual == jogo) { (jogado, anterior, nota) = (0, null, ""); quadros.Clear(); }
    }

    public void Renomeado(string de, string para)
    {
        if (esperando is { } e && e.Jogo == de) esperando = e with { Jogo = para };
        if (ditos.Remove(de, out var l)) ditos[para] = l;
        if (atual == de) atual = para;
    }
}
