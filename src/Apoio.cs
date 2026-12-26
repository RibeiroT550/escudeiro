using System.Diagnostics;

namespace Escudeiro;

/// Endereços e Pix do projeto, fixos no código. O app nunca lida com pagamento e nada daqui leva dados do jogador.
/// Mudou a chave ou o nome? Os testes também precisam mudar: eles leem o QR Code.
public static class Apoio
{
    public const string Repositorio = "https://github.com/RibeiroT550/escudeiro";
    public const string ChavePix = "3a09424f-7d7c-437e-a66a-9ac87b8001da";
    public const string Recebedor = "Thiago Augusto Ribeiro";

    public static string Versao => typeof(Apoio).Assembly.GetName().Version!.ToString(3);

    /// Só a versão do app e a do Windows vão preenchidas; a pessoa revisa e envia no navegador.
    public static string LinkProblema => $"{Repositorio}/issues/new?template=problema.yml&versao={Versao}&windows={Environment.OSVersion.Version.ToString(3)}";
    public static string LinkSugestao => $"{Repositorio}/issues/new?template=sugestao.yml&versao={Versao}";

    public static void Abrir(string link) => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose();
}
