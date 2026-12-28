// Copyright (C) 2015-2026 The Neo Project.
//
// Integer.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Neo.VM.Types;

/// <summary>
/// Represents an integer value in the VM.
/// </summary>
[DebuggerDisplay("Type={GetType().Name}, Value={value}")]
public sealed class Integer : PrimitiveType
{
    /// <summary>
    /// The maximum size of an integer in bytes.
    /// </summary>
    public const int MaxSize = 32;

    // Match the dedicated PUSHM1 through PUSH16 opcodes.
    private const int MinCachedValue = -1;
    private const int MaxCachedValue = 16;
    private static readonly Integer[] s_smallIntegers = CreateSmallIntegers();

    private static Integer[] CreateSmallIntegers()
    {
        var items = new Integer[MaxCachedValue - MinCachedValue + 1];
        for (int i = 0; i < items.Length; i++)
            items[i] = new Integer(i + MinCachedValue);
        return items;
    }

    /// <summary>
    /// Represents the number 0.
    /// </summary>
    public static readonly Integer Zero = s_smallIntegers[-MinCachedValue];
    private readonly BigInteger value;

    public override ReadOnlyMemory<byte> Memory => value.IsZero ? ReadOnlyMemory<byte>.Empty : value.ToByteArray();
    public override int Size { get; }
    public override StackItemType Type => StackItemType.Integer;

    /// <summary>
    /// Create an integer with the specified value.
    /// </summary>
    /// <param name="value">The value of the integer.</param>
    public Integer(BigInteger value)
    {
        if (value.IsZero)
        {
            Size = 0;
        }
        else
        {
            Size = value.GetByteCount();
            if (Size > MaxSize) throw new ArgumentException($"Integer size {Size} bytes exceeds maximum allowed size of {MaxSize} bytes.", nameof(value));
        }
        this.value = value;
    }

    public override StackItem ConvertTo(StackItemType type)
    {
        if (type != StackItemType.Buffer) return base.ConvertTo(type);
        // Zero has an empty byte representation in the VM.
        return new Buffer(value.IsZero ? System.Array.Empty<byte>() : value.ToByteArray(), takeOwnership: true);
    }

    public override bool Equals(StackItem? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is Integer i) return value == i.value;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool GetBoolean()
    {
        return !value.IsZero;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override BigInteger GetInteger()
    {
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(sbyte value)
    {
        return value is >= MinCachedValue and <= MaxCachedValue
            ? s_smallIntegers[value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(byte value)
    {
        return value <= MaxCachedValue
            ? s_smallIntegers[value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(short value)
    {
        return value is >= MinCachedValue and <= MaxCachedValue
            ? s_smallIntegers[value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(ushort value)
    {
        return value <= MaxCachedValue
            ? s_smallIntegers[value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(int value)
    {
        return value is >= MinCachedValue and <= MaxCachedValue
            ? s_smallIntegers[value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(uint value)
    {
        return value <= MaxCachedValue
            ? s_smallIntegers[(int)value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(long value)
    {
        return value is >= MinCachedValue and <= MaxCachedValue
            ? s_smallIntegers[(int)value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(ulong value)
    {
        return value <= MaxCachedValue
            ? s_smallIntegers[(int)value - MinCachedValue]
            : new Integer(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Integer(BigInteger value)
    {
        return value >= MinCachedValue && value <= MaxCachedValue
            ? s_smallIntegers[(int)value - MinCachedValue]
            : new Integer(value);
    }

    public override string ToString()
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
