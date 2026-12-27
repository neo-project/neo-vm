// Copyright (C) 2015-2026 The Neo Project.
//
// UT_PendingFinallyCall.cs file belongs to the neo project and is free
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
using System.Collections.Generic;

namespace Neo.Test;

[TestClass]
public class UT_PendingFinallyCall
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void SuccessfulHelperUnloadsWithoutCallersPendingException(bool nestedCatch, bool implicitReturn)
    {
        using var helper = new ScriptBuilder();
        if (nestedCatch)
        {
            helper.Emit(OpCode.TRY, new byte[] { 5, 0 });
            helper.Emit(OpCode.PUSH2);
            helper.Emit(OpCode.THROW);
            helper.Emit(OpCode.DROP);
            helper.Emit(OpCode.ENDTRY, new byte[] { 2 });
        }
        helper.Emit(OpCode.PUSH7);
        if (!implicitReturn) helper.Emit(OpCode.RET);
        using var engine = new UnloadEngine();
        // The compound exception keeps two references while the helper runs.
        var caller = engine.LoadScript(new byte[]
        {
            (byte)OpCode.TRY, 11, 0,
            (byte)OpCode.TRY, 0, 7,
            (byte)OpCode.PUSH1, (byte)OpCode.NEWARRAY, (byte)OpCode.THROW,
            (byte)OpCode.NOP, (byte)OpCode.ENDFINALLY,
            (byte)OpCode.DROP, (byte)OpCode.ENDTRY, 2, (byte)OpCode.RET
        });
        var debugger = new Debugger(engine);
        for (int i = 0; i < 5; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        engine.LoadScript(helper.ToArray(), rvcount: 1);
        while (engine.CurrentContext != caller)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        Assert.IsFalse(engine.ExceptionOnUnload[0], "A successful return must not look like exceptional unwinding to the host.");
        Assert.IsTrue(caller.TryStack!.Peek().HasPendingException);
        Assert.AreEqual(3, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.IsNull(engine.UncaughtException);
        Assert.AreEqual(7, (int)engine.ResultStack.Peek().GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void ExceptionalUnwindStillExposesExceptionToHost()
    {
        using var engine = new UnloadEngine();
        engine.LoadScript(new byte[] { (byte)OpCode.TRY, 4, 0, (byte)OpCode.ABORT,
            (byte)OpCode.DROP, (byte)OpCode.ENDTRY, 2, (byte)OpCode.RET });
        new Debugger(engine).StepInto();
        engine.LoadScript(new byte[] { (byte)OpCode.PUSH2, (byte)OpCode.THROW });
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.IsTrue(engine.ExceptionOnUnload[0]);
        Assert.IsFalse(engine.ExceptionOnUnload[1]);
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    private sealed class UnloadEngine : TestEngine
    {
        public List<bool> ExceptionOnUnload { get; } = new();

        protected internal override void ContextUnloaded(ExecutionContext context)
        {
            base.ContextUnloaded(context);
            ExceptionOnUnload.Add(UncaughtException is not null);
        }
    }
}
