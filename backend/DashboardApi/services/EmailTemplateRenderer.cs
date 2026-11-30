using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace DashboardApi.Services;

// Interface
public interface IEmailTemplateRenderer
{
    // Carga Templates/Emails/{templateFile} y reemplaza cada {{Clave}} por values["Clave"].
    // En plantillas .html los valores se insertan con WebUtility.HtmlEncode (evita inyectar HTML
    // con un nombre de usuario, p.ej.); en .txt van tal cual.
    // Lanza InvalidOperationException si la plantilla no existe o le queda un marcador sin valor.
    Task<string> RenderAsync(string templateFile, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken);
}

// Implementation
// Las plantillas van como EmbeddedResource (ver DashboardApi.csproj): se leen de la DLL una sola vez.
public class EmailTemplateRenderer : IEmailTemplateRenderer
{
    private static readonly Regex Placeholder = new(@"\{\{(\w+)\}\}", RegexOptions.Compiled);

    private readonly ConcurrentDictionary<string, string> _cache = new();

    public Task<string> RenderAsync(string templateFile, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken)
    {
        var template = _cache.GetOrAdd(templateFile, LoadTemplate);
        var encodeHtml = templateFile.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

        var result = Placeholder.Replace(template, match =>
        {
            var key = match.Groups[1].Value;
            if (!values.TryGetValue(key, out var value))
                throw new InvalidOperationException($"La plantilla {templateFile} usa {{{{{key}}}}} y no se le pasó valor.");

            return encodeHtml ? WebUtility.HtmlEncode(value) : value;
        });

        return Task.FromResult(result);
    }

    private static string LoadTemplate(string templateFile)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith($".Templates.Emails.{templateFile}", StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"No se encontró la plantilla de correo {templateFile}.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
