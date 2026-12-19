// Copyright (C) 2015-2026 The Neo Project.
//
// ExceptionMessageFormat.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

namespace Neo.VM;

/// <summary>
/// Selects the detail included in VM-generated catchable exception messages.
/// </summary>
public enum ExceptionMessageFormat
{
    /// <summary>
    /// Uses fixed messages without values from stack items.
    /// </summary>
    Release = 0,

    /// <summary>
    /// Includes values from stack items for debugging.
    /// </summary>
    Debug = 1
}
