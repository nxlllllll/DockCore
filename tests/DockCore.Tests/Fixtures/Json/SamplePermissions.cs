using System.Text.Json.Serialization;

namespace DockCore.Tests.Fixtures.Json;

/// <summary>Флаги с псевдонимом и явным именем для JSON.</summary>
[Flags]
internal enum SamplePermissions
{
    /// <summary>Нет разрешений.</summary>
    None = 0,

    /// <summary>Чтение.</summary>
    [JsonStringEnumMemberName(name: "read-only")]
    Read = 1,

    /// <summary>Запись.</summary>
    Write = 2,

    /// <summary>Псевдоним разрешения на запись.</summary>
    Edit = Write,

    /// <summary>Все разрешения.</summary>
    All = Read | Write,
}
