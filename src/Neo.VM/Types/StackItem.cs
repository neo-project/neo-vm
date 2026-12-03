// Copyright (C) 2015-2026 The Neo Project.
//
// StackItem.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Neo.VM.Types;

/// <summary>
/// The base class for all types in the VM.
/// </summary>
public abstract partial class StackItem : IEquatable<StackItem>
{
    /// <summary>
    /// Stack Item hashcode.
    /// </summary>
    private int _hashCode = 0;

    [ThreadStatic]
    private static Boolean? tls_true;

    /// <summary>
    /// Represents <see langword="true"/> in the VM.
    /// </summary>
    public static Boolean True
    {
        get
        {
            tls_true ??= new(true);
            return tls_true;
        }
    }

    [ThreadStatic]
    private static Boolean? tls_false;

    /// <summary>
    /// Represents <see langword="false"/> in the VM.
    /// </summary>
    public static Boolean False
    {
        get
        {
            tls_false ??= new(false);
            return tls_false;
        }
    }

    [ThreadStatic]
    private static Null? tls_null;

    /// <summary>
    /// Represents <see langword="null"/> in the VM.
    /// </summary>
    public static StackItem Null
    {
        get
        {
            tls_null ??= new();
            return tls_null;
        }
    }

    /// <summary>
    /// Indicates whether the object is <see cref="Null"/>.
    /// </summary>
    public bool IsNull => this is Null;

    /// <summary>
    /// The type of this VM object.
    /// </summary>
    public abstract StackItemType Type { get; }

    /// <summary>
    /// Convert the VM object to the specified type.
    /// </summary>
    /// <param name="type">The type to be converted to.</param>
    /// <returns>The converted object.</returns>
    public virtual StackItem ConvertTo(StackItemType type)
    {
        if (type == Type) return this;
        if (type == StackItemType.Boolean) return GetBoolean();
        throw new InvalidCastException();
    }

    /// <summary>
    /// Copy the object and all its children.
    /// </summary>
    /// <returns>The copied object.</returns>
    public StackItem DeepCopy(bool asImmutable = false)
    {
        return DeepCopy(asImmutable, out _);
    }

    /// <summary>
    /// Copy the object and all its children.
    /// </summary>
    /// <param name="asImmutable">Whether the copy should be immutable.</param>
    /// <param name="count">The number of visited items, including repeated references.</param>
    /// <returns>The copied object.</returns>
    public StackItem DeepCopy(bool asImmutable, out int count)
    {
        count = 0;
        return DeepCopy(new(ReferenceEqualityComparer.Instance), asImmutable, ref count);
    }

    internal virtual StackItem DeepCopy(Dictionary<StackItem, StackItem> refMap, bool asImmutable, ref int count)
    {
        count++;
        return this;
    }

    public sealed override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj)) return true;
        if (obj is StackItem item) return Equals(item);
        return false;
    }

    public virtual bool Equals(StackItem? other)
    {
        return ReferenceEquals(this, other);
    }

    /// <summary>
    /// Compare this item to <paramref name="other"/> using <paramref name="limits"/>.
    /// <see cref="OpCode.EQUAL"/> / <see cref="OpCode.NOTEQUAL"/> pass
    /// <see cref="ExecutionEngine.Limits"/> so ByteString and Struct honor
    /// <see cref="ExecutionEngineLimits.MaxComparableSize"/>.
    /// </summary>
    public virtual bool Equals(StackItem? other, ExecutionEngineLimits limits)
    {
        return Equals(other);
    }

    /// <summary>
    /// Generates a hash code based on the item's span.
    ///
    /// This method provides a hash code for the StackItem based on its byte span.
    /// It is used for efficient storage and retrieval in hash-based collections.
    ///
    /// Use this method when you need a hash code for a StackItem.
    /// </summary>
    /// <returns>The hash code for the StackItem.</returns>
    public override int GetHashCode()
    {
        if (_hashCode == 0)
        {
            _hashCode = HashCode.Combine(Type, GetSpan().XxHash3_32());
        }
        return _hashCode;
    }

    /// <summary>
    /// Wrap the specified <see cref="object"/> and return an <see cref="InteropInterface"/> containing the <see cref="object"/>.
    /// </summary>
    /// <param name="value">The wrapped <see cref="object"/>.</param>
    /// <returns></returns>
    public static StackItem FromInterface(object? value)
    {
        if (value is null) return Null;
        return new InteropInterface(value);
    }

    /// <summary>
    /// Get the boolean value represented by the VM object.
    /// </summary>
    /// <returns>The boolean value represented by the VM object.</returns>
    public abstract bool GetBoolean();

    /// <summary>
    /// Get the integer value represented by the VM object.
    /// </summary>
    /// <returns>The integer value represented by the VM object.</returns>
    public virtual BigInteger GetInteger()
    {
        throw new InvalidCastException();
    }

    /// <summary>
    /// Get the <see cref="object"/> wrapped by this interface and convert it to the specified type.
    /// </summary>
    /// <typeparam name="T">The type to convert to.</typeparam>
    /// <returns>The wrapped <see cref="object"/>.</returns>
    [return: MaybeNull]
    public virtual T GetInterface<T>() where T : notnull
    {
        throw new InvalidCastException();
    }

    /// <summary>
    /// Get the readonly span used to read the VM object data.
    /// </summary>
    /// <returns></returns>
    public virtual ReadOnlySpan<byte> GetSpan()
    {
        throw new InvalidCastException();
    }

    /// <summary>
    /// Child items for cycle detection. Compounds override this.
    /// </summary>
    internal virtual IEnumerable<StackItem> GetChildren()
        => [];

    /// <summary>
    /// Whether this object graph contains a circular reference.
    /// </summary>
    public bool HasCircularReference()
    {
        var visited = new HashSet<StackItem>(ReferenceEqualityComparer.Instance);
        return DetectCycle(this, visited);
    }

    /// <summary>
    /// DFS with a reference-equality visited set. Re-visiting a node on the
    /// current path is a cycle; the node is removed on the way out so
    /// diamonds are not treated as cycles.
    /// </summary>
    private static bool DetectCycle(StackItem? current, HashSet<StackItem> visited)
    {
        if (current is null)
            return false;
        if (!visited.Add(current))
            return true;
        foreach (var child in current.GetChildren())
        {
            if (DetectCycle(child, visited))
                return true;
        }
        visited.Remove(current);
        return false;
    }

    /// <summary>
    /// Get the <see cref="string"/> value represented by the VM object.
    /// </summary>
    /// <returns>The <see cref="string"/> value represented by the VM object.</returns>
    public virtual string? GetString()
    {
        return GetSpan().ToStrictUtf8String();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(sbyte value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(byte value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(short value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(ushort value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(int value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(uint value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(long value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(ulong value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(BigInteger value)
    {
        return (Integer)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(bool value)
    {
        return value ? True : False;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(byte[] value)
    {
        return (ByteString)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(ReadOnlyMemory<byte> value)
    {
        return (ByteString)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator StackItem(string value)
    {
        return (ByteString)value;
    }
}
