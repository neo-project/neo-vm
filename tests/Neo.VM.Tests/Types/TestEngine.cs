// Copyright (C) 2015-2026 The Neo Project.
//
// TestEngine.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Neo.VM;
using Neo.VM.Types;
using System;

namespace Neo.Test.Types;

public class TestEngine : ExecutionEngine
{
    public Exception FaultException { get; private set; }

    public RunStats LastRunStats { get; private set; }

    public TestEngine() : base(ComposeJumpTable()) { }

    public TestEngine(IReferenceCounter referenceCounter, ExecutionEngineLimits limits, JumpTable jumpTable = null)
        : base(jumpTable ?? ComposeJumpTable(), referenceCounter, limits) { }

    private static JumpTable ComposeJumpTable()
    {
        var jumpTable = new JumpTable();
        jumpTable[OpCode.SYSCALL] = OnSysCall;
        return jumpTable;
    }

    public static void RetBeforePendingFinallyCheck(ExecutionEngine engine, Instruction instruction, ref RunStats runStats)
    {
        var context = engine.InvocationStack.Pop();
        var stack = engine.InvocationStack.Count == 0 ? engine.ResultStack : engine.InvocationStack.Peek().EvaluationStack;
        if (context.EvaluationStack != stack)
        {
            if (context.RVCount >= 0 && context.EvaluationStack.Count != context.RVCount)
                throw new InvalidOperationException($"Return value count mismatch: expected {context.RVCount}, but got {context.EvaluationStack.Count} items on the evaluation stack");
            foreach (var item in context.EvaluationStack)
                stack.PushItemCounted(item, 0);
        }
        if (engine.InvocationStack.Count == 0)
            engine.State = VMState.HALT;
        engine.ContextUnloaded(context);
        engine.isJumping = true;
    }

    private static void OnSysCall(ExecutionEngine engine, Instruction instruction, ref RunStats runStats)
    {
        uint method = instruction.TokenU32;

        if (method == 0x77777777)
        {
            engine.CurrentContext.EvaluationStack.Push(StackItem.FromInterface(new object()));
            return;
        }

        if (method == 0xaddeadde)
        {
            engine.JumpTable.ExecuteThrowNewItem(engine, "error", out _);
            return;
        }

        throw new Exception();
    }

    protected override void OnFault(Exception ex)
    {
        FaultException = ex;
        base.OnFault(ex);
    }

    protected override void PostExecuteInstruction(Instruction instruction, RunStats runStats)
    {
        LastRunStats = runStats;
        base.PostExecuteInstruction(instruction, runStats);
    }
}
