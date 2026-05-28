using CreateUsers.Models;
using NickBuhro.Translit;
using Spectre.Console;

namespace CreateUsers;

public static class Dialogues
{
    public static string AskGroupName()
    {
        var groupName = AnsiConsole.Prompt(new TextPrompt<string>("Название группы:"));
        return Transliteration.CyrillicToLatin(groupName, Language.Russian)
            .Replace('-', '_')
            .ToUpper();
    }

    public static List<AccountType> AskAccountTypes(IList<AccountType> accountTypes) => AnsiConsole.Prompt(
        new MultiSelectionPrompt<AccountType>()
            .Title("Выберете где создавать аккаунты:")
            .AddChoices(accountTypes)
            .Select(AccountType.Gogs)
            .Select(AccountType.MySql)
            .Select(AccountType.SqlServer)
    );

    public static void PrintUsers(IReadOnlyList<User> users)
    {
        var table = new Table();
        table.AddColumn("Логин");
        table.AddColumn("Пароль");
        if (users.Any(x => x.Fio != null))
        {
            table.AddColumn("Фамилия");
            table.AddColumn("Имя");
            table.AddColumn("Отчество");
        }

        foreach (var user in users)
            table.AddRow(user.Fio != null
                ? [user.Username, user.Password, user.Fio.Lastname, user.Fio.Firstname, user.Fio.Middlename]
                : [user.Username, user.Password]);

        AnsiConsole.Write(table);
    }

    public static IReadOnlyList<User> MakeUsers(string groupName)
    {
        var idType = AnsiConsole.Prompt(
            new SelectionPrompt<IdType>()
                .Title("Выберете как создавать аккаунты:")
                .UseConverter(x => Utils.EnumGetDescriptionConverter(x))
                .AddChoices(Enum.GetValues<IdType>().Cast<IdType>())
        );

        var users = new List<User>();

        switch (idType)
        {
            case IdType.WorkspaceNumber:
                var workspacesCount = AskWorkspacesCount();
                users.AddRange(Enumerable.Range(1, workspacesCount)
                    .Select(i => new User($"{groupName}_{i}", Utils.GeneratePassword())));
                break;
            case IdType.GroupList:
                var groupListFilepath = AskGroupListFilepath();
                var lines = File.ReadLines(groupListFilepath);
                users.AddRange(lines.Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Replace(',', ';').Replace("|", ";").Replace("\t", ""))
                    .Select(x => x.Split(';'))
                    .Select(x => new Fio(x[0], x[1], x[2]))
                    .Select(x => (
                        username: Transliteration.CyrillicToLatin($"{x.Lastname}_{x.Firstname[0]}_{x.Middlename[0]}",
                            Language.Russian).Replace("'", "").Replace("`", ""),
                        fio: x)
                    )
                    .Select(x => new User($"{groupName}_{x.username}", Utils.GeneratePassword(), x.fio))
                );
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return users;
    }

    public static int AskWorkspacesCount() => AnsiConsole.Prompt(new TextPrompt<int>("Количество рабочих мест:")
        .DefaultValue(20)
        .Validate(count => count > 0
            ? ValidationResult.Success()
            : ValidationResult.Error("[red]Количество рабочих мест должно быть больше 0[/]")));

    public static string AskGroupListFilepath() => AnsiConsole.Prompt(
        new TextPrompt<string>("Путь до списка студентов:")
            .Validate(path => File.Exists(path)
                ? ValidationResult.Success()
                : ValidationResult.Error("[red]Такого файла не существует[/]"))
            .Validate(path => !string.IsNullOrWhiteSpace(File.ReadAllText(path))
                ? ValidationResult.Success()
                : ValidationResult.Error("[red]Файл пустой[/]")));

    public static ExportMode AskExportMode() => AnsiConsole.Prompt(
        new SelectionPrompt<ExportMode>()
            .Title("Выберете как экспортировать аккаунты:")
            .UseConverter(x => Utils.EnumGetDescriptionConverter(x))
            .AddChoices(Enum.GetValues<ExportMode>().Cast<ExportMode>())
    );
}