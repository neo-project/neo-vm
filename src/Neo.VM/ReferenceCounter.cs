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
using System.Collections.Generic;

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

    // Keeps the total count of references.
    private int _referencesCount = 0;

    // Reusable work list for the iterative walks below. Add/Remove never recurse
    // nor re-enter, so a single shared stack is safe and avoids per-call allocation.
    private readonly Stack<StackItem> _pending = new();

    /// <inheritdoc/>
    public int Count => _referencesCount;

    public ReferenceCounter(ExecutionEngineLimits? limits = null)
    {
        _limits = limits ?? ExecutionEngineLimits.Default;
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
    public void AddStackReference(StackItem item, int count = 1)
    {
        // Iterative walk (no recursion) so an arbitrarily deep compound graph can
        // never overflow the CLR stack. Counts are identical to the recursive form:
        // children are enqueued only on a compound's 0 -> referenced transition, and
        // because references only ever increase here, each compound crosses that
        // transition at most once, so cyclic graphs terminate.
        _referencesCount += count;
        if (item is CompoundType compoundType)
        {
            compoundType.StackReferences += count;
            if (compoundType.StackReferences == count)
            {
                foreach (var subItem in compoundType.SubItems)
                    _pending.Push(subItem);
            }
        }

        while (_pending.Count > 0)
        {
            var current = _pending.Pop();
            _referencesCount++;
            if (current is CompoundType compound)
            {
                compound.StackReferences++;
                if (compound.StackReferences == 1)
                {
                    foreach (var subItem in compound.SubItems)
                        _pending.Push(subItem);
                }
            }
        }
    }

    /// <inheritdoc/>
    public void PostExecuteInstruction()
    {
        if (Count > _limits.MaxStackSize)
            throw new InvalidOperationException($"MaxStackSize exceed: {Count}/{_limits.MaxStackSize}");
    }

    /// <inheritdoc/>
    public void RemoveStackReference(StackItem item)
    {
        // Iterative counterpart of AddStackReference. Children are enqueued only on
        // a compound's referenced -> 0 transition; unreferenced compounds are skipped
        // so cyclic graphs cannot underflow the counter and bypass MaxStackSize.
        _pending.Push(item);
        while (_pending.Count > 0)
        {
            var current = _pending.Pop();
            if (current is CompoundType compoundType)
            {
                if (compoundType.IsStackReferenced)
                {
                    _referencesCount--;
                    compoundType.StackReferences--;

                    if (compoundType.StackReferences == 0)
                    {
                        foreach (var subItem in compoundType.SubItems)
                            _pending.Push(subItem);
                    }
                }
            }
            else
            {
                _referencesCount--;
            }
        }
    }
}