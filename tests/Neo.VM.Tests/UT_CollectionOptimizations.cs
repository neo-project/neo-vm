// Copyright (C) 2015-2027 The Neo Project.
//
// UT_CollectionOptimizations.cs file belongs to the neo project and is free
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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using VMArray = Neo.VM.Types.Array;

namespace Neo.Test;

[TestClass]
public class UT_CollectionOptimizations
{
    [TestMethod]
    [DataRow(OpCode.PACK, 0)]
    [DataRow(OpCode.PACK, 17)]
    [DataRow(OpCode.PACKSTRUCT, 0)]
    [DataRow(OpCode.PACKSTRUCT, 17)]
    public void TestPackCollection(OpCode opcode, int size)
    {
        using var engine = new ExecutionEngine();
        engine.LoadScript(new byte[] { (byte)opcode });
        for (int i = 0; i < size; i++)
            engine.Push(i);
        engine.Push(size);

        RunStats stats = default;
        engine.JumpTable[opcode](engine, engine.CurrentContext!.CurrentInstruction!, ref stats);

        var result = (VMArray)engine.Peek();
        Assert.AreEqual(opcode == OpCode.PACK ? StackItemType.Array : StackItemType.Struct, result.Type);
        Assert.HasCount(size, result);
        for (int i = 0; i < size; i++)
            Assert.AreEqual(size - 1 - i, (int)result[i].GetInteger());
        Assert.AreEqual(size, stats.Length);
        Assert.AreEqual(size + 1, engine.ReferenceCounter.Count);
        engine.Pop();
        Assert.AreEqual(0, engine.ReferenceCounter.Count);
    }

    [TestMethod]
    [DataRow(OpCode.NEWARRAY, StackItemType.Any, 0)]
    [DataRow(OpCode.NEWARRAY, StackItemType.Any, 16)]
    [DataRow(OpCode.NEWSTRUCT, StackItemType.Any, 0)]
    [DataRow(OpCode.NEWSTRUCT, StackItemType.Any, 16)]
    [DataRow(OpCode.NEWARRAY_T, StackItemType.Boolean, 16)]
    [DataRow(OpCode.NEWARRAY_T, StackItemType.Integer, 16)]
    [DataRow(OpCode.NEWARRAY_T, StackItemType.ByteString, 16)]
    [DataRow(OpCode.NEWARRAY_T, StackItemType.Array, 16)]
    public void TestNewCollection(OpCode opcode, StackItemType type, int size)
    {
        using var engine = new ExecutionEngine();
        engine.LoadScript(opcode == OpCode.NEWARRAY_T
            ? new byte[] { (byte)opcode, (byte)type }
            : new byte[] { (byte)opcode });
        engine.Push(size);
        RunStats stats = default;
        engine.JumpTable[opcode](engine, engine.CurrentContext!.CurrentInstruction!, ref stats);
        var result = (VMArray)engine.Peek();
        StackItem expected = type switch
        {
            StackItemType.Boolean => StackItem.False,
            StackItemType.Integer => Integer.Zero,
            StackItemType.ByteString => ByteString.Empty,
            _ => StackItem.Null
        };
        Assert.AreEqual(opcode == OpCode.NEWSTRUCT ? StackItemType.Struct : StackItemType.Array, result.Type);
        Assert.HasCount(size, result);
        foreach (var item in result)
            Assert.AreSame(expected, item);
        Assert.AreEqual(size + 1, engine.ReferenceCounter.Count);
        Assert.AreEqual(size, stats.Length);
        Assert.AreEqual(type, stats.Type);
        Assert.AreEqual(1, result.StackReferences);
        result.Add(Integer.Zero);
        Assert.HasCount(size + 1, result);
    }

    [TestMethod]
    public void TestArrayEnumeration()
    {
        var array = new VMArray { Integer.Zero, StackItem.True };
        using List<StackItem>.Enumerator direct = array.GetEnumerator();
        using var generic = ((IEnumerable<StackItem>)array).GetEnumerator();
        var nonGeneric = ((IEnumerable)array).GetEnumerator();

        for (int i = 0; i < array.Count; i++)
        {
            Assert.IsTrue(direct.MoveNext());
            Assert.IsTrue(generic.MoveNext());
            Assert.IsTrue(nonGeneric.MoveNext());
            Assert.AreSame(array[i], direct.Current);
            Assert.AreSame(array[i], generic.Current);
            Assert.AreSame(array[i], nonGeneric.Current);
        }
        Assert.IsFalse(direct.MoveNext());
        Assert.IsFalse(generic.MoveNext());
        Assert.IsFalse(nonGeneric.MoveNext());
    }

    [TestMethod]
    public void TestStackRange()
    {
        var references = new ReferenceCounter();
        var stack = new EvaluationStack(references);
        for (int i = 0; i < 10; i++)
            stack.Push(i);
        Assert.AreSequenceEqual(new Integer[] { 9, 8, 7 }, stack[..3]);
        Assert.AreSequenceEqual(new Integer[] { 6, 5, 4, 3 }, stack[3..^3]);
        Assert.AreSequenceEqual(new Integer[] { 2, 1, 0 }, stack[^3..]);
        Assert.AreSequenceEqual(stack.Reverse(), stack[..]);
        Assert.IsEmpty(stack[5..5]);
        Assert.IsEmpty(stack[^0..]);
        var snapshot = stack[1..3];
        _ = stack.Pop();
        Assert.AreSequenceEqual(new Integer[] { 8, 7 }, snapshot);
        Assert.AreEqual(9, references.Count);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = stack[4..2]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = stack[^11..]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = stack[..10]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(10)]
    public void TestStackRangeMatchesPreviousImplementation(int size)
    {
        var references = new ReferenceCounter();
        var stack = new EvaluationStack(references);
        for (int i = 0; i < size; i++)
            stack.Push(i);

        var reversed = stack.Reverse().ToList();
        for (int start = 0; start <= size; start++)
        {
            for (int end = start; end <= size; end++)
            {
                var expected = reversed.GetRange(start, end - start);
                var fromEndStart = new Index(size - start, fromEnd: true);
                var fromEndEnd = new Index(size - end, fromEnd: true);
                Assert.AreSequenceEqual(expected, stack[start..end]);
                Assert.AreSequenceEqual(expected, stack[start..fromEndEnd]);
                Assert.AreSequenceEqual(expected, stack[fromEndStart..end]);
                Assert.AreSequenceEqual(expected, stack[fromEndStart..fromEndEnd]);
            }
        }
        Assert.AreSequenceEqual(reversed, stack.Reverse());
        Assert.AreEqual(size, references.Count);
    }
}
