// Copyright (C) 2015-2027 The Neo Project.
//
// Instruction.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Neo.VM;

/// <summary>
/// Represents instructions in the VM script.
/// </summary>
[DebuggerDisplay("OpCode={OpCode}")]
public class Instruction
{
    /// <summary>
    /// Represents the instruction with <see cref="OpCode.RET"/>.
    /// </summary>
    public static Instruction RET { get; } = new Instruction(OpCode.RET);

    /// <summary>
    /// The <see cref="VM.OpCode"/> of the instruction.
    /// </summary>
    public readonly OpCode OpCode;

    /// <summary>
    /// The operand of the instruction.
    /// </summary>
    public readonly ReadOnlyMemory<byte> Operand;

    private static readonly Instruction?[] SharedInstructions = new Instruction?[256];
    private static readonly int[] OperandSizePrefixTable = new int[256];
    private static readonly int[] OperandSizeTable = new int[256];

    /// <summary>
    /// Gets the size of the instruction.
    /// </summary>
    public int Size
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            var prefixSize = OperandSizePrefixTable[(byte)OpCode];
            return prefixSize > 0
                ? 1 + prefixSize + Operand.Length
                : 1 + OperandSizeTable[(byte)OpCode];
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="short"/>.
    /// </summary>
    public short TokenI16
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return BinaryPrimitives.ReadInt16LittleEndian(Operand.Span);
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="int"/>.
    /// </summary>
    public int TokenI32
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return BinaryPrimitives.ReadInt32LittleEndian(Operand.Span);
        }
    }

    /// <summary>
    /// Gets the second operand as <see cref="int"/>.
    /// </summary>
    public int TokenI32_1
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return BinaryPrimitives.ReadInt32LittleEndian(Operand.Span[4..]);
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="sbyte"/>.
    /// </summary>
    public sbyte TokenI8
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return (sbyte)Operand.Span[0];
        }
    }

    /// <summary>
    /// Gets the second operand as <see cref="sbyte"/>.
    /// </summary>
    public sbyte TokenI8_1
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return (sbyte)Operand.Span[1];
        }
    }

    /// <summary>
    /// Gets the operand as <see cref="string"/>.
    /// </summary>
    public string TokenString
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return Encoding.ASCII.GetString(Operand.Span);
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="ushort"/>.
    /// </summary>
    public ushort TokenU16
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return BinaryPrimitives.ReadUInt16LittleEndian(Operand.Span);
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="uint"/>.
    /// </summary>
    public uint TokenU32
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return BinaryPrimitives.ReadUInt32LittleEndian(Operand.Span);
        }
    }

    /// <summary>
    /// Gets the first operand as <see cref="byte"/>.
    /// </summary>
    public byte TokenU8
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return Operand.Span[0];
        }
    }

    /// <summary>
    /// Gets the second operand as <see cref="byte"/>.
    /// </summary>
    public byte TokenU8_1
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return Operand.Span[1];
        }
    }

    static Instruction()
    {
        foreach (FieldInfo field in typeof(OpCode).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var attribute = field.GetCustomAttribute<OperandSizeAttribute>();
            var opcode = (OpCode)field.GetValue(null)!;
            var index = (byte)opcode;
            if (attribute is null)
            {
                SharedInstructions[index] = opcode == OpCode.RET ? RET : new Instruction(opcode);
                continue;
            }
            OperandSizePrefixTable[index] = attribute.SizePrefix;
            OperandSizeTable[index] = attribute.Size;
        }
    }

    internal static Instruction Decode(ReadOnlyMemory<byte> script, int ip)
    {
        // Only these operandless opcodes share instances across scripts:
        // PUSHT, PUSHF, PUSHNULL, PUSHM1..PUSH16, NOP, CALLA, ABORT, ASSERT, THROW, ENDFINALLY, RET, DEPTH,
        // DROP, NIP, XDROP, CLEAR, DUP, OVER, PICK, TUCK, SWAP, ROT, ROLL, REVERSE3, REVERSE4, REVERSEN,
        // LDSFLD0..LDSFLD6, STSFLD0..STSFLD6, LDLOC0..LDLOC6, STLOC0..STLOC6, LDARG0..LDARG6, STARG0..STARG6,
        // NEWBUFFER, MEMCPY, CAT, SUBSTR, LEFT, RIGHT, INVERT, AND, OR, XOR, EQUAL, NOTEQUAL, SIGN, ABS,
        // NEGATE, INC, DEC, ADD, SUB, MUL, DIV, MOD, POW, SQRT, MODMUL, MODPOW, SHL, SHR, NOT, BOOLAND, BOOLOR,
        // NZ, NUMEQUAL, NUMNOTEQUAL, LT, LE, GT, GE, MIN, MAX, WITHIN, PACKMAP, PACKSTRUCT, PACK, UNPACK,
        // NEWARRAY0, NEWARRAY, NEWSTRUCT0, NEWSTRUCT, NEWMAP, SIZE, HASKEY, KEYS, VALUES, PICKITEM, APPEND,
        // SETITEM, REVERSEITEMS, REMOVE, CLEARITEMS, POPITEM, ISNULL, ABORTMSG, ASSERTMSG.
        return SharedInstructions[script.Span[ip]] ?? new Instruction(script, ip);
    }

    private Instruction(OpCode opcode)
    {
        OpCode = opcode;
        if (!Enum.IsDefined(opcode)) throw new BadScriptException();
    }

    internal Instruction(ReadOnlyMemory<byte> script, int ip) : this((OpCode)script.Span[ip++])
    {
        var span = script.Span;
        var operandSizePrefix = OperandSizePrefixTable[(byte)OpCode];
        var operandSize = 0;
        switch (operandSizePrefix)
        {
            case 0:
                operandSize = OperandSizeTable[(byte)OpCode];
                break;
            case 1:
                if (ip >= span.Length)
                    throw new BadScriptException($"Instruction out of bounds. InstructionPointer: {ip}");
                operandSize = span[ip];
                break;
            case 2:
                if (span.Length - ip < 2)
                    throw new BadScriptException($"Instruction out of bounds. InstructionPointer: {ip}");
                operandSize = BinaryPrimitives.ReadUInt16LittleEndian(span[ip..]);
                break;
            case 4:
                if (span.Length - ip < 4)
                    throw new BadScriptException($"Instruction out of bounds. InstructionPointer: {ip}");
                operandSize = BinaryPrimitives.ReadInt32LittleEndian(span[ip..]);
                if (operandSize < 0)
                    throw new BadScriptException($"Instruction out of bounds. InstructionPointer: {ip}, operandSize: {operandSize}");
                break;
        }
        ip += operandSizePrefix;
        if (operandSize > 0)
        {
            if (operandSize > script.Length - ip)
                throw new BadScriptException($"Instruction out of bounds. InstructionPointer: {ip}, operandSize: {operandSize}, length: {script.Length}");
            Operand = script.Slice(ip, operandSize);
        }
    }
}
