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
var checkRes = await AnsiConsole.Status().StartAsync("Проверяем сервера и доступы", async _ =>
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

    if (!anyFailed) return true;
    AnsiConsole.MarkupLine("[red]Один из серверов недоступен или не хватает прав[/]");
    return false;
});
if (!checkRes)
    return 1;

var groupName = Dialogues.AskGroupName();
Console.WriteLine(groupName);

var users = Dialogues.MakeUsers(groupName);
Dialogues.PrintUsers(users);

var accountTypes = Dialogues.AskAccountTypes(services.Keys.ToArray());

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
        AnsiConsole.MarkupLine($"[red]Ошибка при создании пользователя {task.user.Username} в {task.manager.Name}[/]");
}

AnsiConsole.MarkupLine("[green]✓ Все пользователи/БД созданы[/]");
var exportFilename = $"{groupName}_users.csv";
File.WriteAllLines(exportFilename, users.Select(u => $"{groupName},{u.Username},{u.Password}"));
AnsiConsole.MarkupLine($"[green] Логины и пароли пользователей выгружены в {exportFilename}[/]");

foreach (var manager in services.Values)
{
    (manager as IDatabaseManager)?.Dispose();
}

return 0;