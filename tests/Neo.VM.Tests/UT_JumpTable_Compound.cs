// Copyright (C) 2015-2026 The Neo Project.
//
// UT_JumpTable_Compound.cs file belongs to the neo project and is free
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
using Neo.VM.Types;
using System;

namespace Neo.Test;

[TestClass]
public class UT_JumpTable_Compound
{
    [TestMethod]
    [DataRow(0x3FFFFFFF)]
    [DataRow(0x40000000)]
    [DataRow(int.MaxValue)]
    [DataRow(-1)]
    [DataRow(int.MinValue)]
    public void TestPackMapInvalidInt32SizesRejectedBeforeMutation(int invalidSize)
    {
        using var engine = new TestEngine();
        using var sb = new ScriptBuilder();
        // Push duplicate keys (1 -> 10, 1 -> 20) so any premature loop iteration would mutate ReferenceCounter.
        sb.EmitPush(10);
        sb.EmitPush(1);
        sb.EmitPush(20);
        sb.EmitPush(1);
        sb.EmitPush(invalidSize);
        sb.Emit(OpCode.PACKMAP);
        engine.LoadScript(sb.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.HasCount(4, engine.CurrentContext!.EvaluationStack);
        Assert.AreEqual(4, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.Length);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta);
    }

    [TestMethod]
    public void TestPackMapOverflowBoundsCheckPrecedesKeyTypeValidation()
    {
        using var engine = new TestEngine();
        using var sb = new ScriptBuilder();
        // Non-PrimitiveType key on top of stack: if loop were entered before bounds check, PopNoRef<PrimitiveType> would throw InvalidCastException.
        sb.EmitPush(10);
        sb.Emit(OpCode.NEWARRAY0);
        sb.EmitPush(0x40000000);
        sb.Emit(OpCode.PACKMAP);
        engine.LoadScript(sb.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.HasCount(2, engine.CurrentContext!.EvaluationStack);
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.Length);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta);
    }

    [TestMethod]
    [DataRow(0x40000000)]
    [DataRow(int.MaxValue)]
    public void TestPackMapOverflowInsideTryCatchRemainsUncatchableFault(int overflowingSize)
    {
        using var tryBody = new ScriptBuilder();
        tryBody.EmitPush(10);
        tryBody.EmitPush(1);
        tryBody.EmitPush(overflowingSize);
        tryBody.Emit(OpCode.PACKMAP);
        var tryBodyBytes = tryBody.ToArray();

        // TRY (3 bytes) + tryBodyBytes + ENDTRY (2 bytes) -> catch block (DROP, PUSH1, RET) -> RET
        var catchOffset = checked((byte)(3 + tryBodyBytes.Length + 2));
        using var sb = new ScriptBuilder();
        sb.Emit(OpCode.TRY, new byte[] { catchOffset, 0 });
        sb.EmitRaw(tryBodyBytes);
        sb.Emit(OpCode.ENDTRY, new byte[] { 5 });
        sb.Emit(OpCode.DROP);
        sb.Emit(OpCode.PUSH1);
        sb.Emit(OpCode.RET);
        sb.Emit(OpCode.RET);

        using var engine = new TestEngine();
        engine.LoadScript(sb.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<InvalidOperationException>(engine.FaultException);
        Assert.HasCount(1, engine.CurrentContext!.TryStack!);
        Assert.IsEmpty(engine.ResultStack);
        Assert.HasCount(2, engine.CurrentContext.EvaluationStack);
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
        Assert.AreEqual(0, engine.LastRunStats.Length);
        Assert.AreEqual(0, engine.LastRunStats.RefsDelta);
    }

    [TestMethod]
    [DataRow((long)int.MaxValue + 1)]
    [DataRow((long)int.MinValue - 1)]
    public void TestPackMapOutOfInt32RangeSizesFaultWithOverflow(long outOfRangeSize)
    {
        using var engine = new TestEngine();
        using var sb = new ScriptBuilder();
        sb.EmitPush(10);
        sb.EmitPush(1);
        sb.EmitPush(outOfRangeSize);
        sb.Emit(OpCode.PACKMAP);
        engine.LoadScript(sb.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.IsInstanceOfType<OverflowException>(engine.FaultException);
        Assert.HasCount(2, engine.CurrentContext!.EvaluationStack);
        Assert.AreEqual(2, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    public void TestPackMapBoundarySizes()
    {
        // size = 0 on empty stack succeeds
        using (var emptyEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(0);
            sb.Emit(OpCode.PACKMAP);
            emptyEngine.LoadScript(sb.ToArray());
            emptyEngine.ExecuteNext();
            emptyEngine.ExecuteNext();
            Assert.AreEqual(0, emptyEngine.LastRunStats.Length);
            Assert.AreEqual(1, emptyEngine.LastRunStats.RefsDelta);
            Assert.AreEqual(VMState.HALT, emptyEngine.Execute());
            Assert.IsEmpty(emptyEngine.ResultStack.Pop<Map>());
        }

        // size = 1 with 1 item on stack (odd count < 2) fails with InvalidOperationException
        using (var oddInsufficientEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(1);
            sb.EmitPush(1);
            sb.Emit(OpCode.PACKMAP);
            oddInsufficientEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, oddInsufficientEngine.Execute());
            Assert.IsInstanceOfType<InvalidOperationException>(oddInsufficientEngine.FaultException);
            Assert.HasCount(1, oddInsufficientEngine.CurrentContext!.EvaluationStack);
        }

        // size = 2 with 3 items on stack (2 > 3 / 2) fails with InvalidOperationException
        using (var oddTooLargeEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(1);
            sb.EmitPush(2);
            sb.EmitPush(3);
            sb.EmitPush(2);
            sb.Emit(OpCode.PACKMAP);
            oddTooLargeEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, oddTooLargeEngine.Execute());
            Assert.IsInstanceOfType<InvalidOperationException>(oddTooLargeEngine.FaultException);
            Assert.HasCount(3, oddTooLargeEngine.CurrentContext!.EvaluationStack);
        }

        // size = 1 with exact 2 items on stack (1 <= 2 / 2) succeeds
        using (var exactEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(99);
            sb.EmitPush(7);
            sb.EmitPush(1);
            sb.Emit(OpCode.PACKMAP);
            exactEngine.LoadScript(sb.ToArray());
            for (int step = 0; step < 4; step++)
                exactEngine.ExecuteNext();
            Assert.AreEqual(1, exactEngine.LastRunStats.Length);
            Assert.AreEqual(1, exactEngine.LastRunStats.RefsDelta);
            Assert.AreEqual(VMState.HALT, exactEngine.Execute());
            var map = exactEngine.ResultStack.Pop<Map>();
            Assert.HasCount(1, map);
            Assert.AreEqual(99, map[7].GetInteger());
        }

        // size = 1 with 3 items on stack (odd count = 3, 1 <= 3 / 2) succeeds and leaves bottom item intact
        using (var oddValidEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(42);
            sb.EmitPush(99);
            sb.EmitPush(7);
            sb.EmitPush(1);
            sb.Emit(OpCode.PACKMAP);
            oddValidEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.HALT, oddValidEngine.Execute());
            Assert.HasCount(2, oddValidEngine.ResultStack);
            var map = oddValidEngine.ResultStack.Pop<Map>();
            Assert.HasCount(1, map);
            Assert.AreEqual(99, map[7].GetInteger());
            Assert.AreEqual(42, oddValidEngine.ResultStack.Pop().GetInteger());
        }

        // size = 2 with duplicate keys updates RunStats.Length = 2 and RunStats.RefsDelta = 3 (1 size + 2 overwritten refs) cleanly
        using (var duplicateKeyEngine = new TestEngine())
        {
            using var sb = new ScriptBuilder();
            sb.EmitPush(10);
            sb.EmitPush(1);
            sb.EmitPush(20);
            sb.EmitPush(1);
            sb.EmitPush(2);
            sb.Emit(OpCode.PACKMAP);
            duplicateKeyEngine.LoadScript(sb.ToArray());
            for (int step = 0; step < 6; step++)
                duplicateKeyEngine.ExecuteNext();
            Assert.AreEqual(2, duplicateKeyEngine.LastRunStats.Length);
            Assert.AreEqual(3, duplicateKeyEngine.LastRunStats.RefsDelta);
            Assert.AreEqual(3, duplicateKeyEngine.ReferenceCounter.Count);
            Assert.AreEqual(VMState.HALT, duplicateKeyEngine.Execute());
            var map = duplicateKeyEngine.ResultStack.Pop<Map>();
            Assert.HasCount(1, map);
            Assert.AreEqual(10, map[1].GetInteger());
        }
    }
}
