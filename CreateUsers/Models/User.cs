namespace CreateUsers.Models;

public record Fio(string Lastname, string Firstname, string Middlename);
public record User(string Username, string Password, Fio? Fio = null);