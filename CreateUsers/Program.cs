using System.Text;
using CreateUsers;
using CreateUsers.Managers;
using CreateUsers.Models;
using DotNetEnv;
using Spectre.Console;

Env.Load();

var services = new Dictionary<AccountType, IAccountManager>
{
    { AccountType.Gogs, new GogsManager() },
    { AccountType.Gitea, new GiteaManager() },
    { AccountType.SqlServer, new SqlServerManager() },
    { AccountType.MySql, new MySqlManager() },
    { AccountType.PostgreSql, new PostgreSqlManager() },
};

AnsiConsole.Clear();
AnsiConsole.MarkupLine("DeTools - Create Users - v2.2.2");
await AnsiConsole.Status().StartAsync("Проверяем сервера и доступы", async _ =>
{
    var anyFailed = false;
    foreach (var (accountType, manager) in services)
    {
        var res = await manager.CheckAccess();
        if (!res.Item1)
        {
            AnsiConsole.MarkupLine($"[red]{res.Item2}[/]");
            services.Remove(accountType);
            anyFailed = true;
            continue;
        }

        AnsiConsole.MarkupLine($"[green]✓ {manager.Name} доступен[/]");
    }

    if (anyFailed)
    {
        AnsiConsole.MarkupLine("[red]Один из серверов недоступен или не хватает прав[/]");
    }
});

var groupName = Dialogues.AskGroupName();
Console.WriteLine(groupName);

var users = Dialogues.MakeUsers(groupName);
Dialogues.PrintUsers(users);

var accountTypes = Dialogues.AskAccountTypes(services.Keys.ToArray());

var testMode = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_MODE"));

if (!testMode)
{
    var tasks = users
        .SelectMany(user => accountTypes.Select(accountType =>
            (manager: services[accountType], user)))
        .ToList();

    foreach (var task in tasks)
    {
        if (task.manager is IDatabaseManager dbManager)
        {
            var dbRes = await dbManager.CreateDatabase(task.user.Username);
            if (!dbRes)
                AnsiConsole.MarkupLine(
                    $"[red]Ошибка при создании базы данных {task.user.Username} в {task.manager.Name}[/]");
        }

        var userRes = await task.manager.CreateUser(task.user);
        if (!userRes)
            AnsiConsole.MarkupLine(
                $"[red]Ошибка при создании пользователя {task.user.Username} в {task.manager.Name}[/]");
    }

    AnsiConsole.MarkupLine("[green]✓ Все пользователи/БД созданы[/]");
}
else
{
    AnsiConsole.MarkupLine("[DarkOrange]Запущен тестовый режим, пользователи не будут созданы![/]");
}

var sb = new StringBuilder();
foreach (var user in users)
{
    sb.AppendLine("========================================================================");
    if (user.Fio != null)
        sb.AppendLine($"{user.Fio.Lastname} {user.Fio.Firstname} {user.Fio.Middlename}");
    sb.AppendLine($"Логин: {user.Username}"
                  + (accountTypes.Contains(AccountType.PostgreSql)
                      ? $" (Логин для Postgre: {user.Username.ToLower()})"
                      : ""));
    sb.AppendLine($"Пароль: {user.Password}");
    sb.AppendLine();
    sb.AppendLine("Сервисы:");
    foreach (var accountType in accountTypes)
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
    foreach (var accountType in accountTypes)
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

foreach (var manager in services.Values)
{
    (manager as IDatabaseManager)?.Dispose();
}

return 0;