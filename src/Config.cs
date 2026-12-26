using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Escudeiro;

public class Config
{
    public string? Pasta { get; set; }
    public string Atalho { get; set; } = "Ctrl+Alt+G";
    public double Transparencia { get; set; } = 0.55;
    /// Manda para a Lixeira os prints com mais de 30 dias, ao abrir o app.
    public bool ApagarPrintsAntigos { get; set; }
    /// Modo Participativo: vazio = desligado. É por jogo, porque tira prints sozinho.
    public List<string> ParticipaEm { get; set; } = [];
    public int ParticipaMinutos { get; set; } = 10;
    public string ParticipaEstilo { get; set; } = "surpresa";
    /// Jogos em que o aviso de tela cheia exclusiva já foi dispensado.
    public List<string> SemAvisoTela { get; set; } = [];

    /// Nome detectado -> nome que o jogador corrigiu.
    public Dictionary<string, string> Nomes { get; set; } = [];

    public string NomeDe(string detectado) => Nomes.GetValueOrDefault(detectado, detectado);

    public void Corrigir(string de, string para)
    {
        foreach (var k in Nomes.Where(n => n.Value == de).Select(n => n.Key).ToList()) Nomes[k] = para;
        Nomes[de] = para;
        Nomes.Remove(para);
        if (ParticipaEm.Remove(de) && !ParticipaEm.Contains(para)) ParticipaEm.Add(para);
    }

    /// Definido ao abrir; null se outro programa já usa a combinação.
    [JsonIgnore] public string? AtalhoPrint { get; set; }
    /// Outro programa já usa o atalho; vale só enquanto o app está aberto.
    [System.Text.Json.Serialization.JsonIgnore] public bool AtalhoOcupado { get; set; }

    /// Posição em pixels físicos: x, y, largura, altura.
    public int[]? Janela { get; set; }

    [JsonIgnore] public string Arquivo { get; private set; } = "";

    public static Config Abrir(string dir)
    {
        var f = Path.Combine(dir, "config.json");
        Config c;
        try { c = JsonSerializer.Deserialize<Config>(File.ReadAllText(f), Ponte.Json) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { c = new(); }
        c.Arquivo = f;
        return c;
    }

    public void Salvar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, JsonSerializer.Serialize(this, Ponte.Json));
    }
}
