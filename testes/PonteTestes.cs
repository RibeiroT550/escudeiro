using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Escudeiro;

public class PonteTestes : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "escudeiro ção " + Guid.NewGuid().ToString("N")[..8]);
    readonly Ponte p;
    public PonteTestes() => p = new Ponte(dir);
    public void Dispose() => Directory.Delete(dir, true);

    void Responder(string id, string json) => File.WriteAllText(Path.Combine(dir, "Jogo X", "respostas", id + ".json"), json);

    string Esperar(int limite)
    {
        var i = new ProcessStartInfo("powershell") { RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, ".escudeiro", "esperar.ps1"), "-Limite", $"{limite}" }) i.ArgumentList.Add(a);
        using var x = Process.Start(i)!;
        var s = x.StandardOutput.ReadToEnd();
        x.WaitForExit();
        return s;
    }

    [Fact]
    public void Script_entrega_pergunta_com_acentos_e_marca_leitura()
    {
        var id = p.Perguntar("Jogo X", "Não entendi a produção?", "geral", [1, 2, 3]);
        Assert.Equal(EstadoIA.Desconectada, p.Estado(id));
        var q = JsonSerializer.Deserialize<Pergunta>(Esperar(5), Ponte.Json)!;
        Assert.Equal("Não entendi a produção?", q.Texto);
        Assert.True(File.Exists(Path.Combine(dir, q.Print!)));
        Assert.Equal(EstadoIA.Lendo, p.Estado(id));
        Responder(id, """{"texto":"ok"}""");
        Assert.Contains("SEM_PERGUNTA", Esperar(1));
        Assert.Equal(EstadoIA.Ouvindo, p.Estado(null));
    }

    [Fact]
    public void Resposta_pela_metade_espera_e_depois_mostra_o_bruto()
    {
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        Assert.Null(p.LerResposta("Jogo X", id));
        Responder(id, "{\"texto\": \"meia");
        Assert.Null(p.LerResposta("Jogo X", id));
        File.SetLastWriteTimeUtc(Path.Combine(dir, "Jogo X", "respostas", id + ".json"), DateTime.UtcNow.AddMinutes(-1));
        Assert.Contains("meia", p.LerResposta("Jogo X", id)!.Texto);
    }

    [Fact]
    public void Mesclar_nao_duplica_e_preserva_o_que_o_jogador_marcou()
    {
        p.SalvarTarefas("Jogo X", [new() { Texto = "Quartos", Feita = true }, new() { Texto = "Prisão" }]);
        p.Mesclar("Jogo X", new Resposta { Tarefas = ["quartos", "Oficina"], TarefasConcluidas = ["Prisão", "inexistente"] });
        Assert.Equal([("Quartos", true), ("Prisão", true), ("Oficina", false)], p.Tarefas("Jogo X").Select(t => (t.Texto, t.Feita)));
    }

    [Fact]
    public void Planta_aponta_erros_e_aceita_parede_dividida()
    {
        var boa = new Planta
        {
            Largura = 20, Altura = 10, Portas = [new() { X = 10, Y = 4 }],
            Areas = [new() { Nome = "A", Largura = 11, Altura = 10 }, new() { Nome = "B", X = 10, Largura = 10, Altura = 10 }]
        };
        Assert.Empty(boa.Problemas());
        boa.Areas![1].X = 8;
        boa.Areas[1].Largura = 15;
        boa.Portas!.Clear();
        Assert.Equal(["A está sem porta", "B passa do limite da planta", "B está sem porta", "A e B se sobrepõem"], boa.Problemas());
    }

    [Fact]
    public void Medidas_descontam_paredes_e_contam_itens()
    {
        var a = new Area { Nome = "Hospital", X = 0, Y = 0, Largura = 14, Altura = 8 };
        var b = new Area { Nome = "Horta", X = 13, Y = 0, Largura = 5, Altura = 8, Paredes = false };
        var p = new Planta { Largura = 30, Altura = 10, Unidade = "blocos", Areas = [a, b],
            Itens = [new() { Nome = "Cama 1", X = 1, Y = 1 }, new() { Nome = "Cama 2", X = 3, Y = 1 }, new() { Nome = "Poço", X = 15, Y = 3 }] };
        Assert.Equal(["12 x 6 livres (72 blocos)", "14 x 8 com paredes", "Tem: 2x Cama"], p.Medidas(a));
        Assert.Equal(["5 x 8 (40 blocos)", "Tem: Poço"], p.Medidas(b));
        Assert.Equal(1, p.AreaEm(14.5, 3));
        Assert.Null(p.AreaEm(25, 3));
    }

    [Fact]
    public void Parede_na_linha_nao_come_espaco()
    {
        Planta P(double? parede, params Porta[] portas) => new()
        {
            Largura = 8, Altura = 4, Parede = parede, Portas = [.. portas],
            Areas = [new() { Nome = "A", Largura = 4, Altura = 4 }, new() { Nome = "B", X = 4, Largura = 4, Altura = 4 }]
        };
        var p = P(0, new Porta { X = 3, Y = 1, Lado = "direita" });
        Assert.Equal(["4 x 4 (16 quadrados)"], p.Medidas(p.Areas![0]));
        Assert.Empty(p.Problemas()); // a mesma porta serve aos dois lados da linha
        Assert.Equal((new System.Windows.Point(4, 1), new System.Windows.Point(4, 2)), p.Trecho(p.Portas![0]));
        Assert.Empty(P(0, new Porta { X = 4, Y = 1, Lado = "Esquerda" }).Problemas());
        Assert.Equal(["B está sem porta"], P(0, new Porta { X = 0, Y = 0 }).Problemas()); // sem lado: acha uma parede
        Assert.Equal(2, P(0, new Porta { X = 1, Y = 1, Lado = "baixo" }).Problemas().Count); // no meio da sala
        p.Areas[1].X = 3; // o jeito do RimWorld está errado aqui
        Assert.Contains("A e B se sobrepõem", p.Problemas());

        var meia = P(0.5);
        Assert.Equal("3 x 3 livres (9 quadrados)", meia.Medidas(meia.Areas![0])[0]);
        var antiga = P(null);
        Assert.Equal("2 x 2 livres (4 quadrados)", antiga.Medidas(antiga.Areas![0])[0]); // respostas de antes continuam iguais
    }

    [Theory]
    [InlineData(2, 13, 6, 5, false, "a construção fica 3 blocos acima")]
    [InlineData(-9, 0, 4, 10, true, "a construção fica uns 5 blocos à direita")]
    [InlineData(25, -12, 9, 5, false, "a construção fica 7 blocos abaixo e 5 à esquerda")]
    [InlineData(0, 10, 20, 3, false, "a construção encosta, logo acima")]
    [InlineData(5, 5, 1, 1, false, "fica dentro da área da construção")]
    public void Referencia_diz_a_distancia(double x, double y, double l, double a, bool olho, string frase)
    {
        var r = new Referencia { Nome = "R", X = x, Y = y, Largura = l, Altura = a, Aproximado = olho };
        var p = new Planta { Largura = 20, Altura = 10, Unidade = "blocos", Areas = [new() { Nome = "A", Largura = 20, Altura = 10 }], Referencias = [r] };
        Assert.Equal(frase, p.Distancia(r));
        var (onde, _) = p.NoQuadro(r);
        Assert.True(p.Quadro.Contains(onde)); // sempre aparece, mesmo longe
    }

    [Fact]
    public void Referencia_longe_nao_encolhe_a_planta()
    {
        var longe = new Referencia { Nome = "Montanha", X = 300, Y = 2, Largura = 50, Altura = 5 };
        var p = new Planta { Largura = 20, Altura = 10, Areas = [new() { Nome = "A", Largura = 20, Altura = 10 }], Referencias = [longe] };
        Assert.Equal(new System.Windows.Rect(0, 0, 27, 10), p.Quadro);
        Assert.True(p.NoQuadro(longe).Longe);
        p.Referencias = null;
        Assert.Equal(new System.Windows.Rect(0, 0, 20, 10), p.Quadro);
    }

    [Fact]
    public void Volumes_viram_tres_vistas()
    {
        var r = JsonSerializer.Deserialize<Resposta>("""
        {"texto":"ok","planta":{"unidade":"blocos","volumes":[
          {"nome":"Casco","oco":true,"x":-1,"y":0,"z":0,"largura":5,"profundidade":10,"altura":4},
          {"nome":"Cabine","x":1,"y":8,"z":2,"largura":1,"profundidade":2,"altura":1},
          {"nome":"Reator","x":1,"y":1,"z":2,"largura":1,"profundidade":1,"altura":1},
          {"nome":"Ruim","largura":0}, null]}}
        """, Ponte.Json)!.Limitar();
        var p = r.Planta!;
        Assert.True(p.Valida);
        Assert.Equal("5 x 10 x 4", p.Tamanho.Replace('\u00A0', ' '));
        var v = p.Niveis();
        Assert.Equal([("Superior", 5.0, 10.0), ("Frontal", 5, 4), ("Lateral", 10, 4)], v.Select(n => (n.Nome, n.Planta.Largura, n.Planta.Altura)));
        (double, double, double, double) R(int n, int i) => v[n].Planta.Areas![i] is var a ? (a.X, a.Y, a.Largura, a.Altura) : default;
        Assert.Equal((2.0, 8.0, 1.0, 2.0), R(0, 1));
        Assert.Equal((2.0, 1.0, 1.0, 1.0), R(1, 1)); // 4 de altura: z 2 a 3 fica a 1 do topo
        Assert.Equal((0.0, 1.0, 2.0, 1.0), R(2, 1)); // a frente fica à esquerda
        Assert.Equal((8.0, 1.0, 1.0, 1.0), R(2, 2));
        Assert.Equal(1, v[1].Planta.AreaEm(2.5, 1.5)); // de frente, a cabine tapa o reator
        Assert.Equal(0, v[1].Planta.AreaEm(0.5, 3)); // e o casco oco não tapa ninguém
        Assert.Equal(["1 x 2 x 1 blocos", "Largura x profundidade x altura", "Começa 2 acima da base"], v[0].Planta.Medidas(v[0].Planta.Areas![1]));
        Assert.Empty(v[0].Planta.Problemas());
        p.Volumes![2].Y = 8;
        Assert.Equal(["Cabine e Reator ocupam o mesmo lugar"], v[0].Planta.Problemas());

        // Casa: planta baixa e fachadas juntas, sem repetir a vista de cima.
        p.Largura = 5; p.Altura = 10; p.Areas = [new() { Nome = "Sala", Largura = 5, Altura = 10 }];
        Assert.Equal(["Planta", "Frontal", "Lateral"], p.Niveis().Select(n => n.Nome));
        p.Areas = null; p.Volumes = [new() { Nome = "Enorme", Largura = 5000 }]; p.Largura = 0;
        Assert.False(p.Valida);
    }

    static Planta Pecas(params Volume[] v) => new() { Unidade = "cubos", Volumes = [.. v] };

    [Fact]
    public void Montagem_sobe_encostando_e_junta_as_gemeas()
    {
        var p = Pecas(
            new() { Nome = "Cabeça", X = 4, Y = 1, Z = 11, Largura = 2, Profundidade = 2, Altura = 2 },
            new() { Nome = "Tronco", X = 1, Y = 0, Z = 5, Largura = 8, Profundidade = 4, Altura = 6 },
            new() { Nome = "Perna direita", X = 6, Y = 1, Z = 1, Largura = 2, Profundidade = 2, Altura = 4 },
            new() { Nome = "Perna esquerda", X = 2, Y = 1, Z = 1, Largura = 2, Profundidade = 2, Altura = 4 },
            new() { Nome = "Base", Largura = 10, Profundidade = 4, Altura = 1 },
            // Começa mais baixo que o tronco, mas só encosta nele: espera a vez.
            new() { Nome = "Capa", X = 1, Y = -1, Z = 3, Largura = 8, Profundidade = 1, Altura = 8 });
        Assert.True(p.Montavel);
        Assert.Equal(["Base", "Perna direita+Perna esquerda", "Tronco", "Capa", "Cabeça"], p.Etapas().Select(e => string.Join("+", e.Select(i => p.Volumes![i].Nome))));
        Assert.Empty(p.Niveis()[0].Planta.Problemas());
        Assert.Equal(["Comece por aqui, na base"], p.Encaixe(0, 4));
        Assert.Equal(["Em cima de Base, na altura 1", "2 para dentro da borda direita", "No meio: sobram 1 na frente e atrás"], p.Encaixe(1, 2));
        Assert.Equal(["Em cima de Tronco, na altura 11", "No meio: sobram 3 de cada lado", "No meio: sobram 1 na frente e atrás"], p.Encaixe(4, 0));
        Assert.Equal(["Atrás de Tronco, na altura 3", "Mesma largura"], p.Encaixe(3, 5));
        Assert.Equal(16 * 2, p.Blocos(p.Etapas()[1]));
    }

    [Fact]
    public void Montagem_avisa_peca_solta_e_nao_trava()
    {
        var p = Pecas(new() { Nome = "Base" }, new() { Nome = "Quina", X = 1, Y = 1 , Z = 1 }, new() { Nome = "Topo", X = 1, Y = 1, Z = 2 });
        Assert.Equal(3, p.Etapas().Count);
        Assert.Equal(["Quina não encosta em nada", "Topo não encosta em nada"], p.Niveis()[0].Planta.Problemas());
        // Dentro de um casco oco, a peça está presa a ele, e o casco conta só a casca.
        p = Pecas(new() { Nome = "Casco", Oco = true, Largura = 5, Profundidade = 5, Altura = 5, Cor = "#E9ECEE", Material = "blindagem" }, new() { Nome = "Reator", X = 2, Y = 2, Z = 2, Cor = "vermelho" });
        Assert.Empty(p.Niveis()[0].Planta.Problemas());
        Assert.Equal([("Blindagem", 98.0), ("Reator", 1.0)], p.Materiais().Select(m => (m.Nome, m.Quantos)));
        Assert.Equal(System.Windows.Media.Color.FromRgb(0xE9, 0xEC, 0xEE), p.CorDe(p.Volumes![0]));
        Assert.Null(Planta.LerCor("vermelho"));
        Assert.StartsWith("Dentro de Casco", p.Encaixe(1, 1)[0]);
        p = Pecas([.. Enumerable.Range(0, 300).Select(i => new Volume { Nome = $"P{i}", Z = i })]);
        Assert.Equal(300, p.Etapas().Count);
    }

    [Fact]
    public void Build_anda_com_o_nivel()
    {
        var r = JsonSerializer.Deserialize<Resposta>("""
        {"texto":"ok","build":{"titulo":"Blizzard","nivel":"8","etapas":[
          {"nivel":13,"curto":"Blizzard","faca":"Troque","barra":[{"nome":"Blizzard"},{"nome":"Hydra"}]},
          {"nivel":3,"faca":"Pegue Fireball","barra":[{"tecla":"1","nome":"Fireball"},null,{"nome":" "}]},
          {"nivel":5,"faca":"Suba"}, {"nivel":9,"faca":""}, null],
          "equipamento":[{"espaco":"Arma","tem":true},{"espaco":""},null]},
         "veredito":{"trocar":false,"resumo":"O seu é melhor","a_favor":["a",null]}}
        """, Ponte.Json)!.Limitar();
        var b = r.Build!;
        Assert.True(b.Valida && b.PorNivel);
        Assert.Equal([3, 5, 13], b.Etapas!.Select(e => (int)e.Nivel!));
        Assert.Equal((8, 1, -1, 2), (b.Inicio, b.EtapaEm(8), b.EtapaEm(2), b.EtapaEm(60)));
        Assert.Equal("Fireball", Assert.Single(b.BarraEm(1).Barra).Nome); // sem barra própria, vale a anterior
        Assert.Empty(b.BarraEm(1).Novas);
        Assert.Equal(["Blizzard", "Hydra"], b.BarraEm(2).Novas.Order());
        Assert.Single(b.Equipamento!);
        Assert.Equal("Fique com o seu. O seu é melhor", r.Aviso);
        Assert.Single(r.Veredito!.AFavor!);

        // Jogo sem nível: anda por etapa.
        b = new Build { Etapas = [new() { Nome = "Antes de Margit", Faca = "a" }, new() { Faca = "b" }] };
        Assert.Equal((1, 0, 1, 2), (b.Inicio, b.EtapaEm(1), b.EtapaEm(99), b.OndeFica(1)));
        Assert.Equal(("Antes de Margit", "etapa 2"), (b.NomeDa(0), b.NomeDa(1)));
        Assert.False(new Build { Etapas = [] }.Valida);
    }

    static List<string> Conferir(string json, double? q = null) => Conferidor.Conferir(json, _ => q);

    [Fact]
    public void Conferidor_aponta_o_que_o_jogador_nao_veria()
    {
        Assert.Contains("quebrado", Assert.Single(Conferir("{\"texto\": ")));
        Assert.Contains("quebrado", Assert.Single(Conferir("""{"texto":"a","texto":"b"}""")));
        Assert.Single(Conferir("[1]"));
        Assert.Empty(Conferir("""{"texto":"só texto, sem sugestões"}"""));
        void Tem(string json, string parte) => Assert.Contains(Conferir(json), s => s.Contains(parte));
        Tem("""{"texto":"a","veredito":{"trocar":true,"aFavor":["x"]}}""", "\"aFavor\" não existe");
        Tem("""{"texto":"a","tabela":{"colunas":["A","B"],"linhas":[["1"]]}}""", "células");
        Tem("""{"texto":"a","planta":{"titulo":"x"}}""", "não vai aparecer");
        Tem("""{"texto":"a","build":{"etapas":[{"nivel":1,"faca":"x"},{"nivel":2}]}}""", "1 de etapas");
        Tem("""{"texto":"a","build":{"etapas":[{"nivel":1,"faca":"x"},{"faca":"y"}]}}""", "em nenhuma");
        Tem("""{"texto":"a","mapa":{"pontos":[{"nome":"Baú","print_x":120,"print_y":5}]}}""", "Baú está sem posição");
        // Detalhe só vai junto quando já há o que corrigir.
        Assert.Contains(Conferir("""{"texto":"a","planta":{}}"""), s => s.StartsWith("sugestoes"));
    }

    [Fact]
    public void Conferidor_mede_plantas()
    {
        string P(string portas, string itens) => $$$"""{"texto":"a","planta":{"parede":1,"largura":10,"altura":8,"areas":[{"nome":"Sala","largura":10,"altura":8}],"portas":[{{{portas}}}],"itens":[{{{itens}}}]}}""";
        const string porta = """{"x":5,"y":7}""", mesa = """{"nome":"Mesa","x":2,"y":2,"largura":2,"altura":1}""";
        Assert.Empty(Conferir(P(porta, mesa)));
        Assert.Contains("planta: Sala está sem porta", Conferir(P("", mesa)));
        Assert.Contains(Conferir(P(porta + "," + """{"x":5,"y":4}""", mesa)), s => s.Contains("(5, 4) não está em nenhuma parede"));
        Assert.Contains(Conferir(P(porta, """{"nome":"Cama","x":8,"y":2,"largura":2,"altura":1}""")), s => s.Contains("atravessa a parede de Sala"));
        Assert.Contains(Conferir(P(porta, """{"nome":"Cama","x":9,"y":2,"largura":2,"altura":1}""")), s => s.Contains("passa do limite"));
        // Em 3D, cada problema uma vez só, e não uma por vista.
        var l = Conferir("""{"texto":"a","planta":{"volumes":[{"nome":"Base"},{"nome":"Topo","z":3}]}}""");
        Assert.Single(l, s => s.Contains("Topo não encosta em nada"));
        Assert.Contains(l, s => s.Contains("sem cor"));
    }

    [Fact]
    public void Conferidor_mede_o_alinhamento_do_mapa()
    {
        string M(double erro) => FormattableString.Invariant($$$$"""{"texto":"a","mapa":{"pontos":[{"nome":"A","x":0,"y":0,"print_x":10,"print_y":20},{"nome":"B","x":80,"y":0,"print_x":90,"print_y":20},{"nome":"C","x":0,"y":30,"print_x":{{{{10 + erro}}}},"print_y":80}]}}""");
        Assert.Empty(Conferir(M(0), 0.5));
        Assert.Contains("não batem", Conferir(M(20), 0.5)[0]);
        Assert.Empty(Conferir(M(20))); // sem o print não há o que medir
    }

    static string D(string formas) => $$$"""{"texto":"a","desenho":{"formas":[{{{formas}}}]}}""";

    [Fact]
    public void Desenho_e_medido_com_a_letra_de_verdade()
    {
        const string a = """{"tipo":"caixa","texto":"Bomba","x":5,"y":20,"largura":25,"altura":15}""", b = """{"tipo":"Círculo","texto":"Tanque","x":65,"y":17,"largura":25,"altura":20,"cor":"azul"}""";
        Assert.Empty(Conferir(D(a + "," + b + "," + """{"tipo":"seta","texto":"água","pontos":[[30,27],[65,27]]}""")));
        void Tem(string formas, string parte) => Assert.Contains(Conferir(D(formas)), s => s.Contains(parte));
        Tem(a + "," + """{"tipo":"seta","pontos":[[60,27],[10,27]]}""", "por cima do texto \"Bomba\"");
        Tem("""{"tipo":"caixa","texto":"Um nome comprido demais","x":5,"y":5,"largura":8,"altura":5}""", "não cabe");
        Tem("""{"tipo":"texto","texto":"Entrada","x":50,"y":30},{"tipo":"texto","texto":"Saída","x":51,"y":31}""", "um sobre o outro");
        Tem("""{"tipo":"caixa","x":90,"y":5,"largura":20,"altura":5}""", "passa do quadro");
        Tem(a + "," + """{"tipo":"estrela","x":1}""", "1 de formas");
        Tem("""{"tipo":"caixa","cor":"furta-cor","x":1,"y":5,"largura":20,"altura":5}""", "furta-cor");
        // Nome de uma área com coisas dentro sobe, para não ficar em cima delas.
        Assert.Empty(Conferir(D("""{"tipo":"caixa","texto":"Sala","x":5,"y":5,"largura":80,"altura":50},{"tipo":"caixa","texto":"Chefe","x":35,"y":20,"largura":20,"altura":20}""")));
    }

    string Entregar(bool comApp = true)
    {
        var i = new ProcessStartInfo("powershell") { RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, ".escudeiro", "entregar.ps1") }) i.ArgumentList.Add(a);
        using var x = Process.Start(i)!;
        var s = x.StandardOutput.ReadToEndAsync();
        while (!x.WaitForExit(50)) if (comApp) p.AtenderPedido();
        return s.Result;
    }

    [Fact]
    public void Rascunho_volta_para_corrigir_e_depois_chega_ao_jogador()
    {
        var id = p.Perguntar("Jogo X", "planta?", "planta", null);
        string r = Path.Combine(dir, "Jogo X", "respostas", id);
        Assert.StartsWith("SEM_RASCUNHO", Entregar());
        void Rascunho(string s) => File.WriteAllText(r + ".rascunho", s);
        Rascunho("""{"texto":"ção","tabela":{"colunas":["A","B"],"linhas":[["1"]]}}""");
        var s = Entregar();
        Assert.StartsWith("CORRIJA", s);
        Assert.Contains("células", s); // acentos inteiros na ida e na volta
        Assert.Null(p.LerResposta("Jogo X", id)); // o jogador ainda não vê nada
        Rascunho("""{"texto":"ção","tabela":{"colunas":["A"],"linhas":[["1"]]}}""");
        Assert.Equal("ENTREGUE", Entregar().Trim());
        Assert.Equal("ção", p.LerResposta("Jogo X", id)!.Texto);
        Assert.False(File.Exists(r + ".rascunho"));

        // Teimosia não deixa o jogador esperando para sempre.
        id = p.Perguntar("Jogo X", "outra", "geral", null);
        r = Path.Combine(dir, "Jogo X", "respostas", id);
        Rascunho("""{"texto":"x","planta":{}}""");
        Assert.StartsWith("CORRIJA", Entregar());
        Assert.StartsWith("CORRIJA", Entregar());
        Assert.StartsWith("ENTREGUE COM AVISOS", Entregar());
        Assert.NotNull(p.LerResposta("Jogo X", id));
    }

    [Fact]
    public void Rascunho_sem_o_app_ou_sem_a_pergunta()
    {
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        var r = Path.Combine(dir, "Jogo X", "respostas", id);
        File.WriteAllText(r + ".rascunho", """{"texto":"x","planta":{}}""");
        Assert.StartsWith("ENTREGUE SEM CONFERIR", Entregar(false));
        Assert.True(File.Exists(r + ".json"));
        id = p.Perguntar("Jogo X", "b", "geral", null);
        File.WriteAllText(Path.Combine(dir, "Jogo X", "respostas", id + ".rascunho"), "{}");
        p.Cancelar("Jogo X", id);
        Assert.StartsWith("CANCELADA", Entregar());
        Assert.Empty(Directory.GetFiles(Path.Combine(dir, "Jogo X", "respostas"), "*.rascunho"));
        // Pedido que aponta para fora não é atendido.
        File.WriteAllText(Path.Combine(dir, "segredo.rascunho"), "{}");
        foreach (var alvo in new[] { "../respostas/a.rascunho", "Jogo X/respostas/../../segredo.rascunho", "Jogo X/perguntas/a.rascunho", "segredo.rascunho" })
        {
            File.Delete(Path.Combine(dir, ".escudeiro", "conferido.txt"));
            File.WriteAllText(Path.Combine(dir, ".escudeiro", "conferir.txt"), "1\n" + alvo);
            p.AtenderPedido();
            Assert.False(File.Exists(Path.Combine(dir, ".escudeiro", "conferido.txt")));
        }
    }

    [Theory]
    [InlineData("Há 4 fontes. A **nascente** não seca.\n\n- A bica é fácil.\n- O lago serve para pescar.", "Há 4 fontes. A nascente não seca. A bica é fácil. O lago serve para pescar.")]
    [InlineData("Leve:\n- madeira\n- pedra", "Leve: madeira; pedra")]
    [InlineData("Vida 10 - 20", "Vida 10 - 20")]
    [InlineData("", "")]
    public void Aviso_nao_deixa_traco_solto(string texto, string aviso) => Assert.Equal(aviso, App.NumaLinha(texto));

    [Fact]
    public void Nome_do_comodo_nao_tapa_o_movel()
    {
        var sala = new System.Windows.Rect(0, 0, 100, 100);
        var nome = new System.Windows.Size(40, 16);
        System.Windows.Point Em(params System.Windows.Rect[] itens) => DesenhoPlanta.LugarDoNome(sala, nome, 5, itens);
        Assert.Equal(new(30, 42), Em());
        Assert.Equal(new(30, 5), Em(new System.Windows.Rect(20, 40, 60, 20)));
        Assert.Equal(new(30, 79), Em(new System.Windows.Rect(0, 0, 100, 60)));
        Assert.Equal(new(30, 42), Em(new System.Windows.Rect(0, 0, 100, 100))); // sem lugar livre: fica no meio
    }

    [Fact]
    public async Task Conferidor_responde_mesmo_com_o_script_lendo_a_resposta_antiga()
    {
        // Partida de 2026-12-26: o app conferiu, mas não conseguiu trocar o arquivo que o script lia sem parar.
        var id = p.Perguntar("Jogo X", "planta?", "planta", null);
        File.WriteAllText(Path.Combine(dir, "Jogo X", "respostas", id + ".rascunho"), """{"texto":"a"}""");
        var volta = Path.Combine(dir, ".escudeiro", "conferido.txt");
        File.WriteAllText(volta, "antiga");
        File.WriteAllText(Path.Combine(dir, ".escudeiro", "conferir.txt"), $"senha\nJogo X/respostas/{id}.rascunho");
        var lendo = File.Open(volta, FileMode.Open, FileAccess.Read, FileShare.Read);
        var solta = Task.Run(async () => { await Task.Delay(80); lendo.Dispose(); });
        p.AtenderPedido();
        await solta;
        Assert.StartsWith("senha", File.ReadAllText(volta));
    }

    [Fact]
    public void Exemplo_das_instrucoes_passa_no_conferidor()
    {
        // A IA copia o exemplo: ele não pode ensinar um erro.
        var json = p.Prompt.Split("```json")[1].Split("```")[0];
        Assert.Empty(Conferir(json));
        Assert.Empty(Conferir(json, 1071.0 / 2560)); // as posições do mapa batem de verdade com o print de onde saíram
        Assert.Contains(p.Prompt.Split('\n'), l => l.Contains("entregar.ps1"));
        Assert.Contains(".escudeiro/entregar.ps1)", File.ReadAllText(Path.Combine(dir, ".claude", "settings.json")));
    }

    [Fact]
    public void Texto_colado_na_IA_e_curto_e_aponta_para_as_instrucoes()
    {
        var raiz = Path.Combine(dir, "Meus jogos");
        var p = new Ponte(raiz);
        var arquivo = Path.Combine(raiz, "PROMPT.md");
        File.WriteAllText(arquivo, "mexido");
        var c = p.Convite();
        Assert.True(c.Length < 1000);
        Assert.Contains(raiz, c);
        Assert.Contains("PROMPT.md", c);
        Assert.DoesNotContain("{{", c + p.Prompt);
        Assert.Equal(p.Prompt, File.ReadAllText(arquivo)); // voltou ao original
        // A pergunta leva a mesma versão escrita no arquivo: é assim que a IA percebe uma atualização.
        Assert.Contains($"Versão destas instruções: `{Ponte.Versao}`", p.Prompt);
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        Assert.Contains($"\"instrucoes\": \"{Ponte.Versao}\"", File.ReadAllText(Path.Combine(raiz, "Jogo X", "perguntas", id + ".json")).Replace("\":\"", "\": \""));
        using (File.Open(arquivo, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Equal(c, p.Convite()); // preso por outro programa
    }

    [Fact]
    public void Participativo_so_age_no_jogo_ligado()
    {
        var ponte = new Ponte(dir);
        void Ouvir() => File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo");
        static byte[] Cena(System.Drawing.Color c)
        {
            using var b = new System.Drawing.Bitmap(64, 36);
            using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(c);
            using var m = new MemoryStream();
            b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg);
            return m.ToArray();
        }
        var cfg = new Config { ParticipaMinutos = 5, ParticipaEstilos = ["humor"] };
        string frente = "Jogo X";
        byte[]? tela = Cena(System.Drawing.Color.Green);
        int fotos = 0;
        var agora = DateTime.Now;
        var ditos = new List<(string Texto, bool NoJogo)>();
        var m = new Participativo(cfg, () => ponte) { NaFrente = () => new Jogo(frente, IntPtr.Zero, null), Fotografar = _ => { fotos++; return tela; }, Agora = () => agora,
            Quadro = _ => { fotos++; return tela == null ? null : Cena(fotos % 2 == 0 ? System.Drawing.Color.Gray : System.Drawing.Color.Black); } }; // o jogo se mexe entre um comentário e outro
        m.Comentou += (_, _, r, no) => ditos.Add((r.Texto, no));
        string[] Perguntas() => Directory.Exists(Path.Combine(dir, "Jogo X", "perguntas")) ? Directory.GetFiles(Path.Combine(dir, "Jogo X", "perguntas")) : [];
        void Jogar(int min, bool perguntou = false) { for (int i = 0; i < min * 12; i++) { Ouvir(); m.Passo(5, perguntou); } }
        void Responder(string texto)
        {
            var id = Path.GetFileNameWithoutExtension(Perguntas().Max()!);
            File.WriteAllText(Path.Combine(dir, "Jogo X", "respostas", id + ".json"), JsonSerializer.Serialize(new { texto }));
            m.Passo(5, false);
        }

        Jogar(20);
        Assert.Equal(0, fotos); // desligado: nem fotografa
        cfg.ParticipaEm.Add("Jogo X");
        frente = "Banco";
        Jogar(20);
        Assert.Equal(0, fotos); // ligado, mas outra janela está na frente
        frente = "Jogo X";
        Jogar(4);
        Assert.Contains("1:00", m.Situacao("Jogo X"));
        int vistas = fotos;
        frente = "HudMate"; // mexendo na telinha
        Jogar(10);
        Assert.Equal(vistas, fotos);
        frente = "Jogo X"; // de volta ao jogo, com a telinha aberta ou não
        Jogar(1);
        Assert.Contains("já vem", m.Situacao("Jogo X"));
        Assert.Single(Perguntas());
        var q = JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Perguntas()[0]), Ponte.Json)!;
        Assert.Equal(("participativo", "humor"), (q.Tipo, q.Estilo));
        Assert.True(File.Exists(Path.Combine(dir, q.Print!)));

        Responder("Que muro torto!");
        Assert.Equal([("Que muro torto!", true)], ditos);
        Assert.False(File.Exists(Path.Combine(dir, q.Print!))); // não acumula
        Assert.Equal(0, Assert.Single(ponte.Jogos()).Perguntas); // nem conta como pergunta do jogador

        Jogar(5);
        Assert.Single(Perguntas()); // tela igual: jogo pausado
        Assert.Contains("não mudou", m.Situacao("Jogo X"));
        tela = Cena(System.Drawing.Color.Red);
        Jogar(5, perguntou: true);
        Jogar(4);
        Assert.Single(Perguntas()); // conversou agora há pouco: espera de novo
        Jogar(1);
        Assert.Equal(["Que muro torto!"], JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Perguntas().Max()!), Ponte.Json)!.ComentariosAnteriores!);
        Responder("");
        Assert.Single(ditos); // a IA preferiu ficar quieta

        tela = Cena(System.Drawing.Color.Blue);
        Jogar(5);
        frente = "Banco";
        Responder("Cuidado!");
        Assert.Equal(("Cuidado!", false), ditos[^1]); // saiu do jogo: não aparece por cima do banco

        frente = "Jogo X";
        tela = Cena(System.Drawing.Color.White);
        Jogar(5);
        int n = Perguntas().Length;
        agora = agora.AddMinutes(9);
        m.Passo(5, false);
        Assert.Equal(n - 1, Perguntas().Length); // atrasado: desiste
        File.Delete(Path.Combine(dir, ".escudeiro", "ia.txt"));
        int antes = fotos;
        tela = Cena(System.Drawing.Color.Yellow);
        for (int i = 0; i < 100; i++) m.Passo(5, false);
        Assert.Equal(antes, fotos); // sem IA ouvindo, não fotografa
        Assert.Contains("se conectar", m.Situacao("Jogo X"));

        // Comentar agora: não espera o tempo nem a cena mudar, mas respeita o resto.
        var jogo = new Jogo("Jogo X", IntPtr.Zero, null);
        Assert.Contains("não está ouvindo", m.Comentar(jogo));
        Ouvir();
        tela = null;
        Assert.Contains("ver o jogo", m.Comentar(jogo));
        tela = Cena(System.Drawing.Color.White);
        cfg.NomeEscudeiro = "Sancho";
        Assert.Null(m.Comentar(jogo));
        Assert.DoesNotContain("Sancho", File.ReadAllText(Perguntas().Max()!)); // a IA chamava o jogador pelo nome do escudeiro
        Assert.Contains("a caminho", m.Comentar(jogo));
        Assert.NotNull(m.Comentar(jogo with { Nome = "Outro" }));
    }

    [Fact]
    public void Comentarios_nao_empurram_as_respostas_do_historico()
    {
        var p = new Ponte(dir);
        var r = Directory.CreateDirectory(Path.Combine(dir, "Jogo X", "respostas")).FullName;
        var q = Directory.CreateDirectory(Path.Combine(dir, "Jogo X", "perguntas")).FullName;
        void Par(string id, string json) { File.WriteAllText(Path.Combine(q, id + ".json"), "{}"); File.WriteAllText(Path.Combine(r, id + ".json"), json); }
        Par("20260101-000000-000", """{"texto":"planta"}""");
        for (int i = 0; i < 80; i++) Par($"20260102-0000{i:00}-000-c", """{"texto":"oi"}""");
        var h = p.Historico("Jogo X");
        Assert.Equal(("planta", 31), (h[0].Resposta.Texto, h.Count));
    }

    string Partida1(Ponte p, string texto = "base antiga")
    {
        var id = p.Perguntar("Jogo X", "como defendo?", "geral", [1, 2, 3]);
        Responder(id, JsonSerializer.Serialize(new { texto }));
        p.SalvarTarefas("Jogo X", [new Tarefa { Texto = "fazer muro" }]);
        File.WriteAllText(Path.Combine(dir, "Jogo X", "memoria.md"), "# Jogo X\n- Fase: 4 colonos\n- Mods úteis: CE\n## Como se constrói\nParede ocupa 1 quadrado.\n## Base\nLago ao norte");
        return id;
    }

    Pergunta Lida(string id) => JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Path.Combine(dir, "Jogo X", "perguntas", id + ".json")), Ponte.Json)!;

    [Fact]
    public void Nova_partida_comeca_em_branco_e_a_anterior_volta_inteira()
    {
        var p = new Ponte(dir);
        var id1 = Partida1(p);
        Assert.Equal(("Partida 1", true), (Lida(id1).Partida!.Nome, Lida(id1).Partida!.Nova));
        p.NovaPartida("Jogo X");
        Assert.Empty(p.Historico("Jogo X"));
        Assert.Empty(p.Tarefas("Jogo X"));
        Assert.False(File.Exists(Path.Combine(dir, "Jogo X", "memoria.md")));
        // Só as regras do jogo atravessam.
        Assert.Equal("- Mods úteis: CE\n## Como se constrói\nParede ocupa 1 quadrado.", File.ReadAllText(Path.Combine(dir, "Jogo X", "jogo.md")));
        p.NovaPartida("Jogo X"); // em branco: não cria outra
        Assert.Equal(("Partida 1", 1), (Assert.Single(p.Partidas("Jogo X")).Nome, p.Partidas("Jogo X")[0].Perguntas));
        var j = Assert.Single(p.Jogos());
        Assert.Equal((0, 1, 2), (j.Perguntas, j.Prints, j.Partidas));

        var id2 = p.Perguntar("Jogo X", "e agora?", "geral", null);
        Assert.Equal(("Partida 2", true, "Jogo X/jogo.md"), (Lida(id2).Partida!.Nome, Lida(id2).Partida!.Nova, Lida(id2).MemoriaDoJogo));
        Assert.NotEqual("1", Lida(id2).Partida!.Id);
        Assert.False(Lida(p.Perguntar("Jogo X", "mais", "geral", null)).Partida!.Nova);
        // Resposta atrasada da partida antiga cai aqui, mas não aparece.
        Responder(id1, """{"texto":"atrasada"}""");
        Assert.Empty(p.Historico("Jogo X"));
        File.Delete(Path.Combine(dir, "Jogo X", "respostas", id1 + ".json"));

        p.NomearPartida("Jogo X", "Colônia no gelo");
        p.ContinuarPartida("Jogo X", "Partida 1");
        Assert.Equal("base antiga", Assert.Single(p.Historico("Jogo X")).Resposta.Texto);
        Assert.Equal("fazer muro", Assert.Single(p.Tarefas("Jogo X")).Texto);
        Assert.Contains("4 colonos", File.ReadAllText(Path.Combine(dir, "Jogo X", "memoria.md")));
        Assert.NotNull(p.PrintDe("Jogo X", id1));
        Assert.Equal(new Partida("1", "Partida 1"), p.PartidaAtual("Jogo X"));
        Assert.Equal(("Colônia no gelo", 2), (Assert.Single(p.Partidas("Jogo X")).Nome, p.Partidas("Jogo X")[0].Perguntas));
    }

    [Fact]
    public void Continuar_a_partir_de_uma_partida_em_branco_nao_deixa_sobra()
    {
        var p = new Ponte(dir);
        Partida1(p);
        p.NovaPartida("Jogo X");
        p.ContinuarPartida("Jogo X", "Partida 1");
        Assert.Empty(p.Partidas("Jogo X"));
        Assert.Single(p.Historico("Jogo X"));
        Assert.Throws<IOException>(() => p.ContinuarPartida("Jogo X", "nada"));
        Assert.Single(p.Historico("Jogo X"));
    }

    [Fact]
    public void Troca_que_falha_no_meio_nao_muda_nada()
    {
        var p = new Ponte(dir);
        Partida1(p);
        using (File.Open(Path.Combine(dir, "Jogo X", "memoria.md"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<Exception>(() => p.NovaPartida("Jogo X"));
        using (File.Open(Path.Combine(dir, "Jogo X", "tarefas.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => p.NovaPartida("Jogo X"));
        Assert.Equal("base antiga", Assert.Single(p.Historico("Jogo X")).Resposta.Texto);
        Assert.Single(p.Tarefas("Jogo X"));
        Assert.False(File.Exists(Path.Combine(dir, "Jogo X", "jogo.md")));
    }

    [Fact]
    public void Juntar_jogos_leva_as_partidas_guardadas()
    {
        var p = new Ponte(dir);
        Partida1(p);
        p.NovaPartida("Jogo X");
        p.Perguntar("Outro", "oi", "geral", null);
        p.SalvarTarefas("Outro", [new Tarefa { Texto = "x" }]);
        p.NovaPartida("Outro"); // os dois têm "Partida 1" guardada
        p.Renomear("Jogo X", "Outro");
        Assert.Equal(2, p.Partidas("Outro").Count);
        // Com o conteúdo, e não só a contagem: a colisão de nomes não pode apagar uma delas.
        var guardadas = Path.Combine(dir, "Outro", "partidas");
        Assert.Contains("base antiga", File.ReadAllText(Assert.Single(Directory.GetFiles(guardadas, "*.json", SearchOption.AllDirectories), f => f.Contains("respostas"))));
        Assert.Equal(2, Directory.GetFiles(guardadas, "*.json", SearchOption.AllDirectories).Count(f => f.Contains("perguntas")));
        Assert.Equal(2, Directory.GetFiles(guardadas, "tarefas.json", SearchOption.AllDirectories).Length);
        Assert.False(Directory.Exists(Path.Combine(dir, "Jogo X")));
    }

    [Fact]
    public void Permissoes_liberam_so_sites_conhecidos()
    {
        _ = new Ponte(dir);
        using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, ".claude", "settings.json")));
        var webs = j.RootElement.GetProperty("permissions").GetProperty("allow").EnumerateArray().Select(x => x.GetString()!).Where(x => x.StartsWith("WebFetch")).ToList();
        Assert.Contains("WebFetch(domain:steamcommunity.com)", webs);
        // Curinga só na frente de um domínio completo: nada de liberar a internet inteira.
        Assert.All(webs, w => Assert.Matches(@"^WebFetch\(domain:(\*\.)?[a-z0-9-]+(\.[a-z0-9-]+)+\)$", w));
    }

    [Fact]
    public void Permissoes_antigas_sem_mudancas_sao_atualizadas()
    {
        var p = new Ponte(dir);
        var f = Path.Combine(dir, ".claude", "settings.json");
        var novo = File.ReadAllText(f);
        Assert.Contains("partidas/**", novo);
        var v15 = System.Text.RegularExpressions.Regex.Replace(novo.Replace("\r", ""), @"\n[^\n]*entregar\.ps1[^\n]*", "");
        File.WriteAllText(f, v15);
        _ = new Ponte(dir);
        Assert.Equal(novo, File.ReadAllText(f));
        var v11 = System.Text.RegularExpressions.Regex.Replace(v15, @",\n      ""WebFetch[^\n,]*", "");
        File.WriteAllText(f, v11);
        _ = new Ponte(dir);
        Assert.Equal(novo, File.ReadAllText(f));
        var velho = v11.Replace("      \"Edit(/*/jogo.md)\",\n", "").Replace(",\n      \"Edit(/*/partida.json)\",\n      \"Edit(/*/partidas/**)\"", "");
        File.WriteAllText(f, velho);
        _ = new Ponte(dir);
        Assert.Equal(novo, File.ReadAllText(f));
        File.WriteAllText(f, velho + "\n// meu");
        _ = new Ponte(dir);
        Assert.EndsWith("// meu", File.ReadAllText(f));
    }

    [Theory]
    [InlineData("Google Chrome", true)]
    [InlineData("msedge", true)]
    [InlineData("Firefox", true)]
    [InlineData("RimWorld", false)]
    [InlineData("Operation Tango", false)]
    [InlineData("Mirror's Edge Catalyst", false)]
    [InlineData("Tor Browser", true)]
    public void Participativo_nao_liga_em_navegador(string nome, bool e) => Assert.Equal(e, Participativo.Navegador(nome));

    [Fact]
    public void Abrir_de_novo_chama_quem_ja_esta_rodando()
    {
        var nome = @"Local\Escudeiro.Teste." + Guid.NewGuid().ToString("N");
        Assert.False(App.Chamar(nome)); // ninguém atende
        using var vezes = new SemaphoreSlim(0);
        using var c = App.Atender(nome, () => vezes.Release());
        for (int i = 0; i < 2; i++) { Assert.True(App.Chamar(nome)); Assert.True(vezes.Wait(5000)); }
    }

    [Fact]
    public void Inicio_com_o_Windows_ganha_o_argumento_uma_vez_so()
    {
        var novo = Ajustes.Comando("\"C:\\Meus jogos\\HudMate.exe\"");
        Assert.Equal("\"C:\\Meus jogos\\HudMate.exe\" --quieto", novo);
        Assert.Equal(novo, Ajustes.Comando(novo));
    }

    [Fact]
    public void Inicio_com_o_Windows_acompanha_o_exe_de_nome_novo()
    {
        string velho = Path.Combine(dir, "Escudeiro.exe"), exe = Path.Combine(dir, "HudMate.exe");
        Assert.Equal($"\"{exe}\" --quieto", Ajustes.Inicio($"\"{velho}\" --quieto", exe));
        File.WriteAllText(velho, "");
        Assert.Equal($"\"{velho}\" --quieto", Ajustes.Inicio($"\"{velho}\"", exe)); // ainda existe: foi escolha do jogador
    }

    [Fact]
    public void Estilos_marcados_se_revezam()
    {
        static string[] Fila(List<string>? escolhidos, int n) { var l = new List<string>(); for (int i = 0; i < n; i++) l.Add(Participativo.Proximo(escolhidos, l.LastOrDefault())); return [.. l]; }
        Assert.Equal(["analise", "dica", "humor", "analise"], Fila(["humor", "dica", "analise"], 4));
        Assert.Equal(["analise", "humor", "analise"], Fila(["humor", "analise"], 3));
        Assert.Equal(["dica", "dica"], Fila(["dica"], 2));
        Assert.Equal("analise", Participativo.Proximo(["analise", "dica"], "humor")); // desmarcou o último usado
        Assert.Equal(["analise", "dica", "humor"], Fila([], 3));
    }

    [Theory]
    [InlineData("surpresa", 3)]
    [InlineData("humor", 1)]
    public void Estilo_unico_antigo_vira_lista(string antigo, int quantos)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "config.json"), $$"""{"participa_estilo": "{{antigo}}"}""");
        var c = Config.Abrir(dir);
        Assert.Equal(quantos, c.ParticipaEstilos.Count);
        c.ParticipaEstilos = ["dica", "humor"];
        c.Salvar();
        Assert.Equal(["dica", "humor"], Config.Abrir(dir).ParticipaEstilos);
    }

    [Fact]
    public void Navegador_renomeado_continua_bloqueado()
    {
        var ponte = new Ponte(dir);
        File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo");
        var cfg = new Config { ParticipaMinutos = 2 };
        cfg.Corrigir("Google Chrome", "Meu jogo");
        cfg.ParticipaEm.Add("Meu jogo");
        Assert.True(Participativo.Navegador(cfg, "Meu jogo"));
        int fotos = 0;
        var m = new Participativo(cfg, () => ponte) { NaFrente = () => new Jogo("Meu jogo", IntPtr.Zero, null), Fotografar = _ => { fotos++; return null; } };
        for (int i = 0; i < 60; i++) m.Passo(5, false);
        Assert.Equal(0, fotos);
        Assert.False(Participativo.Navegador(cfg, "RimWorld"));
    }

    [Fact]
    public void Janela_na_frente_avisa_uma_vez_e_o_jogador_pode_permitir()
    {
        var ponte = new Ponte(dir);
        var sinal = Path.Combine(dir, ".escudeiro", "ia.txt");
        var cfg = new Config { ParticipaMinutos = 2, ParticipaEm = ["Jogo X"] };
        using var b = new System.Drawing.Bitmap(64, 36);
        using var mem = new MemoryStream();
        b.Save(mem, System.Drawing.Imaging.ImageFormat.Jpeg);
        int olhadas = 0;
        string? quem = "Discord";
        var avisos = new List<string>();
        var enviados = new List<Material.Envio>();
        var m = new Participativo(cfg, () => ponte) { NaFrente = () => new Jogo("Jogo X", IntPtr.Zero, null), Tapando = _ => quem, Fotografar = _ => quem == null || cfg.ParticipaComJanelas ? mem.ToArray() : null,
            Quadro = _ => quem == null || cfg.ParticipaComJanelas ? Liso(64, 36, ++olhadas % 2 == 0 ? System.Drawing.Color.Gray : System.Drawing.Color.Black) : null };
        m.Travou += (_, motivo) => avisos.Add(motivo);
        m.Enviou += enviados.Add;
        void Jogar(int min) { for (int i = 0; i < min * 12; i++) { File.WriteAllText(sinal, "ouvindo"); m.Passo(5, false); } }

        Jogar(6);
        Assert.Contains("Discord", Assert.Single(avisos)); // uma vez só, e diz quem é
        Assert.Contains("Discord", m.Situacao("Jogo X"));
        Assert.Contains("Discord", m.Comentar(new Jogo("Jogo X", IntPtr.Zero, null)));
        quem = "Steam";
        Jogar(2);
        Assert.Contains("Steam", avisos[^1]); // outro motivo, outro aviso
        Assert.Equal(2, avisos.Count);
        Assert.Empty(enviados);
        cfg.ParticipaComJanelas = true;
        Assert.DoesNotContain("Steam", m.Situacao("Jogo X"));
        Jogar(2);
        Assert.Single(enviados);
        Assert.Equal(2, avisos.Count);
    }

    [Theory]
    [InlineData(4, 0), InlineData(60, 1)] // carregamento; tela cheia exclusiva
    public void Tela_preta_so_vira_aviso_se_durar(int passosPreta, int avisosEsperados)
    {
        var ponte = new Ponte(dir);
        var cfg = new Config { ParticipaMinutos = 2, ParticipaEm = ["Jogo X"], ParticipaComJanelas = true };
        int passo = 0, avisos = 0, enviados = 0, olhada = 0;
        byte[] Tela() => Liso(64, 36, ++olhada % 2 == 0 ? System.Drawing.Color.Gray : System.Drawing.Color.Black);
        var m = new Participativo(cfg, () => ponte) { NaFrente = () => new Jogo("Jogo X", IntPtr.Zero, null), Quadro = _ => Tela(), Fotografar = _ => passo is >= 23 && passo < 23 + passosPreta ? null : Tela() };
        m.Travou += (_, _) => avisos++;
        m.Enviou += _ => enviados++;
        for (; passo < 23 + 5; passo++) { File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo"); m.Passo(5, false); }
        Assert.Equal(0, avisos);
        Assert.Equal(1 - avisosEsperados, enviados); // o comentário sai assim que a tela volta
        if (enviados == 0) Assert.Contains("ficou preta", m.Situacao("Jogo X"));
        for (; passo < 23 + 50; passo++) { File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo"); m.Passo(5, false); }
        Assert.Equal(avisosEsperados, avisos);
    }

    [Fact]
    public void Participativo_espera_a_tela_parada_mas_nao_para_sempre()
    {
        var ponte = new Ponte(dir);
        var cfg = new Config { ParticipaMinutos = 5, ParticipaEm = ["Jogo X"] };
        bool mexe = false;
        int tom = 0;
        var agora = DateTime.Now;
        byte[] Tela() => Liso(64, 36, System.Drawing.Color.FromArgb(tom, tom, tom));
        var m = new Participativo(cfg, () => ponte) { NaFrente = () => new Jogo("Jogo X", IntPtr.Zero, null), Agora = () => agora, Fotografar = _ => Tela(), Quadro = _ => { if (mexe) tom = (tom + 90) % 250; return Tela(); } };
        string[] Perguntas() => Directory.Exists(Path.Combine(dir, "Jogo X", "perguntas")) ? Directory.GetFiles(Path.Combine(dir, "Jogo X", "perguntas")) : [];
        void Jogar(int seg, bool perguntou = false) { for (int i = 0; i < seg; i += 5) { File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo"); agora = agora.AddSeconds(5); m.Passo(5, perguntou); } }

        Jogar(6 * 60); // carregamento
        Assert.Empty(Perguntas());
        Assert.Contains("parada", m.Situacao("Jogo X"));
        Jogar(5, perguntou: true); // a conversa recomeça a conta, e o aviso sai
        Assert.Contains("5:00", m.Situacao("Jogo X"));
        Jogar(6 * 60);
        Assert.Empty(Perguntas());
        mexe = true;
        Jogar(20);
        Assert.Single(Perguntas()); // voltou a mexer: vem logo, sem esperar outro intervalo

        // Jogo que quase não se mexe: comenta no dobro do tempo.
        File.WriteAllText(Perguntas()[0].Replace("perguntas", "respostas"), """{"texto":"Boa!"}""");
        Jogar(30);
        mexe = false;
        tom = 200;
        Jogar(8 * 60);
        Assert.Single(Perguntas());
        Jogar(3 * 60);
        Assert.Equal(2, Perguntas().Length);

        // Pedido na hora não espera nada.
        m = new Participativo(cfg, () => ponte) { NaFrente = m.NaFrente, Agora = m.Agora, Fotografar = m.Fotografar };
        Jogar(5 * 60 + 30);
        Assert.Contains("parada", m.Situacao("Jogo X"));
        Assert.Null(m.Comentar(new Jogo("Jogo X", IntPtr.Zero, null)));
    }

    [Fact]
    public void Nome_do_jogador_vai_de_vez_em_quando()
    {
        var c = new Config { NomeJogador = " Bia " };
        Assert.Equal([null, "Bia", null, null, null, "Bia", null, null], Enumerable.Range(0, 8).Select(_ => c.Chamar()));
        c.NomeJogador = " ";
        Assert.All(Enumerable.Range(0, 8), _ => Assert.Null(c.Chamar()));

        var p = new Ponte(dir);
        Assert.Equal("Bia", Lida(p.Perguntar("Jogo X", "e agora?", "geral", null, jogador: "Bia")).Jogador);
        Assert.Null(Lida(p.Perguntar("Jogo X", "e agora?", "geral", null)).Jogador);
    }

    [Fact]
    public void Passos_marcados_ficam_na_configuracao()
    {
        var c = Config.Abrir(dir);
        c.Marcar("a", 1, true); c.Marcar("a", 1, true); c.Marcar("a", 0, true); c.Marcar("a", 0, false);
        c.Salvar();
        c = Config.Abrir(dir);
        Assert.Equal([1], c.PassosFeitos["a"]);
        Assert.True(c.Feito("a", 1) && !c.Feito("a", 0) && !c.Feito("b", 1));
        for (int i = 0; i < 150; i++) c.Marcar($"b{i:000}", 0, true);
        Assert.Equal(100, c.PassosFeitos.Count);
        Assert.True(c.Feito("b149", 0) && !c.Feito("a", 1)); // saem as respostas mais antigas
    }

    [Fact]
    public void Pista_e_telas_pedidas_tem_limite()
    {
        var p = new Ponte(dir);
        var id = p.Perguntar("Jogo X", "e o enigma?", "geral", null);
        Responder(id, JsonSerializer.Serialize(new { texto = "Olhe o sino.", solucao = new string('a', 30000), pedir_telas = new[] { "Mapa.", "", new string('b', 200), "Mochila", "Loja" } }));
        var r = p.LerResposta("Jogo X", id)!;
        Assert.Equal(20003, r.Solucao!.Length);
        Assert.Equal(["Mapa", new string('b', 80) + "...", "Mochila"], r.PedirTelas!);
        id = p.Perguntar("Jogo X", "e agora?", "geral", null);
        Responder(id, """{"texto":"oi","solucao":" ","pedir_telas":[" "]}""");
        r = p.LerResposta("Jogo X", id)!;
        Assert.Null(r.Solucao);
        Assert.Empty(r.PedirTelas ?? []);
    }

    /// Um programa qualquer no lugar do Claude: abrir o de verdade gastaria do plano de quem testa.
    static System.Diagnostics.Process Parado() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-n 120 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;

    [Fact]
    public void Conversa_nova_so_fecha_o_que_o_app_abriu_e_so_quando_esta_a_espera()
    {
        var p = new Ponte(dir);
        var cfg = new Config();
        var sinal = Path.Combine(dir, ".escudeiro", "ia.txt");
        var abertos = new List<(System.Diagnostics.Process P, bool SemFoco)>();
        var agora = DateTime.Now;
        bool abre = true;
        int avisos = 0, trocas = 0;
        var c = new ConversaLeve(() => cfg, () => p) { Agora = () => agora, Abrir = (_, semFoco) => { if (!abre) return null; abertos.Add((Parado(), semFoco)); return System.Diagnostics.Process.GetProcessById(abertos[^1].P.Id); } };
        c.Sugerir += () => avisos++;
        c.Trocou += () => trocas++;
        void IA(string estado) => File.WriteAllText(sinal, estado);
        void Pedir(string jogo, int n) { for (int i = 0; i < n; i++) c.Preparar(jogo); }
        try
        {
            Assert.Null(c.Comecar());
            Assert.False(Assert.Single(abertos).SemFoco); // foi um clique: a janela pode aparecer
            Assert.Contains("lendo as instruções", c.Recado);
            agora = agora.AddMinutes(3);
            Assert.Contains("login", c.Recado);
            Assert.NotNull(c.Comecar()); // aberto e ocupado: não abre dois
            Assert.Single(abertos);

            IA("ouvindo");
            Pedir("Jogo X", 5);
            Pedir("Jogo Y", 2); // conversa curta: não compensa trocar
            Assert.Single(abertos);
            Pedir("Jogo Y", 1);
            IA("pensando");
            Pedir("Jogo X", 1); // no meio de uma resposta: não fecha
            Assert.Single(abertos);
            Assert.False(abertos[0].P.HasExited);
            abre = false;
            IA("ouvindo");
            Pedir("Jogo X", 1); // a nova não abriu: fica a antiga
            Assert.False(abertos[0].P.HasExited);
            abre = true;
            Pedir("Jogo X", 1);
            Assert.Equal(2, abertos.Count);
            Assert.True(abertos[1].SemFoco); // no meio do jogo
            Assert.True(abertos[0].P.WaitForExit(3000));
            Assert.False(abertos[1].P.HasExited);

            Assert.Equal(1, trocas); // o jogador fica sabendo; pelo botão, foi ele quem abriu

            Pedir("Jogo X", 14);
            Assert.Equal(2, abertos.Count);
            Pedir("Jogo X", 1); // comprida, no mesmo jogo
            Assert.Equal(3, abertos.Count);

            cfg.ConversaNova = false;
            Pedir("Jogo X", 40); Pedir("Jogo Y", 1);
            Assert.Equal(3, abertos.Count);
            Assert.Equal(0, avisos);

            // A IA não é do app: só avisa, uma vez.
            cfg.ConversaNova = true;
            c.Esquecer();
            Pedir("Jogo X", 29); // comprida para a nossa, ainda não para sugerir
            Assert.Equal(0, avisos);
            Pedir("Jogo Y", 3);
            Assert.Equal((1, 2), (avisos, trocas));
            Assert.Equal(3, abertos.Count);
            Assert.False(abertos[2].P.HasExited);
            Assert.Null(c.Recado);
            // Ela foi fechada: a próxima já é nova.
            Pedir("Jogo Y", 6);
            File.Delete(sinal);
            Pedir("Jogo X", 1);
            Assert.Equal(1, avisos);
        }
        finally { foreach (var (x, _) in abertos) { if (!x.HasExited) x.Kill(true); x.Dispose(); } }
    }

    [System.Runtime.InteropServices.DllImport("shell32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr CommandLineToArgvW(string s, out int n);

    [Fact]
    public void Abrir_sem_foco_leva_os_argumentos_e_a_pasta_certos()
    {
        string[] dificeis = [.. Claude.Opcoes, "", "a b", "C:\\x y\\", "diz \"oi\"", "\\\"", "fim\\\\"];
        var v = CommandLineToArgvW("x.exe " + string.Join(' ', dificeis.Select(Claude.Citar)), out int n);
        Assert.Equal(dificeis, Enumerable.Range(1, n - 1).Select(i => System.Runtime.InteropServices.Marshal.PtrToStringUni(System.Runtime.InteropServices.Marshal.ReadIntPtr(v, i * IntPtr.Size))));

        using var p = Nativo.AbrirSemFoco(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c echo oi>feito.txt", dir)!;
        Assert.True(p.WaitForExit(10000));
        Assert.Equal("oi", File.ReadAllText(Path.Combine(dir, "feito.txt")).Trim());
        Assert.Null(Nativo.AbrirSemFoco(Path.Combine(dir, "nao-existe.exe"), "", dir));
    }

    [Fact]
    public void Material_guarda_o_que_gerou_o_comentario()
    {
        Assert.Null(Material.Pasta); // a versão pública não guarda nada
        var m = new Material(Path.Combine(dir, "material"));
        Assert.Null(m.Chegou("Jogo X", "1-c", "a"));
        m.Enviou(new("Jogo X", "1-c", [new([1], DateTime.Now), new([2], DateTime.Now)], [3], [4]));
        Assert.Null(m.Chegou("Jogo X", "outro-c", "a"));
        var d = m.Chegou("Jogo X", "1-c", "Que muro torto!")!;
        Assert.Equal(["comentario.txt", "enviado-para-a-ia.jpg", "momento-1.jpg", "momento-2.jpg", "momento-final.jpg"], Directory.GetFiles(d).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("Que muro torto!", File.ReadAllText(Path.Combine(d, "comentario.txt")));
        Assert.Null(m.Chegou("Jogo X", "1-c", "a")); // só uma vez
    }

    [Fact]
    public void Renomear_leva_o_participativo()
    {
        var c = new Config { ParticipaEm = ["A"] };
        c.Corrigir("A", "B");
        Assert.Equal(["B"], c.ParticipaEm);
    }

    [Fact]
    public void Pasta_com_outras_coisas_ganha_subpasta()
    {
        Assert.Equal(dir, Ponte.PastaDeTrabalho(dir));
        var outra = Directory.CreateDirectory(Path.Combine(dir, "Documentos")).FullName;
        Assert.Equal(outra, Ponte.PastaDeTrabalho(outra));
        File.WriteAllText(Path.Combine(outra, "a.txt"), "");
        Assert.Equal(Path.Combine(outra, "HudMate"), Ponte.PastaDeTrabalho(outra));
    }

    [Fact]
    public void Quem_usava_o_nome_antigo_continua_na_mesma_pasta()
    {
        string antiga = Path.Combine(dir, "Escudeiro"), nova = Path.Combine(dir, "HudMate");
        Directory.CreateDirectory(antiga);
        Assert.Equal(nova, Ponte.Propria(dir, "config.json")); // uma pasta qualquer com esse nome não é nossa
        File.WriteAllText(Path.Combine(antiga, "config.json"), "{}");
        Assert.Equal(antiga, Ponte.Propria(dir, "config.json"));
        Directory.CreateDirectory(nova);
        File.WriteAllText(Path.Combine(nova, "config.json"), "{}");
        Assert.Equal(nova, Ponte.Propria(dir, "config.json"));

        var docs = Path.Combine(dir, "Documentos");
        new Ponte(Path.Combine(docs, "Escudeiro"));
        Assert.Equal(Path.Combine(docs, "Escudeiro"), Ponte.PastaDeTrabalho(docs));
    }

    [Fact]
    public void Historico_guarda_a_planta_antiga_e_a_pergunta_aponta_para_ela()
    {
        var a = p.Perguntar("Jogo X", "planta", "planta", null);
        Responder(a, """{"texto":"x","planta":{"largura":5,"altura":5},"tabela":{"linhas":[["a",1]]}}""");
        Thread.Sleep(5);
        var b = p.Perguntar("Jogo X", "outra", "geral", null, a);
        Responder(b, """{"texto":"y"}""");
        var h = p.Historico("Jogo X");
        Assert.Equal(["planta", "outra"], h.Select(c => c.Pergunta));
        Assert.True(h[0].Resposta.Planta!.Valida);
        Assert.Contains($"Jogo X/respostas/{a}.json", File.ReadAllText(Path.Combine(dir, "Jogo X", "perguntas", b + ".json")));
    }

    [Fact]
    public void Renomear_move_muda_maiuscula_e_junta_sem_perder()
    {
        var a = p.Perguntar("rw", "um", "geral", [1]);
        p.SalvarTarefas("rw", [new() { Texto = "A" }, new() { Texto = "B" }]);
        File.WriteAllText(Path.Combine(dir, "rw", "memoria.md"), "velha");
        p.Renomear("rw", "RW");
        Assert.Contains(p.Jogos(), j => j.Nome == "RW");
        Thread.Sleep(5);
        var b = p.Perguntar("RimWorld", "dois", "geral", null);
        p.SalvarTarefas("RimWorld", [new() { Texto = "a", Feita = true }]);
        File.WriteAllText(Path.Combine(dir, "RimWorld", "memoria.md"), "nova");
        File.WriteAllText(Path.Combine(dir, "RW", "do-jogador.txt"), "fica");
        p.Renomear("RW", "RimWorld");
        var j = Assert.Single(p.Jogos());
        Assert.Equal((2, 1), (j.Perguntas, j.Prints));
        Assert.Equal([("a", true), ("B", false)], p.Tarefas("RimWorld").Select(t => (t.Texto, t.Feita)));
        Assert.Equal("nova\n\nvelha", File.ReadAllText(Path.Combine(dir, "RimWorld", "memoria.md")));
        Assert.Equal(["do-jogador.txt"], Directory.GetFileSystemEntries(Path.Combine(dir, "RW")).Select(Path.GetFileName));
    }

    [Fact]
    public void Mudar_de_pasta_leva_so_o_que_e_nosso()
    {
        p.Perguntar("Jogo X", "um", "geral", [1]);
        Directory.CreateDirectory(Path.Combine(dir, "The Witcher 3", "saves"));
        File.WriteAllText(Path.Combine(dir, "contrato.docx"), "x");
        var nova = dir + " nova";
        try
        {
            var n = p.MudarPara(nova);
            Assert.Equal("Jogo X", Assert.Single(n.Jogos()).Nome);
            Assert.Contains(nova, File.ReadAllText(Path.Combine(nova, "PROMPT.md")));
            Assert.Equal(["contrato.docx", "The Witcher 3"], Directory.GetFileSystemEntries(dir).Select(Path.GetFileName).Order());
        }
        finally { Directory.Delete(nova, true); }
    }

    [Fact]
    public void Mudar_de_pasta_nao_sobrescreve_jogo_que_ja_existe_la()
    {
        p.Perguntar("Jogo X", "um", "geral", null);
        var nova = dir + " nova";
        try
        {
            new Ponte(nova).Perguntar("Jogo X", "outra", "geral", null);
            Assert.Throws<IOException>(() => p.MudarPara(nova));
            Assert.Single(p.Jogos());
        }
        finally { Directory.Delete(nova, true); }
    }

    [Fact]
    public void Mudar_de_pasta_volta_atras_se_um_jogo_estiver_preso()
    {
        var a = p.Perguntar("Jogo A", "um", "geral", null);
        p.Perguntar("Jogo B", "um", "geral", null);
        p.Perguntar("Jogo C", "um", "geral", null);
        var nova = dir + " nova";
        try
        {
            using (File.Open(Path.Combine(dir, "Jogo A", "perguntas", a + ".json"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.ThrowsAny<Exception>(() => p.MudarPara(nova));
            Assert.Equal(3, p.Jogos().Count);
            Assert.Empty(new Ponte(nova).Jogos());
        }
        finally { Directory.Delete(nova, true); }
    }

    [Fact]
    public void Correcao_de_nome_vale_nas_proximas_vezes()
    {
        var c = new Config();
        c.Corrigir("javaw", "Mine");
        c.Corrigir("Mine", "Minecraft");
        Assert.Equal("Minecraft", c.NomeDe("javaw"));
        c.Corrigir("Minecraft", "javaw");
        Assert.Equal("javaw", c.NomeDe("javaw"));
        Assert.Equal("Outro", c.NomeDe("Outro"));
    }

    [Theory]
    [InlineData(@"C:\Program Files\Epic Games\Hades\x64\Hades.exe", "", "Hades")]
    [InlineData(@"D:\XboxGames\Forza Horizon 5\Content\F.exe", "", "Forza Horizon 5")]
    [InlineData(@"N:\SteamLibrary\steamapps\common\RimWorld\RimWorldWin64.exe", "RimWorld by Ludeon Studios", "RimWorld")]
    [InlineData(@"C:\x\nao-existe\javaw.exe", "Minecraft 1.21.4", "Minecraft")]
    [InlineData("", "Meu: Jogo?", "Meu Jogo")]
    public void Nome_do_jogo_vira_pasta_estavel(string exe, string titulo, string nome) => Assert.Equal(nome, Nativo.NomeDoJogo(exe, titulo));

    [Theory]
    [InlineData("Ctrl+Alt+G", 0x4003u, 0x47u)]
    [InlineData("F8", 0x4000u, 0x77u)]
    public void Atalho(string s, uint mod, uint vk) => Assert.Equal((mod, vk), Nativo.LerAtalho(s));

    [Fact]
    public void Atalho_invalido() => Assert.Throws<FormatException>(() => Nativo.LerAtalho("Ctrl+Alt"));

    // Pomar Branco: coordenadas da wiki do The Witcher e posições medidas num print 2560x1071.
    static Mapa PomarBranco() => new()
    {
        YParaCima = true, Voce = new() { PrintX = 50, PrintY = 50.2 },
        Pontos =
        [
            new() { Nome = "Axii", X = 1212.5, Y = 1771.5 }, new() { Nome = "Igni", X = 1829.6, Y = 2106.3 }, new() { Nome = "Yrden", X = 2523.5, Y = 606 },
            new() { Nome = "Ponte", Referencia = true, X = 2194, Y = 1301, PrintX = 61.47, PrintY = 45.4 },
            new() { Nome = "Travessia", Referencia = true, X = 2787, Y = 1271, PrintX = 78.2, PrintY = 47.6 },
            new() { Nome = "Quadro", Referencia = true, X = 1908.1, Y = 1292.9, PrintX = 53.2, PrintY = 46.5 },
        ]
    };

    [Fact]
    public void Mapa_alinha_a_fonte_ao_print()
    {
        const double prop = 1071.0 / 2560;
        var m = PomarBranco();
        Assert.True(Mapa.Serve(m.Alinhar(prop)));
        // O baú não entrou na conta: no print ele está em 1461, 432.
        m.Pontos!.Add(new() { Nome = "Baú", X = 2050, Y = 1359 });
        var v = m.NoPrint(prop);
        Assert.Equal([1, 2, 3, 0, 0, 0, 4], v.Marcas.Select(k => k.Numero));
        Assert.True(v.Marcas[0].X is > 30 and < 36 && v.Marcas[0].Y is > 3 and < 8);
        Assert.True(v.Marcas[1].Y < 0, "Igni fica acima do print");
        Assert.Equal("ao norte de você", v.Onde(v.Marcas[1]).Split(',')[0]);
        Assert.Equal("a sudeste de você", v.Onde(v.Marcas[2]).Split(',')[0]);
        var e = m.NoEsboco(prop);
        Assert.InRange(e.Voce!.Value.X, 1750, 1830);
        Assert.Equal(v.Onde(v.Marcas[1]).Split(',')[0], e.Onde(e.Marcas[1]).Split(',')[0]);
    }

    [Fact]
    public void Mapa_com_referencia_errada_nao_marca_o_print()
    {
        var m = PomarBranco();
        m.Pontos![3].PrintX = 20;
        Assert.False(Mapa.Serve(m.Alinhar(0.42)));
        Assert.DoesNotContain(m.NoPrint(0.42).Marcas, k => k.Ponto.Nome == "Igni");
        Assert.Equal(6, m.NoEsboco(0.42).Marcas.Count);
    }

    [Fact]
    public void Diagrama_nao_fala_em_norte_e_area_invalida_e_ignorada()
    {
        var m = new Mapa { Voce = new() { PrintX = 50, PrintY = 50 }, Pontos = [new() { Nome = "Botão", PrintX = 20, PrintY = 20 }] };
        var v = m.NoPrint(0.5);
        Assert.Equal("", v.Onde(v.Marcas[0]));
        Assert.Equal((0, 0, 100, 50), m.Limite(0.5));
        m.Area = [90, 0, 10, 100];
        Assert.Equal((0, 0, 100, 50), m.Limite(0.5));
        m.Area = [10, 20, 90, 80];
        Assert.Equal((10, 10, 80, 30), m.Limite(0.5));
    }

    [Fact]
    public void Mapa_so_com_print_ou_so_com_fonte()
    {
        var a = new Mapa { Pontos = [new() { Nome = "Mapa", PrintX = 36, PrintY = 52 }] };
        Assert.True(a.Valido);
        Assert.Single(a.NoPrint(0.5).Marcas);
        Assert.Empty(a.NoEsboco(0.5).Marcas);
        var b = new Mapa { Pontos = [new() { Nome = "A", X = 1, Y = 2 }, new() { Nome = "Fora", PrintX = 180, PrintY = 5 }] };
        Assert.Single(b.NoEsboco(null).Marcas);
        Assert.Empty(b.NoPrint(0.5).Marcas);
        Assert.False(new Mapa { Pontos = [new() { Nome = "Só referência", X = 1, Y = 1, Referencia = true }] }.Valido);
    }

    [Fact]
    public void Resposta_traz_mapa_e_codigo_e_a_pergunta_leva_o_mapa_atual()
    {
        var a = p.Perguntar("J", "onde?", "geral", [1]);
        ResponderJ(a, """{"texto":"ok","codigo":{"linhas":["se x:","    ir"]},"mapa":{"y_para_cima":true,"pontos":[{"nome":"P","x":"10","y":2,"print_x":5.5,"print_y":6}]}}""");
        var r = p.LerResposta("J", a)!;
        Assert.Equal("    ir", r.Codigo!.Linhas![1]);
        Assert.True(r.Mapa!.YParaCima && r.Mapa.Pontos![0].NoPrint && r.Mapa.Pontos[0].X == 10);
        Assert.NotNull(p.PrintDe("J", a));
        Assert.Null(p.PrintDe("J", @"..\..\segredo"));
        Thread.Sleep(5);
        var b = p.Perguntar("J", "e agora?", "geral", null, null, a);
        Assert.Contains($"\"mapa_atual\": \"J/respostas/{a}.json\"", File.ReadAllText(Path.Combine(dir, "J", "perguntas", b + ".json")));
    }

    [Fact]
    public void Um_campo_errado_nao_esconde_o_resto()
    {
        var a = p.Perguntar("J", "x", "geral", null);
        ResponderJ(a, """{"texto":"Vá ao norte.","passos":["um"],"mapa":{"pontos":"nenhum"}}""");
        var r = p.LerResposta("J", a)!;
        Assert.StartsWith("Vá ao norte.", r.Texto);
        Assert.Contains("mapa", r.Texto);
        Assert.Equal(["um"], r.Passos!);
    }

    void ResponderJ(string id, string json) => File.WriteAllText(Path.Combine(dir, "J", "respostas", id + ".json"), json);

    [Fact]
    public void Zoom_mantem_o_ponto_sob_o_mouse_e_nao_sai_da_planta()
    {
        var l = new Lente(40, 20);
        l.Aproximar(2, 10, 5);
        Assert.Equal((2, 5, 2.5), (l.Z, l.X, l.Y)); // o ponto (10, 5) segue a 1/4 da vista
        l.Mover(-100, 100);
        Assert.Equal((0, 10), (l.X, l.Y));
        l.Trazer(30, 0, 10, 5);
        Assert.Equal((20, 0), (l.X, l.Y));
        l.Aproximar(100, 0, 0);
        Assert.True(l.NoMaximo);
        for (int i = 0; i < 30; i++) l.Aproximar(1 / 1.25);
        Assert.True(l.Tudo);
        Assert.Equal((0, 0), (l.X, l.Y));
    }

    static string Campo(string id, string v) => $"{id}{v.Length:00}{v}";

    /// Se alguém trocar a chave, o nome ou a imagem, um dos lados deixa de bater.
    [Fact]
    public void QR_Code_do_Pix_paga_a_chave_do_projeto()
    {
        Assert.Equal("3a09424f-7d7c-437e-a66a-9ac87b8001da", Apoio.ChavePix);
        Assert.Equal("Thiago Augusto Ribeiro", Apoio.Recebedor);
        using var s = System.Windows.Application.GetResourceStream(new Uri("/HudMate;component/Imagens/pix.png", UriKind.Relative)).Stream;
        var img = new System.Windows.Media.Imaging.FormatConvertedBitmap(System.Windows.Media.Imaging.BitmapFrame.Create(s), System.Windows.Media.PixelFormats.Gray8, null, 0);
        var px = new byte[img.PixelWidth * img.PixelHeight];
        img.CopyPixels(px, img.PixelWidth, 0);
        var lido = new ZXing.BarcodeReaderGeneric().Decode(px, img.PixelWidth, img.PixelHeight, ZXing.RGBLuminanceSource.BitmapFormat.Gray8).Text;

        var esperado = Campo("00", "01") + Campo("26", Campo("00", "br.gov.bcb.pix") + Campo("01", Apoio.ChavePix)) + Campo("52", "0000") + Campo("53", "986")
            + Campo("58", "BR") + Campo("59", Apoio.Recebedor.ToUpperInvariant()) + Campo("60", "BRASIL") + Campo("62", Campo("05", "***")) + "6304";
        int crc = 0xFFFF;
        foreach (var c in esperado)
        {
            crc ^= c << 8;
            for (int i = 0; i < 8; i++) crc = (crc & 0x8000) != 0 ? (crc << 1 ^ 0x1021) & 0xFFFF : crc << 1 & 0xFFFF;
        }
        Assert.Equal(esperado + crc.ToString("X4"), lido);
    }

    [Theory]
    [InlineData("https://github.com/RibeiroT550/hudmate/releases/tag/v0.26.1", "0.26.1")]
    [InlineData("https://github.com/RibeiroT550/hudmate/releases", null)] // nada publicado
    [InlineData("https://github.com/outro/hudmate/releases/tag/v9.0.0", null)]
    [InlineData("https://github.com/RibeiroT550/hudmate/releases/tag/v9.0.0/../../x", null)]
    [InlineData("https://github.com/RibeiroT550/hudmate/releases/tag/v99999999999.0.0", null)]
    [InlineData(null, null)]
    public void Versao_nova_so_vale_do_nosso_endereco(string? endereco, string? versao) => Assert.Equal(versao, Apoio.VersaoDe(endereco)?.ToString());

    [Fact]
    public void Links_do_GitHub_so_levam_as_versoes()
    {
        foreach (var l in new[] { Apoio.LinkProblema, Apoio.LinkSugestao, Apoio.LinkVersoes })
        {
            var u = new Uri(l);
            Assert.Equal(("https", "github.com"), (u.Scheme, u.Host));
            Assert.All(u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries), q => Assert.Contains(q.Split('=')[0], new[] { "template", "versao", "windows" }));
        }
    }

    [Fact]
    public void Permissoes_da_IA_sao_criadas_sem_tocar_nas_do_usuario()
    {
        var f = Path.Combine(dir, ".claude", "settings.json");
        using (var j = JsonDocument.Parse(File.ReadAllText(f)))
        {
            // O comando liberado precisa ser igual ao que o prompt manda rodar.
            var libera = j.RootElement.GetProperty("permissions").GetProperty("allow").EnumerateArray().Select(x => x.GetString()!).First(x => x.StartsWith("Bash("));
            Assert.Contains(libera[5..^1], p.Prompt);
        }
        File.WriteAllText(f, "{}");
        _ = new Ponte(dir);
        Assert.Equal("{}", File.ReadAllText(f));
        var nova = dir + " nova";
        try { p.MudarPara(nova); Assert.True(File.Exists(f)); Assert.True(File.Exists(Path.Combine(nova, ".claude", "settings.json"))); }
        finally { Directory.Delete(nova, true); }
    }

    [Fact]
    public void Resposta_exagerada_ou_com_vazios_nao_trava()
    {
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        Responder(id, """{"texto":null,"passos":["a",null],"planta":{"largura":10,"altura":10,"areas":[null,{"nome":"A","x":1e300},{"nome":"B"}],"portas":[null],"andares":[null]},"mapa":{"pontos":[null,{"nome":"P","x":1e200,"y":1},{"nome":"Q","print_x":1,"print_y":1}]},"codigo":{"linhas":[null,"x"]},"tabela":{"linhas":[null,[1]]}}""");
        var r = p.LerResposta("Jogo X", id)!;
        Assert.Equal("", r.Texto);
        Assert.Equal((1, 1, 0, 1, 1, 1), (r.Passos!.Count, r.Planta!.Areas!.Count, r.Planta.Andares!.Count, r.Mapa!.Pontos!.Count, r.Codigo!.Linhas!.Count, r.Tabela!.Linhas!.Count));
        Responder(id, "{\"texto\":\"" + new string('a', 600_000) + "\"}");
        Assert.Contains("grande demais", p.LerResposta("Jogo X", id)!.Texto);
    }

    [Theory]
    [InlineData("CON", "_CON"), InlineData("nul.txt", "_nul.txt"), InlineData("COM1", "_COM1"), InlineData("Control", "Control"), InlineData(@"..\..\x", "x")]
    public void Nome_reservado_nao_vira_pasta(string nome, string pasta) => Assert.Equal(pasta, Ponte.NomeDePasta(nome));

    [Theory]
    [InlineData(@"C:\Users\x\HudMate", false), InlineData(@"C:\Users\x\OneDrive - Casa\HudMate", true), InlineData(@"\\servidor\jogos", true), InlineData(@"G:\Meu Drive\HudMate", true)]
    public void Avisa_pasta_na_nuvem_ou_na_rede(string pasta, bool sim) => Assert.Equal(sim, Ponte.Compartilhada(pasta));

    [Fact]
    public void Prints_antigos_sao_so_os_dos_jogos()
    {
        var velho = p.Perguntar("Jogo X", "a", "geral", [1]);
        Thread.Sleep(5);
        p.Perguntar("Jogo X", "b", "geral", [1]);
        var f = Path.Combine(dir, "Jogo X", "prints", velho + ".jpg");
        File.SetLastWriteTime(f, DateTime.Now.AddDays(-31));
        Directory.CreateDirectory(Path.Combine(dir, "Fotos", "prints"));
        var alheio = Path.Combine(dir, "Fotos", "prints", "ferias.jpg");
        File.WriteAllText(alheio, "x");
        File.SetLastWriteTime(alheio, DateTime.Now.AddDays(-90));
        Assert.Equal([f], p.PrintsDemais(30, 1000));
        // Passou do limite: sai o mais antigo, fica o mais novo.
        File.SetLastWriteTime(f, DateTime.Now.AddDays(-2));
        Assert.Empty(p.PrintsDemais(30, 2));
        Assert.Equal([f], p.PrintsDemais(30, 1));

        var resto = p.PrintDe("Jogo X", p.Perguntar("Jogo X", "", "participativo", [1]))!;
        p.ApagarRestos();
        Assert.True(File.Exists(resto)); // pode ser o que a IA está vendo
        File.SetLastWriteTime(resto, DateTime.Now.AddHours(-2));
        File.SetLastWriteTime(f, DateTime.Now.AddHours(-2));
        p.ApagarRestos();
        Assert.Equal((false, true), (File.Exists(resto), File.Exists(f)));
        Assert.True(new Config().LimpezaAutomatica);
    }

    static byte[] Liso(int l, int a, System.Drawing.Color c)
    {
        using var b = new System.Drawing.Bitmap(l, a);
        using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(c);
        using var m = new MemoryStream();
        b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg);
        return m.ToArray();
    }

    [Theory]
    [InlineData(2560, 1071), InlineData(2560, 1440), InlineData(1280, 720), InlineData(1080, 1920), InlineData(1024, 768)]
    public void Tira_cabe_na_IA_e_poe_agora_embaixo(int l, int a)
    {
        var h = DateTime.Now;
        var q = Enumerable.Range(1, 5).Select(i => new PrintGuardado(Tira.Reduzir(Liso(l, a, System.Drawing.Color.Red)), h.AddSeconds(-30 + i * 5))).ToList();
        using var m = new MemoryStream(Tira.Montar(q, Liso(l, a, System.Drawing.Color.Blue), h));
        using var t = new System.Drawing.Bitmap(m);
        Assert.InRange(Math.Max(t.Width, t.Height), 700, Tira.Lado);
        var (cima, baixo) = (t.GetPixel(t.Width / 6, t.Height / 10), t.GetPixel(t.Width / 2, t.Height - 20));
        Assert.True(cima.R > 200 && cima.B < 60 && baixo.B > 200 && baixo.R < 60);
    }

    [Theory]
    [InlineData(2), InlineData(10), InlineData(60)]
    public void Participativo_escolhe_os_momentos_da_partida_inteira(int minutos)
    {
        var cfg = new Config { ParticipaMinutos = minutos, ParticipaEm = ["Jogo X"] };
        var agora = DateTime.Now;
        int olhadas = 0, tom = 0, passo = 0;
        double movimento = 0;
        string frente = "Jogo X";
        var ditos = new List<DateTime>();
        var m = new Participativo(cfg, () => p) { NaFrente = () => new Jogo(frente, IntPtr.Zero, null), Agora = () => agora,
            Fotografar = _ => Liso(64, 36, System.Drawing.Color.FromArgb(tom, tom, tom)),
            Quadro = _ => { olhadas++; return Liso(64, 36, System.Drawing.Color.FromArgb(tom, tom, tom)); } };
        m.Comentou += (_, _, _, _) => ditos.Add(agora);
        void Passar(int seg) { for (int i = 0; i < seg; i += 5) { File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo"); agora = agora.AddSeconds(5); if (movimento > 0) { passo++; tom = passo % 2 * (int)movimento + passo * 7 % 97; } m.Passo(5, false); } }
        Pergunta Ultima() => JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Directory.GetFiles(Path.Combine(dir, "Jogo X", "perguntas")).Max()!), Ponte.Json)!;
        void Responder() => File.WriteAllText(Path.Combine(dir, Ultima().ResponderEm), """{"texto":"Boa!"}""");

        movimento = 120; // ação sem parar
        Passar(minutos * 60);
        Assert.Equal(6, Ultima().QuadrosAntes); // um de cada pedaço, do começo ao fim
        Assert.InRange(olhadas, 20, minutos * 60 / 5);
        if (minutos >= 10) Assert.True(olhadas <= minutos * 60 / 20); // não fica capturando à toa
        Assert.Single(Directory.GetFiles(Path.Combine(dir, "Jogo X", "prints"))); // tudo numa imagem

        // A resposta chega no meio da ação: espera baixar.
        Passar(15);
        Responder();
        Passar(5);
        Assert.Empty(ditos);
        Assert.Contains("quando a ação baixar", m.Situacao("Jogo X"));
        Assert.Contains("a caminho", m.Comentar(new Jogo("Jogo X", IntPtr.Zero, null)));
        movimento = 0;
        Passar(5);
        Assert.Single(ditos);
        Assert.Empty(Directory.GetFiles(Path.Combine(dir, "Jogo X", "prints")));

        // Ação que não acaba: no máximo 20 segundos.
        movimento = 120;
        Passar(minutos * 60);
        Passar(15);
        Responder();
        Passar(5);
        var chegou = agora;
        Passar(30);
        Assert.Equal(2, ditos.Count);
        Assert.InRange((ditos[1] - chegou).TotalSeconds, 5, 20);

        // Pediu na hora: mostra na hora, com o que já viu.
        Passar(30);
        Assert.Null(m.Comentar(new Jogo("Jogo X", IntPtr.Zero, null)));
        Assert.True(Ultima().QuadrosAntes >= 1);
        Responder();
        Passar(5);
        Assert.Equal(3, ditos.Count);
    }

    [Fact]
    public void Participativo_esquece_o_que_viu_antes_de_sair_do_jogo()
    {
        var cfg = new Config { ParticipaMinutos = 2, ParticipaEm = ["Jogo X"] };
        var agora = DateTime.Now;
        int tom = 0;
        var m = new Participativo(cfg, () => p) { NaFrente = () => new Jogo("Jogo X", IntPtr.Zero, null), Agora = () => agora, Fotografar = _ => Liso(64, 36, System.Drawing.Color.FromArgb(tom, tom, tom)) };
        File.WriteAllText(Path.Combine(dir, ".escudeiro", "ia.txt"), "ouvindo");
        void Passar(int seg) { for (int i = 0; i < seg; i += 5) { agora = agora.AddSeconds(5); tom = tom == 0 ? 90 : 0; m.Passo(5, false); } }
        Passar(100);
        agora = agora.AddHours(1);
        Passar(20);
        var q = JsonSerializer.Deserialize<Pergunta>(File.ReadAllText(Directory.GetFiles(Path.Combine(dir, "Jogo X", "perguntas")).Single()), Ponte.Json)!;
        Assert.Equal(1, q.QuadrosAntes);
    }

    [Theory]
    [InlineData("Ctrl+A", "selecionar tudo"), InlineData("Ctrl+S", "salvar"), InlineData("Ctrl+K", "um comando de vários programas"), InlineData("Shift+G", "digitar com Shift"), InlineData("Alt+F4", "fechar janelas")]
    [InlineData("Ctrl+Alt+G", null), InlineData("Ctrl+Alt+Shift+G", null), InlineData("F8", null), InlineData("Shift+F8", null), InlineData("Ctrl+F8", null), InlineData(null, null)]
    public void Atalho_que_atrapalha_os_outros_programas(string? atalho, string? uso) => Assert.Equal(uso, Nativo.UsoComum(atalho));

    string Perguntas => Path.Combine(dir, "Jogo X", "perguntas");

    [Fact]
    public void Script_olha_so_as_perguntas_mais_novas()
    {
        var modelo = p.Perguntar("Jogo X", "a", "geral", null);
        File.Delete(Path.Combine(Perguntas, modelo + ".json"));
        for (int i = 0; i < 40; i++)
        {
            File.WriteAllText(Path.Combine(Perguntas, $"20260101-0000{i:00}-000.json"), $"antiga {i}");
            if (i != 3) Responder($"20260101-0000{i:00}-000", "{}"); // a 3 ficou sem resposta há muito tempo
        }
        Assert.Contains("SEM_PERGUNTA", Esperar(1));
        var nova = p.Perguntar("Jogo X", "nova", "geral", null);
        Assert.Contains(nova, Esperar(5));
    }

    [Fact]
    public void Pergunta_que_ficou_para_tras_nao_e_respondida_na_volta()
    {
        Assert.Null(p.RetomarPendente());
        string Antiga(int minutos, string fim = "")
        {
            var id = DateTime.Now.AddMinutes(-minutos).ToString("yyyyMMdd-HHmmss-fff") + fim;
            Directory.CreateDirectory(Perguntas);
            File.WriteAllText(Path.Combine(Perguntas, id + ".json"), "{}");
            return id;
        }
        string ontem = Antiga(1500), respondida = Antiga(1400), dez = Antiga(8), recente = Antiga(2), comentario = Antiga(1, "-c");
        Directory.CreateDirectory(Path.Combine(dir, "Jogo X", "respostas"));
        Responder(respondida, """{"texto":"ok"}""");
        File.WriteAllText(Path.Combine(Perguntas, "meu arquivo.json"), "x");
        var r = p.RetomarPendente()!.Value;
        Assert.Equal(("Jogo X", recente), (r.Jogo, r.Id));
        Assert.InRange((DateTime.Now - r.Desde).TotalMinutes, 1.5, 3); // a contagem continua de onde estava
        Assert.Equal(new[] { respondida, recente, "meu arquivo" }.Order(), Directory.GetFiles(Perguntas).Select(f => Path.GetFileNameWithoutExtension(f)!).Order());
    }

    [Fact]
    public void IA_que_sumiu_com_a_pergunta_nao_fica_respondendo_para_sempre()
    {
        var sinal = Path.Combine(dir, ".escudeiro", "ia.txt");
        File.WriteAllText(sinal, "x");
        File.SetLastWriteTimeUtc(sinal, DateTime.UtcNow.AddMinutes(-9));
        Assert.Equal(EstadoIA.Lendo, p.Estado("x")); // planta difícil demora
        File.SetLastWriteTimeUtc(sinal, DateTime.UtcNow.AddMinutes(-13));
        Assert.Equal(EstadoIA.Parada, p.Estado("x"));
    }

    [Fact]
    public void Campo_repetido_nao_impede_de_ler_a_resposta()
    {
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        Responder(id, """{"texto":"a","texto":"b","passos":3}""");
        var r = p.LerResposta("Jogo X", id)!;
        Assert.StartsWith("b", r.Texto);
        Assert.Contains("passos", r.Texto);
        Assert.Single(p.Historico("Jogo X"));
        Responder(id, """{"texto":"a","passos":["x"],"passos":3}""");
        r = p.LerResposta("Jogo X", id)!;
        Assert.Equal(("a", "x"), (r.Texto, Assert.Single(r.Passos!))); // nada se perdeu, então não há o que avisar
        foreach (var ruim in new[] { """{"texto":"a","planta":{"largura":10,"largura":11,"altura":3}}""", """{"texto":"a","mapa":{"pontos":3,"pontos":4}}""" })
            Assert.Contains("JSON", Assert.Single(Conferidor.Conferir(ruim))); // se caísse, a IA ficaria esperando
    }

    [Fact]
    public async Task Tarefas_presas_nao_viram_lista_vazia()
    {
        p.SalvarTarefas("Jogo X", [new() { Texto = "um" }, new() { Texto = "dois" }]);
        var f = Path.Combine(dir, "Jogo X", "tarefas.json");
        var preso = File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None);
        var solta = Task.Run(async () => { await Task.Delay(80); preso.Dispose(); });
        p.Mesclar("Jogo X", new Resposta { Tarefas = ["três"] });
        await solta;
        Assert.Equal(["um", "dois", "três"], p.Tarefas("Jogo X").Select(t => t.Texto));
        using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => p.Mesclar("Jogo X", new Resposta { Tarefas = ["quatro"] }));
            Assert.Empty(p.Tarefas("Jogo X")); // só para mostrar: a tela não pode cair
        }
        Assert.Equal(3, p.Tarefas("Jogo X").Count);
        File.WriteAllText(f, "[{\"texto\": \"um");
        p.Mesclar("Jogo X", new Resposta { Tarefas = ["novo"] });
        Assert.Equal("novo", Assert.Single(p.Tarefas("Jogo X")).Texto);
        Assert.Contains("um", File.ReadAllText(f + ".ruim"));
    }

    [Fact]
    public void Configuracao_estragada_fica_guardada_ao_lado()
    {
        var f = Path.Combine(dir, "config.json");
        var c = Config.Abrir(dir);
        Assert.False(c.Ilegivel); // primeira vez não é defeito
        c.Pasta = @"D:\Jogos";
        c.Salvar();
        Assert.Equal(@"D:\Jogos", Config.Abrir(dir).Pasta);
        Assert.False(File.Exists(f + ".tmp"));
        var cortado = File.ReadAllText(f)[..30];
        File.WriteAllText(f, cortado);
        c = Config.Abrir(dir);
        Assert.True(c.Ilegivel);
        Assert.Equal(cortado, File.ReadAllText(f)); // ler não mexe em nada
        c.Salvar();
        c.Salvar();
        Assert.Equal(cortado, File.ReadAllText(f + ".ruim"));
        Assert.False(Config.Abrir(dir).Ilegivel);
    }

    [Fact]
    public void Codigo_sai_inteiro_e_sem_nada_escondido()
    {
        var id = p.Perguntar("Jogo X", "a", "geral", null);
        Responder(id, JsonSerializer.Serialize(new { texto = "a", codigo = new { linhas = new[] { "if (x)\u200B", "\tir();\u202E", "    \"fim\"  ", "a\nb", "", "é 🚀", "" } } }));
        Assert.Equal("if (x)\r\n\tir();\r\n    \"fim\"  \r\na\r\nb\r\n\r\né 🚀", p.LerResposta("Jogo X", id)!.Codigo!.ParaColar());
        Responder(id, JsonSerializer.Serialize(new { texto = "a", codigo = new { linhas = Enumerable.Range(0, 1400).Select(i => $"linha {i}") } }));
        Assert.EndsWith("linha 1399", p.LerResposta("Jogo X", id)!.Codigo!.ParaColar());
    }

    [Fact]
    public void Print_nao_sai_com_outra_janela_por_cima()
    {
        static Nativo.RECT R(int l, int t, int r, int b) => new() { L = l, T = t, R = r, B = b };
        var jogo = R(0, 0, 1000, 1000);
        bool Tapado(params Nativo.Acima[] j) => Nativo.QuemTapa(jogo, j) != null;
        var conversa = new Nativo.Acima(R(100, 100, 600, 600));
        Assert.False(Tapado());
        Assert.True(Tapado(conversa));
        Assert.True(Tapado(new(R(0, 0, 50, 50)), conversa)); // olha todas, não só a primeira
        Assert.False(Tapado(new Nativo.Acima(R(0, 0, 300, 300)))); // cantinho: 9%
        Assert.False(Tapado(new Nativo.Acima(R(2000, 0, 3000, 1000)))); // em outro monitor
        Assert.False(Tapado(conversa with { Nossa = true }));
        Assert.False(Tapado(conversa with { Visivel = false }));
        Assert.False(Tapado(conversa with { Minimizada = true }));
        Assert.False(Tapado(conversa with { Atravessavel = true }));
        Assert.False(Tapado(conversa with { Escondida = true }));
        Assert.False(Tapado(conversa with { SemImagem = true })); // gravador, NVIDIA
        Assert.False(Tapado(conversa with { Parte = 0.2 })); // moldura vazada: 25% da tela, mas só um quinto dela tapa
        Assert.Equal(new IntPtr(2), Nativo.QuemTapa(jogo, [new(R(0, 0, 50, 50), Janela: 1), conversa with { Janela = 2 }])!.Value.Janela);
        Assert.Null(Nativo.Fotografar(IntPtr.Zero)); // janela que não existe conta como coberta
    }

    [Fact]
    public void Print_da_vez_fica_num_lugar_fixo_e_some_depois()
    {
        var copia = Path.Combine(dir, ".escudeiro", "print.jpg");
        var id = p.Perguntar("Jogo X", "a", "participativo", [1, 2, 3]);
        Assert.Contains(id, Esperar(5));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(copia));
        p.ApagarPrint("Jogo X", "outra-pergunta");
        Assert.True(File.Exists(copia)); // ainda é a que a IA está vendo
        File.WriteAllText(Path.Combine(dir, "Jogo X", "respostas", id + ".json"), """{"texto":"x"}""");
        p.ApagarPrint("Jogo X", id);
        Assert.False(File.Exists(copia));
        // Pergunta sem print não pode herdar a imagem da anterior.
        File.WriteAllBytes(copia, [9]);
        var b = p.Perguntar("Jogo X", "b", "geral", null);
        Assert.Contains(b, Esperar(5));
        Assert.False(File.Exists(copia));
    }

    [Fact]
    public void Claude_leve_so_procura_em_pastas_completas()
    {
        Assert.Null(Claude.Achar(["", ".", "bin", dir]));
        var exe = Path.Combine(dir, "claude.exe");
        File.WriteAllText(exe, "");
        Assert.Equal(exe, Claude.Achar([".", $"\"{dir}\""]));
        // Exatas: sem uma delas ele volta a carregar tudo; com uma a mais, as permissões da pasta podem deixar de valer.
        Assert.Equal(["--model", "sonnet", "--setting-sources", "project,local", "--strict-mcp-config", "--no-chrome", "--settings", Claude.Opcoes[8], "--tools", "Bash,PowerShell,Read,Write,Edit,WebSearch,WebFetch"], Claude.Opcoes[1..]);
        Assert.False(Claude.Opcoes[0].StartsWith('-'));
        var ajustes = JsonDocument.Parse(Claude.Opcoes[8]).RootElement;
        Assert.False(ajustes.GetProperty("autoMemoryEnabled").GetBoolean());
        var fora = Assert.Single(ajustes.GetProperty("claudeMdExcludes").EnumerateArray()).GetString()!;
        Assert.EndsWith("/.claude/CLAUDE.md", fora); // só o pessoal: as instruções da pasta continuam entrando
        Assert.DoesNotContain('\\', fora);
    }

    [Theory]
    [InlineData(0, "1 s antes"), InlineData(45, "45 s antes"), InlineData(120, "2 min antes"), InlineData(100, "1 min 40 s antes")]
    public void Tempo_escrito_no_quadro(double s, string texto) => Assert.Equal(texto, Tira.Ha(s));
}
