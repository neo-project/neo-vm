// Copyright (C) 2015-2026 The Neo Project.
//
// UT_StackItem.cs file belongs to the neo project and is free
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
using System.Numerics;

namespace Neo.Test;

[TestClass]
public class UT_StackItem
{
    [TestMethod]
    public void TestSmallIntegerConversions()
    {
        for (int i = -1; i <= 16; i++)
        {
            Integer item = i;
            StackItem fromStack = i;
            Integer fromBigInteger = new BigInteger(i);
            Assert.AreSame(item, fromStack);
            Assert.AreSame(item, fromBigInteger);
            Integer[] signed = [(sbyte)i, (short)i, (long)i];
            foreach (var converted in signed)
                Assert.AreSame(item, converted);
            if (i >= 0)
            {
                Integer[] unsigned = [(byte)i, (ushort)i, (uint)i, (ulong)i];
                foreach (var converted in unsigned)
                    Assert.AreSame(item, converted);
            }
            Assert.AreEqual(new BigInteger(i), item.GetInteger());
            Assert.AreNotSame(item, new Integer(i));
        }
        Integer zero = 0;
        Assert.AreSame(Integer.Zero, zero);
        Assert.AreEqual(0, Integer.Zero.Size);
    }

    [TestMethod]
    public void TestIntegerCacheBoundaries()
    {
        foreach (int i in new[] { int.MinValue, -2, 17, int.MaxValue })
        {
            Integer item = i;
            Assert.AreEqual(new BigInteger(i), item.GetInteger());
            Integer other = i;
            Assert.AreNotSame(item, other);
        }
        static void CheckValue(Integer item, BigInteger expected)
        {
            Assert.AreEqual(expected, item.GetInteger());
        }

        CheckValue(sbyte.MinValue, sbyte.MinValue);
        CheckValue(sbyte.MaxValue, sbyte.MaxValue);
        CheckValue(byte.MaxValue, byte.MaxValue);
        CheckValue(short.MinValue, short.MinValue);
        CheckValue(short.MaxValue, short.MaxValue);
        CheckValue(ushort.MaxValue, ushort.MaxValue);
        CheckValue(uint.MaxValue, uint.MaxValue);
        CheckValue(long.MinValue, long.MinValue);
        CheckValue(long.MaxValue, long.MaxValue);
        CheckValue(ulong.MaxValue, ulong.MaxValue);

        BigInteger large = BigInteger.One << 200;
        Assert.AreEqual(large, ((Integer)large).GetInteger());
        Assert.AreEqual(-large, ((Integer)(-large)).GetInteger());
        Assert.ThrowsExactly<System.ArgumentException>(() => (Integer)(BigInteger.One << 255));
    }

    [TestMethod]
    public void TestCircularReference()
    {
        var itemA = new Struct { true, false };
        var itemB = new Struct { true, false };
        var itemC = new Struct { false, false };

        itemA[1] = itemA;
        itemB[1] = itemB;
        itemC[1] = itemC;

        Assert.ThrowsExactly<System.InvalidOperationException>(() => itemA.Equals(itemB, ExecutionEngineLimits.Default));
        Assert.ThrowsExactly<System.InvalidOperationException>(() => itemA.Equals(itemC, ExecutionEngineLimits.Default));
    }

    [TestMethod]
    public void TestHashCode()
    {
        StackItem itemA = "NEO";
        StackItem itemB = "NEO";
        StackItem itemC = "SmartEconomy";

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());

        itemA = new Buffer(1);
        itemB = new Buffer(1);
        itemC = new Buffer(2);

        Assert.ThrowsExactly<System.NotSupportedException>(() => itemA.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemB.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemC.GetHashCode());

        itemA = new byte[] { 1, 2, 3 };
        itemB = new byte[] { 1, 2, 3 };
        itemC = new byte[] { 5, 6 };

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());

        itemA = true;
        itemB = true;
        itemC = false;

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());

        itemA = 1;
        itemB = 1;
        itemC = 123;

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());

        itemA = new Null();
        itemB = new Null();

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());

        itemA = new Array { true, false, 0 };
        itemB = new Array { true, false, 0 };
        itemC = new Array { true, false, 1 };

        Assert.ThrowsExactly<System.NotSupportedException>(() => itemA.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemB.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemC.GetHashCode());

        itemA = new Struct { true, false, 0 };
        itemB = new Struct { true, false, 0 };
        itemC = new Struct { true, false, 1 };

        Assert.ThrowsExactly<System.NotSupportedException>(() => itemA.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemB.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemC.GetHashCode());

        itemA = new Map { [true] = false, [0] = 1 };
        itemB = new Map { [true] = false, [0] = 1 };
        itemC = new Map { [true] = false, [0] = 2 };

        Assert.ThrowsExactly<System.NotSupportedException>(() => itemA.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemB.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemC.GetHashCode());

        // Test CompoundType GetHashCode for subitems
        var junk = new Array { true, false, 0 };
        itemA = new Map { [true] = junk, [0] = junk };
        itemB = new Map { [true] = junk, [0] = junk };
        itemC = new Map { [true] = junk, [0] = 2 };

        Assert.ThrowsExactly<System.NotSupportedException>(() => itemA.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemB.GetHashCode());
        Assert.ThrowsExactly<System.NotSupportedException>(() => itemC.GetHashCode());

        itemA = new InteropInterface(123);
        itemB = new InteropInterface(123);
        itemC = new InteropInterface(124);

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());

        var script = new Script(System.Array.Empty<byte>());
        itemA = new Pointer(script, 123);
        itemB = new Pointer(script, 123);
        itemC = new Pointer(script, 1234);

        Assert.AreEqual(itemB.GetHashCode(), itemA.GetHashCode());
        Assert.AreNotEqual(itemC.GetHashCode(), itemA.GetHashCode());
    }

    [TestMethod]
    public void TestNull()
    {
        StackItem nullItem = System.Array.Empty<byte>();
        Assert.AreNotEqual(StackItem.Null, nullItem);

        nullItem = new Null();
        Assert.AreEqual(StackItem.Null, nullItem);
    }

    [TestMethod]
    public void TestEqual()
    {
        StackItem itemA = "NEO";
        StackItem itemB = "NEO";
        StackItem itemC = "SmartEconomy";
        StackItem itemD = "Smarteconomy";
        StackItem itemE = "smarteconomy";

        Assert.IsTrue(itemA.Equals(itemB));
        Assert.IsFalse(itemA.Equals(itemC));
        Assert.IsFalse(itemC.Equals(itemD));
        Assert.IsFalse(itemD.Equals(itemE));
        Assert.IsFalse(itemA.Equals(new object()));
    }

    [TestMethod]
    public void TestCast()
    {
        // Signed byte

        StackItem item = sbyte.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(sbyte.MaxValue), ((Integer)item).GetInteger());

        // Unsigned byte

        item = byte.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(byte.MaxValue), ((Integer)item).GetInteger());

        // Signed short

        item = short.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(short.MaxValue), ((Integer)item).GetInteger());

        // Unsigned short

        item = ushort.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(ushort.MaxValue), ((Integer)item).GetInteger());

        // Signed integer

        item = int.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(int.MaxValue), ((Integer)item).GetInteger());

        // Unsigned integer

        item = uint.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(uint.MaxValue), ((Integer)item).GetInteger());

        // Signed long

        item = long.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(long.MaxValue), ((Integer)item).GetInteger());

        // Unsigned long

        item = ulong.MaxValue;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), ((Integer)item).GetInteger());

        // BigInteger

        item = BigInteger.MinusOne;

        Assert.IsInstanceOfType<Integer>(item);
        Assert.AreEqual(new BigInteger(-1), ((Integer)item).GetInteger());

        // Boolean

        item = true;

        Assert.IsInstanceOfType<Boolean>(item);
        Assert.IsTrue(item.GetBoolean());

        // ByteString

        item = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09 };

        Assert.IsInstanceOfType<ByteString>(item);
        CollectionAssert.AreEqual(new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09 }, item.GetSpan().ToArray());
    }

    [TestMethod]
    public void TestDeepCopy()
    {
        Array a = new()
        {
            true,
            1,
            new byte[] { 1 },
            StackItem.Null,
            new Buffer(new byte[] { 1 }),
            new Map { [0] = 1, [2] = 3 },
            new Struct { 1, 2, 3 }
        };
        a.Add(a);
        Array aa = (Array)a.DeepCopy();
        Assert.AreNotEqual(a, aa);
        Assert.AreSame(aa, aa[^1]);
        Assert.IsTrue(a[^2].Equals(aa[^2], ExecutionEngineLimits.Default));
        Assert.AreNotSame(a[^2], aa[^2]);

        // root + 7 elements + 2 map values + 3 struct elements + 1 self-reference
        a.DeepCopy(out int count);
        Assert.AreEqual(14, count);
    }

    [TestMethod]
    public void TestDeepCopyCount()
    {
        // Primitive and Null items are visited once.
        new Integer(1).DeepCopy(out int count);
        Assert.AreEqual(1, count);
        StackItem.Null.DeepCopy(out count);
        Assert.AreEqual(1, count);
        new Buffer(new byte[] { 1 }).DeepCopy(out count);
        Assert.AreEqual(1, count);

        // Repeated references are counted, but not traversed again.
        Array b = new() { 2 };
        Array a = new() { 1, b, b };
        a.DeepCopy(out count);
        Assert.AreEqual(5, count);

        // Self-reference.
        Array cyclic = new();
        cyclic.Add(cyclic);
        cyclic.DeepCopy(out count);
        Assert.AreEqual(2, count);

        // Only map values are counted, keys are not.
        Map map = new() { [1] = 2, [3] = 4 };
        map.DeepCopy(out count);
        Assert.AreEqual(3, count);

        // Repeated Buffer is counted on every occurrence.
        Buffer buffer = new(new byte[] { 1 });
        map = new() { [1] = buffer, [2] = buffer };
        map.DeepCopy(out count);
        Assert.AreEqual(3, count);

        // Nested compound items: map(1) + array(1) + struct(1 + 1) + repeated struct(1).
        Struct s = new() { 1 };
        map = new() { [1] = new Array { s, s } };
        map.DeepCopy(out count);
        Assert.AreEqual(5, count);

        // Empty containers.
        new Array().DeepCopy(out count);
        Assert.AreEqual(1, count);
        new Map().DeepCopy(out count);
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void TestMapRemove()
    {
        var key = 1;
        var value = "test";
        Map map = new()
        {
            [key] = value,
        };

        var removed = map.Remove(key, out _);
        Assert.AreEqual(value, removed);
        Assert.IsFalse(map.ContainsKey(key));

        removed = map.Remove(key, out _);
        Assert.IsNull(removed);

        var bigKey = new ByteString(new byte[65]);
        Assert.ThrowsExactly<System.ArgumentException>(() => map.Remove(bigKey, out _));

        var readonlyMap = (Map)map.DeepCopy();
        Assert.ThrowsExactly<System.InvalidOperationException>(() => readonlyMap.Remove(key, out _));
    }

    [TestMethod]
    public void TestBufferConstruction()
    {
        var empty = new Buffer(0);
        Assert.AreEqual(0, empty.Size);

        var buffer = new Buffer(16);
        Assert.AreEqual(16, buffer.Size);
        CollectionAssert.AreEqual(new byte[16], buffer.GetSpan().ToArray());

        var data = new byte[] { 1, 2, 3 };
        var copy = new Buffer(data);
        CollectionAssert.AreEqual(data, copy.GetSpan().ToArray());
        copy.InnerBuffer.Span[0] = 9;
        Assert.AreEqual(1, data[0]);
        data[1] = 9;
        Assert.AreEqual(2, copy.InnerBuffer.Span[1]);

        Assert.ThrowsExactly<System.ArgumentOutOfRangeException>(() => new Buffer(-1));
    }

    [TestMethod]
    public void TestBufferOwnership()
    {
        byte[] source = { 1, 2, 3, 4 };
        var memory = new System.Memory<byte>(source, 1, 2);
        var copy = new Buffer(memory, takeOwnership: false);
        var owned = new Buffer(memory, takeOwnership: true);

        Assert.AreEqual(2, owned.Size);
        CollectionAssert.AreEqual(new byte[] { 2, 3 }, owned.GetSpan().ToArray());
        owned.InnerBuffer.Span[0] = 9;
        Assert.AreEqual((byte)9, source[1]);
        CollectionAssert.AreEqual(new byte[] { 2, 3 }, copy.GetSpan().ToArray());
        CollectionAssert.AreEqual(new byte[] { 1, 9, 3, 4 }, source);
    }

    [TestMethod]
    public void TestIntegerToBuffer()
    {
        BigInteger[] values =
        {
            BigInteger.Zero, BigInteger.One, -BigInteger.One,
            127, 128, -128, -129, 255, 256,
            (BigInteger.One << 255) - 1, -(BigInteger.One << 255)
        };

        foreach (BigInteger value in values)
        {
            Integer integer = new(value);
            var expected = integer.Memory.ToArray();
            var first = (Buffer)integer.ConvertTo(StackItemType.Buffer);
            var second = (Buffer)integer.ConvertTo(StackItemType.Buffer);

            Assert.AreEqual(integer.Size, first.Size);
            CollectionAssert.AreEqual(expected, first.GetSpan().ToArray());
            CollectionAssert.AreEqual(expected, second.GetSpan().ToArray());

            if (first.Size > 0)
                first.InnerBuffer.Span[0] ^= 0xff;

            CollectionAssert.AreEqual(expected, second.GetSpan().ToArray());
            CollectionAssert.AreEqual(expected, integer.Memory.ToArray());
            Assert.AreEqual(value, integer.GetInteger());
        }
    }

    [TestMethod]
    public void TestCustomPrimitiveToBufferCopiesMemory()
    {
        var integer = new CustomInteger();
        var buffer = (Buffer)integer.ConvertTo(StackItemType.Buffer);
        CollectionAssert.AreEqual(new byte[] { 42, 43 }, buffer.GetSpan().ToArray());
        buffer.InnerBuffer.Span[0] = 0;
        Assert.AreEqual((byte)42, integer.Memory.Span[0]);
    }

    private sealed class CustomInteger : PrimitiveType
    {
        private readonly byte[] memory = { 42, 43 };

        public override StackItemType Type => StackItemType.Integer;
        public override System.ReadOnlyMemory<byte> Memory => memory;
        public override bool GetBoolean() => true;
        public override bool Equals(StackItem other) => ReferenceEquals(this, other);
    }
}
