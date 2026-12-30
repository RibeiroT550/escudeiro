using System.IO;

namespace Escudeiro;

/// Só na versão de testes do autor: guarda o que gerou cada comentário e como ele apareceu, para a divulgação. A versão pública nem compila a pasta.
public class Material(string pasta)
{
    public static string? Pasta =>
#if MATERIAL
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "HudMate-material");
#else
        null;
#endif

    public record Envio(string Jogo, string Id, IReadOnlyList<PrintGuardado> Antes, byte[] Agora, byte[] Imagem);

    /// Só se grava quando o comentário chega: envio sem comentário não serve para divulgar.
    Envio? ultimo;
    public void Enviou(Envio e) => ultimo = e;

    /// Onde ficou; null = nada a guardar.
    public string? Chegou(string jogo, string id, string texto)
    {
        if (ultimo is not { } e || e.Id != id) return null;
        ultimo = null;
        var d = Directory.CreateDirectory(Path.Combine(pasta, Ponte.NomeDePasta(jogo), id)).FullName;
        for (int i = 0; i < e.Antes.Count; i++) File.WriteAllBytes(Path.Combine(d, $"momento-{i + 1}.jpg"), e.Antes[i].Jpg);
        File.WriteAllBytes(Path.Combine(d, "momento-final.jpg"), e.Agora);
        File.WriteAllBytes(Path.Combine(d, "enviado-para-a-ia.jpg"), e.Imagem);
        File.WriteAllText(Path.Combine(d, "comentario.txt"), texto);
        return d;
    }
}
