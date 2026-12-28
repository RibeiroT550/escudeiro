using System.IO;
using System.Text.Json;

namespace Escudeiro;

/// O id não muda quando o jogador troca o nome: é por ele que a IA sabe que a partida é outra.
public record Partida(string Id, string Nome);
public record PartidaGuardada(string Pasta, string Nome, int Perguntas, DateTime Ultima, string UltimaPergunta);
/// O que vai em cada pergunta. Nova = ainda não houve nenhuma pergunta nela.
public record PartidaDaPergunta(string Id, string Nome, bool Nova);

/// A partida atual fica direto na pasta do jogo, onde a IA sempre olhou; as outras esperam em "partidas".
/// Trocar é só mover pastas: instantâneo, e a IA nunca enxerga duas ao mesmo tempo.
public partial class Ponte
{
    static readonly string[] DaPartida = ["perguntas", "respostas", "prints", "tarefas.json", "memoria.md", "partida.json"];

    public Partida PartidaAtual(string jogo) => LerPartida(Do(jogo)) ?? new Partida("1", Tr("Partida 1"));

    static Partida? LerPartida(string pasta)
    {
        try { return JsonSerializer.Deserialize<Partida>(File.ReadAllText(Path.Combine(pasta, "partida.json")), Json) is { Id: { Length: > 0 }, Nome: { Length: > 0 } } p ? p : null; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    static FileInfo[] PerguntasEm(string pasta) =>
        new DirectoryInfo(Path.Combine(pasta, "perguntas")) is { Exists: true } q ? [.. q.GetFiles("*.json").Where(f => !EhComentario(f.Name))] : [];

    public List<PartidaGuardada> Partidas(string jogo)
    {
        var raiz = new DirectoryInfo(Do(jogo, "partidas"));
        if (!raiz.Exists) return [];
        return [.. raiz.GetDirectories().Select(d => Resumir(d, LerPartida(d.FullName)?.Nome ?? d.Name)).OrderByDescending(p => p.Ultima)];
    }

    public PartidaGuardada ResumoDaAtual(string jogo) => Resumir(new DirectoryInfo(Do(jogo)), PartidaAtual(jogo).Nome);

    /// A última pergunta ajuda a lembrar qual partida é qual.
    static PartidaGuardada Resumir(DirectoryInfo d, string nome)
    {
        var q = PerguntasEm(d.FullName);
        return new PartidaGuardada(d.Name, nome, q.Length, q.Length == 0 ? d.LastWriteTime : q.Max(f => f.LastWriteTime), q.Length == 0 ? "" : LerPergunta(q.MaxBy(f => f.Name)!.FullName)?.Texto ?? "");
    }

    public string ProximoNome(string jogo)
    {
        var nomes = Partidas(jogo).Select(p => p.Nome).Append(PartidaAtual(jogo).Nome).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        int n = nomes.Count + 1;
        while (nomes.Contains(Trf($"Partida {n}"))) n++;
        return Trf($"Partida {n}");
    }

    /// Sem pergunta, tarefa nem memória, não há o que guardar.
    public bool PartidaVazia(string jogo) => PerguntasEm(Do(jogo)).Length == 0 && Tarefas(jogo).Count == 0 && !File.Exists(Do(jogo, "memoria.md"));

    public void NomearPartida(string jogo, string nome) =>
        Gravar(Do(jogo, "partida.json"), JsonSerializer.Serialize(PartidaAtual(jogo) with { Nome = Curto(nome) }, Json));

    static string Curto(string nome) { nome = nome.Trim(); return nome.Length > 40 ? nome[..40].Trim() : nome; }

    /// Guarda a atual e começa outra em branco. As regras do jogo (jogo.md) continuam valendo.
    public void NovaPartida(string jogo, string? nome = null)
    {
        if (PartidaVazia(jogo)) return;
        nome = string.IsNullOrWhiteSpace(nome) ? ProximoNome(jogo) : Curto(nome);
        var regras = File.Exists(Do(jogo, "memoria.md")) && !File.Exists(Do(jogo, "jogo.md")) ? RegrasDoJogo(File.ReadAllText(Do(jogo, "memoria.md"))) : "";
        MoverTudo(Guardar(jogo));
        if (regras != "") Gravar(Do(jogo, "jogo.md"), regras);
        Directory.CreateDirectory(Do(jogo, "perguntas")); // é o que diz que a pasta é de um jogo nosso
        Gravar(Do(jogo, "partida.json"), JsonSerializer.Serialize(new Partida(DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), nome), Json));
    }

    /// Até a 0.9 tudo ia para uma memória só. O que vale para qualquer partida: os mods e "Como se constrói".
    static string RegrasDoJogo(string memoria)
    {
        var fica = new List<string>();
        bool secao = false;
        foreach (var l in memoria.Replace("\r", "").Split('\n'))
        {
            var t = l.TrimStart(' ', '-', '*');
            if (l.StartsWith('#')) secao = l.Contains("Como se constrói", StringComparison.CurrentCultureIgnoreCase);
            if (secao || t.StartsWith("Mods", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Como se constrói", StringComparison.CurrentCultureIgnoreCase)) fica.Add(l);
        }
        return string.Join("\n", fica).Trim();
    }

    public void ContinuarPartida(string jogo, string pasta)
    {
        var de = Do(jogo, "partidas", Path.GetFileName(pasta));
        if (!Directory.Exists(de)) throw new IOException(Tr("Essa partida não está mais na pasta."));
        bool vazia = PartidaVazia(jogo);
        var idas = Guardar(jogo);
        MoverTudo([.. idas, .. DaPartida.Select(x => (De: Path.Combine(de, x), Para: Do(jogo, x))).Where(m => Existe(m.De))]);
        try
        {
            if (!Directory.EnumerateFileSystemEntries(de).Any()) Directory.Delete(de);
            // Partida em branco não merece lugar na lista.
            if (vazia && idas.Count > 0) Directory.Delete(Path.GetDirectoryName(idas[0].Para)!, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Directory.CreateDirectory(Do(jogo, "perguntas"));
    }

    static bool Existe(string c) => File.Exists(c) || Directory.Exists(c);

    List<(string De, string Para)> Guardar(string jogo)
    {
        var p = PartidaAtual(jogo);
        // Partida antiga ainda sem ficha: precisa de uma para manter o id quando voltar.
        if (!File.Exists(Do(jogo, "partida.json"))) Gravar(Do(jogo, "partida.json"), JsonSerializer.Serialize(p, Json));
        var destino = Livre(Do(jogo, "partidas"), p.Nome);
        return [.. DaPartida.Select(x => (De: Do(jogo, x), Para: Path.Combine(destino, x))).Where(m => Existe(m.De))];
    }

    static string Livre(string raiz, string nome)
    {
        var limpo = NomeDePasta(nome);
        var c = Path.Combine(raiz, limpo);
        for (int i = 2; Existe(c); i++) c = Path.Combine(raiz, $"{limpo} ({i})");
        return c;
    }

    /// Ou vai tudo, ou nada: metade de uma partida misturada com outra seria pior que o erro.
    static void MoverTudo(List<(string De, string Para)> lista)
    {
        var feitos = new Stack<(string De, string Para)>();
        try { foreach (var m in lista) { MoverUm(m.De, m.Para); feitos.Push(m); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            foreach (var m in feitos) MoverUm(m.Para, m.De);
            throw;
        }
    }

    static void MoverUm(string de, string para)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(para)!);
        for (int i = 0; ; i++)
        {
            try { if (Directory.Exists(de)) Directory.Move(de, para); else File.Move(de, para); return; }
            // O script de espera da IA lista a pasta a cada instante; costuma soltar logo.
            catch (Exception e) when (i < 8 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(60); }
        }
    }

    public List<string> PastasDePrints(string jogo)
    {
        var l = new List<string> { Do(jogo, "prints") };
        if (Directory.Exists(Do(jogo, "partidas"))) l.AddRange(Directory.GetDirectories(Do(jogo, "partidas")).Select(d => Path.Combine(d, "prints")));
        return [.. l.Where(Directory.Exists)];
    }
}
