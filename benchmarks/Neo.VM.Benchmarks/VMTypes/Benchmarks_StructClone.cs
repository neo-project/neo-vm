// Copyright (C) 2015-2026 The Neo Project.
//
// Benchmarks_StructClone.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using BenchmarkDotNet.Attributes;
using Neo.VM.Types;

namespace Neo.VM.Benchmarks.VMTypes;

[MemoryDiagnoser]
public class Benchmarks_StructClone
{
    [Params(0, 3, 16, 17)]
    public int Fields { get; set; }

    private Struct _flat = null!;
    private Struct _nested = null!;

    [GlobalSetup]
    public void Setup()
    {
        _flat = new Struct();
        for (int i = 0; i < Fields; i++)
            _flat.Add(i);
        _nested = new Struct { _flat, _flat };
    }

    [Benchmark]
    public Struct Flat() => _flat.Clone(ExecutionEngineLimits.Default, out _);

    [Benchmark]
    public Struct Nested() => _nested.Clone(ExecutionEngineLimits.Default, out _);
}
