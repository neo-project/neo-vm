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

    // Only compounds whose children still need to be counted go on the work stack.
    private readonly Stack<CompoundType> _pending = new();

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
        _referencesCount += count;
        if (item is not CompoundType compound) return;

        compound.StackReferences += count;
        if (compound.StackReferences == count)
            AddChildren(compound);
    }

    private void AddChildren(CompoundType parent)
    {
        do
        {
            foreach (var child in parent.SubItems)
            {
                _referencesCount++;
                // Only the first reference to a compound brings its children into the count.
                if (child is CompoundType compound && ++compound.StackReferences == 1)
                    _pending.Push(compound);
            }
        }
        while (_pending.TryPop(out parent!));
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
        if (item is not CompoundType compound)
        {
            _referencesCount--;
            return;
        }

        if (!compound.IsStackReferenced) return;
        _referencesCount--;
        if (--compound.StackReferences == 0)
            RemoveChildren(compound);
    }

    private void RemoveChildren(CompoundType parent)
    {
        do
        {
            foreach (var child in parent.SubItems)
            {
                if (child is CompoundType compound)
                {
                    if (!compound.IsStackReferenced) continue;
                    if (--compound.StackReferences == 0)
                        _pending.Push(compound);
                }
                _referencesCount--;
            }
        }
        while (_pending.TryPop(out parent!));
    }
}
