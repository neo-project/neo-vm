// Copyright (C) 2015-2026 The Neo Project.
//
// UT_CatchableExceptionCulture.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Neo.VM;
using System;
using System.Globalization;
using System.Text;

namespace Neo.Test;

[TestClass]
public class UT_CatchableExceptionCulture
{
    [TestMethod]
    [DataRow("en-US", OpCode.NEWARRAY0, "The index of VMArray is out of range, -1/[0, 0).")]
    [DataRow("sv-SE", OpCode.NEWARRAY0, "The index of VMArray is out of range, -1/[0, 0).")]
    [DataRow("en-US", OpCode.NEWMAP, "Key -1 not found in Map.")]
    [DataRow("sv-SE", OpCode.NEWMAP, "Key -1 not found in Map.")]
    public void PickItemCaughtTextIsCultureInvariant(string culture, OpCode collection, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            using ScriptBuilder script = new();
            script.Emit(OpCode.TRY, new byte[] { 6, 0 });
            script.Emit(collection);
            script.Emit(OpCode.PUSHM1);
            script.Emit(OpCode.PICKITEM);
            script.Emit(OpCode.RET);

            using ExecutionEngine engine = new(null, ExecutionEngineLimits.Default with
            {
                ExceptionMessageFormat = ExceptionMessageFormat.Debug
            });
            engine.LoadScript(script.ToArray());
            Assert.AreEqual(VMState.HALT, engine.Execute());
            Assert.AreEqual(expected, Encoding.UTF8.GetString(engine.ResultStack.Peek().GetSpan()));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void ReleaseIsTheDefaultExceptionMessageFormat()
    {
        Assert.AreEqual(ExceptionMessageFormat.Release, ExecutionEngineLimits.Default.ExceptionMessageFormat);
    }

    [TestMethod]
    [DataRow(OpCode.NEWARRAY0, OpCode.PICKITEM, false, "The index of VMArray is out of range.")]
    [DataRow(OpCode.NEWMAP, OpCode.PICKITEM, false, "Key not found in Map.")]
    [DataRow(OpCode.NEWMAP, OpCode.PICKITEM, true, "Key not found in Map.")]
    [DataRow(OpCode.PUSHDATA1, OpCode.PICKITEM, false, "The index of PrimitiveType is out of range.")]
    [DataRow(OpCode.NEWBUFFER, OpCode.PICKITEM, false, "The index of Buffer is out of range.")]
    [DataRow(OpCode.NEWARRAY0, OpCode.SETITEM, false, "The index of VMArray is out of range.")]
    [DataRow(OpCode.NEWBUFFER, OpCode.SETITEM, false, "The index of Buffer is out of range.")]
    public void ReleaseCatchableExceptionsOmitStackValues(OpCode collection, OpCode operation, bool binaryKey, string expected)
    {
        Assert.AreEqual(expected, ExecuteWithCatch(collection, operation, binaryKey, ExceptionMessageFormat.Release));
    }

    [TestMethod]
    [DataRow(OpCode.NEWARRAY0, OpCode.PICKITEM, false, "The index of VMArray is out of range, -1/[0, 0).")]
    [DataRow(OpCode.NEWMAP, OpCode.PICKITEM, true, "Key \"Base64: /w==\" not found in Map.")]
    [DataRow(OpCode.PUSHDATA1, OpCode.PICKITEM, false, "The index of PrimitiveType is out of range, -1/[0, 1).")]
    [DataRow(OpCode.NEWBUFFER, OpCode.PICKITEM, false, "The index of Buffer is out of range, -1/[0, 0).")]
    [DataRow(OpCode.NEWARRAY0, OpCode.SETITEM, false, "The index of VMArray is out of range, -1/[0, 0).")]
    [DataRow(OpCode.NEWBUFFER, OpCode.SETITEM, false, "The index of Buffer is out of range, -1/[0, 0).")]
    public void DebugCatchableExceptionsKeepStackValues(OpCode collection, OpCode operation, bool binaryKey, string expected)
    {
        Assert.AreEqual(expected, ExecuteWithCatch(collection, operation, binaryKey, ExceptionMessageFormat.Debug));
    }

    private static string ExecuteWithCatch(OpCode collection, OpCode operation, bool binaryKey, ExceptionMessageFormat format)
    {
        using ScriptBuilder body = new();
        if (collection == OpCode.PUSHDATA1)
            body.EmitPush(new byte[] { 1 });
        else
        {
            if (collection == OpCode.NEWBUFFER)
                body.Emit(OpCode.PUSH0);
            body.Emit(collection);
        }

        if (binaryKey)
            body.EmitPush(new byte[] { 0xff });
        else
            body.Emit(OpCode.PUSHM1);
        if (operation == OpCode.SETITEM)
            body.Emit(OpCode.PUSH0);
        body.Emit(operation);

        var instructions = body.ToArray();
        using ScriptBuilder script = new();
        script.Emit(OpCode.TRY, new byte[] { checked((byte)(3 + instructions.Length)), 0 });
        script.EmitRaw(instructions);
        script.Emit(OpCode.RET);

        using ExecutionEngine engine = new(null, ExecutionEngineLimits.Default with { ExceptionMessageFormat = format });
        engine.LoadScript(script.ToArray());
        Assert.AreEqual(VMState.HALT, engine.Execute());
        return Encoding.UTF8.GetString(engine.ResultStack.Peek().GetSpan());
    }
}
