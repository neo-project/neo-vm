// Copyright (C) 2015-2026 The Neo Project.
//
// UT_ExceptionHandling.cs file belongs to the neo project and is free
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
public class UT_ExceptionHandling
{
    private static TestEngine CreateEngine(bool tracking)
    {
        var limits = ExecutionEngineLimits.Default with { EnablePendingExceptionRefTracking = tracking };
        return new TestEngine(new ReferenceCounter(limits), limits);
    }

    /// <summary>
    /// try { throw } finally { ... }: while the exception is pending in the finally block,
    /// the exception handling context holds an additional reference to it.
    /// </summary>
    [TestMethod]
    public void PendingExceptionHoldsReferenceWhileInFinally()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 7 });     // @0: no catch, finally @7
        script.Emit(OpCode.PUSH0);                        // @3
        script.Emit(OpCode.THROW);                        // @4: enter finally with pending exception
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });     // @5: unreachable
        script.Emit(OpCode.PUSH1);                        // @7: finally body
        script.Emit(OpCode.DROP);                         // @8
        script.Emit(OpCode.ENDFINALLY);                   // @9: rethrow, no handler -> FAULT

        using var engine = CreateEngine(tracking: true);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> finally
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // the context holds the reference
        Assert.AreEqual(7, engine.CurrentContext!.InstructionPointer);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH1
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // DROP
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.FAULT, debugger.StepInto());           // ENDFINALLY -> rethrow unhandled
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FinallyRethrowTransfersExceptionToOuterCatch(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 9, 0 }); // outer catch
        script.Emit(OpCode.TRY, new byte[] { 0, 5 }); // inner finally
        script.Emit(OpCode.PUSH0);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.ENDFINALLY);
        script.Emit(OpCode.DROP); // catch
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(tracking);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());
        for (int i = 0; i < 4; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        Assert.AreEqual(tracking ? 1 : 0, engine.ReferenceCounter.Count);
        Assert.AreEqual(tracking ? 2 : 1, engine.LastRunStats.RefsDelta); // Pop, then optionally retain.
        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // ENDFINALLY
        Assert.AreEqual(tracking ? 2 : 1, engine.LastRunStats.RefsDelta); // Optionally release, then push.
        Assert.AreEqual(9, engine.CurrentContext!.InstructionPointer);
        Assert.IsNull(engine.UncaughtException);
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FinallyRethrowTransfersCompoundWithoutRecountingChildren(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 10, 0 }); // outer catch @10
        script.Emit(OpCode.TRY, new byte[] { 0, 6 }); // inner finally @9
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.NEWARRAY);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.ENDFINALLY);
        script.Emit(OpCode.DROP); // catch
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(tracking);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());
        for (int i = 0; i < 5; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        Assert.AreEqual(tracking ? 2 : 0, engine.ReferenceCounter.Count);
        Assert.AreEqual(tracking ? 4 : 2, engine.LastRunStats.RefsDelta);

        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // ENDFINALLY
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(2, engine.LastRunStats.RefsDelta); // transfer the root, without recounting its element
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ContextUnloadRemovesPendingExceptionReference(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.PUSH0);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.PUSH1); // finally
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(tracking);
        var context = engine.LoadScript(script.ToArray());
        Debugger debugger = new(engine);
        for (int i = 0; i < 3; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(tracking ? 1 : 0, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(tracking ? 2 : 1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, debugger.StepInto());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(tracking ? 0 : 1, context.TryStack!.Count);
        // Hosts inspect the uncaught exception when deciding whether to commit the frame.
        Assert.IsNotNull(engine.UncaughtException);
    }

    [TestMethod]
    public void CatchInsideFinallyPreservesOuterPendingException()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 17, 0 }); // outer catch
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.TRY, new byte[] { 5, 0 }); // nested try inside finally
        script.Emit(OpCode.PUSH2);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.DROP); // handle the second exception
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });
        script.Emit(OpCode.ENDFINALLY); // rethrow the first exception
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(tracking: true);
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(1, (int)engine.ResultStack.Peek().GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ThrowInsideFinallyReplacesPendingException(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 11, 0 }); // outer catch
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });  // inner finally
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.PUSH2);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.ENDFINALLY);
        script.Emit(OpCode.ENDTRY, new byte[] { 2 }); // catch
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(tracking);
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(2, (int)engine.ResultStack.Peek().GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SharedExceptionReferenceIsReleasedOnRethrow(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.INITSSLOT, new byte[] { 1 });
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.NEWARRAY);
        script.Emit(OpCode.STSFLD0);
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.LDSFLD0);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.ENDFINALLY);

        using var engine = CreateEngine(tracking);
        engine.LoadScript(script.ToArray());
        Debugger debugger = new(engine);
        for (int i = 0; i < 7; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        // The slot and the pending exception share the array. Its element counts only once.
        Assert.AreEqual(tracking ? 3 : 2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.FAULT, debugger.StepInto());
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EndFinallyWithoutEnteredFinallyFaults(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 4, 0 });
        script.Emit(OpCode.ENDFINALLY);
        script.Emit(OpCode.RET); // catch

        using var engine = CreateEngine(tracking);
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.FAULT, engine.Execute());
        if (tracking)
            Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        else
            Assert.IsInstanceOfType<ArgumentOutOfRangeException>(engine.FaultException);
    }


    /// <summary>
    /// THROW -> outer finally -> inner THROW/catch -> RET. The inner catch clears
    /// <see cref="ExecutionEngine.UncaughtException"/>, but the outer handler still owns
    /// the original exception. With tracking, frame unload must make that exception
    /// visible again. Without tracking, the engine keeps the legacy cleared field.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CatchInsideFinallyRetKeepsOriginalExceptionVisible(bool tracking)
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });      // @0 finally @5
        script.Emit(OpCode.PUSH1);                         // @3 original exception
        script.Emit(OpCode.THROW);                         // @4
        script.Emit(OpCode.TRY, new byte[] { 5, 0 });      // @5 nested catch @10
        script.Emit(OpCode.PUSH2);                         // @8
        script.Emit(OpCode.THROW);                         // @9
        script.Emit(OpCode.DROP);                          // @10 catch
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });      // @11
        script.Emit(OpCode.RET);                           // @13

        using var engine = CreateEngine(tracking);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        for (int i = 0; i < 3; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(5, engine.CurrentContext!.InstructionPointer);
        Assert.AreEqual(1, (int)engine.UncaughtException!.GetInteger());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // inner TRY
        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // PUSH2
        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // THROW -> catch
        Assert.AreEqual(10, engine.CurrentContext.InstructionPointer);
        Assert.IsNull(engine.UncaughtException);

        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // DROP
        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // ENDTRY
        Assert.AreEqual(VMState.HALT, debugger.StepInto());  // RET
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
        if (tracking)
            Assert.AreEqual(1, (int)engine.UncaughtException!.GetInteger());
        else
            Assert.IsNull(engine.UncaughtException);
    }

    /// <summary>
    /// The RET reproducer from #633: a finally block grows the pending exception's graph and
    /// then rethrows it into the outer catch, which returns the frame. With tracking the pending
    /// reference keeps the graph counted, so MaxStackSize trips while the block still runs.
    /// Without tracking the growth stays unaccounted and the graph is only counted when the
    /// rethrow hands it to the outer catch, which walks it iteratively instead of overflowing
    /// the stack.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GrowingPendingExceptionGraphTripsMaxStackSize(bool tracking)
    {
        // initslot 2; try catch@44; try_l finally@21; newarray0; dup; stloc0; push1; pack; throw;
        // pushint32 200000; stloc1; loop: ldloc0; newarray0; dup; stloc0; append; ldloc1;
        // jmpifnot end; ldloc1; dec; stloc1; jmp loop; end: endfinally; drop; ret
        var script = Convert.FromHexString(
            "5702003B29003C000000000F000000C24A7011C03A02400D03007168C24A70CF69260A699D7123F5FFFFFF3F4540");

        using var engine = CreateEngine(tracking);
        engine.LoadScript(script);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);

        if (tracking)
        {
            // Counted while the finally block runs, so the exception is still pending.
            Assert.IsNotNull(engine.UncaughtException);
            Assert.IsTrue(engine.ReferenceCounter.Count <= engine.Limits.MaxStackSize + 1);
        }
        else
        {
            // Unaccounted while the finally block runs, counted only by the rethrow.
            Assert.IsNull(engine.UncaughtException);
            Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize * 2);
        }
    }

    /// <summary>
    /// Return directly from a finally block while its exception owns a growing graph.
    /// The legacy mode never counts that graph; tracking faults when it exceeds MaxStackSize.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DirectRetFromFinallyWithGrowingPendingException(bool tracking)
    {
        // Same graph-building script as above, but RET replaces ENDFINALLY inside finally.
        // The trailing DROP and RET are unreachable in this variant.
        var script = Convert.FromHexString(
            "5702003B29003C000000000F000000C24A7011C03A02400D03007168C24A70CF69260A699D7123F5FFFFFF404540");

        using var engine = CreateEngine(tracking);
        engine.LoadScript(script);

        Assert.AreEqual(tracking ? VMState.FAULT : VMState.HALT, engine.Execute());
        Assert.IsNotNull(engine.UncaughtException);
        if (tracking)
        {
            Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
            Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize);
        }
        else
        {
            Assert.AreEqual(0, engine.ReferenceCounter.Count);
        }
    }
}
