// Copyright (C) 2015-2026 The Neo Project.
//
// UT_PendingFinallyReturn.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Neo.Test.Types;
using Neo.VM;
using System;

namespace Neo.Test;

[TestClass]
public class UT_PendingFinallyReturn
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ReturnFromPendingFinallyFaultsBeforeUnloading(bool nestedCatch, bool implicitReturn)
    {
        using var script = new ScriptBuilder();
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.THROW);
        if (nestedCatch)
        {
            script.Emit(OpCode.TRY, new byte[] { 5, 0 });
            script.Emit(OpCode.PUSH2);
            script.Emit(OpCode.THROW);
            script.Emit(OpCode.DROP);
            script.Emit(OpCode.ENDTRY, new byte[] { 2 });
        }
        script.Emit(OpCode.PUSH7);
        if (!implicitReturn) script.Emit(OpCode.RET);
        using var engine = new TestEngine();
        var context = engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.AreEqual("Cannot return from a finally block while an exception is pending.", engine.FaultException.Message);
        Assert.AreSame(context, engine.CurrentContext);
        Assert.HasCount(1, engine.InvocationStack);
        Assert.IsEmpty(engine.ResultStack);
        Assert.AreEqual(7, (int)context.EvaluationStack.Peek().GetInteger());
        Assert.IsTrue(context.TryStack!.Peek().HasPendingException);
    }

    [TestMethod]
    public void PendingExceptionInAnOuterHandlerAlsoBlocksReturn()
    {
        using var engine = new TestEngine();
        engine.LoadScript(new byte[]
        {
            (byte)OpCode.TRY, 0, 5, (byte)OpCode.PUSH1, (byte)OpCode.THROW,
            (byte)OpCode.TRY, 4, 0, (byte)OpCode.RET, (byte)OpCode.DROP, (byte)OpCode.RET
        });

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.HasCount(2, engine.CurrentContext!.TryStack!);
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
    }

    [TestMethod]
    public void NormalFinallyReturnIsStillAllowed()
    {
        using var engine = new TestEngine();
        engine.LoadScript(new byte[]
        {
            (byte)OpCode.TRY, 0, 5, (byte)OpCode.ENDTRY, 4,
            (byte)OpCode.PUSH7, (byte)OpCode.RET, (byte)OpCode.RET
        });

        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(7, (int)engine.ResultStack.Peek().GetInteger());
        Assert.IsNull(engine.UncaughtException);
    }

    [TestMethod]
    public void HelperMayReturnWhileCallerHasPendingException()
    {
        using var engine = new TestEngine();
        engine.LoadScript(new byte[]
        {
            (byte)OpCode.TRY, 0, 5, (byte)OpCode.PUSH1, (byte)OpCode.THROW,
            (byte)OpCode.CALL, 3, (byte)OpCode.ENDFINALLY,
            (byte)OpCode.TRY, 0, 5, (byte)OpCode.ENDTRY, 3, (byte)OpCode.RET, (byte)OpCode.RET
        });

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        // The helper returned normally; ENDFINALLY then propagated the original exception.
        Assert.IsInstanceOfType<VMUnhandledException>(engine.FaultException);
        Assert.AreEqual(1, (int)engine.UncaughtException!.GetInteger());
        Assert.AreEqual(OpCode.ENDFINALLY, engine.CurrentContext!.CurrentInstruction!.OpCode);
    }

    [TestMethod]
    public void EndFinallyStillTransfersExceptionToCatch()
    {
        using var engine = new TestEngine();
        engine.LoadScript(new byte[]
        {
            (byte)OpCode.TRY, 9, 0,
            (byte)OpCode.TRY, 0, 5, (byte)OpCode.PUSH1, (byte)OpCode.THROW, (byte)OpCode.ENDFINALLY,
            (byte)OpCode.ENDTRY, 2, (byte)OpCode.RET
        });

        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(1, (int)engine.ResultStack.Peek().GetInteger());
        Assert.IsNull(engine.UncaughtException);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CustomReturnDoesNotAdvanceTheUnloadedFrame(bool implicitReturn)
    {
        var table = new JumpTable();
        table[OpCode.RET] = TestEngine.RetBeforePendingFinallyCheck;
        var limits = ExecutionEngineLimits.Default;
        using var engine = new TestEngine(new ReferenceCounter(limits), limits, table);
        var caller = engine.LoadScript(new byte[] { (byte)OpCode.NOP, (byte)OpCode.RET });
        byte[] script = implicitReturn
            ? [(byte)OpCode.PUSH7]
            : [(byte)OpCode.PUSH7, (byte)OpCode.RET];
        var callee = engine.LoadScript(script, rvcount: 1);
        var debugger = new Debugger(engine);

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(1, callee.InstructionPointer);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreSame(caller, engine.CurrentContext);
        Assert.AreEqual(1, callee.InstructionPointer);
        Assert.AreEqual(0, caller.InstructionPointer);
        Assert.AreEqual(7, (int)caller.EvaluationStack.Peek().GetInteger());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(7, (int)engine.ResultStack.Peek().GetInteger());
    }

    [TestMethod]
    public void ReentrantUnloadDoesNotExecuteTheCallerInstructionTwice()
    {
        using var engine = new ReentrantUnloadEngine();
        engine.LoadScript(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.RET });
        engine.LoadScript(new byte[] { (byte)OpCode.RET }, rvcount: 0);

        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.HasCount(1, engine.ResultStack);
        Assert.AreEqual(1, (int)engine.ResultStack.Peek().GetInteger());
    }

    private sealed class ReentrantUnloadEngine : ExecutionEngine
    {
        private bool _stepped;

        protected internal override void ContextUnloaded(ExecutionContext context)
        {
            base.ContextUnloaded(context);
            if (!_stepped && CurrentContext is not null)
            {
                _stepped = true;
                ExecuteNext();
            }
        }
    }

}
