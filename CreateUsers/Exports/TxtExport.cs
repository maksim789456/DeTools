using System.Text;
using CreateUsers.Managers;
using CreateUsers.Models;
using Spectre.Console;

namespace CreateUsers.Exports;

public static class TxtExport
{
    public static void Execute(
        Dictionary<AccountType, IAccountManager> services,
        List<AccountType> activeTypes,
        string groupName,
        IReadOnlyList<User> users
    )
    {
        var sb = new StringBuilder();
        foreach (var user in users)
        {
            sb.AppendLine("========================================================================");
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
        }

        var exportFilename = $"{groupName}_users.txt";
        File.WriteAllText(exportFilename, sb.ToString());
        AnsiConsole.MarkupLine($"[green] Логины и пароли пользователей выгружены в {exportFilename}[/]");
    }
}