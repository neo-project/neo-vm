// Copyright (C) 2015-2026 The Neo Project.
//
// Map.cs file belongs to the neo project and is free
// software distributed under the MIT software license, see the
// accompanying file LICENSE in the main directory of the
// repository or http://www.opensource.org/licenses/mit-license.php
// for more details.
//
// Redistribution and use in source and binary forms with or without
// modifications are permitted.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Neo.VM.Types;

/// <summary>
/// Represents an ordered collection of key-value pairs in the VM.
/// </summary>
public class Map : CompoundType, IReadOnlyDictionary<PrimitiveType, StackItem>
{
    /// <summary>
    /// Indicates the maximum size of keys in bytes.
    /// </summary>
    public const int MaxKeySize = 64;

    private readonly OrderedDictionary<PrimitiveType, StackItem> dictionary = new();

    /// <summary>
    /// Gets or sets the element that has the specified key in the map.
    /// </summary>
    /// <param name="key">The key to locate.</param>
    /// <returns>The element that has the specified key in the map.</returns>
    public StackItem this[PrimitiveType key]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (key.Size > MaxKeySize)
                throw new ArgumentException($"Key size {key.Size} bytes exceeds maximum allowed size of {MaxKeySize} bytes.", nameof(key));
            return dictionary[key];
        }
        set
        {
            if (key.Size > MaxKeySize)
                throw new ArgumentException($"Key size {key.Size} bytes exceeds maximum allowed size of {MaxKeySize} bytes.", nameof(key));
            if (IsReadOnly) throw new InvalidOperationException("The map is readonly, can not set value.");
            dictionary[key] = value;
        }
    }

    public override int Count => dictionary.Count;

    /// <summary>
    /// Gets an enumerable collection that contains the keys in the map.
    /// </summary>
    public IEnumerable<PrimitiveType> Keys => dictionary.Keys;

    public override IEnumerable<StackItem> SubItems => Keys.Concat(Values);

    public override int SubItemsCount => dictionary.Count * 2;

    public override StackItemType Type => StackItemType.Map;

    /// <summary>
    /// Gets an enumerable collection that contains the values in the map.
    /// </summary>
    public IEnumerable<StackItem> Values => dictionary.Values;

    /// <summary>
    /// Create a new map.
    /// </summary>
    public Map() : base()
    {
    }

    /// <summary>
    /// Create a new map.
    /// </summary>
    /// <param name="dictionary">Dictionary</param>
    public Map(IEnumerable<KeyValuePair<PrimitiveType, StackItem>> dictionary)
        : this()
    {
        foreach (var (k, v) in dictionary)
        {
            this[k] = v;
        }
    }

    /// <summary>
    /// Content equality for hosts and <see cref="IEquatable{T}"/>.
    /// </summary>
    public override bool Equals(StackItem? other)
        => ReferenceEquals(this, other) || EqualsContent(other);

    /// <summary>
    /// Reference equality used by <see cref="OpCode.EQUAL"/> / <see cref="OpCode.NOTEQUAL"/>.
    /// </summary>
    public override bool Equals(StackItem? other, ExecutionEngineLimits limits)
        => ReferenceEquals(this, other);

    private bool EqualsContent(StackItem? other)
    {
        if (other is not Map m || Count != m.Count)
            return false;
        foreach (var (k, v) in dictionary)
        {
            if (!m.TryGetValue(k, out var ov))
                return false;
            if (v is null)
            {
                if (ov is not null) return false;
                continue;
            }
            if (!v.Equals(ov))
                return false;
        }
        return true;
    }

    public override void Clear()
    {
        if (IsReadOnly) throw new InvalidOperationException("The map is readonly, can not clear.");
        dictionary.Clear();
    }

    /// <summary>
    /// Determines whether the map contains an element that has the specified key.
    /// </summary>
    /// <param name="key">The key to locate.</param>
    /// <returns>
    /// <see langword="true" /> if the map contains an element that has the specified key;
    /// otherwise, <see langword="false" />.
    /// </returns>
    public bool ContainsKey(PrimitiveType key)
    {
        if (key.Size > MaxKeySize)
            throw new ArgumentException($"Key size {key.Size} bytes exceeds maximum allowed size of {MaxKeySize} bytes.", nameof(key));
        return dictionary.ContainsKey(key);
    }

    internal override StackItem DeepCopy(Dictionary<StackItem, StackItem> refMap, bool asImmutable, ref int count)
    {
        count++;
        if (refMap.TryGetValue(this, out StackItem? mappedItem)) return mappedItem;
        Map result = new();
        refMap.Add(this, result);
        foreach (var (k, v) in dictionary)
        {
            result[k] = v.DeepCopy(refMap, asImmutable, ref count);
        }
        result.IsReadOnly = IsReadOnly || asImmutable;
        return result;
    }

    IEnumerator<KeyValuePair<PrimitiveType, StackItem>> IEnumerable<KeyValuePair<PrimitiveType, StackItem>>.GetEnumerator()
    {
        return ((IDictionary<PrimitiveType, StackItem>)dictionary).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return ((IDictionary<PrimitiveType, StackItem>)dictionary).GetEnumerator();
    }

    /// <summary>
    /// Removes the element with the specified key from the map.
    /// </summary>
    /// <param name="key">The key of the element to remove.</param>
    /// <param name="index">The index of the element to remove.</param>
    /// <returns>
    /// <see cref="StackItem"/> if the element is successfully removed;
    /// otherwise, <see langword="null"/>.
    /// </returns>
    public StackItem? Remove(PrimitiveType key, out int index)
    {
        if (key.Size > MaxKeySize)
            throw new ArgumentException($"Can not remove key from map, MaxKeySize of {nameof(Map)} is exceeded: {key.Size}/{MaxKeySize}.", nameof(key));
        if (IsReadOnly) throw new InvalidOperationException("The map is readonly, can not remove key.");
        index = dictionary.IndexOf(key);
        if (index < 0)
            return null;
        StackItem oldValue = dictionary.GetAt(index).Value;
        dictionary.RemoveAt(index);
        return oldValue;
    }

    /// <summary>
    /// Gets the value that is associated with the specified key.
    /// </summary>
    /// <param name="key">The key to locate.</param>
    /// <param name="value">
    /// When this method returns, the value associated with the specified key, if the key is found;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns>
    /// <see langword="true" /> if the map contains an element that has the specified key;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool TryGetValue(PrimitiveType key, [MaybeNullWhen(false)] out StackItem value)
    {
        if (key.Size > MaxKeySize)
            throw new ArgumentException($"Key size {key.Size} bytes exceeds maximum allowed size of {MaxKeySize} bytes.", nameof(key));
        return dictionary.TryGetValue(key, out value);
    }
}
