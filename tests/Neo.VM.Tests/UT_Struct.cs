// Copyright (C) 2015-2026 The Neo Project.
//
// UT_Struct.cs file belongs to the neo project and is free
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

namespace Neo.Test;

[TestClass]
public class UT_Struct
{
    private readonly Struct @struct;

    public UT_Struct()
    {
        @struct = new Struct { 1 };
        for (int i = 0; i < 20000; i++)
            @struct = new Struct { @struct };
    }

    [TestMethod]
    public void TestClone()
    {
        Struct s1 = new() { 1, new Struct { 2 } };
        var s2 = s1.Clone(ExecutionEngineLimits.Default, out int _);
        s1[0] = 3;
        Assert.AreEqual(1, s2[0]);
        ((Struct)s1[1])[0] = 3;
        Assert.AreEqual(2, ((Struct)s2[1])[0]);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = @struct.Clone(ExecutionEngineLimits.Default, out int _));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(17)]
    public void TestCloneFlatAtLimit(int fields)
    {
        Struct source = new();
        for (int i = 0; i < fields; i++)
            source.Add(i);
        var limits = ExecutionEngineLimits.Default with { MaxStackSize = (uint)fields + 1 };

        var clone = source.Clone(limits, out int count);

        Assert.AreNotSame(source, clone);
        Assert.AreEqual(fields + 1, count);
        Assert.HasCount(fields, clone);
        for (int i = 0; i < fields; i++)
            Assert.AreSame(source[i], clone[i]);
        source.Add(StackItem.Null);
        Assert.HasCount(fields, clone);
        Assert.ThrowsExactly<InvalidOperationException>(() => source.Clone(limits, out _));
    }

    [TestMethod]
    public void TestCloneRepeatedNestedStructs()
    {
        var array = new Neo.VM.Types.Array { 1 };
        Struct child = new() { 2, new Struct { 3 } };
        Struct source = new() { child, array, child };
        var limits = ExecutionEngineLimits.Default with { MaxStackSize = 10 };

        var clone = source.Clone(limits, out int count);

        Assert.AreEqual(10, count);
        Assert.AreSame(array, clone[1]);
        var first = (Struct)clone[0];
        var last = (Struct)clone[2];
        Assert.AreNotSame(child, first);
        Assert.AreNotSame(first, last);
        ((Struct)first[1])[0] = 4;
        Assert.AreEqual(3, ((Struct)child[1])[0]);
        Assert.AreEqual(3, ((Struct)last[1])[0]);
        Assert.ThrowsExactly<InvalidOperationException>(() => source.Clone(limits with { MaxStackSize = 9 }, out _));
    }

    [TestMethod]
    public void TestEquals()
    {
        Struct s1 = new() { 1, new Struct { 2 } };
        Struct s2 = new() { 1, new Struct { 2 } };
        Assert.IsTrue(s1.Equals(s2, ExecutionEngineLimits.Default));
        Struct s3 = new() { 1, new Struct { 3 } };
        Assert.IsFalse(s1.Equals(s3, ExecutionEngineLimits.Default));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = @struct.Equals(@struct.Clone(ExecutionEngineLimits.Default, out int _), ExecutionEngineLimits.Default));
    }

    [TestMethod]
    public void TestEqualsDos()
    {
        var payloadStr = new string('h', 65535);
        Struct s1 = new();
        Struct s2 = new();
        for (int i = 0; i < 2; i++)
        {
            s1.Add(payloadStr);
            s2.Add(payloadStr);
        }
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = s1.Equals(s2, ExecutionEngineLimits.Default));

        for (int i = 0; i < 1000; i++)
        {
            s1.Add(payloadStr);
            s2.Add(payloadStr);
        }
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = s1.Equals(s2, ExecutionEngineLimits.Default));
    }
}
