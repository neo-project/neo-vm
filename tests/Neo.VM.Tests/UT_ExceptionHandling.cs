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
    private static ExecutionEngineLimits WithTracking() =>
        ExecutionEngineLimits.Default with { EnablePendingExceptionRefTracking = true };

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

        using var engine = new TestEngine(new ReferenceCounter(), WithTracking());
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

    /// <summary>
    /// try { try { throw } finally { } } catch { }: the rethrow of ENDFINALLY removes the
    /// pending reference before the exception enters the outer catch block.
    /// </summary>
    [TestMethod]
    public void FinallyRethrowRemovesPendingReferenceBeforeCatch()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 13, 10 });   // @0: outer catch @13, finally @10
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });     // @3: inner, no catch, finally @8
        script.Emit(OpCode.PUSH0);                        // @6
        script.Emit(OpCode.THROW);                        // @7: enter the inner finally with the pending exception
        script.Emit(OpCode.NOP);                          // @8: inner finally body
        script.Emit(OpCode.ENDFINALLY);                   // @9: rethrow into the outer catch
        script.Emit(OpCode.PUSH1);                        // @10: outer finally body (not executed on this path)
        script.Emit(OpCode.ENDFINALLY);                   // @11
        script.Emit(OpCode.RET);                          // @12 (padding)
        script.Emit(OpCode.DROP);                         // @13: outer catch body (the exception is pushed)
        script.Emit(OpCode.RET);                          // @14

        using var engine = new TestEngine(new ReferenceCounter(), WithTracking());
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY outer
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY inner
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> inner finally
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // pending reference held by the inner context
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // NOP (inner finally body)
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // ENDFINALLY -> rethrow -> outer catch
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // pending reference removed, item pushed to the catch stack
        Assert.AreEqual(13, engine.CurrentContext!.InstructionPointer);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // DROP
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, debugger.StepInto());           // RET
    }

    /// <summary>
    /// With the legacy behavior (tracking disabled), a pending exception is not referenced
    /// by the exception handling context.
    /// </summary>
    [TestMethod]
    public void LegacyBehaviorDoesNotReferencePendingException()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 13, 10 });   // @0: outer catch @13, finally @10
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });     // @3: inner, no catch, finally @8
        script.Emit(OpCode.PUSH0);                        // @6
        script.Emit(OpCode.THROW);                        // @7: enter the inner finally with the pending exception
        script.Emit(OpCode.NOP);                          // @8: inner finally body
        script.Emit(OpCode.ENDFINALLY);                   // @9: rethrow into the outer catch
        script.Emit(OpCode.PUSH1);                        // @10: outer finally body (not executed on this path)
        script.Emit(OpCode.ENDFINALLY);                   // @11
        script.Emit(OpCode.RET);                          // @12 (padding)
        script.Emit(OpCode.DROP);                         // @13: outer catch body (the exception is pushed)
        script.Emit(OpCode.RET);                          // @14

        using var engine = new TestEngine(new ReferenceCounter(), ExecutionEngineLimits.Default);
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY outer
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY inner
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> inner finally
        Assert.AreEqual(0, engine.ReferenceCounter.Count);             // legacy: no reference while pending
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // NOP (inner finally body)
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // ENDFINALLY -> rethrow -> outer catch
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // the exception is pushed to the catch stack
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // DROP
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, debugger.StepInto());           // RET
    }

    /// <summary>
    /// A frame returning from inside a finally block unloads the pending exception reference.
    /// </summary>
    [TestMethod]
    public void ContextUnloadRemovesPendingExceptionReference()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 7 });     // @0: no catch, finally @7
        script.Emit(OpCode.PUSH0);                        // @3
        script.Emit(OpCode.THROW);                        // @4: enter finally with pending exception
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });     // @5: unreachable
        script.Emit(OpCode.PUSH1);                        // @7: finally body
        script.Emit(OpCode.RET);                          // @8: return while the exception is pending

        using var engine = new TestEngine(new ReferenceCounter(), WithTracking());
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> finally
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH1
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.HALT, debugger.StepInto());           // RET unloads the context
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // only the result item remains
    }

    /// <summary>
    /// An exception item that is also referenced elsewhere (a static slot here) is not
    /// double-counted: the context reference is removed again when ENDFINALLY rethrows.
    /// </summary>
    [TestMethod]
    public void SharedExceptionReferenceIsReleasedOnRethrow()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.INITSSLOT, new byte[] { 1 });  // @0
        script.Emit(OpCode.TRY, new byte[] { 0, 11 });    // @2: no catch, finally @13
        script.Emit(OpCode.PUSH0);                        // @5
        script.Emit(OpCode.STSFLD0);                      // @6: slot holds the item
        script.Emit(OpCode.LDSFLD0);                      // @7: stack holds it too
        script.Emit(OpCode.THROW);                        // @8: pop, enter finally
        script.Emit(OpCode.ENDTRY, new byte[] { 2 });     // @9: unreachable
        script.Emit(OpCode.NOP);                          // @11
        script.Emit(OpCode.NOP);                          // @12
        script.Emit(OpCode.ENDFINALLY);                   // @13: rethrow unhandled

        using var engine = new TestEngine(new ReferenceCounter(), WithTracking());
        Debugger debugger = new(engine);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // INITSSLOT
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // TRY
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // PUSH0
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // STSFLD0
        Assert.AreEqual(1, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // LDSFLD0
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(VMState.BREAK, debugger.StepInto());           // THROW -> finally
        Assert.AreEqual(2, engine.ReferenceCounter.Count);             // slot + pending context reference
        Assert.AreEqual(VMState.FAULT, debugger.StepInto());           // ENDFINALLY -> rethrow unhandled
        Assert.AreEqual(1, engine.ReferenceCounter.Count);             // only the slot remains
    }

    /// <summary>
    /// ENDFINALLY without an entered finally block faults instead of jumping to an
    /// undefined end pointer.
    /// </summary>
    [TestMethod]
    public void EndFinallyWithoutEnteredFinallyFaults()
    {
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 2, 0 });     // @0: catch @2, no finally
        script.Emit(OpCode.NOP);                          // @2: catch body - never entered, ENDFINALLY is invalid here
        script.Emit(OpCode.ENDFINALLY);                   // @3

        using var engine = new TestEngine(new ReferenceCounter(), WithTracking());
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.FAULT, engine.Execute());
    }
}
