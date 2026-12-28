global using static Escudeiro.Idioma;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Escudeiro;

/// O texto em português, como está no código, é a chave. Cada outro idioma é um arquivo em Idiomas; o que faltar nele aparece em português.
public static class Idioma
{
    public static readonly (string Id, string Nome)[] Todos = [("pt", "Português"), ("en", "English")];
    static readonly CultureInfo doPc = CultureInfo.CurrentCulture;
    static Dictionary<string, string>? textos;

    public static string Atual { get; private set; } = "pt";

    /// null = o do Windows: português para quem usa em português, inglês para o resto.
    public static void Usar(string? id)
    {
        Atual = Todos.Any(i => i.Id == id) ? id! : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en";
        textos = Atual == "pt" ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(Ponte.Recurso(Atual + ".json"));
        // Número e data acompanham o idioma. Se o Windows já usa esse idioma, vale o jeito de lá.
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = doPc.TwoLetterISOLanguageName == Atual ? doPc : CultureInfo.GetCultureInfo(Atual == "pt" ? "pt-BR" : "en-US");
    }

    public static string Tr(string s) => textos?.GetValueOrDefault(s) ?? s;

    /// Para texto com valores no meio: a tradução pode mudar a ordem deles.
    public static string Trf(FormattableString s) => string.Format(Tr(s.Format), s.GetArguments());

    /// Os textos fixos do XAML. Chame logo depois de InitializeComponent, antes de pôr na tela o que veio do jogador ou da IA.
    public static void Traduzir(DependencyObject o)
    {
        if (textos == null) return;
        foreach (var p in new[] { TextBlock.TextProperty, ContentControl.ContentProperty, FrameworkElement.ToolTipProperty, AutomationProperties.NameProperty })
            if (o.ReadLocalValue(p) is string s && textos.TryGetValue(s, out var t)) o.SetValue(p, t);
        foreach (var f in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) Traduzir(f);
    }
}
