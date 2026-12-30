using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Escudeiro;

/// Aba Build, resposta do "Vale trocar?" e o modo Montar da planta.
public partial class Overlay
{
    /// Dentro da aba Planta: montar peça por peça, em vez das vistas inteiras.
    bool montando = true;

    int Onde(string id, int inicio) => cfg.Progresso.GetValueOrDefault(id, inicio);

    void Avancar(string id, int onde)
    {
        cfg.Avancar(id, onde);
        try { cfg.Salvar(); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { } // vale até fechar o app
        Mostrar();
    }

    /// O que a IA precisa saber e não está no arquivo da resposta: até onde o jogador já foi.
    List<string> Andou()
    {
        var l = new List<string>();
        if (Atual(AbaPlanta) is { Resposta.Planta: { Montavel: true } p } cp && Onde(cp.Id, 0) is > 0 and var e && e <= p.Etapas().Count)
            l.Add(Trf($"planta: montando a etapa {e} de {p.Etapas().Count} ({NomesDa(p, e)})"));
        if (Atual(AbaPassos) is { Resposta.Passos: { Count: > 0 } ps } ca && Enumerable.Range(0, ps.Count).Where(i => cfg.Feito(ca.Id, i)).ToList() is { Count: > 0 } ok)
            l.Add(Trf($"passos feitos: {string.Join(", ", ok.Select(i => i + 1))}, de {ps.Count}"));
        if (Atual(AbaBuild) is { Resposta.Build: { } b } cb)
        {
            if (b.Etapas is { Count: > 0 }) l.Add(b.PorNivel ? $"build: {b.Un} {Onde(cb.Id, b.Inicio)}" : $"build: {b.NomeDa(b.EtapaEm(Onde(cb.Id, b.Inicio)))}");
            if (b.Equipamento is { Count: > 0 } eq) l.Add(Tr("equipamento pronto: ") + (Prontos(cb.Id, eq) is { Count: > 0 } q ? string.Join(", ", q.Select(x => x.Espaco)) : Tr("nenhum")));
        }
        return l;
    }

    TextBlock Linha(string s, double tamanho, string cor, bool forte = false, double topo = 0) =>
        new() { Text = s, FontSize = tamanho, Foreground = Cor(cor), FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, topo, 0, 0) };

    // --- Build ---

    int Marcados(string id, List<Equipamento> eq) => Onde(id + "#eq", eq.Select((x, i) => x.Tem ? 1 << i : 0).Sum());
    List<Equipamento> Prontos(string id, List<Equipamento> eq) { int m = Marcados(id, eq); return [.. eq.Where((_, i) => (m & 1 << i) != 0)]; }

    void MostrarBuild(Conversa c)
    {
        var b = c.Resposta.Build!;
        int onde = b.Limitar(Onde(c.Id, b.Inicio)), etapa = b.EtapaEm(onde);
        var etapas = b.Etapas ?? [];
        if (modo == Modo.Fixado) { Faixa(c, b, onde, etapa); return; }

        var titulo = new TextBlock { FontSize = 15, Foreground = Cor("Texto") };
        titulo.Inlines.Add(new Run(b.Titulo ?? Tr("Build")) { FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrWhiteSpace(b.Versao)) titulo.Inlines.Add(new Run("  " + b.Versao.Trim()) { Foreground = Cor("Texto2"), FontSize = 13 });
        Topo(titulo, AbaBuild);

        int fixos = 0;
        if (etapas.Count > 0)
        {
            var passo = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var botoes = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(botoes, Dock.Right);
            RepeatButton menos = null!, mais = null!;
            TextBlock valor = null!;
            // Só o que vem abaixo é refeito: o botão continua sob o dedo e pode repetir.
            void Ir(int n)
            {
                onde = b.Limitar(n);
                etapa = b.EtapaEm(onde);
                cfg.Avancar(c.Id, onde);
                try { cfg.Salvar(); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { }
                Valor();
                Conteudo.Children.RemoveRange(fixos, Conteudo.Children.Count - fixos);
                Resto();
            }
            menos = Passo("\uE738", b.PorNivel ? Trf($"Diminuir {b.Un} (Ctrl e -)") : Tr("Etapa anterior (Ctrl e -)"), () => Ir(onde - 1));
            mais = Passo("\uE710", b.PorNivel ? Trf($"Aumentar {b.Un} (Ctrl e +)") : Tr("Próxima etapa (Ctrl e +)"), () => Ir(onde + 1));
            valor = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Cor("Texto"), MinWidth = 46, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            void Valor()
            {
                valor.Text = b.PorNivel ? $"{onde}" : Trf($"{onde} de {etapas.Count}");
                menos.IsEnabled = b.Limitar(onde - 1) != onde;
                mais.IsEnabled = b.Limitar(onde + 1) != onde;
            }
            Valor();
            foreach (var x in new UIElement[] { menos, valor, mais }) botoes.Children.Add(x);
            passo.Children.Add(botoes);
            var rotulo = Linha(b.PorNivel ? char.ToUpper(b.Un[0]) + b.Un[1..] : Tr("Onde estou"), 14, "Texto");
            rotulo.VerticalAlignment = VerticalAlignment.Center;
            passo.Children.Add(rotulo);
            Conteudo.Children.Add(passo);
        }
        fixos = Conteudo.Children.Count;
        Resto();

        void Resto()
        {
            if (etapas.Count > 0)
            {
                Conteudo.Children.Add(Trilha(c.Id, b, etapa));
                Conteudo.Children.Add(CartaoAgora(b, onde, etapa));
                MostrarBarra(b, etapa);
            }
            if (b.Equipamento is { Count: > 0 } eq) MostrarEquipamento(c.Id, eq);

            var depois = etapas.Skip(etapa + 1).Take(3).Select((e, i) => $"{(b.PorNivel ? $"{e.Nivel:0.#}" : b.NomeDa(etapa + 1 + i))}: {e.Resumo.TrimEnd('.')}").ToList();
            if (depois.Count > 0)
            {
                Conteudo.Children.Add(Linha(Tr("Depois"), 14, "Texto", true, 16));
                foreach (var d in depois) Conteudo.Children.Add(Linha(d, 13, "Texto2", false, 3));
            }
            if (!string.IsNullOrWhiteSpace(b.Notas)) Rico(b.Notas, 12);
            Conteudo.Children.Add(Linha(string.IsNullOrWhiteSpace(b.Fonte) ? Tr("Sem fonte: sugestão da sua IA. Confira antes de gastar recursos raros.") : Trf($"Fonte: {b.Fonte.Trim()}"), 12.5, "Texto2", false, 12));
        }
    }

    /// Segurar o botão repete: do 1 ao 50 sem 49 cliques.
    RepeatButton Passo(string glifo, string nome, Action acao)
    {
        var b = new RepeatButton { Style = (Style)FindResource("Botao"), FontFamily = (FontFamily)FindResource("Icones"), Content = glifo, ToolTip = nome, Width = 34, Height = 30, Padding = new Thickness(0), Delay = 450, Interval = 90 };
        System.Windows.Automation.AutomationProperties.SetName(b, nome);
        b.Click += (_, _) => acao();
        return b;
    }

    Grid Trilha(string id, Build b, int etapa)
    {
        const int cabem = 8;
        int total = b.Etapas!.Count, ini = Math.Clamp(etapa - cabem / 2 + 1, 0, Math.Max(0, total - cabem)), n = Math.Min(cabem, total);
        var g = new Grid { Margin = new Thickness(-4, 4, -4, 0) };
        for (int k = 0; k < n; k++)
        {
            int i = ini + k;
            bool feita = i <= etapa, aqui = i == etapa;
            g.ColumnDefinitions.Add(new());
            void Fio(HorizontalAlignment lado, bool aceso)
            {
                var f = new Rectangle { Height = 3, Fill = Cor(aceso ? "Acento" : "Linha"), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 14, 0, 0) };
                var meio = new Grid();
                meio.ColumnDefinitions.Add(new());
                meio.ColumnDefinitions.Add(new());
                Grid.SetColumn(f, lado == HorizontalAlignment.Left ? 0 : 1);
                meio.Children.Add(f);
                Grid.SetColumn(meio, k);
                g.Children.Add(meio);
            }
            if (i > 0) Fio(HorizontalAlignment.Left, feita);
            if (i < total - 1) Fio(HorizontalAlignment.Right, i < etapa);
            double d = aqui ? 19 : 13;
            var ponto = new StackPanel
            {
                Children =
                {
                    new Grid { Height = 24, Children = { new Ellipse { Width = d, Height = d, Fill = Cor(feita ? "Acento" : "Fundo"), Stroke = Cor(feita ? "Acento" : "Texto2"), StrokeThickness = 2 } } },
                    new TextBlock { Text = b.PorNivel ? $"{b.Etapas[i].Nivel:0.#}" : $"{i + 1}", FontSize = aqui ? 14 : 12.5, FontWeight = aqui ? FontWeights.Bold : FontWeights.Normal, Foreground = Cor(aqui ? "Texto" : "Texto2"), HorizontalAlignment = HorizontalAlignment.Center },
                }
            };
            var nome = $"{b.NomeDa(i)}: {b.Etapas[i].Resumo}";
            var bt = new Button { Content = ponto, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Padding = new Thickness(0, 1, 0, 2), HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = char.ToUpper(nome[0]) + nome[1..] };
            System.Windows.Automation.AutomationProperties.SetName(bt, nome);
            bt.Click += (_, _) => Avancar(id, b.OndeFica(i));
            Grid.SetColumn(bt, k);
            g.Children.Add(bt);
        }
        return g;
    }

    Border Destaque(params UIElement[] linhas)
    {
        var s = new StackPanel();
        foreach (var l in linhas) s.Children.Add(l);
        return new Border { Background = Cor("Acento"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 12), Margin = new Thickness(0, 10, 0, 0), Child = s };
    }

    Border CartaoAgora(Build b, int onde, int etapa)
    {
        if (etapa < 0) return Destaque(Linha(Trf($"A build começa no {b.NomeDa(0)}"), 12.5, "SobreAcento"), Linha(b.Etapas![0].Faca, 16, "SobreAcento", true, 1));
        var e = b.Etapas![etapa];
        bool certo = !b.PorNivel || onde == b.OndeFica(etapa);
        var l = new List<UIElement> { Linha(certo ? Trf($"Agora: {b.NomeDa(etapa)}") : Trf($"{char.ToUpper(b.Un[0]) + b.Un[1..]} {onde}: continue com o do {b.NomeDa(etapa)}"), 12.5, "SobreAcento"), Linha(e.Faca, 16, "SobreAcento", true, 1) };
        if (!string.IsNullOrWhiteSpace(e.Detalhe)) l.Add(Linha(e.Detalhe.Trim(), 13.5, "SobreAcento", false, 2));
        return Destaque([.. l]);
    }

    void MostrarBarra(Build b, int etapa)
    {
        var (barra, novas) = b.BarraEm(etapa);
        if (barra.Count == 0) return;
        Conteudo.Children.Add(Linha(Tr("Sua barra"), 14, "Texto", true, 16));
        var g = new UniformGrid { Columns = barra.Count > 6 ? 5 : Math.Max(4, barra.Count), Margin = new Thickness(-3, 5, -3, 0) };
        foreach (var h in barra)
        {
            bool nova = novas.Contains(h.Nome);
            var nome = new TextBlock { Text = h.Nome.Trim(), FontSize = 12.5, FontWeight = nova ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Cor("Texto"), TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 52 };
            var dentro = new DockPanel { MinHeight = 50 };
            var tecla = new TextBlock { Text = h.Tecla?.Trim() ?? "", FontSize = 11, Foreground = Cor("Texto2"), TextWrapping = TextWrapping.NoWrap };
            DockPanel.SetDock(tecla, Dock.Top);
            if (tecla.Text != "") dentro.Children.Add(tecla);
            dentro.Children.Add(nome);
            g.Children.Add(new Border { Background = Cor("Campo"), BorderBrush = Cor(nova ? "Acento" : "Linha"), BorderThickness = new Thickness(nova ? 2 : 1), CornerRadius = new CornerRadius(6), Padding = new Thickness(5, 2, 5, 4), Margin = new Thickness(3), ToolTip = h.Nome + (nova ? Tr(" (novo nesta etapa)") : ""), Child = dentro });
        }
        Conteudo.Children.Add(g);
        if (novas.Count > 0) Conteudo.Children.Add(Linha(Tr("Contorno claro: o que mudou nesta etapa."), 12.5, "Texto2", false, 3));
    }

    void MostrarEquipamento(string id, List<Equipamento> eq)
    {
        var conta = new TextBlock { FontSize = 13, Foreground = Cor("Texto2"), VerticalAlignment = VerticalAlignment.Bottom };
        DockPanel.SetDock(conta, Dock.Right);
        Conteudo.Children.Add(new DockPanel { Margin = new Thickness(0, 16, 0, 6), Children = { conta, Linha(Tr("Equipamento"), 14, "Texto", true) } });
        void Contar() => conta.Text = Trf($"{Prontos(id, eq).Count} de {eq.Count} prontos");
        Contar();
        for (int i = 0; i < eq.Count; i++)
        {
            int n = i;
            var t = new TextBlock { FontSize = 13.5, LineHeight = 19 };
            t.Inlines.Add(new Run(eq[i].Espaco.Trim()) { FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrWhiteSpace(eq[i].Procure)) t.Inlines.Add(new Run("  " + eq[i].Procure!.Trim()) { Foreground = Cor("Texto2") });
            var c = new CheckBox { Content = t, IsChecked = (Marcados(id, eq) & 1 << n) != 0, Margin = new Thickness(0, 0, 0, 7), ToolTip = Tr("Marque quando já tiver") };
            System.Windows.Automation.AutomationProperties.SetName(c, $"{eq[i].Espaco}: {eq[i].Procure}");
            c.Click += (_, _) =>
            {
                cfg.Avancar(id + "#eq", Marcados(id, eq) ^ 1 << n);
                try { cfg.Salvar(); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { }
                Contar();
            };
            Conteudo.Children.Add(c);
        }
    }

    /// Fixada, a build vira duas linhas: o bastante para jogar olhando de canto.
    void Faixa(Conversa c, Build b, int onde, int etapa)
    {
        var l = new StackPanel();
        var falta = b.Equipamento is { } eq ? eq.Except(Prontos(c.Id, eq)).FirstOrDefault() : null;
        if (b.Etapas is { Count: > 0 } etapas)
        {
            var agora = new DockPanel();
            var selo = new Border { Background = Cor("Acento"), CornerRadius = new CornerRadius(5), Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = b.PorNivel ? $"{char.ToUpper(b.Un[0]) + b.Un[1..]} {onde}" : Trf($"{onde} de {etapas.Count}"), FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Cor("SobreAcento"), TextWrapping = TextWrapping.NoWrap } };
            DockPanel.SetDock(selo, Dock.Left);
            agora.Children.Add(selo);
            agora.Children.Add(Linha(etapas[Math.Max(0, etapa)].Faca, 14.5, "Texto", true, 1));
            l.Children.Add(agora);
        }
        var resto = new List<string>();
        if (b.Etapas is { } todas && etapa + 1 < todas.Count) resto.Add(Trf($"Próximo: {b.NomeDa(etapa + 1)}, {todas[etapa + 1].Resumo.TrimEnd('.')}"));
        if (falta != null) resto.Add(Trf($"Procure: {falta.Espaco}{(string.IsNullOrWhiteSpace(falta.Procure) ? "" : ", " + falta.Procure.Trim())}"));
        foreach (var r in resto) l.Children.Add(Linha(r, 13, "Texto2", false, 5));
        l.Children.Add(Linha(ComoMexer(), 12, "Texto2", false, 5));
        Conteudo.Children.Add(l);
    }

    // --- Vale trocar? ---

    void MostrarVeredito(Veredito v)
    {
        bool sim = v.Trocar == true;
        var cor = sim ? "SobreAcento" : "Texto";
        var cartao = Destaque(Linha(v.Palavra, 24, cor, true));
        if (v.Resumo.Trim() != "") ((StackPanel)cartao.Child).Children.Add(Linha(v.Resumo.Trim(), 14, cor, false, 1));
        if (!sim) { cartao.Background = Cor("CampoAtivo"); cartao.BorderBrush = Cor("Linha"); cartao.BorderThickness = new Thickness(1); }
        cartao.Margin = new Thickness(0, 0, 0, 12);
        Conteudo.Children.Add(cartao);
        // Sinal, e não só a cor: serve para quem não distingue as duas.
        foreach (var (lista, sinal, tom) in new[] { (v.AFavor, "+", "Acento"), (v.Contra, "−", "Alerta") })
            foreach (var s in lista ?? [])
            {
                var d = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var m = new TextBlock { Text = sinal, Width = 20, FontSize = 16, LineHeight = 20, FontWeight = FontWeights.Bold, Foreground = Cor(tom) };
                DockPanel.SetDock(m, Dock.Left);
                d.Children.Add(m);
                d.Children.Add(Paragrafo(s));
                Conteudo.Children.Add(d);
            }
        if (!string.IsNullOrWhiteSpace(v.Depois)) { Conteudo.Children.Add(Linha(Tr("O que fazer com o outro"), 13, "Texto2", false, 4)); Rico(v.Depois, 1); }
    }

    // --- Montar ---

    static string NomesDa(Planta p, int etapa)
    {
        var l = p.Etapas()[etapa - 1].Select(i => p.Volumes![i].Nome).ToList();
        return l.Count > 3 ? Trf($"{l[0]} e mais {l.Count - 1} iguais") : l.Count == 1 ? l[0] : string.Join(", ", l.SkipLast(1)) + Tr(" e ") + l[^1];
    }

    void MostrarMontagem(Planta p, string id)
    {
        int total = p.Etapas().Count, e = Math.Clamp(Onde(id, 0), 0, total);
        var texto = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        void T(string s, double tam, bool forte) => texto.Children.Add(new TextBlock { Text = s, FontSize = tam, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Cor("SobreAcento"), TextAlignment = TextAlignment.Center });
        if (e == 0)
        {
            T(Tr("Antes de começar"), 12.5, false);
            T(p.ContaBlocos ? Trf($"Separe {p.Blocos(Enumerable.Range(0, p.Volumes!.Count)):#,0} {p.Un}") : Tr("Assim fica pronto"), 16, true);
            T(Trf($"São {total} etapas"), 12.5, false);
        }
        else
        {
            var agora = p.Etapas()[e - 1];
            var v = p.Volumes![agora[0]];
            T(Trf($"Etapa {e} de {total}"), 12.5, false);
            T(NomesDa(p, e), 16, true);
            T(Trf($"{v.Largura:0.#} de largura, {v.Profundidade:0.#} de profundidade, {v.Altura:0.#} de altura") + (agora.Count > 1 ? Tr(", cada") : ""), 12.5, false);
        }
        var cartao = new DockPanel();
        if (modo != Modo.Fixado)
        {
            Button Seta(string glifo, string nome, bool ativo, int para, Dock lado)
            {
                var b = Icone(glifo, nome, ativo, () => Avancar(id, para));
                b.Foreground = Cor("SobreAcento");
                b.FontSize = 18;
                b.Padding = new Thickness(12, 14, 12, 14);
                DockPanel.SetDock(b, lado);
                return b;
            }
            cartao.Children.Add(Seta("\uE76B", Tr("Etapa anterior (Ctrl e seta para a esquerda)"), e > 0, e - 1, Dock.Left));
            cartao.Children.Add(Seta("\uE76C", e == 0 ? Tr("Começar a montar (Ctrl e seta para a direita)") : Tr("Próxima etapa (Ctrl e seta para a direita)"), e < total, e + 1, Dock.Right));
        }
        cartao.Children.Add(texto);
        Conteudo.Children.Add(new Border { Background = Cor("Acento"), CornerRadius = new CornerRadius(8), Padding = new Thickness(2, 7, 2, 8), Margin = new Thickness(0, 6, 0, 10), MinHeight = 74, Child = cartao });
        Conteudo.Children.Add(new DesenhoMontagem(p, e));

        if (e == 0) { MostrarMateriais(p); return; }
        var pecas = p.Etapas()[e - 1];
        Conteudo.Children.Add(Linha(Tr("Onde encaixar"), 14, "Texto", true, 10));
        // Com muitas peças iguais, o desenho explica melhor que uma lista.
        foreach (var i in pecas.Take(3))
        {
            var l = p.Encaixe(e - 1, i);
            Conteudo.Children.Add(Linha((pecas.Count > 1 ? p.Volumes![i].Nome + ": " + char.ToLower(l[0][0]) + l[0][1..] : l[0]), 14, "Texto", false, 3));
            foreach (var s in l.Skip(1)) Conteudo.Children.Add(Linha(s, 13, "Texto2", false, 1));
        }
        if (pecas.Count > 3) Conteudo.Children.Add(Linha(Tr("As outras são iguais: veja o lugar de cada uma no desenho."), 13, "Texto2", false, 3));
        var k = p.Volumes![pecas[0]];
        var oque = new List<string>();
        if (p.ContaBlocos) oque.Add($"{p.Blocos(pecas):#,0} {p.Un}");
        if (!string.IsNullOrWhiteSpace(k.Material)) oque.Add(k.Material.Trim());
        if (k.Oco) oque.Add(Tr("deixe oco por dentro"));
        if (oque.Count > 0) Conteudo.Children.Add(Amostra(p.CorDe(k), string.Join(", ", oque), null, 8));
        if (!string.IsNullOrWhiteSpace(k.Detalhe)) Conteudo.Children.Add(Linha(k.Detalhe.Trim(), 13, "Texto2", false, 4));
        if (modo == Modo.Fixado) return;
        var mudar = new Button { Content = Tr("Pedir mudança nesta peça"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        mudar.Click += (_, _) => Completar(Trf($"Na planta, mude {NomesDa(p, e)}: "), "planta");
        Conteudo.Children.Add(mudar);
    }

    void MostrarMateriais(Planta p)
    {
        Conteudo.Children.Add(Linha(p.ContaBlocos ? Tr("O que separar") : Tr("Cores"), 14, "Texto", true, 10));
        foreach (var (nome, cor, n) in p.Materiais()) Conteudo.Children.Add(Amostra(cor, nome, p.ContaBlocos ? $"{n:#,0}" : null, 5));
        if (p.ContaBlocos && p.Volumes!.Any(v => v.Oco)) Conteudo.Children.Add(Linha(Tr("Peças ocas contam só a casca, com 1 de espessura."), 12.5, "Texto2", false, 5));
    }

    DockPanel Amostra(Color cor, string nome, string? n, double topo)
    {
        var d = new DockPanel { Margin = new Thickness(0, topo, 0, 0) };
        d.Children.Add(new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(cor), BorderBrush = Cor("Linha"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 2, 9, 0), VerticalAlignment = VerticalAlignment.Top });
        if (n != null) { var t = Linha(n, 13.5, "Texto", true); DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); }
        d.Children.Add(Linha(nome, 13.5, "Texto"));
        return d;
    }

    /// Ctrl e setas trocam a etapa da montagem; Ctrl e + ou - mudam o nível da build.
    bool TeclaDeEtapa(System.Windows.Input.Key k)
    {
        int d = k is System.Windows.Input.Key.OemPlus or System.Windows.Input.Key.Add ? 1 : k is System.Windows.Input.Key.OemMinus or System.Windows.Input.Key.Subtract ? -1 : 0;
        if (AbaBuild.IsChecked == true && d != 0 && Atual(AbaBuild) is { Resposta.Build: { Etapas.Count: > 0 } b } c)
        {
            Avancar(c.Id, b.Limitar(b.Limitar(Onde(c.Id, b.Inicio)) + d));
            return true;
        }
        int s = k == System.Windows.Input.Key.Right ? 1 : k == System.Windows.Input.Key.Left ? -1 : 0;
        if (s == 0 || Campo.Text != "" || AbaPlanta.IsChecked != true || !montando || Atual(AbaPlanta) is not { Resposta.Planta: { Montavel: true } p } cp) return false;
        Avancar(cp.Id, Math.Clamp(Onde(cp.Id, 0) + s, 0, p.Etapas().Count));
        return true;
    }

    /// Usados pelas capturas e pelos testes.
    public void PrepararMontagem(int etapa) { montando = true; if (Atual(AbaPlanta) is { } c) Avancar(c.Id, etapa); }
    public void PrepararBuild(int onde) { if (Atual(AbaBuild) is { } c) Avancar(c.Id, onde); }
}
