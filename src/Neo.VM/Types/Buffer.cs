// Copyright (C) 2015-2026 The Neo Project.
//
// Buffer.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace Neo.VM.Types;

/// <summary>
/// Represents a memory block that can be used for reading and writing in the VM.
/// </summary>
[DebuggerDisplay("Type={GetType().Name}, Value={System.Convert.ToHexString(GetSpan())}")]
public sealed class Buffer : StackItem
{
    /// <summary>
    /// The internal byte array used to store the actual data.
    /// </summary>
    public readonly Memory<byte> InnerBuffer;

    /// <summary>
    /// The size of the buffer.
    /// </summary>
    public int Size => InnerBuffer.Length;
    public override StackItemType Type => StackItemType.Buffer;

    /// <summary>
    /// Create a buffer of the specified size.
    /// </summary>
    /// <param name="size">The size of this buffer.</param>
    public Buffer(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        InnerBuffer = size == 0 ? System.Array.Empty<byte>() : new byte[size];
    }

    /// <summary>
    /// Create a buffer with the specified data.
    /// </summary>
    /// <param name="data">The data to be contained in this buffer.</param>
    public Buffer(ReadOnlySpan<byte> data)
    {
        InnerBuffer = data.ToArray();
    }

    /// <summary>
    /// Creates a buffer from existing memory, optionally taking ownership of it.
    /// </summary>
    /// <param name="data">The memory to store in the buffer.</param>
    /// <param name="takeOwnership">Whether to use the supplied memory directly instead of copying it. The caller must not share or reuse the memory when transferring ownership.</param>
    internal Buffer(Memory<byte> data, bool takeOwnership)
    {
        InnerBuffer = takeOwnership ? data : data.ToArray();
    }

    public override StackItem ConvertTo(StackItemType type)
    {
        switch (type)
        {
            case StackItemType.Integer:
                if (InnerBuffer.Length > Integer.MaxSize)
                    throw new InvalidCastException();
                return new BigInteger(InnerBuffer.Span);
            case StackItemType.ByteString:
                byte[] clone = GC.AllocateUninitializedArray<byte>(InnerBuffer.Length);
                InnerBuffer.CopyTo(clone);
                return clone;
            default:
                return base.ConvertTo(type);
        }
    }

    internal override StackItem DeepCopy(Dictionary<StackItem, StackItem> refMap, ref int count)
    {
        count++;
        if (refMap.TryGetValue(this, out StackItem? mappedItem)) return mappedItem;
        StackItem result = new ByteString(InnerBuffer.ToArray());
        refMap.Add(this, result);
        return result;
    }

    public override bool GetBoolean()
    {
        return true;
    }

    public override ReadOnlySpan<byte> GetSpan()
    {
        return InnerBuffer.Span;
    }

    public override string ToString()
    {
        return GetSpan().TryToStrictUtf8String(out var str)
            ? $"(\"{str}\")"
            : $"(\"Base64: {Convert.ToBase64String(GetSpan())}\")";
    }

    public override int GetHashCode() => throw new NotSupportedException("Mutable buffer does not support GetHashCode.");
}
