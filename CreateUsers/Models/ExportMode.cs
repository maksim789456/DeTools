using System.ComponentModel;

namespace CreateUsers.Models;

public enum ExportMode
{
    [Description("В текстовый файл")]
    TxtFile,
    [Description("В ODT документ (A5 для удобства печати)")]
    OdtFile
}