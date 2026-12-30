using System.Windows;
using System.Windows.Controls;

namespace Escudeiro;

/// Usar sem parar o jogo: passos que se marcam, o atalho de próxima etapa, a pista antes da solução e as telas que faltaram.
public partial class Overlay
{
    int PrimeiroAFazer(Conversa c) => Enumerable.Range(0, c.Resposta.Passos!.Count).FirstOrDefault(i => !cfg.Feito(c.Id, i), -1);

    void SalvarSemParar()
    {
        try { cfg.Salvar(); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { } // vale até fechar o app
    }

    void MostrarPassos(Conversa c)
    {
        var passos = c.Resposta.Passos!;
        int primeiro = PrimeiroAFazer(c);
        if (modo == Modo.Fixado)
        {
            if (primeiro < 0) { Conteudo.Children.Add(Linha(Tr("Todos os passos feitos."), 14, "Texto", true)); return; }
            Conteudo.Children.Add(Linha(Trf($"Passo {primeiro + 1} de {passos.Count}"), 12.5, "Texto2"));
        }
        var pintar = new List<Action>();
        for (int i = Math.Max(0, modo == Modo.Fixado ? primeiro : 0); i < passos.Count; i++)
        {
            int n = i;
            bool Feito() => cfg.Feito(c.Id, n);
            if (modo == Modo.Fixado && Feito()) continue;
            var g = new Grid();
            g.ColumnDefinitions.Add(new() { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new());
            var numero = new TextBlock { Text = $"{n + 1}.", FontSize = 14, LineHeight = 21, FontWeight = FontWeights.SemiBold };
            var t = Paragrafo(passos[n]);
            Grid.SetColumn(t, 1);
            g.Children.Add(numero);
            g.Children.Add(t);
            pintar.Add(() =>
            {
                t.TextDecorations = Feito() ? TextDecorations.Strikethrough : null;
                t.Foreground = Cor(Feito() ? "Texto2" : "Texto");
                numero.Foreground = Cor(Feito() ? "Texto2" : "Acento");
            });
            // Fixada, o clique passa para o jogo: sem caixinha que não funciona.
            if (modo == Modo.Fixado) 
            {
                g.Margin = new Thickness(0, n == primeiro ? 4 : 0, 0, 10);
                Conteudo.Children.Add(g);
                if (n != primeiro || cfg.AtalhoProxima is not { } a) continue;
                g.Margin = new Thickness(0, 4, 0, 0);
                var tecla = Linha(Trf($"{Nativo.NomeAtalho(a)}: feito, próximo"), 12.5, "Acento", true);
                tecla.Margin = new Thickness(26, 2, 0, 12);
                Conteudo.Children.Add(tecla);
                continue;
            }
            var b = new CheckBox { Content = g, IsChecked = Feito(), Margin = new Thickness(0, 0, 0, 10), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(b, $"{n + 1}. {passos[n]}");
            b.Click += (_, _) => { cfg.Marcar(c.Id, n, b.IsChecked == true); SalvarSemParar(); foreach (var p in pintar) p(); };
            Conteudo.Children.Add(b);
        }
        foreach (var p in pintar) p();
    }

    /// As abas em que há o que ler, na ordem da tela.
    List<RadioButton> AbasCheias() => [.. Abas.Children.OfType<RadioButton>().Where(a => a.Visibility == Visibility.Visible && (a != AbaResposta || historico.Count > 0) && (a != AbaComentarios || comentarios.Count > 0))];

    /// Pelo atalho, com a telinha fixada: 1 vai para a próxima aba, -1 volta.
    public void MudarAba(int passo)
    {
        if (modo != Modo.Fixado || AbasCheias() is not { Count: > 0 } l) return;
        int i = l.FindIndex(a => a.IsChecked == true);
        l[i < 0 ? 0 : (i + passo + l.Count) % l.Count].IsChecked = true;
    }

    /// Fixada, as abas somem: esta linha diz em qual se está e que tecla leva às vizinhas.
    void MostrarFixada()
    {
        bool fixo = modo == Modo.Fixado;
        // A faixa da build já diz como voltar, e precisa ocupar pouco.
        Cabecalho.Visibility = Ver(!(fixo && AbaBuild.IsChecked == true));
        if (fixo) TextoEstado.Text = ComoMexer();
        var l = AbasCheias();
        int i = l.FindIndex(a => a.IsChecked == true), n = l.Count;
        AbasFixada.Visibility = Ver(fixo && i >= 0 && n > 1 && (cfg.AbaDepois ?? cfg.AbaAntes) != null);
        AbasFixada.Inlines.Clear();
        if (AbasFixada.Visibility != Visibility.Visible) return;
        void Vizinha(string? tecla, int passo) { if (tecla != null) AbasFixada.Inlines.Add($"   {Nativo.NomeAtalho(tecla)}\u00A0{l[(i + passo + n) % n].Content}"); }
        AbasFixada.Inlines.Add(new System.Windows.Documents.Run($"{l[i].Content}") { FontWeight = FontWeights.SemiBold, Foreground = Cor("Texto") });
        AbasFixada.Inlines.Add("  " + Trf($"{i + 1} de {n}"));
        Vizinha(cfg.AbaDepois, 1);
        if (n > 2 || cfg.AbaDepois == null) Vizinha(cfg.AbaAntes, -1); // com duas, as duas teclas levam à mesma
    }

    /// Nesta aba, o atalho de próxima etapa tem o que fazer.
    bool TemProxima => AbaPassos.IsChecked == true || AbaTarefas.IsChecked == true
        || AbaBuild.IsChecked == true && Atual(AbaBuild)?.Resposta.Build?.Etapas is { Count: > 0 }
        || AbaPlanta.IsChecked == true && montando && Atual(AbaPlanta)?.Resposta.Planta?.Montavel == true;

    /// Pelo atalho, com a telinha fixada: marca o que está na frente e mostra o seguinte, sem sair do jogo.
    public void ProximaEtapa()
    {
        if (modo != Modo.Fixado) return;
        if (AbaPassos.IsChecked == true && Atual(AbaPassos) is { } c)
        {
            if (PrimeiroAFazer(c) is >= 0 and var i) { cfg.Marcar(c.Id, i, true); SalvarSemParar(); Mostrar(); }
        }
        else if (AbaTarefas.IsChecked == true)
        {
            var l = ponte.Tarefas(jogo.Nome);
            if (l.Find(t => !t.Feita) is not { } t) return;
            t.Feita = true;
            try { ponte.SalvarTarefas(jogo.Nome, l); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { return; } // continua por fazer, e dá para apertar de novo
            Mostrar();
        }
        else if (AbaBuild.IsChecked == true && Atual(AbaBuild) is { Resposta.Build: { Etapas: { Count: > 0 } etapas } b } cb)
        {
            int seguinte = b.EtapaEm(b.Limitar(Onde(cb.Id, b.Inicio))) + 1;
            if (seguinte < etapas.Count) Avancar(cb.Id, b.OndeFica(seguinte));
        }
        else if (AbaPlanta.IsChecked == true && montando && Atual(AbaPlanta) is { Resposta.Planta: { Montavel: true } p } cp)
            Avancar(cp.Id, Math.Min(Onde(cp.Id, 0) + 1, p.Etapas().Count));
    }

    /// Só na memória: ao voltar outro dia, a solução está escondida de novo.
    readonly HashSet<Resposta> reveladas = [];

    void MostrarSolucao(Resposta r)
    {
        if (r.Solucao == null) return;
        if (reveladas.Contains(r))
        {
            Conteudo.Children.Add(Linha(Tr("Solução"), 14, "Texto", true, 6));
            Rico(r.Solucao, 4);
        }
        else if (modo != Modo.Fixado)
        {
            var b = new Button { Content = Tr("Mostrar a solução"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 4, 0, 10), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => { reveladas.Add(r); Mostrar(); Campo.Focus(); };
            Conteudo.Children.Add(b);
        }
    }

    /// A IA não viu o que precisava: ensina a mostrar e repete a pergunta com os prints guardados.
    void MostrarTelas(Conversa c)
    {
        if (c.Resposta.PedirTelas is not { Count: > 0 } telas) return;
        var p = new StackPanel();
        p.Children.Add(Linha(Tr("Para responder melhor, falta ver:"), 13.5, "Texto", true));
        foreach (var t in telas) p.Children.Add(Linha("•  " + t, 13.5, "Texto", false, 4));
        // Resposta antiga: a pergunta já ficou para trás.
        if (modo != Modo.Fixado && c == historico.LastOrDefault() && c.Pergunta != "")
        {
            var como = Linha(cfg.AtalhoPrint is { } a ? Trf($"No jogo, abra cada tela e aperte {Nativo.NomeAtalho(a)}. Depois volte aqui.") : Tr("No jogo, abra essa tela e volte aqui: o print vai junto."), 13, "Texto2", false, 8);
            var b = new Button { Content = Tr("Perguntar de novo"), Background = Cor("CampoAtivo"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => { tipo = "geral"; Perguntar(c.Pergunta); };
            p.Children.Add(como);
            p.Children.Add(b);
        }
        Conteudo.Children.Add(new Border { Background = Cor("Campo"), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 12), Margin = new Thickness(0, 4, 0, 10), Child = p });
    }
}
