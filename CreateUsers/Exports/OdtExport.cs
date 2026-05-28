using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CreateUsers.Models;
using CreateUsers.Managers;
using Spectre.Console;

namespace CreateUsers.Exports;

public static class OdtExport
{
    private static readonly XNamespace office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private static readonly XNamespace text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";

    public static void Execute(
        Dictionary<AccountType, IAccountManager> services,
        List<AccountType> activeTypes,
        string groupName,
        IReadOnlyList<User> users
    )
    {
        var pages = new List<string>();

        foreach (var user in users)
        {
            var sb = new StringBuilder();
            if (user.Fio != null)
                sb.AppendLine($"{user.Fio.Lastname} {user.Fio.Firstname} {user.Fio.Middlename}");
            sb.AppendLine($"Логин: {user.Username}"
                          + (activeTypes.Contains(AccountType.PostgreSql)
                              ? $" (Логин для Postgre: {user.Username.ToLower()})"
                              : ""));
            sb.AppendLine($"Пароль: {user.Password}");
            sb.AppendLine();
            sb.AppendLine("Сервисы:");
            foreach (var accountType in activeTypes)
            {
                var service = services[accountType];
                var str = $"{service.DumpName}: {service.Host}";
                if (service is IDatabaseManager dbManager)
                {
                    str += dbManager is SqlServerManager ? "," : ":";
                    str += $"{service.Port} База данных: {user.Username}";
                }

                sb.AppendLine(str);
            }

            sb.AppendLine();
            sb.AppendLine("Строки подключения:");
            foreach (var accountType in activeTypes)
            {
                if (services[accountType] is IDatabaseManager dbManager)
                {
                    sb.AppendLine($"{dbManager.DumpName}: {dbManager.MakeConnectionString(user)}");
                }
            }

            pages.Add(sb.ToString());
        }

        Export(groupName, pages);
    }

    private static void Export(string groupName, List<string> pages)
    {
        var outputPath = $"{groupName}_users.odt";
        File.Copy("template.odt", outputPath, overwrite: true);

        using var fs = new FileStream(outputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Update, leaveOpen: true);

        var entry = zip.GetEntry("content.xml") ?? throw new InvalidOperationException("content.xml not found.");
        XDocument doc;
        using (var s = entry.Open())
            doc = XDocument.Load(s, LoadOptions.PreserveWhitespace);

        var body = doc.Descendants(office + "text").First();

        foreach (var page in pages)
        {
            var content = page.Replace("\r", "").Split("\n");
            body.Add(
                new XElement(text + "p",
                    new XAttribute(text + "style-name", "P1"),
                    content.First()));

            foreach (var paragraph in content.Skip(1))
            {
                body.Add(
                    new XElement(text + "p",
                        new XAttribute(text + "style-name", "Standard"),
                        paragraph));
            }
        }

        entry.Delete();
        var newEntry = zip.CreateEntry("content.xml");
        using (var s = newEntry.Open())
            doc.Save(s, SaveOptions.DisableFormatting);

        AnsiConsole.MarkupLine($"[green] Логины и пароли пользователей выгружены в {outputPath}[/]");
    }
}