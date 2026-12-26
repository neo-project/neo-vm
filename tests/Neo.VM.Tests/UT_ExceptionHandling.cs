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
    private static TestEngine CreateEngine(bool legacyRet = false)
    {
        var limits = ExecutionEngineLimits.Default;
        JumpTable table = null;
        if (legacyRet)
        {
            // These reference-accounting regressions intentionally replay historical RET.
            table = new JumpTable();
            table[OpCode.RET] = TestEngine.RetBeforePendingFinallyCheck;
        }
        return new TestEngine(new ReferenceCounter(limits), limits, table);
    }

    /// <summary>
    /// try { throw } finally { ... }: the exception keeps its reference while the handler is
    /// pending on it, so it stays counted for the whole finally block.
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

        using var engine = CreateEngine();
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> finally
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // the handler holds the reference
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta);             // the exception only moves
        Assert.AreEqual(7, engine.CurrentContext!.InstructionPointer);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH1
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // DROP
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.FAULT, debugger.StepInto());           // ENDFINALLY -> rethrow unhandled
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void FinallyRethrowTransfersExceptionToOuterCatch()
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

        using var engine = CreateEngine();
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());
        for (int i = 0; i < 4; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta); // The exception only moves.
        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // ENDFINALLY
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta); // The exception only moves.
        Assert.AreEqual(9, engine.CurrentContext!.InstructionPointer);
        Assert.IsNull(engine.UncaughtException);
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void FinallyRethrowTransfersCompoundWithoutRecountingChildren()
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

        using var engine = CreateEngine();
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());
        for (int i = 0; i < 5; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta);

        Assert.AreEqual(VMState.BREAK, debugger.StepInto()); // ENDFINALLY
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta); // transfer the root, without recounting its element
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void ContextUnloadRemovesPendingExceptionReference()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.PUSH0);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.PUSH1); // finally
        script.Emit(OpCode.RET);

        using var engine = CreateEngine(legacyRet: true);
        var context = engine.LoadScript(script.ToArray());
        Debugger debugger = new(engine);
        for (int i = 0; i < 3; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, debugger.StepInto());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, context.TryStack!.Count);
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

        using var engine = CreateEngine();
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(1, (int)engine.ResultStack.Peek().GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void ThrowInsideFinallyReplacesPendingException()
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

        using var engine = CreateEngine();
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(2, (int)engine.ResultStack.Peek().GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void SharedExceptionReferenceIsReleasedOnRethrow()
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

        using var engine = CreateEngine();
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());
        for (int i = 0; i < 7; i++)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        // The slot and the pending exception share the array. Its element counts only once.
        Assert.AreEqual(3, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.FAULT, debugger.StepInto());
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void EndFinallyWithoutEnteredFinallyFaults()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 4, 0 });
        script.Emit(OpCode.ENDFINALLY);
        script.Emit(OpCode.RET); // catch

        using var engine = CreateEngine();
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<ArgumentOutOfRangeException>(engine.FaultException);
    }

    /// <summary>
    /// THROW -> outer finally -> inner THROW/catch -> RET. The inner catch clears
    /// <see cref="ExecutionEngine.UncaughtException"/>, but the outer handler still owns
    /// the original exception, so frame unload has to make it visible again.
    /// </summary>
    [TestMethod]
    public void CatchInsideFinallyRetKeepsOriginalExceptionVisible()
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

        using var engine = CreateEngine(legacyRet: true);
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
        Assert.AreEqual(1, (int)engine.UncaughtException!.GetInteger());
    }

    /// <summary>
    /// The RET reproducer from #633: a finally block grows the pending exception's graph and
    /// then rethrows it into the outer catch, which returns the frame. The pending reference
    /// keeps the graph counted, so MaxStackSize trips while the block still runs.
    /// </summary>
    [TestMethod]
    public void GrowingPendingExceptionGraphTripsMaxStackSize()
    {
        // initslot 2; try catch@44; try_l finally@21; newarray0; dup; stloc0; push1; pack; throw;
        // pushint32 200000; stloc1; loop: ldloc0; newarray0; dup; stloc0; append; ldloc1;
        // jmpifnot end; ldloc1; dec; stloc1; jmp loop; end: endfinally; drop; ret
        var script = Convert.FromHexString(
            "5702003B29003C000000000F000000C24A7011C03A02400D03007168C24A70CF69260A699D7123F5FFFFFF3F4540");

        using var engine = CreateEngine();
        engine.LoadScript(script);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        // Counted while the finally block runs, so the exception is still pending.
        Assert.IsNotNull(engine.UncaughtException);
        Assert.IsTrue(engine.ReferenceCounter.Count <= engine.Limits.MaxStackSize + 1);
    }

    /// <summary>
    /// Return directly from a finally block while its exception owns a growing graph.
    /// The pending reference keeps the graph counted, so MaxStackSize trips.
    /// </summary>
    [TestMethod]
    public void DirectRetFromFinallyWithGrowingPendingException()
    {
        // Same graph-building script as above, but RET replaces ENDFINALLY inside finally.
        // The trailing DROP and RET are unreachable in this variant.
        var script = Convert.FromHexString(
            "5702003B29003C000000000F000000C24A7011C03A02400D03007168C24A70CF69260A699D7123F5FFFFFF404540");

        using var engine = CreateEngine();
        engine.LoadScript(script);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsNotNull(engine.UncaughtException);
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize);
    }

    /// <summary>
    /// A child frame throws into its own finally and returns directly (the #633 pattern). The
    /// parent's finally was entered normally, so it has nothing pending: ENDFINALLY completes
    /// instead of rethrowing the child's exception. The exception stays visible to the host so
    /// the child frame is rolled back, and its reference is released on unload.
    /// </summary>
    [TestMethod]
    public void ChildRetFromPendingFinallyIsNotRethrownByParentFinally()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 8 });   // @0 parent finally @8
        script.Emit(OpCode.CALL, new byte[] { 8 });     // @3 -> child @11
        script.Emit(OpCode.ENDTRY, new byte[] { 5 });   // @5 -> @10
        script.Emit(OpCode.NOP);                        // @7
        script.Emit(OpCode.ENDFINALLY);                 // @8 parent finally body
        script.Emit(OpCode.NOP);                        // @9
        script.Emit(OpCode.RET);                        // @10
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });   // @11 child finally @16
        script.Emit(OpCode.PUSH1);                      // @14
        script.Emit(OpCode.THROW);                      // @15
        script.Emit(OpCode.RET);                        // @16 direct RET from the child finally

        using var engine = CreateEngine(legacyRet: true);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
        Assert.AreEqual(1, (int)engine.UncaughtException!.GetInteger());
    }

    /// <summary>
    /// A same-context child CALL packs a caller-shared array into an exception, throws into its
    /// own finally, and returns via RET while the caller grows the array chain. UncaughtException
    /// retains the handler's reference until execution halts, so MaxStackSize still trips.
    /// </summary>
    [TestMethod]
    public void ChildCallRetCountsUncaughtException()
    {
        var script = Convert.FromHexString(
            "570200C24A70341602400D03007168C24A70CF692607699D7122F5403B000611C03A40");

        using var engine = CreateEngine(legacyRet: true);
        engine.LoadScript(script);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsNotNull(engine.UncaughtException);
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize);
    }

    /// <summary>
    /// Even if a nested catch inside the child's finally clears UncaughtException before RET,
    /// ContextUnloaded restores the outer pending exception and keeps its reference counted in
    /// the caller.
    /// </summary>
    [TestMethod]
    public void ChildNestedCatchRetCountsOuterException()
    {
        // main (@0..@27): identical to the 35-byte reproducer;
        // child (@28): TRY 0,+6 (->@34); PUSH1; PACK; THROW;
        // finally (@34): TRY +5,0 (catch @39); PUSH2; THROW; DROP (@39); ENDTRY +2 (->@42); RET (@42)
        var raw = Convert.FromHexString(
            "570200C24A70341602400D03007168C24A70CF692607699D7122F5403B000611C03A3B0500123A453D0240");

        using var engine = CreateEngine(legacyRet: true);
        engine.LoadScript(raw);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsNotNull(engine.UncaughtException);
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize);
    }

    /// <summary>
    /// When a child unwinds multiple pending finally handlers via RET, only the retained
    /// UncaughtException keeps its reference while outer discarded handlers are released, and a
    /// subsequent caught THROW in the caller releases the retained reference cleanly.
    /// </summary>
    [TestMethod]
    public void CallerThrowReleasesRetainedException()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.CALL, new byte[] { 11 });     // @0 -> child @11
        script.Emit(OpCode.TRY, new byte[] { 5, 0 });    // @2 catch @7
        script.Emit(OpCode.PUSH3);                       // @5
        script.Emit(OpCode.THROW);                       // @6
        script.Emit(OpCode.DROP);                        // @7
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });    // @8 -> @10
        script.Emit(OpCode.RET);                         // @10
        // child (@11): nested pending finallys + non-pending outer TRY, exiting via RET
        script.Emit(OpCode.TRY, new byte[] { 0, 14 });   // @11 non-pending outer finally @25 (pending == null)
        script.Emit(OpCode.TRY, new byte[] { 0, 6 });    // @14 pending outer finally @20
        script.Emit(OpCode.PUSH1);                       // @17
        script.Emit(OpCode.NEWARRAY);                    // @18 (compound exception: 2 refs)
        script.Emit(OpCode.THROW);                       // @19 -> @20
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });    // @20 pending inner finally @25
        script.Emit(OpCode.PUSH2);                       // @23 (inner exception: 1 ref)
        script.Emit(OpCode.THROW);                       // @24 -> @25
        script.Emit(OpCode.RET);                         // @25: retains 2 (1 ref), releases array (2 refs), skips non-pending outer TRY

        using var engine = CreateEngine(legacyRet: true);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        // Step until child's RET (@25) returns to main (@2).
        while (engine.CurrentContext!.InstructionPointer != 2)
            Assert.AreEqual(VMState.BREAK, debugger.StepInto());

        // Retained UncaughtException (2) holds 1 reference while outer array (2 refs) was released.
        Assert.AreEqual(2, (int)engine.UncaughtException!.GetInteger());
        Assert.AreEqual(1, engine.ReferenceCounter.Count);

        Assert.AreEqual(VMState.HALT, engine.Execute());
        Assert.IsNull(engine.UncaughtException);
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    /// <summary>
    /// A cross-context callee with its own EvaluationStack packs a returned array into a pending
    /// finally exception and exits via RET. The retained exception reference keeps the returned
    /// array graph counted while the caller context grows it.
    /// </summary>
    [TestMethod]
    public void CrossContextRetCountsUncaughtException()
    {
        using ScriptBuilder caller = new();
        caller.Emit(OpCode.INITSLOT, new byte[] { 2, 0 });
        caller.Emit(OpCode.STLOC0);
        caller.EmitPush(200_000);
        caller.Emit(OpCode.STLOC1);
        caller.Emit(OpCode.LDLOC0);                      // @10 loop
        caller.Emit(OpCode.NEWARRAY0);
        caller.Emit(OpCode.DUP);
        caller.Emit(OpCode.STLOC0);
        caller.Emit(OpCode.APPEND);
        caller.Emit(OpCode.LDLOC1);
        caller.Emit(OpCode.JMPIFNOT, new byte[] { 7 });  // @16 -> @23 RET
        caller.Emit(OpCode.LDLOC1);
        caller.Emit(OpCode.DEC);
        caller.Emit(OpCode.STLOC1);
        caller.Emit(OpCode.JMP, new byte[] { unchecked((byte)-11) }); // @21 -> @10
        caller.Emit(OpCode.RET);                         // @23

        using ScriptBuilder callee = new();
        callee.Emit(OpCode.NEWARRAY0);
        callee.Emit(OpCode.DUP);
        callee.Emit(OpCode.PUSH1);
        callee.Emit(OpCode.PACK);
        callee.Emit(OpCode.TRY, new byte[] { 0, 4 });    // @4 -> finally @8
        callee.Emit(OpCode.THROW);                       // @7
        callee.Emit(OpCode.RET);                         // @8

        using var engine = CreateEngine(legacyRet: true);
        engine.LoadScript(caller.ToArray());
        engine.LoadScript(callee.ToArray(), rvcount: 1);

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsNotNull(engine.UncaughtException);
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.IsTrue(engine.ReferenceCounter.Count > engine.Limits.MaxStackSize);
    }
}
