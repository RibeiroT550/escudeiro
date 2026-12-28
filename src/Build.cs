using System.Text.Json.Serialization;

namespace Escudeiro;

public class Habilidade { public string? Tecla { get; set; } public string Nome { get; set; } = ""; }

public class EtapaBuild
{
    /// null em jogo sem nível: vale o nome ("Antes de Margit").
    public double? Nivel { get; set; }
    public string? Nome { get; set; }
    /// O que muda, em duas ou três palavras, para "Depois" e para a faixa.
    public string? Curto { get; set; }
    public string Faca { get; set; } = "";
    public string? Detalhe { get; set; }
    /// Como a barra fica depois desta etapa, na ordem do jogo. Sem ela, vale a da etapa anterior.
    public List<Habilidade>? Barra { get; set; }

    [JsonIgnore] public string Resumo => string.IsNullOrWhiteSpace(Curto) ? Faca : Curto.Trim();
}

public class Equipamento
{
    public string Espaco { get; set; } = "";
    public string? Procure { get; set; }
    public bool Tem { get; set; }
}

/// O caminho inteiro do personagem de uma vez: subir de nível só anda por ele, sem perguntar de novo.
public class Build
{
    public string? Titulo { get; set; }
    /// Temporada ou atualização, e a nota na fonte.
    public string? Versao { get; set; }
    public string? Unidade { get; set; }
    public double? Nivel { get; set; }
    public List<EtapaBuild>? Etapas { get; set; }
    public List<Equipamento>? Equipamento { get; set; }
    public string? Fonte { get; set; }
    public string? Notas { get; set; }

    [JsonIgnore] public bool Valida => Etapas is { Count: > 0 } || Equipamento is { Count: > 0 };
    [JsonIgnore] public bool PorNivel => Etapas is { Count: > 0 } l && l.All(e => e.Nivel != null);
    [JsonIgnore] public string Un => string.IsNullOrWhiteSpace(Unidade) ? Tr("nível") : Unidade.Trim().ToLower();
    /// Onde o jogador está: o nível ou, sem níveis, o número da etapa.
    [JsonIgnore] public int Inicio => Limitar((int)(Nivel ?? (PorNivel ? Etapas![0].Nivel! : 1)));

    public int Limitar(int onde) => Math.Clamp(onde, 1, PorNivel ? 9999 : Math.Max(1, Etapas?.Count ?? 1));

    /// A última etapa já alcançada; -1 = ainda antes da primeira.
    public int EtapaEm(int onde) => PorNivel ? Etapas!.FindLastIndex(e => e.Nivel <= onde) : (Etapas?.Count ?? 0) == 0 ? -1 : Limitar(onde) - 1;

    /// O contrário: onde é preciso estar para esta etapa.
    public int OndeFica(int etapa) => PorNivel ? (int)Math.Ceiling(Etapas![etapa].Nivel!.Value) : etapa + 1;

    public string NomeDa(int etapa) => PorNivel ? $"{Un} {Etapas![etapa].Nivel:0.#}" : Etapas![etapa].Nome is { Length: > 0 } n ? n.Trim() : Trf($"etapa {etapa + 1}");

    public (List<Habilidade> Barra, HashSet<string> Novas) BarraEm(int etapa)
    {
        List<Habilidade>? Ate(int n) => n < 0 ? null : Etapas!.Take(n + 1).LastOrDefault(e => e.Barra is { Count: > 0 })?.Barra;
        var agora = Ate(etapa) ?? [];
        var antes = Ate(etapa - 1);
        // Na primeira barra tudo é novo: destacar tudo não destaca nada.
        return (agora, antes == null || antes == agora ? [] : [.. agora.Select(h => h.Nome).Except(antes.Select(h => h.Nome), StringComparer.CurrentCultureIgnoreCase)]);
    }

    public void Arrumar()
    {
        Etapas = Etapas?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Faca) && e.Nivel is null or >= 0 and <= 9999).Take(100).ToList();
        foreach (var e in Etapas ?? []) e.Barra = e.Barra?.Where(h => h != null && !string.IsNullOrWhiteSpace(h.Nome)).Take(12).ToList();
        if (PorNivel) Etapas = [.. Etapas!.OrderBy(e => e.Nivel)];
        Equipamento = Equipamento?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Espaco)).Take(30).ToList();
        if (Nivel is < 0 or > 9999) Nivel = null;
    }
}

/// "Vale trocar?" respondido em uma palavra, com os motivos embaixo.
public class Veredito
{
    /// null = depende.
    public bool? Trocar { get; set; }
    public string Resumo { get; set; } = "";
    public List<string>? AFavor { get; set; }
    public List<string>? Contra { get; set; }
    /// O que fazer com a peça que sobrou.
    public string? Depois { get; set; }

    [JsonIgnore] public string Palavra => Trocar switch { true => Tr("Troque"), false => Tr("Fique com o seu"), _ => Tr("Depende") };
}
