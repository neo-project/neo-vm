// Copyright (C) 2015-2026 The Neo Project.
//
// Benchmarks_BufferAllocations.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using BenchmarkDotNet.Attributes;
using Neo.VM.Types;
using System.Numerics;
using Buffer = Neo.VM.Types.Buffer;

namespace Neo.VM.Benchmarks.VMTypes;

[MemoryDiagnoser]
public class Benchmarks_BufferAllocations
{
    [Params(0, 32, 256, 4096, 65536)]
    public int Size { get; set; }

    private byte[] _data = null!;
    private StackItem _byteString = null!;

    [GlobalSetup]
    public void Setup()
    {
        _data = new byte[Size];
        new Random(42).NextBytes(_data);
        _byteString = new ByteString(_data);
    }

    [Benchmark]
    public Buffer CreateBuffer() => new(Size);

    [Benchmark]
    public Buffer CopyBuffer() => new(_data);

    [Benchmark]
    public StackItem ByteStringToBuffer() => _byteString.ConvertTo(StackItemType.Buffer);
}

[MemoryDiagnoser]
public class Benchmarks_IntegerConversions
{
    [Params(0, 1, 2, 32)]
    public int Size { get; set; }

    private StackItem _integer = null!;

    [GlobalSetup]
    public void Setup()
    {
        BigInteger value = Size == 0 ? BigInteger.Zero : BigInteger.One << (Size * 8 - 2);
        _integer = new Integer(value);
    }

    [Benchmark]
    public StackItem IntegerToBuffer() => _integer.ConvertTo(StackItemType.Buffer);

    [Benchmark]
    public StackItem IntegerToByteString() => _integer.ConvertTo(StackItemType.ByteString);

    [Benchmark]
    public StackItem IntegerToBoolean() => _integer.ConvertTo(StackItemType.Boolean);
}

[MemoryDiagnoser]
public class Benchmarks_BufferScript
{
    private const int Repetitions = 128;

    [Params(32, 4096)]
    public int Size { get; set; }

    private Script _script = null!;

    [GlobalSetup]
    public void Setup()
    {
        byte[] data = new byte[Size];
        new Random(42).NextBytes(data);
        byte[] bufferType = [(byte)StackItemType.Buffer];
        using ScriptBuilder builder = new();
        for (int i = 0; i < Repetitions; i++)
        {
            builder.EmitPush(new BigInteger(Size)).Emit(OpCode.NEWBUFFER).Emit(OpCode.DROP);
            builder.EmitPush(data).Emit(OpCode.CONVERT, bufferType).Emit(OpCode.DROP);
            builder.EmitPush(BigInteger.One << 254).Emit(OpCode.CONVERT, bufferType).Emit(OpCode.DROP);
        }
        builder.Emit(OpCode.RET);
        _script = new Script(builder.ToArray(), true);
    }

    [Benchmark]
    public void Execute()
    {
        using ExecutionEngine engine = new();
        engine.LoadScript(_script);
        if (engine.Execute() != VMState.HALT)
            throw new InvalidOperationException("The benchmark script did not halt successfully.");
    }
}
