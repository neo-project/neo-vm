// Copyright (C) 2015-2026 The Neo Project.
//
// UT_TemporaryAllocations.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Neo.VM;
using Org.BouncyCastle.Crypto.Digests;
using System;
using System.Security.Cryptography;

namespace Neo.Test;

[TestClass]
public class UT_TemporaryAllocations
{
    [TestMethod]
    [DataRow(-129, OpCode.CALL_L, "7FFFFFFF")]
    [DataRow(-128, OpCode.CALL, "80")]
    [DataRow(127, OpCode.CALL, "7F")]
    [DataRow(128, OpCode.CALL_L, "80000000")]
    [DataRow(int.MinValue, OpCode.CALL_L, "00000080")]
    [DataRow(int.MaxValue, OpCode.CALL_L, "FFFFFF7F")]
    public void TestCallEncoding(int offset, OpCode opcode, string operand)
    {
        using ScriptBuilder builder = new();
        Assert.AreSame(builder, builder.EmitCall(offset));
        Assert.AreEqual($"{(byte)opcode:X2}{operand}", Convert.ToHexString(builder.ToArray()));
    }

    [TestMethod]
    [DataRow(OpCode.JMP, -129, OpCode.JMP_L, "7FFFFFFF")]
    [DataRow(OpCode.JMP, -128, OpCode.JMP, "80")]
    [DataRow(OpCode.JMPIF, 127, OpCode.JMPIF, "7F")]
    [DataRow(OpCode.JMPIF, 128, OpCode.JMPIF_L, "80000000")]
    [DataRow(OpCode.JMPLE_L, -1, OpCode.JMPLE_L, "FFFFFFFF")]
    public void TestJumpEncoding(OpCode opcode, int offset, OpCode expectedOpcode, string operand)
    {
        using ScriptBuilder builder = new();
        Assert.AreSame(builder, builder.EmitJump(opcode, offset));
        Assert.AreEqual($"{(byte)expectedOpcode:X2}{operand}", Convert.ToHexString(builder.ToArray()));
    }

    [TestMethod]
    public void TestSysCallEncoding()
    {
        using ScriptBuilder builder = new();
        Assert.AreSame(builder, builder.EmitSysCall(0xFEDCBA98));
        Assert.AreSequenceEqual(new byte[] { (byte)OpCode.SYSCALL, 0x98, 0xBA, 0xDC, 0xFE }, builder.ToArray());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(31)]
    [DataRow(32)]
    [DataRow(4096)]
    public void TestScriptHashMatchesArrayBasedHash160(int size)
    {
        byte[] data = new byte[size];
        new Random(42).NextBytes(data);
        byte[] sha256 = SHA256.HashData(data);
        var digest = new RipeMD160Digest();
        digest.BlockUpdate(sha256);
        byte[] expected = new byte[digest.GetDigestSize()];
        digest.DoFinal(expected, 0);

        Script script = new(data);
        Assert.AreSequenceEqual(expected, script.ScriptHash.ToArray());
        Assert.AreEqual(script.ScriptHash, script.ScriptHash);
    }
}
