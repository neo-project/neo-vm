// Copyright (C) 2015-2026 The Neo Project.
//
// ReferenceCounter.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Neo.VM.Types;
using System;
using System.Runtime.CompilerServices;

namespace Neo.VM;

/// <summary>
/// Counts VM stack items the same way neo-go does: a single integer for the
/// total number of references, plus a per-compound <see cref="CompoundType.StackReferences"/>
/// count. Compound children are walked only when the compound becomes
/// referenced (0 → 1) or unreferenced (1 → 0). Unreferenced compounds are not
/// decremented, so cyclic graphs cannot drive the counter negative.
/// </summary>
public sealed class ReferenceCounter : IReferenceCounter
{
    private readonly ExecutionEngineLimits _limits;
    private readonly Action<StackItem> _addSubItem;
    private readonly Action<StackItem> _removeSubItem;

    // Keeps the total count of references.
    private int _referencesCount = 0;

    /// <inheritdoc/>
    public int Count => _referencesCount;

    public ReferenceCounter(ExecutionEngineLimits? limits = null)
    {
        _limits = limits ?? ExecutionEngineLimits.Default;
        _addSubItem = AddStackReference;
        _removeSubItem = RemoveStackReference;
    }

    /// <inheritdoc/>
    public void Inc(int count = 1)
    {
        _referencesCount += count;
    }

    /// <inheritdoc/>
    public void Dec(int count = 1)
    {
        _referencesCount -= count;
    }

    /// <inheritdoc/>
    public void AddStackReference(StackItem item)
    {
        _referencesCount++;

        if (item is CompoundType compoundType)
        {
            compoundType.StackReferences++;

            // First reference: count children (array/struct items, map keys and values).
            if (compoundType.StackReferences == 1)
            {
                compoundType.ForEachSubItem(_addSubItem);
            }
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AssertMaxStackSize()
    {
        if (Count > _limits.MaxStackSize)
            throw new InvalidOperationException($"MaxStackSize exceed: {Count}/{_limits.MaxStackSize}");
    }

    /// <inheritdoc/>
    [Obsolete("Use AssertMaxStackSize() instead.")]
    public void PostExecuteInstruction() => AssertMaxStackSize();

    /// <inheritdoc/>
    public void RemoveStackReference(StackItem item)
    {
        if (item is CompoundType compoundType)
        {
            // Skip compounds that are already unreferenced so cyclic graphs
            // cannot underflow the counter and bypass MaxStackSize.
            if (compoundType.IsStackReferenced)
            {
                _referencesCount--;
                compoundType.StackReferences--;

                if (compoundType.StackReferences == 0)
                {
                    compoundType.ForEachSubItem(_removeSubItem);
                }
            }
        }
        else
        {
            _referencesCount--;
        }
    }
}
