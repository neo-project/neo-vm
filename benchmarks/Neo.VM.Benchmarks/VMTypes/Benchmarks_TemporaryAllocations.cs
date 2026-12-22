// Copyright (C) 2015-2026 The Neo Project.
//
// Benchmarks_TemporaryAllocations.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using BenchmarkDotNet.Attributes;

namespace Neo.VM.Benchmarks.VMTypes;

[MemoryDiagnoser]
public class Benchmarks_ScriptBuilderOperands
{
    private const int Operations = 128;

    [Benchmark(OperationsPerInvoke = Operations)]
    public byte[] EmitCall()
    {
        using ScriptBuilder builder = new(Operations * 5);
        for (int i = 0; i < Operations; i++)
            builder.EmitCall(i % 2 == 0 ? -128 : 32768);
        return builder.ToArray();
    }

    [Benchmark(OperationsPerInvoke = Operations)]
    public byte[] EmitJump()
    {
        using ScriptBuilder builder = new(Operations * 5);
        for (int i = 0; i < Operations; i++)
            builder.EmitJump(OpCode.JMPIF, i % 2 == 0 ? 127 : -32768);
        return builder.ToArray();
    }

    [Benchmark(OperationsPerInvoke = Operations)]
    public byte[] EmitSysCall()
    {
        using ScriptBuilder builder = new(Operations * 5);
        for (int i = 0; i < Operations; i++)
            builder.EmitSysCall(0xFEDCBA00u + (uint)i);
        return builder.ToArray();
    }
}

[MemoryDiagnoser]
public class Benchmarks_ScriptHash
{
    [Params(0, 32, 4096)]
    public int Size { get; set; }

    private byte[] _data = null!;

    [GlobalSetup]
    public void Setup()
    {
        _data = new byte[Size];
        new Random(42).NextBytes(_data);
    }

    [Benchmark]
    public Script ComputeHash()
    {
        var script = new Script(_data);
        _ = script.ScriptHash;
        return script;
    }
}
