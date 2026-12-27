// Copyright (C) 2015-2026 The Neo Project.
//
// Struct.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Collections.Generic;

namespace Neo.VM.Types;

/// <summary>
/// Represents a structure in the VM.
/// </summary>
public class Struct : Array
{
    public override StackItemType Type => StackItemType.Struct;

    /// <summary>
    /// Create a structure with the specified fields.
    /// </summary>
    /// <param name="fields">The fields to be included in the structure.</param>
    public Struct(IEnumerable<StackItem>? fields = null)
        : base(fields)
    {
    }

    /// <summary>
    /// Create a new structure with the same content as this structure. All nested structures will be copied by value.
    /// </summary>
    /// <param name="limits">Execution engine limits</param>
    /// <param name="nClonedItems">The number of items cloned.</param>
    /// <returns>The copied structure.</returns>
    public Struct Clone(ExecutionEngineLimits limits, out int nClonedItems)
    {
        int count = (int)(limits.MaxStackSize - 1);
        Struct result = new();
        var current = (Source: this, Target: result);
        Queue<(Struct Source, Struct Target)>? pending = null;
        do
        {
            // Reserve only when visiting this struct and within the remaining clone budget.
            int fields = current.Source.InnerList.Count;
            if (fields <= count)
                current.Target.InnerList.EnsureCapacity(fields);

            foreach (StackItem item in current.Source)
            {
                count--;
                if (count < 0) throw new InvalidOperationException("Beyond struct subitem clone limits!");
                if (item is Struct nested)
                {
                    Struct copy = new();
                    current.Target.Add(copy);
                    pending ??= new(2);
                    pending.Enqueue((nested, copy));
                }
                else
                {
                    current.Target.Add(item);
                }
            }
        } while (pending is not null && pending.TryDequeue(out current));
        nClonedItems = (int)limits.MaxStackSize - count;
        return result;
    }

    public override StackItem ConvertTo(StackItemType type)
    {
        if (type == StackItemType.Array)
            return new Array(new List<StackItem>(InnerList));
        return base.ConvertTo(type);
    }

    public override bool Equals(StackItem? other)
    {
        throw new NotSupportedException();
    }

    internal override bool Equals(StackItem? other, ExecutionEngineLimits limits)
    {
        if (other is not Struct s) return false;
        Stack<StackItem> stack1 = new();
        Stack<StackItem> stack2 = new();
        stack1.Push(this);
        stack2.Push(s);
        uint count = limits.MaxStackSize;
        uint maxComparableSize = limits.MaxComparableSize;
        while (stack1.Count > 0)
        {
            if (count-- == 0)
                throw new InvalidOperationException("Too many struct items to compare in struct comparison.");
            StackItem a = stack1.Pop();
            StackItem b = stack2.Pop();
            if (a is ByteString byteString)
            {
                if (!byteString.Equals(b, ref maxComparableSize)) return false;
            }
            else
            {
                if (maxComparableSize == 0)
                    throw new InvalidOperationException("The operand exceeds the maximum comparable size in struct comparison.");
                maxComparableSize -= 1;
                if (a is Struct sa)
                {
                    if (ReferenceEquals(a, b)) continue;
                    if (b is not Struct sb) return false;
                    if (sa.Count != sb.Count) return false;
                    foreach (StackItem item in sa)
                        stack1.Push(item);
                    foreach (StackItem item in sb)
                        stack2.Push(item);
                }
                else
                {
                    if (!a.Equals(b)) return false;
                }
            }
        }
        return true;
    }
}
