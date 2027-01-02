// Copyright (C) 2015-2027 The Neo Project.
//
// UT_Script.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Neo.VM;
using Neo.VM.Types;
using System;
using System.Text;

namespace Neo.Test;

[TestClass]
public class UT_Script
{
    [TestMethod]
    public void OnlyListedOpcodesShareInstructionsAcrossScripts()
    {
        ReadOnlySpan<OpCode> shared =
        [
            OpCode.PUSHT, OpCode.PUSHF, OpCode.PUSHNULL, OpCode.PUSHM1, OpCode.PUSH0, OpCode.PUSH1, OpCode.PUSH2,
            OpCode.PUSH3, OpCode.PUSH4, OpCode.PUSH5, OpCode.PUSH6, OpCode.PUSH7, OpCode.PUSH8, OpCode.PUSH9,
            OpCode.PUSH10, OpCode.PUSH11, OpCode.PUSH12, OpCode.PUSH13, OpCode.PUSH14, OpCode.PUSH15,
            OpCode.PUSH16, OpCode.NOP, OpCode.CALLA, OpCode.ABORT, OpCode.ASSERT, OpCode.THROW, OpCode.ENDFINALLY,
            OpCode.RET, OpCode.DEPTH, OpCode.DROP, OpCode.NIP, OpCode.XDROP, OpCode.CLEAR, OpCode.DUP,
            OpCode.OVER, OpCode.PICK, OpCode.TUCK, OpCode.SWAP, OpCode.ROT, OpCode.ROLL, OpCode.REVERSE3,
            OpCode.REVERSE4, OpCode.REVERSEN, OpCode.LDSFLD0, OpCode.LDSFLD1, OpCode.LDSFLD2, OpCode.LDSFLD3,
            OpCode.LDSFLD4, OpCode.LDSFLD5, OpCode.LDSFLD6, OpCode.STSFLD0, OpCode.STSFLD1, OpCode.STSFLD2,
            OpCode.STSFLD3, OpCode.STSFLD4, OpCode.STSFLD5, OpCode.STSFLD6, OpCode.LDLOC0, OpCode.LDLOC1,
            OpCode.LDLOC2, OpCode.LDLOC3, OpCode.LDLOC4, OpCode.LDLOC5, OpCode.LDLOC6, OpCode.STLOC0,
            OpCode.STLOC1, OpCode.STLOC2, OpCode.STLOC3, OpCode.STLOC4, OpCode.STLOC5, OpCode.STLOC6,
            OpCode.LDARG0, OpCode.LDARG1, OpCode.LDARG2, OpCode.LDARG3, OpCode.LDARG4, OpCode.LDARG5,
            OpCode.LDARG6, OpCode.STARG0, OpCode.STARG1, OpCode.STARG2, OpCode.STARG3, OpCode.STARG4,
            OpCode.STARG5, OpCode.STARG6, OpCode.NEWBUFFER, OpCode.MEMCPY, OpCode.CAT, OpCode.SUBSTR, OpCode.LEFT,
            OpCode.RIGHT, OpCode.INVERT, OpCode.AND, OpCode.OR, OpCode.XOR, OpCode.EQUAL, OpCode.NOTEQUAL,
            OpCode.SIGN, OpCode.ABS, OpCode.NEGATE, OpCode.INC, OpCode.DEC, OpCode.ADD, OpCode.SUB, OpCode.MUL,
            OpCode.DIV, OpCode.MOD, OpCode.POW, OpCode.SQRT, OpCode.MODMUL, OpCode.MODPOW, OpCode.SHL, OpCode.SHR,
            OpCode.NOT, OpCode.BOOLAND, OpCode.BOOLOR, OpCode.NZ, OpCode.NUMEQUAL, OpCode.NUMNOTEQUAL, OpCode.LT,
            OpCode.LE, OpCode.GT, OpCode.GE, OpCode.MIN, OpCode.MAX, OpCode.WITHIN, OpCode.PACKMAP,
            OpCode.PACKSTRUCT, OpCode.PACK, OpCode.UNPACK, OpCode.NEWARRAY0, OpCode.NEWARRAY, OpCode.NEWSTRUCT0,
            OpCode.NEWSTRUCT, OpCode.NEWMAP, OpCode.SIZE, OpCode.HASKEY, OpCode.KEYS, OpCode.VALUES,
            OpCode.PICKITEM, OpCode.APPEND, OpCode.SETITEM, OpCode.REVERSEITEMS, OpCode.REMOVE, OpCode.CLEARITEMS,
            OpCode.POPITEM, OpCode.ISNULL, OpCode.ABORTMSG, OpCode.ASSERTMSG
        ];

        // Leave room for PUSHINT256 and use zero lengths for prefixed operands.
        var bytes = new byte[33];
        for (int i = 0; i <= byte.MaxValue; i++)
        {
            bytes[0] = (byte)i;
            var opcode = (OpCode)i;
            var first = new Script(bytes);
            if (!Enum.IsDefined(opcode))
            {
                Assert.ThrowsExactly<BadScriptException>(() => first.GetInstruction(0));
                continue;
            }

            var instruction = first.GetInstruction(0);
            var other = new Script(bytes).GetInstruction(0);
            Assert.AreEqual(opcode, instruction.OpCode);
            Assert.AreEqual(shared.Contains(opcode), ReferenceEquals(instruction, other), opcode.ToString());
        }
    }

    [TestMethod]
    public void OperandlessInstructionsAreSharedAcrossScripts()
    {
        var first = new Script(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.PUSH1, (byte)OpCode.RET }, true);
        var second = new Script(new byte[] { (byte)OpCode.PUSH1 });
        Assert.AreSame(first.GetInstruction(0), first.GetInstruction(1));
        Assert.AreSame(first.GetInstruction(0), second.GetInstruction(0));
        Assert.AreSame(Instruction.RET, first.GetInstruction(2));
    }

    [TestMethod]
    public void InstructionsWithOperandsKeepTheirOwnData()
    {
        var script = new Script(new byte[] { (byte)OpCode.PUSHINT8, 1, (byte)OpCode.PUSHINT8, 2,
            (byte)OpCode.PUSHDATA1, 0, (byte)OpCode.PUSHDATA1, 1, 3 });
        Assert.AreEqual((byte)1, script.GetInstruction(0).TokenU8);
        Assert.AreEqual((byte)2, script.GetInstruction(2).TokenU8);
        Assert.IsTrue(script.GetInstruction(4).Operand.IsEmpty);
        Assert.AreEqual((byte)3, script.GetInstruction(6).TokenU8);
        Assert.ThrowsExactly<BadScriptException>(() => new Script(new byte[] { (byte)OpCode.PUSHDATA1 }).GetInstruction(0));
    }

    [TestMethod]
    public void ScriptHashIsCachedHash160()
    {
        var script = new Script(ReadOnlyMemory<byte>.Empty);
        Assert.AreEqual("B472A266D0BD89C13706A4132CCFB16F7C3B9FCB", Convert.ToHexString(script.ScriptHash.Span));
        Assert.AreEqual(script.ScriptHash, script.ScriptHash);
    }

    [TestMethod]
    public void ScriptEqualityUsesHash()
    {
        var first = new Script(new byte[] { (byte)OpCode.RET });
        var same = new Script(new byte[] { (byte)OpCode.RET });
        var different = new Script(new byte[] { (byte)OpCode.NOP });
        Script missing = null;

        Assert.IsTrue(first == same);
        Assert.IsFalse(first != same);
        Assert.IsTrue(first.Equals(same));
        Assert.AreEqual(first.GetHashCode(), same.GetHashCode());
        Assert.IsTrue(first != different);
        Assert.IsFalse(first == different);
        Assert.IsTrue(first != missing);
        Assert.IsFalse(missing == first);
        Assert.IsTrue(missing == null);
    }

    [TestMethod]
    public void PointersCompareByScriptHash()
    {
        var first = new Script(new byte[] { (byte)OpCode.RET });
        var same = new Script(new byte[] { (byte)OpCode.RET });
        var different = new Script(new byte[] { (byte)OpCode.NOP });
        var pointer = new Pointer(first, 0);
        var matching = new Pointer(same, 0);

        Assert.IsTrue(pointer.Equals(matching));
        Assert.AreEqual(pointer.GetHashCode(), matching.GetHashCode());
        Assert.IsFalse(pointer.Equals(new Pointer(different, 0)));
        Assert.IsFalse(pointer.Equals(new Pointer(same, 1)));
    }

    [TestMethod]
    [DataRow(OpCode.PUSHA)]
    [DataRow(OpCode.JMP_L)]
    [DataRow(OpCode.JMPIF_L)]
    [DataRow(OpCode.JMPIFNOT_L)]
    [DataRow(OpCode.JMPEQ_L)]
    [DataRow(OpCode.JMPNE_L)]
    [DataRow(OpCode.JMPGT_L)]
    [DataRow(OpCode.JMPGE_L)]
    [DataRow(OpCode.JMPLT_L)]
    [DataRow(OpCode.JMPLE_L)]
    [DataRow(OpCode.CALL_L)]
    [DataRow(OpCode.ENDTRY_L)]
    [DataRow(OpCode.TRY_L)]
    public void StrictModeRejectsInvalidLongTargets(OpCode opcode)
    {
        foreach (int offset in new[] { int.MaxValue, int.MinValue, -2, 2, 100 })
        {
            byte[] bytes = new byte[opcode == OpCode.TRY_L ? 10 : 6];
            bytes[0] = (byte)OpCode.NOP;
            bytes[1] = (byte)opcode;
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), offset);
            Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(bytes, true));
            if (opcode == OpCode.TRY_L)
            {
                // Validate the finally offset independently of the catch offset.
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), 0);
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(6), offset);
                Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(bytes, true));
            }
        }
    }

    [TestMethod]
    public void StrictModeAcceptsValidRelativeTargets()
    {
        byte[] bytes = [(byte)OpCode.NOP, (byte)OpCode.JMP_L, 0xFF, 0xFF, 0xFF, 0xFF];
        _ = new Script(bytes, true);
        bytes = [(byte)OpCode.TRY_L, 9, 0, 0, 0, 10, 0, 0, 0, (byte)OpCode.NOP, (byte)OpCode.RET];
        _ = new Script(bytes, true);
    }

    [TestMethod]
    public void TestConversion()
    {
        byte[] rawScript;
        using (var builder = new ScriptBuilder())
        {
            builder.Emit(OpCode.PUSH0);
            builder.Emit(OpCode.CALL, new byte[] { 0x00, 0x01 });
            builder.EmitSysCall(123);

            rawScript = builder.ToArray();
        }

        var script = new Script(rawScript);

        ReadOnlyMemory<byte> scriptConversion = script;
        Assert.AreEqual(rawScript, scriptConversion);

        ByteString byteString = script;
        CollectionAssert.AreEqual(rawScript, byteString.GetSpan().ToArray());

        StackItem[] stackItems = new StackItem[] { script };
        Assert.IsInstanceOfType<ByteString>(stackItems[0]);
        CollectionAssert.AreEqual(rawScript, stackItems[0].GetSpan().ToArray());
    }

    [TestMethod]
    public void TestStrictMode()
    {
        var rawScript = new byte[] { (byte)OpCode.PUSH0, 0xFF };
        Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(rawScript, true));

        var script = new Script(rawScript, false);
        Assert.AreEqual(2, script.Length);

        rawScript = new byte[] { (byte)OpCode.PUSHDATA1 };
        Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(rawScript, true));

        rawScript = new byte[] { (byte)OpCode.PUSHDATA2 };
        Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(rawScript, true));

        rawScript = new byte[] { (byte)OpCode.PUSHDATA4 };
        Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(rawScript, true));
    }

    [TestMethod]
    public void PushData4LengthOverflowThrowsBadScriptException()
    {
        foreach (int operandSize in new[] { int.MaxValue - 4, int.MaxValue })
        {
            byte[] bytes = new byte[5];
            bytes[0] = (byte)OpCode.PUSHDATA4;
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(1), operandSize);

            Assert.ThrowsExactly<BadScriptException>(() => _ = new Script(bytes, true));
            Assert.ThrowsExactly<BadScriptException>(() => new Script(bytes).GetInstruction(0));
        }
    }

    [TestMethod]
    public void TestIsStrictMode()
    {
        byte[] rawScript = [(byte)OpCode.RET];

        Assert.IsFalse(Script.Empty.IsStrictMode);
        Assert.IsFalse(new Script(rawScript).IsStrictMode);
        Assert.IsFalse(new Script(rawScript, false).IsStrictMode);
        Assert.IsTrue(new Script(rawScript, true).IsStrictMode);
    }

    [TestMethod]
    public void TestSequenceEqual()
    {
        var script = new Script(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.RET });
        Assert.IsTrue(script.SequenceEqual(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.RET }));
        Assert.IsFalse(script.SequenceEqual(new byte[] { (byte)OpCode.PUSH1 }));
        Assert.IsFalse(script.SequenceEqual(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.NOP }));
        Assert.IsTrue(Script.Empty.SequenceEqual(ReadOnlySpan<byte>.Empty));
        Assert.IsTrue(script.SequenceEqual(new Script(new byte[] { (byte)OpCode.PUSH1, (byte)OpCode.RET })));
        Assert.IsFalse(script.SequenceEqual(new Script(new byte[] { (byte)OpCode.PUSH1 })));
    }

    [TestMethod]
    public void TestParse()
    {
        Script script;

        using (var builder = new ScriptBuilder())
        {
            builder.Emit(OpCode.PUSH0);
            builder.Emit(OpCode.CALL_L, new byte[] { 0x00, 0x01, 0x00, 0x00 });
            builder.EmitSysCall(123);

            script = new Script(builder.ToArray());
        }

        Assert.AreEqual(11, script.Length);

        var ins = script.GetInstruction(0);

        Assert.AreEqual(OpCode.PUSH0, ins.OpCode);
        Assert.IsTrue(ins.Operand.IsEmpty);
        Assert.AreEqual(1, ins.Size);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => { var x = ins.TokenI16; });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => { var x = ins.TokenU32; });

        ins = script.GetInstruction(1);

        Assert.AreEqual(OpCode.CALL_L, ins.OpCode);
        CollectionAssert.AreEqual(new byte[] { 0x00, 0x01, 0x00, 0x00 }, ins.Operand.ToArray());
        Assert.AreEqual(5, ins.Size);
        Assert.AreEqual(256, ins.TokenI32);
        Assert.AreEqual(Encoding.ASCII.GetString(new byte[] { 0x00, 0x01, 0x00, 0x00 }), ins.TokenString);

        ins = script.GetInstruction(6);

        Assert.AreEqual(OpCode.SYSCALL, ins.OpCode);
        CollectionAssert.AreEqual(new byte[] { 123, 0x00, 0x00, 0x00 }, ins.Operand.ToArray());
        Assert.AreEqual(5, ins.Size);
        Assert.AreEqual(123, ins.TokenI16);
        Assert.AreEqual(Encoding.ASCII.GetString(new byte[] { 123, 0x00, 0x00, 0x00 }), ins.TokenString);
        Assert.AreEqual(123U, ins.TokenU32);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = script.GetInstruction(100));
    }
}
