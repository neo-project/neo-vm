// Copyright (C) 2015-2026 The Neo Project.
//
// ExceptionHandlingContext.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Neo.VM.Types;
using System.Diagnostics;

namespace Neo.VM;

/// <summary>
/// Represents the context used for exception handling.
/// </summary>
[DebuggerDisplay("State={State}, CatchPointer={CatchPointer}, FinallyPointer={FinallyPointer}, EndPointer={EndPointer}")]
public sealed class ExceptionHandlingContext
{
    /// <summary>
    /// The position of the <see langword="catch"/> block.
    /// </summary>
    public int CatchPointer { get; }

    /// <summary>
    /// The position of the <see langword="finally"/> block.
    /// </summary>
    public int FinallyPointer { get; }

    /// <summary>
    /// The end position of the <see langword="try"/>-<see langword="catch"/>-<see langword="finally"/> block.
    /// </summary>
    public int EndPointer { get; internal set; } = -1;

    /// <summary>
    /// Indicates whether the <see langword="catch"/> block is included in the context.
    /// </summary>
    public bool HasCatch => CatchPointer >= 0;

    /// <summary>
    /// Indicates whether the <see langword="finally"/> block is included in the context.
    /// </summary>
    public bool HasFinally => FinallyPointer >= 0;

    /// <summary>
    /// Indicates the state of the context.
    /// </summary>
    public ExceptionHandlingState State { get; internal set; } = ExceptionHandlingState.Try;

    private StackItem? _pendingException;

    internal bool HasPendingException => _pendingException is not null;

    /// <summary>
    /// Stores the exception this handler is pending on. The handler works like a slot: it takes
    /// over the reference of the item, so the reference counter is not touched.
    /// </summary>
    internal void HoldException(StackItem exception)
    {
        _pendingException = exception;
    }

    /// <summary>
    /// Hands the pending exception over to the caller, which takes over its reference.
    /// </summary>
    internal StackItem? TakeException()
    {
        var pending = _pendingException;
        _pendingException = null;
        return pending;
    }

    /// <summary>
    /// Drops the pending exception and releases the reference this handler held.
    /// </summary>
    internal StackItem? DiscardException(IReferenceCounter counter)
    {
        var pending = _pendingException;
        if (pending is not null)
        {
            counter.RemoveStackReference(pending);
            _pendingException = null;
        }
        return pending;
    }

    internal ExceptionHandlingContext(int catchPointer, int finallyPointer)
    {
        CatchPointer = catchPointer;
        FinallyPointer = finallyPointer;
    }
}
