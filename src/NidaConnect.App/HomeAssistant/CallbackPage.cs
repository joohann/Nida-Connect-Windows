using System.Net;
using NidaConnect.Core.Localization;

namespace NidaConnect.App.HomeAssistant;

/// <summary>The page the browser shows after signing in, from Assets/login-callback.html with escaped texts.</summary>
internal sealed class CallbackPage(string template, ILocalizer l, string appName)
{
    public static CallbackPage Load(string path, ILocalizer l, string appName) =>
        new(File.Exists(path) ? File.ReadAllText(path) : "<h1>{{title}}</h1><p>{{body}}</p>", l, appName);

    public string Render(bool success) => success
        ? Fill(l.T("login.done.title"), l.T("login.done.body", appName))
        : Fill(l.T("login.failed.title"), l.T("login.failed.body", appName));

    private string Fill(string title, string body) => template
        .Replace("{{lang}}", WebUtility.HtmlEncode(l.Culture.Name), StringComparison.Ordinal)
        .Replace("{{dir}}", l.IsRightToLeft ? "rtl" : "ltr", StringComparison.Ordinal)
        .Replace("{{title}}", WebUtility.HtmlEncode(title), StringComparison.Ordinal)
        .Replace("{{body}}", WebUtility.HtmlEncode(body), StringComparison.Ordinal);
}
