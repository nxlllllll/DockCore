using System.Diagnostics.CodeAnalysis;

namespace DockCore.Shared.Authentication;

/// <summary>Разбирает токен узла без проверки его подлинности.</summary>
public interface INodeTokenReader
{
    /// <summary>Отклоняет неподдерживаемые версии и некорректные данные.</summary>
    bool TryParse(string? value, [NotNullWhen(returnValue: true)] out NodeToken? token);
}
