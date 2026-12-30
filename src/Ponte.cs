using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Escudeiro;

public record Pergunta(string Id, string Jogo, [property: JsonPropertyName("pergunta")] string Texto, string Tipo,
    string? Print, string ResponderEm, string Tarefas, string Memoria, string? PlantaAtual = null, string? MapaAtual = null,
    List<PrintEnviado>? PrintsGuardados = null, string? Instrucoes = null,
    string? Estilo = null, List<string>? ComentariosAnteriores = null, PartidaDaPergunta? Partida = null, string? MemoriaDoJogo = null,
    string? BuildAtual = null, List<string>? Andamento = null, string? DesenhoAtual = null, int? QuadrosAntes = null, string? ImagemDoJogador = null,
    /// Só nas vezes em que é para chamar pelo nome.
    string? Jogador = null);

public record PrintEnviado(string Arquivo, string Hora);
/// Fica só na memória até a pergunta sair.
public record PrintGuardado(byte[] Jpg, DateTime Quando);

public class Area
{
    public string Nome { get; set; } = "";
    public string? Tipo { get; set; }
    public string? Detalhe { get; set; }
    /// false para áreas abertas: plantação, pátio, rua.
    public bool Paredes { get; set; } = true;
    public double X { get; set; }
    public double Y { get; set; }
    public double Largura { get; set; } = 1;
    public double Altura { get; set; } = 1;
    [JsonIgnore] public Volume? Volume { get; set; }
}

public class Porta
{
    public double X { get; set; }
    public double Y { get; set; }
    /// cima, baixo, esquerda ou direita do quadrado.
    public string? Lado { get; set; }
    public double Largura { get; set; } = 1;
}

public class Andar
{
    public string Nome { get; set; } = "";
    public List<Area>? Areas { get; set; }
    public List<Porta>? Portas { get; set; }
    public List<Area>? Itens { get; set; }
}

public class Tabela
{
    public string? Titulo { get; set; }
    public List<string>? Colunas { get; set; }
    public List<List<JsonElement>>? Linhas { get; set; }
}

public partial class Planta
{
    public string? Titulo { get; set; }
    public double Largura { get; set; }
    public double Altura { get; set; }
    public List<Area>? Areas { get; set; }
    public List<Porta>? Portas { get; set; }
    public List<Area>? Itens { get; set; }
    public string? Notas { get; set; }
    /// Como o jogo chama a unidade da grade: quadrados, blocos, tiles, metros.
    public string? Unidade { get; set; }
    public List<Andar>? Andares { get; set; }

    /// Medidas calculadas aqui, nunca pela IA: é o que o jogador vai contar no jogo.
    public List<string> Medidas(Area a)
    {
        if (a.Volume is { } v) return MedidasDoVolume(a, v);
        var un = Un;
        var l = new List<string>();
        double g = Grossura, li = a.Largura - 2 * g, ai = a.Altura - 2 * g;
        if (a.Paredes && g > 0 && li > 0 && ai > 0)
        {
            l.Add(Trf($"{li:0.#} x {ai:0.#} livres ({li * ai:0.#} {un})"));
            l.Add(Trf($"{a.Largura:0.#} x {a.Altura:0.#} com paredes"));
        }
        else l.Add($"{a.Largura:0.#} x {a.Altura:0.#} ({a.Largura * a.Altura:0.#} {un})");
        if (!string.IsNullOrWhiteSpace(a.Detalhe)) l.Add(a.Detalhe.Trim());
        var dentro = (Itens ?? []).Where(i => AreaEm(i.X + i.Largura / 2, i.Y + i.Altura / 2) is { } n && Areas![n] == a)
            .GroupBy(i => i.Nome.TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9')).Select(g => g.Count() == 1 ? g.Key : $"{g.Count()}x {g.Key}").ToList();
        if (dentro.Count > 0) l.Add(Tr("Tem: ") + string.Join(", ", dentro));
        return l;
    }

    /// A menor área sob o ponto; na parede dividida, prefere quem tem o ponto no interior.
    public int? AreaEm(double x, double y)
    {
        if (Ordem != null)
        {
            int n = Ordem.FindLastIndex(i => Areas![i] is var a && x >= a.X && x < a.X + a.Largura && y >= a.Y && y < a.Y + a.Altura);
            return n < 0 ? null : Ordem[n];
        }
        double g = Grossura;
        var achadas = (Areas ?? []).Select((a, i) => (a, i)).Where(t => x >= t.a.X && x < t.a.X + t.a.Largura && y >= t.a.Y && y < t.a.Y + t.a.Altura)
            .OrderBy(t => x >= t.a.X + g && x < t.a.X + t.a.Largura - g && y >= t.a.Y + g && y < t.a.Y + t.a.Altura - g ? 0 : 1)
            .ThenBy(t => t.a.Largura * t.a.Altura).ToList();
        return achadas.Count == 0 ? null : achadas[0].i;
    }

    /// Erros comuns de IA ao desenhar: o usuário precisa saber antes de construir.
    public List<string> Problemas()
    {
        if (Ordem != null) return ProblemasDosVolumes();
        var p = new List<string>();
        var areas = Areas ?? [];
        foreach (var a in areas)
        {
            if (a.X < 0 || a.Y < 0 || a.X + a.Largura > Largura || a.Y + a.Altura > Altura)
                p.Add(Trf($"{a.Nome} passa do limite da planta"));
            bool porta = (Portas ?? []).Any(d => PortaEm(a, d));
            if (!porta && a.Paredes) p.Add(Trf($"{a.Nome} está sem porta"));
        }
        for (int i = 0; i < areas.Count; i++)
            for (int j = i + 1; j < areas.Count; j++)
            {
                Area a = areas[i], b = areas[j];
                double l = Math.Min(a.X + a.Largura, b.X + b.Largura) - Math.Max(a.X, b.X);
                double h = Math.Min(a.Y + a.Altura, b.Y + b.Altura) - Math.Max(a.Y, b.Y);
                if (l > Grossura + 0.01 && h > Grossura + 0.01) p.Add(Trf($"{a.Nome} e {b.Nome} se sobrepõem"));
            }
        return p;
    }
}

public class Resposta
{
    public string Texto { get; set; } = "";
    /// O texto é só uma pista; isto fica atrás de um botão.
    public string? Solucao { get; set; }
    /// Telas do jogo que faltaram para responder bem.
    public List<string>? PedirTelas { get; set; }
    public List<string>? Passos { get; set; }
    public List<string>? Tarefas { get; set; }
    public List<string>? TarefasConcluidas { get; set; }
    public Planta? Planta { get; set; }
    public Tabela? Tabela { get; set; }
    public Mapa? Mapa { get; set; }
    public Codigo? Codigo { get; set; }
    public Build? Build { get; set; }
    public Desenho? Desenho { get; set; }
    public Veredito? Veredito { get; set; }
    /// O que o aviso sobre o jogo diz: num "vale trocar?", a decisão vem antes de tudo.
    [JsonIgnore] public string Aviso => Veredito is { } v ? $"{v.Palavra}. {v.Resumo}".Trim() : Texto;
    /// A IA notou no print que o jogador recomeçou.
    public bool PareceNovaPartida { get; set; }
    /// Próximas perguntas que fazem sentido neste jogo; viram os botões da telinha.
    public List<string>? Sugestoes { get; set; }

    /// Tira itens vazios e corta exageros: um arquivo ruim não pode travar nem quebrar a telinha.
    public Resposta Limitar()
    {
        static List<T>? L<T>(List<T>? l, int max) => l?.Where(x => x != null).Take(max).ToList();
        static bool Ok(params double[] v) => v.All(x => Math.Abs(x) < 1e6);
        static List<Area>? A(List<Area>? l, int max) => L(l?.Where(a => a != null && a.Nome != null && Ok(a.X, a.Y, a.Largura, a.Altura)).ToList(), max);
        static List<Porta>? P(List<Porta>? l) => L(l?.Where(d => d != null && Ok(d.X, d.Y) && d.Largura is > 0 and <= 500).ToList(), 1000);
        Texto ??= "";
        if (Texto.Length > 20000) Texto = Texto[..20000] + "...";
        if (Solucao?.Length > 20000) Solucao = Solucao[..20000] + "...";
        if (string.IsNullOrWhiteSpace(Solucao)) Solucao = null;
        PedirTelas = L(PedirTelas?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().TrimEnd('.')).Select(t => t.Length > 80 ? t[..80] + "..." : t).ToList(), 3);
        Passos = L(Passos, 200);
        Tarefas = L(Tarefas, 200);
        TarefasConcluidas = L(TarefasConcluidas, 200);
        Sugestoes = L(Sugestoes, 10);
        if (Planta is { } p)
        {
            (p.Areas, p.Itens, p.Portas) = (A(p.Areas, 300), A(p.Itens, 1000), P(p.Portas));
            p.Andares = L(p.Andares, 30);
            p.Volumes = L(p.Volumes?.Where(v => v != null && v.Nome != null && Ok(v.X, v.Y, v.Z, v.Largura, v.Profundidade, v.Altura) && Math.Min(v.Largura, Math.Min(v.Profundidade, v.Altura)) > 0).ToList(), 300);
            p.Referencias = L(p.Referencias?.Where(r => r != null && r.Nome != null && Ok(r.X, r.Y, r.Largura, r.Altura) && Math.Min(r.Largura, r.Altura) > 0).ToList(), 20);
            foreach (var a in p.Andares ?? []) (a.Areas, a.Itens, a.Portas) = (A(a.Areas, 300), A(a.Itens, 1000), P(a.Portas));
        }
        if (Tabela is { } t) { t.Colunas = L(t.Colunas, 6); t.Linhas = L(t.Linhas, 200); }
        Build?.Arrumar();
        Desenho?.Arrumar();
        if (Veredito is { } x) (x.Resumo, x.AFavor, x.Contra) = (x.Resumo ?? "", L(x.AFavor, 5), L(x.Contra, 5));
        if (Codigo is { } c) c.Linhas = c.Linhas?.Where(x => x != null).SelectMany(Escudeiro.Codigo.Limpar).ToList();
        if (Mapa is { } m) m.Pontos = L(m.Pontos?.Where(k => k != null && k.Nome != null && Math.Abs(k.X ?? 0) < 1e9 && Math.Abs(k.Y ?? 0) < 1e9).ToList(), 200);
        return this;
    }
}

public record ResumoJogo(string Nome, int Perguntas, DateTime Ultima, int Prints, long BytesPrints, int Partidas = 1);

public record Conversa(string Id, string Pergunta, Resposta Resposta, string? Estilo = null)
{
    public bool Comentario => Ponte.EhComentario(Id);
}

public class Tarefa { public string Texto { get; set; } = ""; public bool Feita { get; set; } }

/// Parada = pegou a pergunta há tanto tempo que deve ter travado ou sido fechada.
public enum EstadoIA { Desconectada, Ouvindo, Lendo, Parada }

/// A pasta escolhida pelo usuário é a única ligação entre o app e a IA.
public partial class Ponte
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Raiz { get; }
    string Sinal => Path.Combine(Raiz, ".escudeiro", "ia.txt");

    public Ponte(string raiz)
    {
        Raiz = raiz;
        Directory.CreateDirectory(Path.Combine(raiz, ".escudeiro"));
        Gravar(Path.Combine(raiz, ".escudeiro", "esperar.ps1"), Script("esperar.ps1"));
        Gravar(Path.Combine(raiz, ".escudeiro", "entregar.ps1"), Script("entregar.ps1"));
        Gravar(Path.Combine(raiz, "PROMPT.md"), Prompt);
        // Permissões mínimas para o Claude Code. Se já houver um arquivo ali, é do usuário: não mexe.
        // Se for o nosso de uma versão anterior, sem mudanças, atualiza.
        if (!File.Exists(Permissoes) || Marca(File.ReadAllText(Permissoes)) is "e8d7fadd31584a36" or "f0241258ecbcdd7b" or "4ab65a422ac22ba4") Gravar(Permissoes, Recurso("claude-settings.json"));
    }

    string Permissoes => Path.Combine(Raiz, ".claude", "settings.json");

    /// As instruções completas, que ficam na pasta.
    public string Prompt => Instrucoes.Replace("{{PASTA}}", Raiz).Replace("{{VERSAO}}", Versao);

    /// No idioma do jogador: ele pode abrir o arquivo e saber o que a IA dele está seguindo. Um teste cobra que as versões peçam o mesmo.
    static string Instrucoes => Recurso(Idioma.Atual == "en" ? "PROMPT.en.md" : "PROMPT.md");

    /// O que os scripts escrevem aparece no terminal da IA: cada [[texto]] sai no idioma do jogador.
    internal static string Script(string nome) => System.Text.RegularExpressions.Regex.Replace(Recurso(nome), @"\[\[(.+?)\]\]", m => Tr(m.Groups[1].Value));

    /// Muda sozinha quando o texto ou o idioma muda. Vai em cada pergunta, para a IA saber que precisa reler.
    public static string Versao => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Instrucoes.Replace("\r", ""))))[..8].ToLowerInvariant();

    /// O texto curto que o jogador cola na IA. O arquivo para onde ele aponta é regravado, caso tenha sido apagado ou mexido.
    public string Convite()
    {
        try { Gravar(Path.Combine(Raiz, "PROMPT.md"), Prompt); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // aberto em outro programa: vale o que já está lá
        return Recurso(Idioma.Atual == "en" ? "CONVITE.en.md" : "CONVITE.md").Replace("{{PASTA}}", Raiz);
    }

    static string Marca(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(s.Replace("\r", ""))))[..16].ToLowerInvariant();

    internal static string Recurso(string nome)
    {
        using var s = typeof(Ponte).Assembly.GetManifestResourceStream(nome)!;
        return new StreamReader(s).ReadToEnd();
    }

    // Grava ao lado e troca: quem lê nunca pega arquivo pela metade.
    internal static void Gravar(string destino, string texto)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        File.WriteAllText(destino + ".tmp", texto, new UTF8Encoding(false));
        // Quem estiver lendo o arquivo nesse instante impede a troca; é coisa de milissegundos.
        for (int i = 0; ; i++)
            try { File.Move(destino + ".tmp", destino, true); return; }
            catch (Exception e) when (i < 8 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(25); }
    }

    public static string NomeDePasta(string nome)
    {
        var limpo = string.Concat(nome.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim(' ', '.');
        if (limpo.Length > 60) limpo = limpo[..60].Trim(' ', '.');
        // CON, NUL e companhia são dispositivos no Windows, com ou sem extensão.
        if (System.Text.RegularExpressions.Regex.IsMatch(limpo, @"^(con|prn|aux|nul|com\d|lpt\d)\s*(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) limpo = "_" + limpo;
        return limpo.Length == 0 ? Tr("Jogo") : limpo;
    }

    /// Fora de Documentos de propósito: lá ficam saves de jogos e, em muitos PCs, tudo vai para a nuvem.
    public static string PastaPadrao => PastaDeTrabalho(Propria(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".escudeiro"));

    /// Até a 0.21 o app se chamava Escudeiro. Quem já tem a pasta com esse nome continua nela; "marca" é o que prova que ela é nossa.
    public static string Propria(string onde, string marca)
    {
        string nova = Path.Combine(onde, "HudMate"), antiga = Path.Combine(onde, "Escudeiro");
        return !Path.Exists(Path.Combine(nova, marca)) && Path.Exists(Path.Combine(antiga, marca)) ? antiga : nova;
    }

    /// Pasta de jogo é a que tem "perguntas": as outras não são nossas e nunca são tocadas.
    public List<ResumoJogo> Jogos()
    {
        var l = new List<ResumoJogo>();
        foreach (var d in new DirectoryInfo(Raiz).EnumerateDirectories())
        {
            var q = new DirectoryInfo(Path.Combine(d.FullName, "perguntas"));
            if (!q.Exists) continue;
            var qs = q.GetFiles("*.json").Where(f => !EhComentario(f.Name)).ToArray();
            var prints = PastasDePrints(d.Name).SelectMany(p => new DirectoryInfo(p).GetFiles("*.jpg")).ToArray();
            int partidas = Directory.Exists(Do(d.Name, "partidas")) ? Directory.GetDirectories(Do(d.Name, "partidas")).Length + 1 : 1;
            l.Add(new ResumoJogo(d.Name, qs.Length, qs.Length == 0 ? d.LastWriteTime : qs.Max(f => f.LastWriteTime), prints.Length, prints.Sum(f => f.Length), partidas));
        }
        return [.. l.OrderByDescending(j => j.Ultima)];
    }

    public string PastaDoJogo(string jogo) => Do(jogo);

    /// Se já existir um jogo com o nome novo, junta os dois sem perder nada.
    public void Renomear(string de, string para)
    {
        string a = Do(de), b = Do(para);
        if (a == b || !Directory.Exists(a)) return;
        if (a.Equals(b, StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(a, a + ".tmp");
            Directory.Move(a + ".tmp", b);
            return;
        }
        if (!Directory.Exists(b)) { Directory.Move(a, b); return; }

        var tarefas = LerTarefas(para);
        tarefas.AddRange(LerTarefas(de).Where(t => !tarefas.Any(x => x.Texto.Equals(t.Texto, StringComparison.CurrentCultureIgnoreCase))));
        if (tarefas.Count > 0) SalvarTarefas(para, tarefas);
        foreach (var nome in new[] { "memoria.md", "jogo.md" })
        {
            string ma = Path.Combine(a, nome), mb = Path.Combine(b, nome);
            if (!File.Exists(ma)) continue;
            Gravar(mb, (File.Exists(mb) ? File.ReadAllText(mb).TrimEnd() + "\n\n" : "") + File.ReadAllText(ma));
            File.Delete(ma);
        }
        if (Directory.Exists(Path.Combine(a, "partidas")))
            foreach (var d in Directory.GetDirectories(Path.Combine(a, "partidas"))) MoverUm(d, Livre(Path.Combine(b, "partidas"), Path.GetFileName(d)));
        foreach (var sub in new[] { "perguntas", "respostas", "prints" })
        {
            var origem = Path.Combine(a, sub);
            if (!Directory.Exists(origem)) continue;
            Directory.CreateDirectory(Path.Combine(b, sub));
            foreach (var f in Directory.GetFiles(origem)) File.Move(f, Path.Combine(b, sub, Path.GetFileName(f)));
        }
        File.Delete(Path.Combine(a, "partida.json"));
        File.Delete(Path.Combine(a, "tarefas.json"));
        // Só apaga o que ficou vazio: arquivo que não é nosso continua lá.
        foreach (var d in Directory.GetDirectories(a).Append(a))
            if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
    }

    /// Leva os jogos para outra pasta e tira daqui só o que é do HudMate.
    public Ponte MudarPara(string nova)
    {
        var destino = new Ponte(nova);
        if (Path.GetFullPath(nova).TrimEnd('\\').Equals(Path.GetFullPath(Raiz).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return destino;
        var jogos = Jogos();
        var repetido = jogos.Find(j => Directory.Exists(destino.Do(j.Nome)));
        if (repetido != null) throw new IOException(Trf($"Já existe {repetido.Nome} na pasta nova."));
        var levados = new List<string>();
        try
        {
            foreach (var j in jogos) { Mover(Path.Combine(Raiz, j.Nome), destino.Do(j.Nome)); levados.Add(j.Nome); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            foreach (var n in levados) Mover(destino.Do(n), Path.Combine(Raiz, n)); // ou vai tudo, ou nada
            throw;
        }
        try
        {
            File.Delete(Path.Combine(Raiz, "PROMPT.md"));
            Directory.Delete(Path.Combine(Raiz, ".escudeiro"), true);
            if (File.Exists(Permissoes) && File.ReadAllText(Permissoes) == Recurso("claude-settings.json"))
            {
                File.Delete(Permissoes);
                var d = Path.GetDirectoryName(Permissoes)!;
                if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // sobra inofensiva: os jogos já foram
        return destino;
    }

    // Entre discos diferentes o Windows não move pastas: copia tudo e só então apaga a origem.
    static void Mover(string de, string para)
    {
        if (Path.GetPathRoot(Path.GetFullPath(de)) == Path.GetPathRoot(Path.GetFullPath(para))) { Directory.Move(de, para); return; }
        foreach (var f in Directory.GetFiles(de, "*", SearchOption.AllDirectories))
        {
            var alvo = Path.Combine(para, Path.GetRelativePath(de, f));
            Directory.CreateDirectory(Path.GetDirectoryName(alvo)!);
            File.Copy(f, alvo);
        }
        Directory.Delete(de, true);
    }

    /// Pasta com outras coisas ganha uma subpasta própria, para não misturar com saves e documentos.
    public static string PastaDeTrabalho(string escolhida) =>
        !Directory.Exists(escolhida) || Directory.Exists(Path.Combine(escolhida, ".escudeiro")) || !Directory.EnumerateFileSystemEntries(escolhida).Any()
            ? escolhida : Propria(escolhida, ".escudeiro");

    /// Quem mais grava na pasta também manda nela: na nuvem ou na rede, os prints saem do PC e o script de espera pode ser trocado.
    public static bool Compartilhada(string pasta)
    {
        var p = Path.GetFullPath(pasta);
        if (p.StartsWith(@"\\")) return true;
        try { if (new DriveInfo(Path.GetPathRoot(p)!).DriveType == DriveType.Network) return true; } catch (ArgumentException) { }
        return p.Split('\\').Any(d => new[] { "OneDrive", "Dropbox", "Google Drive", "Meu Drive", "My Drive", "iCloudDrive" }.Any(n => d.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
    }

    IEnumerable<FileInfo> TodosOsPrints() => Jogos().SelectMany(j => PastasDePrints(j.Nome)).SelectMany(d => new DirectoryInfo(d).GetFiles("*.jpg"));

    /// Os com mais de tantos dias e, se o resto ainda passar do limite, os mais antigos dele.
    public List<string> PrintsDemais(int dias, long maximo)
    {
        long soma = 0;
        return [.. TodosOsPrints().OrderByDescending(f => f.LastWriteTime).Where(f => (soma += f.Length) > maximo || f.LastWriteTime < DateTime.Now.AddDays(-dias)).Select(f => f.FullName)];
    }

    /// Imagem de comentário automático que sobrou porque o app fechou antes da resposta.
    public void ApagarRestos()
    {
        foreach (var f in TodosOsPrints().Where(f => EhComentario(f.Name) && f.LastWriteTime < DateTime.Now.AddHours(-1)).ToList())
            try { f.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    string Do(string jogo, params string[] resto) => Path.Combine([Raiz, NomeDePasta(jogo), .. resto]);

    public string Perguntar(string jogo, string texto, string tipo, byte[]? jpg, string? idDaPlanta = null, string? idDoMapa = null, IReadOnlyList<PrintGuardado>? guardados = null, string? estilo = null, List<string>? comentarios = null, string? idDaBuild = null, List<string>? andamento = null, string? idDoDesenho = null, int quadros = 0, byte[]? imagem = null, string? jogador = null)
    {
        var id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + (tipo == "participativo" ? Comentario : "");
        var g = NomeDePasta(jogo);
        var partida = PartidaAtual(jogo);
        bool nova = PerguntasEm(Do(jogo)).Length == 0;
        Directory.CreateDirectory(Do(jogo, "respostas"));
        guardados ??= [];
        if (jpg != null || imagem != null || guardados.Count > 0) Directory.CreateDirectory(Do(jogo, "prints"));
        if (jpg != null) File.WriteAllBytes(Do(jogo, "prints", id + ".jpg"), jpg);
        if (imagem != null) File.WriteAllBytes(Do(jogo, "prints", id + "-imagem.jpg"), imagem);
        for (int i = 0; i < guardados.Count; i++) File.WriteAllBytes(Do(jogo, "prints", $"{id}-{i + 1}.jpg"), guardados[i].Jpg);
        Gravar(Do(jogo, "perguntas", id + ".json"), JsonSerializer.Serialize(new Pergunta(id, jogo, texto, tipo,
            jpg == null ? null : $"{g}/prints/{id}.jpg", $"{g}/respostas/{id}.json",
            $"{g}/tarefas.json", $"{g}/memoria.md", idDaPlanta == null ? null : $"{g}/respostas/{idDaPlanta}.json",
            idDoMapa == null ? null : $"{g}/respostas/{idDoMapa}.json",
            guardados.Count == 0 ? null : [.. guardados.Select((x, i) => new PrintEnviado($"{g}/prints/{id}-{i + 1}.jpg", x.Quando.ToString("HH:mm:ss")))], Versao, estilo, comentarios, new PartidaDaPergunta(partida.Id, partida.Nome, nova), $"{g}/jogo.md",
            idDaBuild == null ? null : $"{g}/respostas/{idDaBuild}.json", andamento is { Count: > 0 } ? andamento : null, idDoDesenho == null ? null : $"{g}/respostas/{idDoDesenho}.json", quadros == 0 ? null : quadros, imagem == null ? null : $"{g}/prints/{id}-imagem.jpg", jogador), Json));
        return id;
    }

    /// Fim do id dos comentários automáticos: não podem empurrar plantas e respostas para fora do histórico.
    const string Comentario = "-c";
    internal static bool EhComentario(string arquivo) => Path.GetFileNameWithoutExtension(arquivo).EndsWith(Comentario);

    public void Cancelar(string jogo, string id)
    {
        if (Directory.Exists(Do(jogo, "perguntas"))) File.Delete(Do(jogo, "perguntas", id + ".json"));
        ApagarPrint(jogo, id);
    }

    public void ApagarPrint(string jogo, string id)
    {
        // A cópia que a IA abre sai junto, se ainda for desta pergunta.
        try { if (File.ReadAllText(Path.Combine(Raiz, ".escudeiro", "ia.txt")).Trim() == id) File.Delete(Path.Combine(Raiz, ".escudeiro", "print.jpg")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (!Directory.Exists(Do(jogo, "prints"))) return;
        try { foreach (var f in Directory.GetFiles(Do(jogo, "prints"), id + "*.jpg")) File.Delete(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // a IA pode estar lendo; sobra só a imagem
    }

    public string? PrintDe(string jogo, string id)
    {
        var f = Do(jogo, "prints", Path.GetFileNameWithoutExtension(id) + ".jpg");
        return File.Exists(f) ? f : null;
    }

    /// Um campo fora do formato não pode esconder o resto da resposta. Campo repetido: vale o último que estiver certo.
    static Resposta? Aproveitar(string bruto)
    {
        try
        {
            using var d = JsonDocument.Parse(bruto, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (d.RootElement.ValueKind != JsonValueKind.Object) return null;
            var bons = new Dictionary<string, JsonElement>();
            var ruins = new List<string>();
            foreach (var c in d.RootElement.EnumerateObject())
                try { JsonSerializer.Deserialize<Resposta>(JsonSerializer.Serialize(new Dictionary<string, JsonElement> { [c.Name] = c.Value }), Json); bons[c.Name] = c.Value; }
                catch (JsonException) { ruins.Add(c.Name); }
            ruins = [.. ruins.Distinct().Where(n => !bons.ContainsKey(n))];
            if (ruins.Contains("texto") || JsonSerializer.Deserialize<Resposta>(JsonSerializer.Serialize(bons), Json) is not { } r) return null;
            if (ruins.Count > 0) r.Texto = (r.Texto + Trf($"\n\nNão consegui mostrar: {string.Join(", ", ruins)}. Peça de novo para sua IA.")).Trim();
            return r;
        }
        catch (JsonException) { return null; }
    }

    /// null = ainda não chegou (ou a IA ainda está gravando).
    public Resposta? LerResposta(string jogo, string id)
    {
        var f = Do(jogo, "respostas", id + ".json");
        if (!File.Exists(f)) return null;
        string bruto;
        try
        {
            // Resposta de verdade tem poucos KB. Arquivo enorme travaria a telinha no meio do jogo.
            if (new FileInfo(f).Length > 512 * 1024) return new Resposta { Texto = Tr("A resposta veio grande demais para mostrar. Peça uma versão mais curta para sua IA.") };
            bruto = File.ReadAllText(f);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        try
        {
            var r = JsonSerializer.Deserialize<Resposta>(bruto, Json);
            if (r != null) return r.Limitar();
        }
        catch (JsonException) { }
        if (Aproveitar(bruto) is { } parte) return parte.Limitar();
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromSeconds(4)) return null;
        return new Resposta { Texto = Tr("A IA respondeu fora do formato combinado. O que ela escreveu:\n\n") + bruto }.Limitar();
    }

    /// Da mais antiga para a mais nova.
    public List<Conversa> Historico(string jogo, int max = 60)
    {
        var dir = Do(jogo, "respostas");
        var lista = new List<Conversa>();
        if (!Directory.Exists(dir)) return lista;
        var todos = Directory.GetFiles(dir, "*.json").Order().ToList();
        foreach (var f in todos.Where(f => !EhComentario(f)).TakeLast(max).Concat(todos.Where(EhComentario).TakeLast(30)).Order())
        {
            var id = Path.GetFileNameWithoutExtension(f);
            // Resposta que chegou depois de cancelada ou de trocar de partida: ninguém mais a espera.
            if (!File.Exists(Do(jogo, "perguntas", id + ".json"))) continue;
            if (LerResposta(jogo, id) is { } r) lista.Add(new Conversa(id, TextoDaPergunta(jogo, id), r, EstiloDaPergunta(jogo, id)));
        }
        return lista;
    }

    public string TextoDaPergunta(string jogo, string id) => LerPergunta(Do(jogo, "perguntas", id + ".json"))?.Texto ?? "";

    /// Só nos comentários do Participativo.
    public string? EstiloDaPergunta(string jogo, string id) => EhComentario(id) ? LerPergunta(Do(jogo, "perguntas", id + ".json"))?.Estilo : null;

    static Pergunta? LerPergunta(string arquivo)
    {
        try { return JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(arquivo), Json); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public List<Tarefa> Tarefas(string jogo)
    {
        try { return LerTarefas(jogo); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// Para quem vai gravar por cima: arquivo preso é erro, não lista vazia.
    List<Tarefa> LerTarefas(string jogo)
    {
        var f = Do(jogo, "tarefas.json");
        if (LerTexto(f) is not { } texto) return [];
        try { return [.. (JsonSerializer.Deserialize<List<Tarefa>>(texto, Json) ?? []).Where(t => t?.Texto != null)]; }
        catch (JsonException) { File.Copy(f, f + ".ruim", true); return []; }
    }

    /// null = o arquivo não existe. Preso por outro programa, tenta de novo; se não soltar, é erro.
    internal static string? LerTexto(string arquivo, int tentativas = 8)
    {
        for (int i = 0; ; i++)
            try { return File.ReadAllText(arquivo); }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
            catch (Exception e) when (i < tentativas && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(25); }
    }

    public void SalvarTarefas(string jogo, List<Tarefa> t) => Gravar(Do(jogo, "tarefas.json"), JsonSerializer.Serialize(t, Json));

    public void Mesclar(string jogo, Resposta r)
    {
        if (r.Tarefas is not { Count: > 0 } && r.TarefasConcluidas is not { Count: > 0 }) return;
        var lista = LerTarefas(jogo);
        Tarefa? Achar(string s) => lista.Find(t => t.Texto.Trim().Equals(s.Trim(), StringComparison.CurrentCultureIgnoreCase));
        foreach (var s in r.Tarefas ?? [])
            if (!string.IsNullOrWhiteSpace(s) && Achar(s) == null) lista.Add(new Tarefa { Texto = s.Trim() });
        foreach (var s in r.TarefasConcluidas ?? [])
            if (Achar(s) is { } t) t.Feita = true;
        SalvarTarefas(jogo, lista);
    }

    /// Nem uma planta 3D corrigida três vezes leva tanto.
    static readonly TimeSpan Demais = TimeSpan.FromMinutes(12);

    /// Perguntas que ficaram sem resposta quando o app fechou: a mais nova continua valendo, se for de agora há pouco. As outras
    /// saem da fila, senão a IA gastaria do plano com o que ninguém mais espera.
    public (string Jogo, string Id, DateTime Desde)? RetomarPendente()
    {
        var abertas = new List<(string Jogo, string Id, DateTime Desde)>();
        foreach (var d in Directory.GetDirectories(Raiz).Select(d => Path.GetFileName(d)!).Where(d => Directory.Exists(Path.Combine(Raiz, d, "perguntas"))))
            foreach (var id in Directory.GetFiles(Path.Combine(Raiz, d, "perguntas"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)))
                if (id.Length >= 19 && DateTime.TryParseExact(id[..19], "yyyyMMdd-HHmmss-fff", null, System.Globalization.DateTimeStyles.None, out var quando) && !File.Exists(Path.Combine(Raiz, d, "respostas", id + ".json")))
                    abertas.Add((d, id, quando));
        var vale = abertas.Where(a => !EhComentario(a.Id) && DateTime.Now - a.Desde < TimeSpan.FromMinutes(10)).OrderBy(a => a.Id).Select(a => ((string, string, DateTime)?)a).LastOrDefault();
        foreach (var a in abertas.Where(a => a != vale))
            try { Cancelar(a.Jogo, a.Id); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return vale;
    }

    /// Parada à espera de pergunta, neste instante: não está no meio de nada.
    public bool Escutando
    {
        get
        {
            try { return File.Exists(Sinal) && DateTime.UtcNow - File.GetLastWriteTimeUtc(Sinal) < TimeSpan.FromSeconds(8) && File.ReadAllText(Sinal).Trim() == "ouvindo"; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    /// O esperar.ps1 renova o sinal enquanto espera e grava o id quando entrega uma pergunta.
    public EstadoIA Estado(string? pendente)
    {
        try
        {
            if (!File.Exists(Sinal)) return EstadoIA.Desconectada;
            var idade = DateTime.UtcNow - File.GetLastWriteTimeUtc(Sinal);
            var texto = File.ReadAllText(Sinal).Trim();
            if (pendente != null && texto == pendente) return idade < Demais ? EstadoIA.Lendo : EstadoIA.Parada;
            // Entre uma resposta e a próxima espera, a IA leva um tempo para voltar.
            return idade < TimeSpan.FromSeconds(texto == "ouvindo" ? 8 : 90) ? EstadoIA.Ouvindo : EstadoIA.Desconectada;
        }
        catch (IOException) { return EstadoIA.Ouvindo; }
    }
}
