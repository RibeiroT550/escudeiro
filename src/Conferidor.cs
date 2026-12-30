using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Escudeiro;

public partial class Planta
{
    /// Além do que o jogador já vê como aviso, o que só interessa a quem está desenhando.
    public List<string> ParaIA()
    {
        var l = new List<string>();
        foreach (var (nome, n) in Niveis())
        {
            string onde = nome == "" ? "" : $"{nome}: ";
            l.AddRange(n.Problemas().Select(s => onde + s));
            if (n.Ordem != null) break; // as três vistas são as mesmas peças
            foreach (var d in n.Portas ?? [])
                if (!(n.Areas ?? []).Any(a => a.Paredes && n.PortaEm(a, d))) l.Add(onde + Trf($"a porta em ({d.X:0.#}, {d.Y:0.#}) não está em nenhuma parede"));
            foreach (var i in n.Itens ?? [])
            {
                string pos = onde + Trf($"o item {i.Nome}, em ({i.X:0.#}, {i.Y:0.#}),");
                if (i.X < 0 || i.Y < 0 || i.X + i.Largura > n.Largura || i.Y + i.Altura > n.Altura) { l.Add(pos + Tr(" passa do limite da planta")); continue; }
                if (n.AreaEm(i.X + i.Largura / 2, i.Y + i.Altura / 2) is not { } k || n.Areas![k] is not { Paredes: true } a) continue;
                double g = n.Grossura - 0.01;
                if (i.X < a.X + g || i.Y < a.Y + g || i.X + i.Largura > a.X + a.Largura - g || i.Y + i.Altura > a.Y + a.Altura - g) l.Add(pos + Trf($" atravessa a parede de {a.Nome}"));
            }
        }
        if (Parede == null && Niveis().Any(n => n.Planta.Ordem == null && (n.Planta.Areas ?? []).Any(a => a.Paredes))) l.Add(Tr("diga em parede quanto da grade ela ocupa neste jogo"));
        return l;
    }
}

/// A IA confere a resposta antes de entregar: erro que ela conserta em segundos, o jogador só descobriria construindo.
public static class Conferidor
{
    static readonly JsonSerializerOptions Rigoroso = new(Ponte.Json) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// Vazia = pode entregar. proporcao: altura / largura do print que o mapa marca, se existir.
    public static List<string> Conferir(string bruto, Func<string?, double?>? proporcao = null)
    {
        JsonObject o;
        try
        {
            if (JsonNode.Parse(bruto, null, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, AllowDuplicateProperties = false }) is not JsonObject x) return [Tr("o arquivo precisa ser um objeto JSON, com texto e os outros campos")];
            o = x;
        }
        catch (JsonException e) { return [Tr("o JSON está quebrado: ") + e.Message]; }

        var l = new List<string>();
        foreach (var (nome, valor) in o.ToList())
        {
            try { new JsonObject { [nome] = valor?.DeepClone() }.Deserialize<Resposta>(Rigoroso); }
            catch (JsonException e)
            {
                var sobra = System.Text.RegularExpressions.Regex.Match(e.Message, "property '([^']+)' could not be mapped");
                l.Add(sobra.Success ? Trf($"em {nome}, o campo \"{sobra.Groups[1].Value}\" não existe ({e.Path})") : Trf($"em {nome}, o valor está fora do formato ({e.Path})"));
            }
        }
        Resposta r;
        try { r = (o.Deserialize<Resposta>(Ponte.Json) ?? new()).Limitar(); }
        catch (JsonException) { return l; }

        // O que some em silêncio na tela é o pior erro: o jogador nem sabe que existia.
        int Mandou(string campo, string lista) => (o[campo] as JsonObject)?[lista] is JsonArray a ? a.Count : 0;
        void Sumiu(string campo, string lista, int ficou, string porque) { int n = Mandou(campo, lista) - ficou; if (n > 0) l.Add(Trf($"{campo}: {n} de {lista} não vão aparecer ({porque})")); }

        if (r.Planta is { } p)
        {
            if (!p.Valida) l.Add(Tr("planta: não vai aparecer. Mande largura e altura de 1 a 500 com areas, ou volumes"));
            else l.AddRange(p.ParaIA().Select(s => "planta: " + s));
            Sumiu("planta", "volumes", p.Volumes?.Count ?? 0, Tr("sem medida maior que zero, ou mais de 300"));
        }
        if (r.Build is { } b)
        {
            if (!b.Valida) l.Add(Tr("build: não vai aparecer. Mande etapas ou equipamento"));
            Sumiu("build", "etapas", b.Etapas?.Count ?? 0, Tr("falta \"faca\""));
            if (b.Etapas is { Count: > 0 } e && !b.PorNivel && e.Any(x => x.Nivel != null)) l.Add(Tr("build: ponha nivel em todas as etapas, ou em nenhuma"));
        }
        if (r.Mapa is { } m)
        {
            if (!m.Valido) l.Add(Tr("mapa: não vai aparecer. Pelo menos um ponto que eu procuro precisa de x e y, ou de print_x e print_y"));
            foreach (var k in (m.Pontos ?? []).Where(k => !k.NaFonte && !k.NoPrint)) l.Add(Trf($"mapa: {k.Nome} está sem posição válida (print_x e print_y vão de 0 a 100)"));
            int duas = (m.Pontos ?? []).Count(k => k.NaFonte && k.NoPrint);
            if (duas is 1 or 2) l.Add(Tr("mapa: para alinhar com o print, dê as duas posições a pelo menos 3 lugares afastados"));
            if (duas > 2 && proporcao?.Invoke(m.Print) is { } q && m.Alinhar(q) is var a && !Mapa.Serve(a))
                l.Add(a is { Escala: > 0 } ? Trf($"mapa: as posições não batem com o print (erro de {a.Erro:0.#}% da largura; o limite é 3%). Meça de novo os lugares com as duas posições") : Tr("mapa: as posições não batem com o print. Confira y_para_cima e se os lugares são os mesmos"));
        }
        if (r.Tabela is { } t)
        {
            if (t.Colunas is not { Count: > 0 } || t.Linhas is not { Count: > 0 }) l.Add(Tr("tabela: faltam colunas ou linhas"));
            else if (t.Linhas.Any(x => x.Count != t.Colunas.Count)) l.Add(Trf($"tabela: há linhas com quantidade de células diferente das {t.Colunas.Count} colunas"));
        }
        if (r.Desenho is { } d)
        {
            if (!d.Valido) l.Add(Tr("desenho: não vai aparecer. Mande largura, altura e formas"));
            else l.AddRange(d.Problemas().Select(s => "desenho: " + s));
            Sumiu("desenho", "formas", d.Formas?.Count ?? 0, Tr("tipo desconhecido, ou faltam medidas, pontos ou texto"));
            foreach (var c in (d.Formas ?? []).Where(f => !DesenhoLivre.Conhece(f.Cor)).Select(f => f.Cor).Distinct()) l.Add(Trf($"desenho: a cor \"{c}\" não existe"));
        }
        if (l.Count == 0) return l;
        // Detalhes que não merecem fazer o jogador esperar: só vão junto, se já for preciso corrigir.
        if (r.Sugestoes is not { Count: 3 } || r.Sugestoes.Any(s => s.Length > 30)) l.Add(Tr("sugestoes: mande 3, de até 30 letras"));
        if (r.Planta?.Volumes?.Any(v => Planta.LerCor(v.Cor) == null || string.IsNullOrWhiteSpace(v.Material)) == true) l.Add(Tr("planta: há peças sem cor #RRGGBB ou sem material"));
        return [.. l.Distinct()];
    }
}

public partial class Ponte
{
    string Pedido => Path.Combine(Raiz, ".escudeiro", "conferir.txt");

    /// O entregar.ps1 deixa um pedido e espera alguns segundos. Sem o app aberto, ele entrega sem conferir.
    public void AtenderPedido()
    {
        try
        {
            if (!File.Exists(Pedido)) return;
            var l = File.ReadAllLines(Pedido);
            File.Delete(Pedido);
            if (l.Length < 2) return;
            var c = l[1].Split('/');
            // Só um rascunho dentro da pasta de um jogo: o pedido não serve para ler outro arquivo.
            if (c is not [var jogo, "respostas", var nome] || NomeDePasta(jogo) != jogo || !System.Text.RegularExpressions.Regex.IsMatch(nome, @"^[\w-]+\.rascunho$")) return;
            var f = new FileInfo(Do(jogo, "respostas", nome));
            if (!f.Exists) return;
            var id = Path.GetFileNameWithoutExtension(nome);
            var erros = f.Length > 512 * 1024 ? [Tr("o arquivo passa de 512 KB: mande uma versão menor")] : Conferidor.Conferir(File.ReadAllText(f.FullName), print => ProporcaoDoPrint(jogo, print ?? id));
            Gravar(Path.Combine(Raiz, ".escudeiro", "conferido.txt"), l[0] + "\n" + string.Join("\n", erros.Take(20).Select(e => "- " + e.ReplaceLineEndings(" "))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // o script desiste de esperar e entrega
    }

    double? ProporcaoDoPrint(string jogo, string id)
    {
        if (PrintDe(jogo, id) is not { } f) return null;
        try
        {
            using var s = File.OpenRead(f);
            var q = System.Windows.Media.Imaging.BitmapDecoder.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
            return (double)q.PixelHeight / q.PixelWidth;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException) { return null; }
    }
}
