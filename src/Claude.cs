using System.Diagnostics;
using System.IO;

namespace Escudeiro;

/// Atalho opcional para quem tem o Claude Code: abre na pasta só com o que o HudMate usa.
/// O que a pessoa instalou para outros trabalhos entra em toda conversa e é relido a cada comentário.
public static class Claude
{
    public static string? Achar() => Achar((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin")));

    public static string? Achar(IEnumerable<string> pastas) =>
        pastas.Select(p => p.Trim().Trim('"')).Where(Path.IsPathFullyQualified).Select(p => Path.Combine(p, "claude.exe")).FirstOrDefault(File.Exists);

    /// Montadas a cada vez: o pedido aparece no terminal e precisa estar no idioma de agora.
    /// O pedido vem primeiro: --tools aceita vários valores e o engoliria.
    public static string[] Opcoes =>
    [
        Tr("Abra o arquivo PROMPT.md desta pasta, leia até o fim e siga: são as minhas instruções. Comece o ciclo e continue ouvindo até eu pedir para parar."),
        "--model", "sonnet",
        "--setting-sources", "project,local", // só as permissões que o HudMate deixou na pasta
        "--strict-mcp-config",
        "--no-chrome", // quem usa o Claude no navegador carregaria as instruções dele em toda conversa
        // A memória do Claude também sai: o que ele aprende do jogo fica na pasta. Junto com o navegador, era metade da abertura.
        // As regras pessoais dela entram como se fossem do projeto, porque a pasta fica dentro da pasta do usuário.
        "--settings", System.Text.Json.JsonSerializer.Serialize(new { autoMemoryEnabled = false, claudeMdExcludes = new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "CLAUDE.md").Replace('\\', '/') } }),
        "--tools", "Bash,PowerShell,Read,Write,Edit,WebSearch,WebFetch",
    ];

    /// semFoco: minimizado e sem sair da frente do jogo. null = não abriu.
    public static Process? Abrir(string pasta, bool semFoco)
    {
        if (Achar() is not { } exe) return null;
        if (semFoco) return Nativo.AbrirSemFoco(exe, string.Join(' ', Opcoes.Select(Citar)), pasta);
        var i = new ProcessStartInfo(exe) { WorkingDirectory = pasta, UseShellExecute = true };
        foreach (var o in Opcoes) i.ArgumentList.Add(o);
        try { return Process.Start(i); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { return null; }
    }

    /// Aspas e barras do jeito que o Windows separa os argumentos.
    public static string Citar(string s) =>
        "\"" + System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s, @"(\\*)""", @"$1$1\"""), @"(\\+)$", "$1$1") + "\"";
}

/// Cuida para a conversa com a IA não ficar comprida: ela é relida inteira a cada comentário.
/// Só fecha o Claude que o próprio HudMate abriu, e só enquanto ele está à espera de pergunta.
public class ConversaLeve(Func<Config> cfg, Func<Ponte?> ponte)
{
    /// Abrir uma conversa custa o mesmo que uns cinco comentários: antes de oito respostas, não compensa trocar.
    /// Refazendo a conta de uma partida real de 36 pedidos, trocar a cada 10 a 15 foi o mais barato; 15 interrompe menos.
    /// Alheia: com a IA que não é nossa, quem troca é o jogador, e pedir isso toda hora incomoda.
    public const int Curta = 8, Longa = 15, Alheia = 30;
    /// Trocados nos testes.
    public Func<string, bool, Process?> Abrir { get; init; } = Claude.Abrir;
    public Func<DateTime> Agora { get; init; } = () => DateTime.Now;

    /// A IA não é do HudMate: só dá para sugerir.
    public event Action? Sugerir;
    /// Trocou sozinho, no meio do jogo.
    public event Action? Trocou;

    Process? processo;
    DateTime abriuEm;
    string? jogo;
    int pedidos;
    bool deve;

    bool Nossa { get { try { return processo is { HasExited: false }; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } } }

    /// Para a telinha explicar por que ninguém está ouvindo. null = não é por causa daqui.
    public string? Recado => !Nossa ? null
        : (Agora() - abriuEm).TotalSeconds < 90 ? Tr("O Claude está abrindo e lendo as instruções. A primeira resposta demora um pouco mais.")
        : Tr("O Claude está aberto, mas não está ouvindo. Veja o terminal dele: pode estar pedindo login ou permissão.");

    /// Pelo botão. null = abriu; senão, o que dizer.
    public string? Comecar()
    {
        if (ponte() is not { } p) return Tr("Não consegui abrir. Use Copiar prompt.");
        if (Nossa && !p.Escutando) return Tr("Ele já está aberto. Veja o terminal dele.");
        return Trocar(p, false) ? null : Tr("Não consegui abrir. Use Copiar prompt.");
    }

    /// Antes de cada pergunta ou comentário. Trocar de janela não conta: só o que é pedido em outro jogo.
    public void Preparar(string nome)
    {
        if (ponte() is not { } p) return;
        // Quem respondia foi embora: a próxima conversa já é nova.
        if (!Nossa && p.Estado(null) == EstadoIA.Desconectada) (pedidos, deve) = (0, false);
        deve = cfg().ConversaNova && (deve || jogo != null && jogo != nome && pedidos >= Curta || pedidos >= (Nossa ? Longa : Alheia));
        jogo = nome;
        if (deve && !Nossa) { (pedidos, deve) = (0, false); Sugerir?.Invoke(); }
        // Ocupada, continua com ela e tenta no próximo pedido.
        else if (deve && p.Escutando && Trocar(p, true)) Trocou?.Invoke();
        pedidos++;
    }

    /// Abre a nova antes de fechar a antiga: se a nova não abrir, o jogador não fica sem ninguém.
    bool Trocar(Ponte p, bool semFoco)
    {
        if (Abrir(p.Raiz, semFoco) is not { } nova) return false;
        if (Nossa)
            try { processo!.Kill(true); processo.WaitForExit(2000); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException or NotSupportedException)
            {
                // Duas ouvindo responderiam em dobro: se a antiga não fecha, fica ela.
                if (Nossa) { try { nova.Kill(true); } catch (Exception x) when (x is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { } nova.Dispose(); return false; }
            }
        processo?.Dispose();
        (processo, abriuEm, pedidos, deve) = (nova, Agora(), 0, false);
        return true;
    }

    public void Renomeado(string de, string para) { if (jogo == de) jogo = para; }

    /// Mudou de pasta: o Claude aberto continua na antiga, e quem o fecha é o jogador.
    public void Esquecer() { processo?.Dispose(); (processo, jogo, pedidos, deve) = (null, null, 0, false); }
}
