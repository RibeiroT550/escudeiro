using System.IO;

namespace Escudeiro;

/// De tempos em tempos manda os momentos em que mais coisa mudou, numa imagem só, e pede um comentário. Só no jogo em que foi ligado, e só com ele na frente.
public class Participativo(Config cfg, Func<Ponte?> ponte)
{
    public static readonly int[] Minutos = [2, 3, 5, 10, 15, 20, 30, 45, 60];
    public static (string Id, string Nome)[] Estilos => [("analise", Tr("Análise")), ("dica", Tr("Dica")), ("humor", Tr("Humor"))];
    /// Ligado num navegador, mandaria qualquer página aberta para a IA.
    static readonly string[] navegadores = ["browser", "navegador", "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "chromium", "waterfox", "librewolf", "yandex", "duckduckgo", "floorp", "thorium"];
    public static bool Navegador(string nome) => nome.ToLowerInvariant().Split(' ', '-', '_').Any(navegadores.Contains);
    /// Vale também para o navegador que o jogador renomeou: o que conta é o nome detectado.
    public static bool Navegador(Config cfg, string nome) => Navegador(nome) || cfg.Nomes.Any(n => n.Value == nome && Navegador(n.Key));

    /// Nome já corrigido pelo jogador; sem print.
    public Func<Jogo> NaFrente { get; init; } = () => { var j = Nativo.JanelaNaFrente(); return j with { Nome = cfg.NomeDe(j.Nome) }; };
    public Func<IntPtr, byte[]?> Fotografar { get; init; } = Nativo.Fotografar;
    /// Já reduzido, para pesar menos no jogo.
    public Func<IntPtr, byte[]?>? Quadro { get; init; }
    /// Quem está tapando o jogo.
    public Func<IntPtr, string?> Tapando { get; init; } = Nativo.NaFrenteDoJogo;
    public Func<DateTime> Agora { get; init; } = () => DateTime.Now;

    /// Jogo, id, resposta e se o jogador ainda está nele (senão, só fica no histórico).
    public event Action<string, string, Resposta, bool>? Comentou;

    /// Jogo e motivo de não ter conseguido olhar. Uma vez por motivo: repetir a cada minuto seria pior que o silêncio.
    public event Action<string, string>? Travou;
    readonly HashSet<string> avisados = [];
    public event Action<Material.Envio>? Enviou;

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
    /// A partida desde o último comentário, em seis pedaços iguais. De cada um fica só o quadro em que mais coisa mudou. Só na memória.
    const int Pedacos = 6;
    readonly (PrintGuardado Quadro, double Novidade)?[] pedacos = new (PrintGuardado, double)?[Pedacos];
    double olharEm;
    byte[]? marcaAntes;
    DateTime vistoEm;
    /// O quanto a tela mudou entre olhadas seguidas. Diz se a ação está alta ou baixa para este jogo.
    readonly List<double> movimentos = [];

    /// Em cada olhada do intervalo, se a tela tinha mudado. Quase tudo parado é carregamento, menu ou pausa.
    readonly List<bool> mexeu = [];
    bool adiado;
    /// Olhadas seguidas sem conseguir ver. Um carregamento deixa a tela preta por um instante: meio minuto de espera evita o alarme falso.
    int cegas;
    const int Insistir = 6;
    bool Parada => mexeu.Count >= 4 && mexeu.Count(m => !m) * 2 > mexeu.Count;
    /// Chamado antes de cada pedido à IA.
    public Action<string>? VaiPedir { get; set; }

    void Zerar()
    {
        mexeu.Clear();
        adiado = false;
        cegas = 0;
        Array.Clear(pedacos);
        olharEm = 0;
        movimentos.Clear();
        marcaAntes = null;
    }

    void Olhar(Jogo j, bool guardar)
    {
        if ((Quadro != null ? Quadro(j.Janela) : Fotografar(j.Janela) is { } g ? Tira.Reduzir(g) : null) is not { } jpg) return;
        var marca = Nativo.Assinatura(jpg);
        double mudou = marcaAntes == null ? 0 : Nativo.Diferenca(marcaAntes, marca);
        if (marcaAntes != null && (Agora() - vistoEm).TotalSeconds <= 7)
        {
            movimentos.Add(mudou);
            if (movimentos.Count > 10) movimentos.RemoveAt(0);
        }
        if (guardar && marcaAntes != null) mexeu.Add(mudou >= 1);
        (marcaAntes, vistoEm) = (marca, Agora());
        if (!guardar) return;
        int i = Math.Clamp((int)(jogado / Alvo * Pedacos), 0, Pedacos - 1);
        if (pedacos[i] is not { } p || mudou >= p.Novidade) pedacos[i] = (new(jpg, Agora()), mudou);
    }

    /// Menos movimento que o normal dos últimos segundos, ou quase parado.
    bool Calmo => movimentos.Count < 3 || movimentos[^1] < 4 || movimentos[^1] <= 0.7 * movimentos.Average();

    /// Sem repetir cena parada: quadro igual não conta nada e gasta da IA.
    List<PrintGuardado> Momentos(byte[] atual)
    {
        var l = new List<PrintGuardado>();
        byte[]? marca = null;
        foreach (var q in pedacos.Where(p => p != null).Select(p => p!.Value.Quadro).Where(q => (Agora() - q.Quando).TotalSeconds <= Alvo + 120)) // saiu do jogo no meio: o de antes já não importa
        {
            var m = Nativo.Assinatura(q.Jpg);
            if (marca == null || Nativo.Diferenca(marca, m) >= 1) l.Add(q);
            marca = m;
        }
        if (marca != null && l.Count == 1 && Nativo.Diferenca(marca, atual) < 1) l.Clear();
        return l;
    }

    double jogado;
    byte[]? anterior;
    (string Jogo, string Id, DateTime Desde, bool Pedido)? esperando;
    /// Chegou no meio da ação: espera ela baixar para o jogador conseguir ler.
    (string Jogo, string Id, Resposta R, DateTime Ate)? pronto;
    readonly Dictionary<string, List<string>> ditos = [];

    string nota = "";
    bool tapado;
    double Alvo => Math.Clamp(cfg.ParticipaMinutos, 2, 120) * 60;

    /// Para o jogador saber por que ainda não veio nada.
    public string Situacao(string jogo)
    {
        if (ponte() is not { } p) return "";
        if (pronto != null) return Tr("O comentário chegou. Vou mostrar quando a ação baixar.");
        if (esperando is { } e) return e.Jogo == jogo ? Tr("Olhando a partida. O comentário já vem.") : Trf($"Olhando {e.Jogo} primeiro.");
        var estado = p.Estado(null);
        if (estado == EstadoIA.Desconectada) return Tr("Começa quando sua IA se conectar.");
        if (tapado && cfg.ParticipaComJanelas) (tapado, nota) = (false, "");
        int s = (int)Math.Ceiling(Alvo - (atual == jogo ? jogado : 0));
        if (adiado && atual == jogo) return Tr("A tela está parada. Comento quando ela voltar a mudar.");
        if (cegas > 0 && atual == jogo) return Tr("A tela ficou preta. Tento de novo já.");
        return nota + (s <= 0 ? Tr("Esperando sua IA terminar o que está fazendo.") : Trf($"Próximo comentário em {s / 60}:{s % 60:00}. O tempo só conta enquanto você joga."));
    }

    /// perguntou = o jogador espera uma resposta, e ela vem primeiro.
    public void Passo(double segundos, bool perguntou)
    {
        if (ponte() is not { } p) return;
        if (pronto is { } c)
        {
            var f = NaFrente();
            bool no = f.Nome == c.Jogo;
            if (no) Olhar(f, false);
            if (no && !Calmo && Agora() < c.Ate) return;
            pronto = null;
            Comentou?.Invoke(c.Jogo, c.Id, c.R, no);
            return;
        }
        if (esperando is { } e) { Receber(p, e); return; }
        if (perguntou) { jogado = 0; Zerar(); return; } // acabou de conversar: não emenda um comentário
        if (cfg.ParticipaEm.Count == 0) return;
        // Só vale o jogo em foco. A telinha pode estar aberta ao lado: muita gente joga assim.
        var j = NaFrente();
        if (!cfg.ParticipaEm.Contains(j.Nome) || Navegador(cfg, j.Nome)) return;
        if (j.Nome != atual) { (atual, jogado, anterior, nota, adiado) = (j.Nome, 0, null, "", false); Zerar(); }
        // Conta tempo de jogo, não de relógio: sair para o navegador para a contagem.
        jogado += segundos;
        if (p.Estado(null) != EstadoIA.Ouvindo) return;
        if (jogado < Alvo)
        {
            // Umas quatro olhadas por pedaço bastam; no fim olha mais, para saber o ritmo da ação.
            if (jogado < olharEm && jogado < Alvo - 30) return;
            olharEm = jogado + Math.Clamp(Alvo / (Pedacos * 4), 5, 30);
            Olhar(j, true);
            return;
        }
        // Tela de carregamento: a IA responderia "nada a dizer" e gastaria quase o mesmo que um comentário. Espera a tela voltar a mudar.
        // Não para sempre: há jogo que quase não se mexe. No dobro do tempo, vale a regra de baixo, que só pula cena igual à do último pedido.
        adiado = Parada && jogado < Alvo * 2;
        if (adiado)
        {
            Olhar(j, true);
            if (mexeu.Count > 6) mexeu.RemoveRange(0, mexeu.Count - 6); // daqui em diante, só importa o último meio minuto
            if (Parada) return;
            adiado = false;
        }
        Pedir(p, j, false);
    }

    /// O jogador pediu um comentário já. null = pedido feito; senão, o motivo.
    public string? Comentar(Jogo j)
    {
        if (ponte() is not { } p || !cfg.ParticipaEm.Contains(j.Nome) || Navegador(cfg, j.Nome)) return Tr("Ligue o Participativo neste jogo primeiro.");
        if (esperando != null || pronto != null) return Tr("Já pedi um comentário. Ele está a caminho.");
        if (p.Estado(null) != EstadoIA.Ouvindo) return Tr("Sua IA não está ouvindo agora. Confira se ela está aberta na pasta e se terminou a resposta anterior.");
        if (j.Nome != atual) { (atual, anterior) = (j.Nome, null); Zerar(); }
        return Pedir(p, j, true) ? null : nota.Trim();
    }

    bool Pedir(Ponte p, Jogo j, bool pedido)
    {
        var jpg = Fotografar(j.Janela);
        if (jpg == null) // coberto ou preto: tenta daqui a um minuto
        {
            var quem = cfg.ParticipaComJanelas ? null : Tapando(j.Janela);
            if (!pedido && quem == null && ++cegas < Insistir) return false; // tenta na próxima olhada
            (jogado, cegas) = (Alvo - 60, 0);
            tapado = quem != null;
            nota = tapado ? Trf($"{quem} está na frente do jogo. Não olhei, para não mostrar essa janela à sua IA. Para permitir, marque \"Comentar com outra janela na frente\" na aba. ")
                : Tr("Não consegui ver o jogo. Deixe-o em tela cheia sem bordas. ");
            if (!pedido && avisados.Add($"{j.Nome}/{quem}")) Travou?.Invoke(j.Nome, nota.Trim());
            return false;
        }
        (jogado, tapado, adiado, cegas) = (0, false, false, 0);
        var marca = Nativo.Assinatura(jpg);
        // Pausado ou parado no menu: não há nada novo para comentar, e cada comentário gasta da IA do jogador.
        if (!pedido && anterior != null && Nativo.Diferenca(anterior, marca) < 1) { nota = Tr("A cena não mudou, então pulei uma vez. "); Zerar(); return false; }
        anterior = marca;
        var antes = Momentos(marca);
        Array.Clear(pedacos);
        mexeu.Clear();
        olharEm = 0;
        var agora = jpg;
        if (antes.Count > 0) jpg = Tira.Montar(antes, jpg, Agora());
        try
        {
            VaiPedir?.Invoke(j.Nome);
            var estilo = Proximo(cfg.ParticipaEstilos, ultimoEstilo);
            var id = p.Perguntar(j.Nome, Trf($"Comentário automático das {Agora():HH:mm}"), "participativo", jpg, estilo: estilo, comentarios: ditos.GetValueOrDefault(j.Nome), quadros: antes.Count, jogador: cfg.Chamar());
            ultimoEstilo = estilo;
            esperando = (j.Nome, id, Agora(), pedido);
            nota = "";
            Enviou?.Invoke(new(j.Nome, id, antes, agora, jpg));
            return true;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { nota = Tr("Não consegui gravar na pasta. "); return false; } // tenta no próximo intervalo
    }

    void Receber(Ponte p, (string Jogo, string Id, DateTime Desde, bool Pedido) e)
    {
        var f = NaFrente();
        bool no = f.Nome == e.Jogo;
        if (no && !e.Pedido && (Agora() - e.Desde).TotalSeconds < 60) Olhar(f, false);
        if (p.LerResposta(e.Jogo, e.Id) is not { } r)
        {
            // Comentário atrasado não serve: a cena já mudou.
            if ((Agora() - e.Desde).TotalMinutes > 8) { esperando = null; p.Cancelar(e.Jogo, e.Id); nota = Tr("Sua IA não respondeu a tempo da última vez. "); }
            return;
        }
        esperando = null;
        p.ApagarPrint(e.Jogo, e.Id); // já foi visto; não acumula no disco
        if (string.IsNullOrWhiteSpace(r.Texto)) { nota = Tr("Da última vez, sua IA achou melhor ficar quieta. "); return; } // a IA achou melhor ficar quieta
        if (!ditos.TryGetValue(e.Jogo, out var l)) ditos[e.Jogo] = l = [];
        l.Add(r.Texto.Length > 200 ? r.Texto[..200] : r.Texto);
        if (l.Count > 6) l.RemoveAt(0);
        if (no && !e.Pedido && !Calmo) { pronto = (e.Jogo, e.Id, r, Agora().AddSeconds(20)); return; }
        Comentou?.Invoke(e.Jogo, e.Id, r, no);
    }

    /// Vai trocar de partida: o comentário a caminho é da outra.
    public void Esquecer(string jogo)
    {
        if (esperando is { } e && e.Jogo == jogo) { esperando = null; ponte()?.Cancelar(e.Jogo, e.Id); }
        if (pronto?.Jogo == jogo) pronto = null;
        ditos.Remove(jogo);
        if (atual == jogo) { (jogado, anterior, nota) = (0, null, ""); Zerar(); }
    }

    public void Renomeado(string de, string para)
    {
        if (esperando is { } e && e.Jogo == de) esperando = e with { Jogo = para };
        if (pronto is { } c && c.Jogo == de) pronto = c with { Jogo = para };
        if (ditos.Remove(de, out var l)) ditos[para] = l;
        if (atual == de) atual = para;
    }
}
