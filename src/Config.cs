using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Escudeiro;

public class Config
{
    public string? Pasta { get; set; }
    /// "pt" ou "en"; null = o do Windows.
    public string? Idioma { get; set; }
    public string Atalho { get; set; } = "Ctrl+Alt+G";
    public double Transparencia { get; set; } = 0.2; // acima disso, texto sobre jogo claro perde leitura
    /// Manda para a Lixeira os prints antigos ou que passam do limite. Ligada de fábrica: quem não olha isso é quem mais precisa.
    public bool LimpezaAutomatica { get; set; } = true;
    public const int DiasDosPrints = 30, MegasDosPrints = 500;
    /// Modo Participativo: vazio = desligado. É por jogo, porque tira prints sozinho.
    public List<string> ParticipaEm { get; set; } = [];
    public int ParticipaMinutos { get; set; } = 10;
    /// O jogador deixou comentar com outra janela na frente, e ela sai na imagem.
    public bool ParticipaComJanelas { get; set; }
    /// Um ou mais; cada comentário usa o próximo.
    public List<string> ParticipaEstilos { get; set; } = ["analise", "dica", "humor"];
    /// Até a 0.11 era um só.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ParticipaEstilo { get; set; }
    /// Avisos sobre o jogo: 0 normal, 1 grande, 2 enorme.
    public int AvisoTamanho { get; set; } = 1;
    public int AvisoSegundos { get; set; } = 20;
    /// Quanto do fundo aparece. A letra fica sempre firme.
    public double AvisoFundo { get; set; } = 0.7;
    /// Como o jogador chama a IA. Vazio = sem nome.
    public string NomeEscudeiro { get; set; } = "";
    /// Como o jogador quer ser chamado. Vazio = por nome nenhum.
    public string NomeJogador { get; set; } = "";
    int chamadas;
    /// O nome vai em uma pergunta a cada quatro: repetido sempre, soa falso. Quem conta é o app, porque a IA perde a conta.
    public string? Chamar() => NomeJogador.Trim() is { Length: > 0 } n && ++chamadas % 4 == 2 ? n : null;
    /// No modo leve, troca de conversa sozinho quando a antiga ficou cara; com outra IA, só avisa.
    public bool ConversaNova { get; set; } = true;
    /// Jogos em que o aviso de tela cheia exclusiva já foi dispensado.
    public List<string> SemAvisoTela { get; set; } = [];

    /// Onde o jogador parou em cada build e em cada montagem, pelo id da resposta.
    public Dictionary<string, int> Progresso { get; set; } = [];

    public void Avancar(string id, int onde)
    {
        Progresso.Remove(id);
        Progresso[id] = onde;
        // O id começa pela data: saem os mais antigos.
        foreach (var k in Progresso.Keys.Order().SkipLast(200).ToList()) Progresso.Remove(k);
    }

    /// Passos que o jogador marcou, pelo id da resposta.
    public Dictionary<string, List<int>> PassosFeitos { get; set; } = [];

    public bool Feito(string id, int passo) => PassosFeitos.GetValueOrDefault(id)?.Contains(passo) == true;

    public void Marcar(string id, int passo, bool feito)
    {
        var l = PassosFeitos.GetValueOrDefault(id) ?? [];
        l.Remove(passo);
        if (feito) l.Add(passo);
        PassosFeitos[id] = l;
        foreach (var k in PassosFeitos.Keys.Order().SkipLast(100).ToList()) PassosFeitos.Remove(k);
    }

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

    /// Escolhido pelo jogador; null = o de abrir a telinha, mais Shift.
    public string? AtalhoGuardar { get; set; }

    /// Com a telinha fixada, marca o passo e mostra o próximo.
    public string AtalhoEtapa { get; set; } = "Ctrl+Alt+N";
    /// O que está valendo agora: só existe com a telinha fixada, para não tirar a combinação dos outros programas.
    [JsonIgnore] public string? AtalhoProxima { get; set; }

    /// Com a telinha fixada, andam pelas abas que têm algo.
    public string AtalhoAbaDepois { get; set; } = "Ctrl+Shift+Right";
    public string AtalhoAbaAntes { get; set; } = "Ctrl+Shift+Left";
    [JsonIgnore] public string? AbaDepois { get; set; }
    [JsonIgnore] public string? AbaAntes { get; set; }

    /// Definido ao abrir; null se outro programa já usa a combinação.
    [JsonIgnore] public string? AtalhoPrint { get; set; }
    /// Outro programa já usa o atalho; vale só enquanto o app está aberto.
    [System.Text.Json.Serialization.JsonIgnore] public bool AtalhoOcupado { get; set; }

    /// Posição em pixels físicos: x, y, largura, altura.
    public int[]? Janela { get; set; }

    [JsonIgnore] public string Arquivo { get; private set; } = "";
    /// Havia uma configuração, mas não deu para ler: valem as de fábrica, e o jogador precisa saber.
    [JsonIgnore] public bool Ilegivel { get; private set; }
    bool guardarRuim;

    public static Config Abrir(string dir)
    {
        var f = Path.Combine(dir, "config.json");
        Config c;
        try { c = Ponte.LerTexto(f, 40) is { } texto ? JsonSerializer.Deserialize<Config>(texto, Ponte.Json) ?? new() : new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { c = new() { Ilegivel = true, guardarRuim = true }; }
        c.Arquivo = f;
        if (c.ParticipaEstilo is { } antigo && antigo != "surpresa") c.ParticipaEstilos = [antigo];
        c.ParticipaEstilo = null;
        return c;
    }

    public void Salvar()
    {
        // A que não deu para ler vai para o lado antes de ser trocada.
        if (guardarRuim && File.Exists(Arquivo)) File.Copy(Arquivo, Arquivo + ".ruim", true);
        guardarRuim = false;
        Ponte.Gravar(Arquivo, JsonSerializer.Serialize(this, Ponte.Json));
    }
}
