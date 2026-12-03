// Copyright (C) 2015-2026 The Neo Project.
//
// Array.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Neo.VM.Types;

/// <summary>
/// Represents an array or a complex object in the VM.
/// </summary>
public class Array : CompoundType, IReadOnlyList<StackItem>
{
    protected readonly List<StackItem> InnerList;

    /// <summary>
    /// Get or set item in the array.
    /// </summary>
    /// <param name="index">The index of the item in the array.</param>
    /// <returns>The item at the specified index.</returns>
    public StackItem this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => InnerList[index];
        set
        {
            if (IsReadOnly) throw new InvalidOperationException("The object is readonly.");
            InnerList[index] = value;
        }
    }

    /// <summary>
    /// The number of items in the array.
    /// </summary>
    public override int Count => InnerList.Count;
    public override IEnumerable<StackItem> SubItems => InnerList;
    public override int SubItemsCount => InnerList.Count;
    public override StackItemType Type => StackItemType.Array;

    /// <summary>
    /// Create an array containing the specified items.
    /// </summary>
    /// <param name="items">The items to be included in the array.</param>
    public Array(IEnumerable<StackItem>? items = null)
        : base()
    {
        InnerList = items switch
        {
            null => new List<StackItem>(),
            List<StackItem> list => list,
            _ => new List<StackItem>(items)
        };
    }

    /// <summary>
    /// Add a new item at the end of the array.
    /// </summary>
    /// <param name="item">The item to be added.</param>
    public void Add(StackItem item)
    {
        if (IsReadOnly) throw new InvalidOperationException("The array is readonly, can not add item.");
        InnerList.Add(item);
    }

    /// <summary>
    /// Content equality for hosts and <see cref="IEquatable{T}"/>.
    /// Circular graphs use a pair map so they do not recurse.
    /// </summary>
    public override bool Equals(StackItem? other)
    {
        if (other is not Array a)
            return false;
        return EqualsContent(a, new Dictionary<StackItem, StackItem>(ReferenceEqualityComparer.Instance));
    }

    /// <summary>
    /// Reference equality used by <see cref="OpCode.EQUAL"/> / <see cref="OpCode.NOTEQUAL"/>.
    /// </summary>
    public override bool Equals(StackItem? other, ExecutionEngineLimits limits)
        => ReferenceEquals(this, other);

    /// <summary>
    /// Item-by-item compare with a pair map so circular graphs do not recurse.
    /// </summary>
    private bool EqualsContent(Array other, Dictionary<StackItem, StackItem> seen)
    {
        if (ReferenceEquals(this, other)) return true;
        if (seen.TryGetValue(this, out var mapped))
            return ReferenceEquals(mapped, other);
        if (Type != other.Type || Count != other.Count)
            return false;
        seen.Add(this, other);
        for (var i = 0; i < Count; i++)
        {
            var left = this[i];
            var right = other[i];
            if (left is null)
            {
                if (right is not null) return false;
                continue;
            }
            if (left is Array la)
            {
                if (right is not Array ra)
                    return false;
                if (!la.EqualsContent(ra, seen))
                    return false;
                continue;
            }
            if (!left.Equals(right))
                return false;
        }
        return true;
    }

    public override void Clear()
    {
        if (IsReadOnly) throw new InvalidOperationException("The array is readonly, can not clear.");
        InnerList.Clear();
    }

    public override StackItem ConvertTo(StackItemType type)
    {
        if (Type == StackItemType.Array && type == StackItemType.Struct)
            return new Struct(new List<StackItem>(InnerList));
        return base.ConvertTo(type);
    }

    internal sealed override StackItem DeepCopy(Dictionary<StackItem, StackItem> refMap, bool asImmutable, ref int count)
    {
        count++;
        if (refMap.TryGetValue(this, out StackItem? mappedItem)) return mappedItem;
        Array result = this is Struct ? new Struct() : new Array();
        refMap.Add(this, result);
        foreach (StackItem item in InnerList)
            result.Add(item.DeepCopy(refMap, asImmutable, ref count));
        result.IsReadOnly = IsReadOnly || asImmutable;
        return result;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public IEnumerator<StackItem> GetEnumerator()
    {
        return InnerList.GetEnumerator();
    }

    /// <summary>
    /// Remove the item at the specified index.
    /// </summary>
    /// <param name="index">The index of the item to be removed.</param>
    public void RemoveAt(int index)
    {
        if (IsReadOnly) throw new InvalidOperationException("The array is readonly, can not remove item.");
        InnerList.RemoveAt(index);
    }

    /// <summary>
    /// Reverse all items in the array.
    /// </summary>
    public void Reverse()
    {
        if (IsReadOnly) throw new InvalidOperationException("The array is readonly, can not reverse.");
        InnerList.Reverse();
    }
}
