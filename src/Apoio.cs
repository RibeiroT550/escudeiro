using System.Diagnostics;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Escudeiro;

/// Endereços e Pix do projeto, fixos no código. O app nunca lida com pagamento e nada daqui leva dados do jogador.
/// Mudou a chave ou o nome? Os testes também precisam mudar: eles leem o QR Code.
public static class Apoio
{
    public const string Repositorio = "https://github.com/RibeiroT550/hudmate";
    public const string ChavePix = "3a09424f-7d7c-437e-a66a-9ac87b8001da";
    /// Para quem apoia de fora do Brasil, ou com cartão.
    public const string KoFi = "https://ko-fi.com/hudmate";
    public const string Recebedor = "Thiago Augusto Ribeiro";

    public static string Versao => typeof(Apoio).Assembly.GetName().Version!.ToString(3);

    /// Só a versão do app e a do Windows vão preenchidas; a pessoa revisa e envia no navegador.
    public static string LinkProblema => $"{Repositorio}/issues/new?template=problema.yml&versao={Versao}&windows={Environment.OSVersion.Version.ToString(3)}";
    public static string LinkSugestao => $"{Repositorio}/issues/new?template=sugestao.yml&versao={Versao}";

    public const string LinkVersoes = Repositorio + "/releases/latest";

    /// Única vez que o app usa a internet, e só quando a pessoa clica: o GitHub responde com o endereço da última versão publicada.
    /// Não baixa nem instala nada. null = não deu para saber.
    public static async Task<Version?> UltimaVersao()
    {
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(10) };
            using var r = await http.GetAsync(LinkVersoes, HttpCompletionOption.ResponseHeadersRead);
            return VersaoDe(r.Headers.Location?.ToString());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return null; }
    }

    /// Do endereço só sai o número: a página que o app abre é sempre a fixa.
    public static Version? VersaoDe(string? endereco) =>
        endereco != null && Regex.Match(endereco, "^" + Regex.Escape(Repositorio) + @"/releases/tag/v([0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4})\z") is { Success: true } m ? Version.Parse(m.Groups[1].Value) : null;

    public static void Abrir(string link) => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose();
}
