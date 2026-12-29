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

    /// O pedido vem primeiro: --tools aceita vários valores e o engoliria.
    public static readonly string[] Opcoes =
    [
        Tr("Abra o arquivo PROMPT.md desta pasta, leia até o fim e siga: são as minhas instruções. Comece o ciclo e continue ouvindo até eu pedir para parar."),
        "--model", "sonnet",
        "--setting-sources", "project,local", // só as permissões que o HudMate deixou na pasta
        "--strict-mcp-config",
        // As regras pessoais dela entram como se fossem do projeto, porque a pasta fica dentro da pasta do usuário.
        "--settings", System.Text.Json.JsonSerializer.Serialize(new { claudeMdExcludes = new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "CLAUDE.md").Replace('\\', '/') } }),
        "--tools", "Bash,PowerShell,Read,Write,Edit,WebSearch,WebFetch",
    ];

    public static bool Abrir(string pasta)
    {
        if (Achar() is not { } exe) return false;
        var i = new ProcessStartInfo(exe) { WorkingDirectory = pasta, UseShellExecute = true };
        foreach (var o in Opcoes) i.ArgumentList.Add(o);
        try { using var _ = Process.Start(i); return true; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { return false; }
    }
}
