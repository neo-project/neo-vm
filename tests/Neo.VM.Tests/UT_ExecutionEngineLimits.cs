// Copyright (C) 2015-2026 The Neo Project.
//
// UT_ExecutionEngineLimits.cs file belongs to the neo project and is free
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

namespace Neo.VM.Tests;

[TestClass]
public class UT_ExecutionEngineLimits
{
    [TestMethod]
    public void TestCustomInvocationStackLimit()
    {
        var limits = ExecutionEngineLimits.Default with { MaxInvocationStackSize = 2 };
        using var engine = new ExecutionEngine(null, limits);
        Assert.AreSame(limits, engine.Limits);

        var context = engine.LoadScript(new byte[] { (byte)OpCode.RET });
        engine.LoadContext(context.Clone());
        Assert.ThrowsExactly<InvalidOperationException>(() => engine.LoadContext(context.Clone()));
        Assert.HasCount(2, engine.InvocationStack);
    }

    [TestMethod]
    public void TestDefaultInvocationStackLimit()
    {
        using var engine = new ExecutionEngine();
        Assert.AreEqual(128u, engine.Limits.MaxInvocationStackSize);

        var context = engine.LoadScript(new byte[] { (byte)OpCode.RET });
        for (int i = 1; i < 128; i++)
            engine.LoadContext(context.Clone());
        Assert.HasCount(128, engine.InvocationStack);
        Assert.ThrowsExactly<InvalidOperationException>(() => engine.LoadContext(context.Clone()));
    }

    [TestMethod]
    public void TestZeroTryNestingDepthRejectsFirstTry()
    {
        var limits = ExecutionEngineLimits.Default with { MaxTryNestingDepth = 0 };
        using var engine = new TestEngine(new ReferenceCounter(limits), limits);
        using var script = new ScriptBuilder();
        script.Emit(OpCode.TRY, new byte[] { 3, 0 });
        script.Emit(OpCode.RET);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.AreEqual("MaxTryNestingDepth exceed.", engine.FaultException.Message);
        Assert.IsNull(engine.CurrentContext!.TryStack);
    }

    [TestMethod]
    public void TestOneTryNestingDepthAllowsOneTry()
    {
        var limits = ExecutionEngineLimits.Default with { MaxTryNestingDepth = 1 };
        using var engine = new TestEngine(new ReferenceCounter(limits), limits);
        using var script = new ScriptBuilder();
        script.Emit(OpCode.TRY, new byte[] { 6, 0 });
        script.Emit(OpCode.TRY, new byte[] { 3, 0 });
        script.Emit(OpCode.RET);
        engine.LoadScript(script.ToArray());

        Assert.AreEqual(VMState.FAULT, engine.Execute());
        Assert.AreEqual("MaxTryNestingDepth exceed.", engine.FaultException.Message);
        Assert.HasCount(1, engine.CurrentContext!.TryStack!);
    }

    [TestMethod]
    public void TestCustomMaxStackSizeIsEnforced()
    {
        var limits = ExecutionEngineLimits.Default with { MaxStackSize = 1 };
        using var engine = new ExecutionEngine(null, limits);

        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { 0, 5 });
        script.Emit(OpCode.PUSH0);
        script.Emit(OpCode.THROW);
        script.Emit(OpCode.PUSH1);
        script.Emit(OpCode.RET);

        engine.LoadScript(script.ToArray());

        // The pending exception takes the only allowed reference, so PUSH1 exceeds the limit.
        Assert.AreEqual(VMState.FAULT, engine.Execute());
    }

    [TestMethod]
    public void TestCustomMaxStackSizeLimit()
    {
        var strictLimits = ExecutionEngineLimits.Default with { MaxStackSize = 3 };
        var customJumpTable = new JumpTable();

        // Boundary: 3 primitive items fit within MaxStackSize = 3, and custom JumpTable is preserved.
        using (var okEngine = new ExecutionEngine(customJumpTable, strictLimits))
        {
            Assert.AreSame(customJumpTable, okEngine.JumpTable);
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.PUSH1);
            sb.Emit(OpCode.PUSH1);
            sb.Emit(OpCode.PUSH1);
            okEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.HALT, okEngine.Execute());
            Assert.HasCount(3, okEngine.ResultStack);
        }

        // Exceeding custom MaxStackSize = 3 via primitives must FAULT (not use default 2048).
        using (var faultEngine = new ExecutionEngine(null, strictLimits))
        {
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.PUSH1);
            sb.Emit(OpCode.PUSH1);
            sb.Emit(OpCode.PUSH1);
            sb.Emit(OpCode.PUSH1);
            faultEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, faultEngine.Execute());
            Assert.AreEqual(4, faultEngine.ReferenceCounter.Count);
        }

        // Compound allocation boundary: 1 array + 2 elements = 3 HALTs; 1 array + 3 elements = 4 FAULTs.
        using (var compoundOkEngine = new ExecutionEngine(null, strictLimits))
        {
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.PUSH2);
            sb.Emit(OpCode.NEWARRAY);
            compoundOkEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.HALT, compoundOkEngine.Execute());
            Assert.AreEqual(3, compoundOkEngine.ReferenceCounter.Count);
        }
        using (var compoundEngine = new ExecutionEngine(null, strictLimits))
        {
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.PUSH3);
            sb.Emit(OpCode.NEWARRAY);
            compoundEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, compoundEngine.Execute());
            Assert.AreEqual(4, compoundEngine.ReferenceCounter.Count);
        }

        // Static slots boundary: INITSSLOT 3 allocates 3 refs and HALTs; INITSSLOT 4 FAULTs.
        using (var slotOkEngine = new ExecutionEngine(null, strictLimits))
        {
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.INITSSLOT, new byte[] { 3 });
            slotOkEngine.LoadScript(sb.ToArray());
            slotOkEngine.ExecuteNext();
            Assert.AreEqual(3, slotOkEngine.ReferenceCounter.Count);
            Assert.AreEqual(VMState.HALT, slotOkEngine.Execute());
        }
        using (var slotEngine = new ExecutionEngine(null, strictLimits))
        {
            using var sb = new ScriptBuilder();
            sb.Emit(OpCode.INITSSLOT, new byte[] { 4 });
            slotEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, slotEngine.Execute());
            Assert.AreEqual(4, slotEngine.ReferenceCounter.Count);
        }

        // Edge boundary: MaxStackSize = 0 allows RET (0 items) and FAULTs on first push.
        var zeroLimits = ExecutionEngineLimits.Default with { MaxStackSize = 0 };
        using (var zeroOkEngine = new ExecutionEngine(null, zeroLimits))
        {
            zeroOkEngine.LoadScript(new byte[] { (byte)OpCode.RET });
            Assert.AreEqual(VMState.HALT, zeroOkEngine.Execute());
        }
        using (var zeroFaultEngine = new ExecutionEngine(null, zeroLimits))
        {
            zeroFaultEngine.LoadScript(new byte[] { (byte)OpCode.PUSH1 });
            Assert.AreEqual(VMState.FAULT, zeroFaultEngine.Execute());
        }

        // Raising MaxStackSize above default (2048 -> 2050) allows 2050 items to HALT and FAULTs at 2051.
        var expandedLimits = ExecutionEngineLimits.Default with { MaxStackSize = 2050 };
        using (var expandedOkEngine = new ExecutionEngine(null, expandedLimits))
        {
            using var sb = new ScriptBuilder();
            for (int i = 0; i < 2050; i++)
                sb.Emit(OpCode.PUSH1);
            expandedOkEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.HALT, expandedOkEngine.Execute());
            Assert.HasCount(2050, expandedOkEngine.ResultStack);
        }
        using (var expandedFaultEngine = new ExecutionEngine(null, expandedLimits))
        {
            using var sb = new ScriptBuilder();
            for (int i = 0; i < 2051; i++)
                sb.Emit(OpCode.PUSH1);
            expandedFaultEngine.LoadScript(sb.ToArray());
            Assert.AreEqual(VMState.FAULT, expandedFaultEngine.Execute());
            Assert.AreEqual(2051, expandedFaultEngine.ReferenceCounter.Count);
        }
    }
}
