using System.Numerics;
using System.Runtime.CompilerServices;

namespace DockCore.Sdk;

/// <summary>Проверяет биты значения перечисления независимо от его базового типа.</summary>
public static class EnumExtensions
{
    extension<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        /// <summary>Возвращает количество установленных битов без расширения знака.</summary>
        public int CountSetBits() => BitOperations.PopCount(value: Unsafe.SizeOf<TEnum>() switch
        {
            sizeof(byte) => Unsafe.BitCast<TEnum, byte>(source: value),
            sizeof(ushort) => Unsafe.BitCast<TEnum, ushort>(source: value),
            sizeof(uint) => Unsafe.BitCast<TEnum, uint>(source: value),
            sizeof(ulong) => Unsafe.BitCast<TEnum, ulong>(source: value),
            _ => throw new NotSupportedException(message: $"Unsupported enum size for {typeof(TEnum).Name}."),
        });

        /// <summary>Проверяет, установлен ли ровно один бит.</summary>
        public bool IsSingleFlag()
            => value.CountSetBits() is 1;

        /// <summary>Проверяет, установлено ли несколько битов.</summary>
        public bool IsMultiFlag()
            => value.CountSetBits() > 1;
    }
}
