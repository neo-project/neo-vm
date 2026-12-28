# Already known issues

## Compound stack items are engine-bound

A `CompoundType` instance must not be used or shared across different `ExecutionEngine` instances. Its stack-reference metadata is stored on the compound stack item itself, rather than in an engine's `ReferenceCounter`.

Sharing the same instance can make one engine skip counting the compound's children and later subtract references that engine never added. This can make `ReferenceCounter.Count` negative and invalidate `MaxStackSize` accounting. Hosts must preserve exclusive engine ownership or pass a `DeepCopy()` of the compound item to another engine.
