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
}
