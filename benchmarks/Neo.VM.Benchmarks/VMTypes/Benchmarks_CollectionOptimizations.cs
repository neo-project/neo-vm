// Copyright (C) 2015-2026 The Neo Project.
//
// Benchmarks_CollectionOptimizations.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using BenchmarkDotNet.Attributes;
using Neo.VM.Types;
using VMArray = Neo.VM.Types.Array;

namespace Neo.VM.Benchmarks.VMTypes;

[MemoryDiagnoser]
public class Benchmarks_CollectionOptimizations
{
    [Params(1, 16, 128)]
    public int Size { get; set; }

    private ExecutionEngine _engine = null!;
    private Integer _size = null!;
    private EvaluationStack _stack = null!;
    private Instruction _newArray = null!;
    private Instruction _newArrayTyped = null!;
    private Instruction _newStruct = null!;

    [GlobalSetup]
    public void Setup()
    {
        _engine = new ExecutionEngine();
        _engine.LoadScript(new byte[] { (byte)OpCode.RET });
        _size = Size;
        _stack = new EvaluationStack(new ReferenceCounter());
        for (int i = 0; i < 1024; i++)
            _stack.Push(Integer.Zero);
        _newArray = new Instruction(new byte[] { (byte)OpCode.NEWARRAY }, 0);
        _newArrayTyped = new Instruction(new byte[] { (byte)OpCode.NEWARRAY_T, (byte)StackItemType.Integer }, 0);
        _newStruct = new Instruction(new byte[] { (byte)OpCode.NEWSTRUCT }, 0);
    }

    [GlobalCleanup]
    public void Cleanup() => _engine.Dispose();

    [Benchmark]
    public VMArray NewArray()
    {
        _engine.Push(_size);
        RunStats stats = default;
        _engine.JumpTable.NewArray(_engine, _newArray, ref stats);
        return _engine.Pop<VMArray>();
    }

    [Benchmark]
    public VMArray NewArrayTyped()
    {
        _engine.Push(_size);
        RunStats stats = default;
        _engine.JumpTable.NewArray_T(_engine, _newArrayTyped, ref stats);
        return _engine.Pop<VMArray>();
    }

    [Benchmark]
    public Struct NewStruct()
    {
        _engine.Push(_size);
        RunStats stats = default;
        _engine.JumpTable.NewStruct(_engine, _newStruct, ref stats);
        return _engine.Pop<Struct>();
    }

    [Benchmark]
    public IReadOnlyList<StackItem> StackRange() => _stack[..Size];
}
