using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Escudeiro;
using static Escudeiro.Idioma;

/// O idioma vale para o app inteiro: nada mais roda enquanto estes testes trocam.
[CollectionDefinition("Idioma", DisableParallelization = true)]
public class SoUmPorVez;

[Collection("Idioma")]
public class IdiomaTestes : IDisposable
{
    readonly CultureInfo antes = CultureInfo.CurrentCulture;
    readonly string dir = Directory.CreateTempSubdirectory().FullName;
    static readonly Dictionary<string, string> Ingles = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Fonte(), "Idiomas", "en.json")))!;

    public void Dispose()
    {
        Idioma.Usar("pt");
        CultureInfo.CurrentCulture = antes;
        CultureInfo.DefaultThreadCurrentCulture = null;
        Directory.Delete(dir, true);
    }

    static string Fonte([CallerFilePath] string aqui = "") => Path.Combine(Path.GetDirectoryName(aqui)!, "..", "src");

    /// Os textos fixos do XAML e os que passam por Tr no código.
    static IEnumerable<string> Usados()
    {
        string[] visiveis = ["Text", "Content", "ToolTip", "AutomationProperties.Name"];
        foreach (var f in Directory.GetFiles(Fonte(), "*.xaml"))
            foreach (var a in XDocument.Load(f).Descendants().Attributes())
                if (visiveis.Contains(a.Name.LocalName) && Regex.IsMatch(a.Value, "[a-z]{2}") && a.Value[0] != '{') yield return a.Value;
        foreach (var f in Directory.GetFiles(Fonte(), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"\bTr\(""((?:[^""\\]|\\.)*)""\)"))
                yield return Regex.Unescape(m.Groups[1].Value);
        foreach (var f in Directory.GetFiles(Path.Combine(Fonte(), "Pasta"), "*.ps1"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"\[\[(.+?)\]\]"))
                yield return m.Groups[1].Value;
        foreach (var f in Directory.GetFiles(Fonte(), "*.cs"))
            foreach (var pedaco in File.ReadAllText(f).Split("Trf($\"").Skip(1))
                yield return Regex.Unescape(Formato(pedaco));
    }

    /// $"há {n:0} dias" vira "há {0:0} dias", que é a chave usada pelo app.
    static string Formato(string s)
    {
        var r = new System.Text.StringBuilder();
        for (int i = 0, valor = 0; s[i] != '"'; i++)
        {
            if (s[i] != '{') { r.Append(s[i]); if (s[i] == '\\') r.Append(s[++i]); continue; }
            int fundo = 0, formato = -1;
            bool texto = false;
            for (i++; texto || fundo > 0 || s[i] != '}'; i++)
            {
                if (s[i] == '"') texto = !texto;
                else if (texto) continue;
                else if ("([{".Contains(s[i])) fundo++;
                else if (")]}".Contains(s[i])) fundo--;
                else if (s[i] == ':' && fundo == 0 && formato < 0) formato = i;
            }
            r.Append('{').Append(valor++).Append(formato < 0 ? "" : s[formato..i]).Append('}');
        }
        return r.ToString();
    }

    [Fact]
    public void Todo_texto_da_tela_tem_ingles()
    {
        var usados = Usados().Distinct().ToList();
        Assert.True(usados.Count > 250, $"só achei {usados.Count} textos: a busca deste teste quebrou");
        Assert.Equal([], usados.Where(u => !Ingles.ContainsKey(u)));
    }

    /// Valor que some ou sobra na tradução derruba a tela na hora de mostrar.
    [Fact]
    public void Traducao_mantem_os_valores_do_texto()
    {
        static string[] Valores(string s) => [.. Regex.Matches(s, @"\{(\d+)[^}]*\}").Select(m => m.Groups[1].Value).Order()];
        Assert.Empty(Ingles.Where(t => !Valores(t.Key).SequenceEqual(Valores(t.Value)) || t.Value.Trim() == "").Select(t => t.Key));
        Assert.Empty(Ingles.Where(t => t.Key.EndsWith(' ') != t.Value.EndsWith(' ') || t.Key.StartsWith(' ') != t.Value.StartsWith(' ')).Select(t => t.Key));
    }

    [Fact]
    public void Ingles_muda_textos_numeros_e_o_que_a_IA_le()
    {
        Idioma.Usar("pt");
        var p = new Ponte(dir);
        var (versao, convite) = (Ponte.Versao, p.Convite());
        Assert.Contains("Escreva em português do Brasil", p.Prompt);

        Idioma.Usar("en");
        p = new Ponte(dir);
        Assert.Equal("Ask", Tr("Perguntar"));
        Assert.Equal("Step 2 of 5", Trf($"Etapa {2} de {5}"));
        Assert.Equal("7.5 past the left edge", Trf($"passa {7.5:0.#} da borda {Tr("esquerda")}"));
        Assert.Equal("sem tradução", Tr("sem tradução"));
        Assert.NotEqual(versao, Ponte.Versao); // é o que faz a IA reler as instruções
        Assert.NotEqual(convite, p.Convite());
        Assert.DoesNotContain("Portuguese", p.Convite());
        var gravado = File.ReadAllText(Path.Combine(dir, "PROMPT.md"));
        Assert.Contains("Write everything I read in English", gravado);
        Assert.DoesNotContain("{{", gravado);
        // O que aparece no terminal da IA.
        Assert.Contains("'NO_QUESTION'", File.ReadAllText(Path.Combine(dir, ".escudeiro", "esperar.ps1")));
        var entregar = File.ReadAllText(Path.Combine(dir, ".escudeiro", "entregar.ps1"));
        Assert.Contains("'DELIVERED'", entregar);
        Assert.DoesNotContain("ENTREGUE", entregar);
        Assert.DoesNotContain("[[", entregar);
        Assert.True(entregar.All(char.IsAscii)); // o PowerShell 5 lê errado o resto
        Assert.StartsWith("Open the PROMPT.md file", Claude.Opcoes[0]);
        Assert.Equal(["the JSON is broken: "], Conferidor.Conferir("{").Select(e => e[..20]));
        Assert.Equal("1 min 40 s before", Tira.Ha(100));
        Idioma.Usar("pt");
        Assert.StartsWith("Abra o arquivo PROMPT.md", Claude.Opcoes[0]); // trocar no meio vale na próxima vez que abrir
        _ = new Ponte(dir);
        Assert.Contains("'SEM_PERGUNTA'", File.ReadAllText(Path.Combine(dir, ".escudeiro", "esperar.ps1")));
    }

    /// São dois arquivos: mudou um, o outro tem de pedir a mesma coisa.
    [Fact]
    public void As_instrucoes_pedem_o_mesmo_nos_dois_idiomas()
    {
        var (pt, en) = (Pasta("PROMPT.md"), Pasta("PROMPT.en.md"));
        static string Pasta(string nome) => File.ReadAllText(Path.Combine(Fonte(), "Pasta", nome)).ReplaceLineEndings("\n");
        static string[] Achar(string s, string regra) => [.. Regex.Matches(s, regra).Select(m => m.Value.Replace(',', '.')).Distinct().Order(StringComparer.Ordinal)];
        static string[] Campos(JsonElement e) => e.ValueKind == JsonValueKind.Object ? [.. e.EnumerateObject().SelectMany(p => Campos(p.Value).Prepend(p.Name))] : e.ValueKind == JsonValueKind.Array ? [.. e.EnumerateArray().SelectMany(Campos)] : [];
        static string Exemplo(string s) => s.Split("```json")[1].Split("```")[0];
        foreach (var regra in new[] { @"`[a-z_]+(\.[a-z0-9]+)?`", @"`powershell[^`]+`", @"https://[^`]+", @"\{\{\w+\}\}", @"\d+([.,]\d+)?" })
        {
            Assert.NotEmpty(Achar(pt, regra));
            Assert.Equal(Achar(pt, regra), Achar(en, regra));
        }
        foreach (var marca in new[] { "\n## ", "\n- ", "\n|", "\n**" }) Assert.Equal(pt.Split(marca).Length, en.Split(marca).Length);
        Assert.Equal(Campos(JsonDocument.Parse(Exemplo(pt)).RootElement), Campos(JsonDocument.Parse(Exemplo(en)).RootElement));
        // O exemplo ensina: se ele tiver erro, a IA copia.
        Assert.Equal(Conferidor.Conferir(Exemplo(pt)).Count, Conferidor.Conferir(Exemplo(en)).Count);
        foreach (var termo in new[] { "NO_QUESTION", "DELIVERED", "FIX", "CANCELED", "NOW" }) Assert.Contains($"`{termo}`", en);
    }

    [Fact]
    public void Apoio_em_ingles_comeca_pelo_KoFi() => TelinhaTestes.NaTela(() =>
    {
        Assert.Equal("https://ko-fi.com/hudmate", Apoio.KoFi);
        foreach (var (idioma, primeiro) in new[] { ("pt", "PainelPix"), ("en", "PainelKoFi") })
        {
            Idioma.Usar(idioma);
            var o = new Overlay(Config.Abrir(dir), new Ponte(dir)) { Left = -9000, ShowActivated = false };
            try { Assert.Equal([primeiro, primeiro == "PainelPix" ? "PainelKoFi" : "PainelPix"], ((System.Windows.Controls.StackPanel)o.FindName("Apoios")).Children.OfType<System.Windows.FrameworkElement>().Select(f => f.Name)); }
            finally { o.Close(); }
        }
    });

    [Fact]
    public void Montagem_em_ingles()
    {
        Idioma.Usar("en");
        var c = new Planta { Unidade = "blocks", Volumes = [new() { Nome = "Base", Largura = 6, Profundidade = 4, Altura = 1 }, new() { Nome = "Tower", X = 1, Y = 1, Z = 1, Largura = 2, Profundidade = 2, Altura = 3 }] };
        Assert.Equal(["On top of Base, at height 1", "1 in from the left edge", "Centered: 1 left over at the front and back"], c.Encaixe(1, 1));
        Assert.True(c.ContaBlocos);
        Assert.Equal("at the base", Tr("na base"));
    }

    [Fact]
    public void Idioma_escolhido_fica_na_configuracao()
    {
        var c = Config.Abrir(dir);
        Assert.Null(c.Idioma);
        c.Idioma = "en";
        c.Salvar();
        Assert.Equal("en", Config.Abrir(dir).Idioma);
        Idioma.Usar("xx"); // valor estragado: vale o do Windows
        Assert.Contains(Idioma.Atual, new[] { "pt", "en" });
    }
}
