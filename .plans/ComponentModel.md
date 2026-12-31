# Component Model Implementation Plan

Status: provisional. This captures current design direction and open questions, not a finalized implementation
contract. Developer experience and a stable consumer-facing surface come first; high-performance internals are recorded
under [Deferred Internals](#deferred-internals) as paths to keep in mind, not as first steps.

## Intent

SimLynx applies composition to the *systems* side of ECS and then seals it:

- **Entity prototypes** compose a tree of components. They describe *types* of things and *how they work*.
- **Components** are per-prototype, per-stage runtime objects. Each one is effectively a small system specialized to
  one prototype: it owns the schema of its instance data, the invariants over that data, the public API other code
  uses, and the update logic.
- **Instances** are not objects. An instance is a row in data owned by its entity prototype's components.

Component hierarchies (including which entities and components exist in a simulation) are immutable once the simulation
starts. The only structural changes at simulation time are instance adds and deletes. This means:

- data layouts are known in advance and never migrate between "archetypes";
- dependencies between components in a tree resolve statically, to data with the same row indexing;
- components on different prototypes are physically distinct and can always run in parallel;
- scheduling, save data, and (later) [presentation](./Presentation.md) to players can be planned against a fixed
  schema.

The primary goal is that this is easy to use compared to alternatives such as Unity DOTS. Consumers, including
middleware such as `SimLynx.Features.World`, should write against a small surface that never names storage, threads,
or buffers, so that internals can change later without breaking consumers that follow good practice.

## Terminology

- **Phase** is already taken by the engine lifecycle (Design, Simulation, ...). The whole simulation runs within the
  Simulation phase. The update schedule is built while setting up that phase, during the prior phase (Design by
  default).
- **Pass**: an ordered unit of work within a tick (currently `Update` and `PostUpdate`).
- **Stage**: an independent simulation world (`IStage`), each with its own component instances. The engine always
  spawns one stage, colloquially the **backstage**. It is not special otherwise: games are suggested to use it for
  things that are not really part of their physical world or are purely technical (e.g. player data, or connected
  clients; see [Presentation](./Presentation.md#stages-and-the-backstage)), and to create world stages as they need
  them.
- **Slice**: a contiguous range of instance rows of one entity prototype, handed to a component's update.
- **Schema**: the frozen, compiled description of a component CLR type (declarations, dependencies, handlers, defaults)
  that the simulation uses. A component type has exactly one schema. "Config" is reserved for prototype configuration.
- **Schema definition**: a class (extending `ComponentSchemaDefinition<TComponent>`) that configures a component type's
  schema through a schema builder. See [Component Schema Definitions](#component-schema-definitions).

## Runtime Graph

Entity prototypes compile into immutable component trees. During stage assembly, each concrete component node produces
one component object per stage.

Runtime concepts:

- `EntityPrototype`: design/compiled component tree root.
- `ComponentPrototype`: static configuration for a component (its properties, injection parameters, state defaults).
- `Component`: per-stage, per-prototype runtime object; the API and contract over its instances.
- `ComponentContext`: immutable runtime location in the entity/component tree.
- `InstanceId`: identifies a simulation instance (see [Identity and structural changes](#identity-and-structural-changes)).

Because each component node is a separate object created from its own prototype, the same component CLR type on two
prototypes (e.g. `Pawn.Mover` and `Wolf.Mover`) can have different static configuration (`MaxSpeed`) and different
injected services. Component prototypes participate in DI individually, including prototyped injection parameters.

The tree is strictly 1:1 with its root: every component node has exactly one "slot" per entity instance. Fixed
multiplicity (e.g. four equipment slots) is expressed as named sibling nodes. Anything with variable multiplicity is a
separate entity (see [Dynamic behavior](#dynamic-behavior-enabled-flags-and-effect-entities)).

## Instance Data Model

### Logical model

Each component node logically owns its own table: its declared state columns, indexed by the entity's shared row
numbers. Across the whole entity this is a three-dimensional model (rows × component nodes × columns):

```
            ┌ Transform ──────────────┐ ┌ Mover ──────────┐ ┌ Needs ─┐
 rows       │ position rotation world │ │ velocity        │ │ needs  │
 (Pawn #)   │                         │ │                 │ │        │
```

Consumers only ever see this logical model.

### Initial physical model

The first implementation should be the simplest thing that fits the logical model: one plain `T[]` per declared column
per component node, all indexed by the entity's shared row number, with the entity root managing row allocation and
capacity. Chunking, snapshotting, and other layouts are deferred (see [Deferred Internals](#deferred-internals)) and must
remain invisible to consumers.

### Declaring state

State is declared as fields of handle type, once, directly on the component. **The column type is whatever `T` the
consumer declares**, primitive or struct:

```csharp
public struct NeedsData { public float Hunger, Rest, Joy; }

public class Needs(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceState<NeedsData> needs = default;
}
```

- One handle is one column. Fields grouped in a struct share a column (array-of-structs); separate handles are separate
  columns (structure-of-arrays). This is the only layout decision consumers make.
- Inherited component types declare additional handles; their layout is the base's columns plus their own. No
  `Component<TData>`-style generic chains are needed.
- Column identity is (component node path, declaring type, member name). A subclass's `position` never collides with
  its base's, and two same-typed components in one tree get distinct columns. An attribute may assign a stable external
  name for saves and UGC.
- Unmanaged column types are the expected, fast path. Managed types are allowed as an escape hatch, through the same
  API. The scheduler protects the *column* (the references), not the objects they point to, so managed state should be
  immutable or exclusively owned by its row. This is documented, not enforced.

### Initial values

Because declarations are known without constructing components, a prototype can configure a state's initial value
by state name, alongside the component's ordinary configurable properties:

```
Wolf:
  components:
    Mover:
      MaxSpeed: 9                   # per-prototype constant (component property)
      velocity: { init: [0,0,0] }   # per-instance state, initial value for new rows
```

Per-prototype constants belong in `[Configurable]` component properties, not in columns. They cost no per-instance
memory and are uniform across every slice the component processes.

## Component Boundary and Access

### States are private

An instance state is only reachable through its owning component. The component is the API and contract over its
instances and performs all validation, so no other component can do something it shouldn't to the underlying data.

- `InstanceState<T>` handles are `private` fields, or `protected` if the author deliberately grants subclasses access.
  C# accessibility enforces the boundary at compile time; no runtime ownership checks are required.
- Other components interact through the owning component's public methods.
- Unvalidated direct access is an explicit opt-in by the owner, through a typed accessor:

```csharp
public class Transform(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceState<Vector3> position = default;
    private readonly InstanceState<Quaternion> rotation = default;
    private readonly InstanceState<Matrix4x4> world = default;

    // Explicit opt-in: holders of this Transform may read these columns directly
    public StateReader<Vector3> Position => Expose.Read(position);
    public StateReader<Matrix4x4> World => Expose.Read(world);

    // Writes go through Transform's rules
    public void Translate(in Slice slice, ReadOnlySpan<Vector3> velocity, float dt) { /* validate, write */ }
}
```

`StateReader<T>` / `StateWriter<T>` (names provisional) are the only way another component can pass a foreign column to
a slice. Exposure is declared as an ordinary public property so that it reads as part of the component's API. A field
attribute (`[Expose(Access.Read)]`) is a possible alternative but keeps exposure away from the rest of the public
surface.

No one may attach columns to a component they don't own. Extra per-instance data for an existing component is a new
sibling component added through prototypes.

### Access paths

Consumer code never names storage. It uses exactly two access paths:

1. **Batch**: `slice.Read(handle)` / `slice.Write(handle)`, returning `ReadOnlySpan<T>` / `Span<T>` over the slice's
   rows. Accepts the component's own `InstanceState<T>` or an exposed `StateReader<T>` / `StateWriter<T>`.
2. **Random access**: `handle[instance]`, returning `ref readonly T` / `ref T`.

`Slice` is a `ref struct`, so spans cannot be stored in fields, captured in lambdas, or held across `await`, and `ref`
returns cannot be stored in fields either. No consumer can hold onto memory past the current update. This is what frees
the engine to chunk, snapshot, compact, or relocate data later.

`slice.Write(handle)` is also the single choke point for future features: copy-on-write, dirty tracking, debug-build
access validation, and scheduler access tracking. Initially it can simply return `column.AsSpan(start, length)`.

## Updates and Scheduling

### Updates are messages

All simulation work is delivered by the [message dispatcher](#messages). Every tick, the engine enqueues `Update` and
`PostUpdate` messages with a global scope at their respective delivery points, each a separate pass:

```
Update pass      (ordered by dependency edges, otherwise parallel)
── barrier ──
PostUpdate pass  (same edges)
── end-of-tick messages, structural sync ──
```

The component schema builder is the source of truth for which methods handle which messages, including updates. There
is no reflection-based detection of overrides or marker interfaces:

```csharp
public class Mover(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly ComponentRef<Transform> transform = default;   // ⇒ ordered after Transform
    private readonly InstanceState<Vector3> velocity = default;

    [Configurable] public float MaxSpeed { get; init; }

    private void Move(in TickContext tick, in Slice slice)
    {
        var v = slice.Write(velocity);
        for (var i = 0; i < v.Length; i++)
            v[i] = ClampLength(v[i], MaxSpeed);

        transform.Component.Translate(slice, v, tick.DeltaSeconds);
    }

    internal sealed class Def : ComponentSchemaDefinition<Mover>
    {
        public override void Configure(IComponentSchemaBuilder<Mover> b)
        {
            b.Dependency(x => x.transform).Required();
            b.On<Update>(x => x.Move);
        }
    }
}
```

Components that register no handlers are never scheduled. Pure data/API components, such as a `Health` that only
changes in response to calls or messages, are expected to be common. Handler registrations follow the usual
configuration precedence, so a prototype may later override or disable a handler for its own component.

Registering handlers requires a schema definition even for simple components. A convention layer feeding builder defaults
(e.g. marker interfaces, not method-name matching) is a possible later convenience, not a current goal.

### Ordering from dependencies

A `ComponentRef<T>` is a dependency edge. At every delivery point, a component's handlers run after those of the
components it depends on. This also orders which receivers on one entity see a message first.

- This is conservative and always safe; an opt-out (e.g. `.Unordered()` on the dependency config) may be added later
  for references that exist only for binding.
- When data flows against the reference direction, the work moves to the other pass instead of reversing the edge.
  Mover depends on Transform, but Transform composes world matrices *after* movement: Mover handles `Update`, and
  Transform handles `PostUpdate`.
- Cycles are a Design-time error reported with the path through the tree.

### Conflict analysis falls out of privacy

Because states are private, a component can only touch its own columns, columns exposed by components it references,
and whatever those components' public methods write. All of these require a `ComponentRef`. Therefore:

- components on the same entity with no reference path between them cannot touch the same data and may run in
  parallel with no extra declarations;
- components on different prototypes are always independent;
- the one case requiring attention is two components that both reference (and can write to) a third without being
  ordered relative to each other. This is detectable from the graph at Design time; initially warn and fall back to
  tree order, possibly becoming an error later.

The dependency graph already declared for binding doubles as the conflict graph.

### Scheduling per prototype

Loop ownership is per-prototype: each component object handles the slices of its own prototype. Small prototypes with
few instances are a scheduler concern (batching several tiny slices into one work item), not a data-model concern.

## Dynamic Behavior: Enabled Flags and Effect Entities

The sealed hierarchy is retained; "dynamic" behavior is expressed through occupancy and separate entities.

### Enabled flags (0-or-1)

Every component carries a per-instance enabled flag. Disabled components remain part of the instance (e.g. still
serialized on save).

- Storage is a per-row mask per component node.
- The **effective** enabled state is the node's own flag AND its tree ancestors' AND its required dependencies'. It is
  recomputed at structural sync so delivery only reads one mask.
- Whether a handler runs for disabled rows is declared per handler (see [Enabled modes](#enabled-modes)); by default,
  handlers only run for enabled rows.
- A component may toggle its own rows; toggling another component's rows is a cross-component or cross-entity write
  and follows those rules.

### Effect entities (0-to-n)

States such as "on fire" or "poisoned" are not components. They are separate effect entities associated with their
target. A pawn or wolf has no concept of burning; the `Burning` effect knows how to apply damage or nudge the target's
AI through the target's public contracts.

This is built from [entity links](#entity-links) (an effect holds a cascading link to its target, so it dies with
it) and [messages](#messages) (the effect affects its target only through messages the target chooses to receive).

## Entity Links

Links are the engine's "foreign key" concept for relationships between entities.

### References

`EntityRef` is an unmanaged 8-byte value (packed prototype index, slot, generation) with `IsNull` and equality.
`EntityRef<TContract>` carries the same bits plus a compile-time contract and converts implicitly to `EntityRef`. The
contract only matters when resolving:

```csharp
if (tick.TryResolve(target, out var t))            // t.Component : IDamageable, t.Instance : Instance
{
    var pos = t.Component.Position[t.Instance];   // only what the target chose to expose
}
```

Resolution uses the prototype's slot table plus a `(entity prototype × contract) → component` map built at Design or
lazily. Multiple components on one prototype satisfying the contract is an ambiguity error. References to deleted
instances fail resolution (generation mismatch), so dangling references are always safe.

### Declared links

A link is a distinct, explicitly declared member kind, alongside `InstanceState<T>` and `ComponentRef<T>`. It is a
column of `EntityRef<TContract>`, declared and configured through the component schema builder:

```csharp
public class Burning(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceLink<IDamageable> target = default;
    private readonly InstanceState<float> remaining = default;

    internal sealed class Def : ComponentSchemaDefinition<Burning>
    {
        public override void Configure(IComponentSchemaBuilder<Burning> builder)
        {
            builder.Link(x => x.target)
                .Required()                                  // must be non-null when the instance goes live
                .OnTargetDeleted(LinkDeleteBehavior.Cascade);
        }
    }
}
```

- Only declared `InstanceLink<T>` members participate in link semantics (delete behavior, validation, and later the
  reverse index). An `EntityRef` stored anywhere else (inside a struct state, in a message) is plain data: still safe
  via generations, but ignored by the engine. The engine never inspects fields nested inside state types.
- Delete behaviors: `Weak` (default; may dangle and resolves as dead) and `Cascade` (delete the holding instance when
  the target is deleted). `Restrict` and prototype-level overrides are possible later additions.
- `Required` links are validated when the instance goes live at structural sync.

### Link access

```csharp
var targets = slice.Read(target);            // ReadOnlySpan<EntityRef<IDamageable>>
slice.SetLink(target, i, newTarget);         // per-element write through the engine
pending.Set(target, victim);                 // at spawn
```

Link columns never hand out writable spans. Link writes are rare (mostly at spawn), and routing them through the
engine is the hook for later maintaining a reverse index incrementally.

### One-to-many relationships

Links always point from the "many" side to the "one" side, as with relational foreign keys: an item links to its
container, an effect to its target, a pawn to its faction. Components never hold variable-length reference lists;
"what is in this inventory?" or "is this pawn burning?" are reverse queries over links.

### Initial implementation

- Cascade: at structural sync, collect the tick's deleted IDs in a set, scan only the declared cascade link columns,
  and repeat to a fixed point to follow chains.
- Reverse queries (e.g. `tick.FindLinked(...)`): naive scans over declared link columns, if needed at all initially.
- Later: a reverse index (target → referencing instances) maintained via `SetLink`, spawn, and delete, with identical
  semantics.

## Cross-Instance, Cross-Component, and Cross-Entity Interaction

Working rule:

> Direct access only on the same row, through the owning component's API or explicit exposure. Anything off-row: read
> from stable state, write by message.

- **Cross-component (same entity, same row):** direct and synchronous through `ComponentRef` and the owner's public
  API or exposed accessors. Ordered by dependency edges.
- **Cross-instance (same component, other rows):**
  - reads of other rows must see stable data (not being written in the same pass);
  - writes to other rows are messages to the affected entities;
  - commutative writes (accumulating damage, forces) may later use accumulator columns instead.
- **Cross-entity:** [messages](#messages) by default, with reads of exposed state via resolved
  [links](#entity-links).

A declared, coarse direct cross-entity write (serialized by the scheduler) is a possible later escape hatch for hot
paths, added only if profiling shows a need.

### Contract principle

Define the weakest contract the engine is willing to keep permanently, and implement it naively. Later optimizations
then only add speed or guarantees, never break consumers. In particular, for now:

- message order within a receiver's batch is unspecified;
- a cross-entity read during a pass may observe the target's value from before or after its update in the current
  tick.

### Cross-entity hierarchies

Hierarchical dependent reads across entities (an item carried by a pawn, a rider on a mount) cannot tolerate one tick
of lag per level. Within one entity's tree this is not an issue (same row, direct access in tree order). Across
entities, the intended approach is **levelized propagation** over links:

- the engine maintains each linked entity's depth, changing only at structural sync;
- per-level row lists are rebuilt incrementally at structural sync;
- the propagation pass runs level by level with a barrier between levels; each level reads its parents' committed
  results and writes only its own rows.

This should be a general "propagate over relation R" primitive, with transforms as the first user.

## Messages

### Model

Messages are handled by an **entity-aware message dispatcher** that builds routes for every message type. The
responsibilities are split:

- **Receivers** declare, through the component schema builder, "I accept messages of type `T` on this method", plus
  options such as [enabled mode](#enabled-modes).
- **Senders** declare the message's [destination](#destinations) when it is enqueued: a scope (who it is for) and a
  delivery point (when it is delivered). For now the destination is always given explicitly at enqueue.
- **Message types** carry only the payload. A type implies neither scope nor timing, so for example an `Update` can be
  enqueued for one specific component.
- **The dispatcher** resolves scope to the applicable components using its routes (per message type, per entity
  prototype, the ordered list of receiving component nodes and handlers), the target's prototype and slot tables, and
  enabled masks, and holds each message until its delivery point.

Routes are derived entirely from the sealed blueprints, so they can be computed once during simulation setup. There is
no dynamic runtime subscription, even if the initial implementation behaves like a dynamic bus internally.

Updates are simply engine-sent messages under this model (see [Updates are messages](#updates-are-messages)).

### Destinations

A destination is a scope plus a delivery point, both chosen by the sender at enqueue:

```csharp
tick.Enqueue(dmg, to: targets[i], at: DeliveryPoint.EndOfTick);            // EntityRef converts to an entity scope
tick.Enqueue(new Update(), to: Scope.Component(pawn, brain), at: DeliveryPoint.Update);
```

Broadcast versus addressed is therefore a sender concern:

| Scope | Created by | Recipients |
|---|---|---|
| Global | `Scope.Global` | every receiver of `T` on every prototype, all rows |
| Prototype | `Scope.Prototype(blueprint)` | every receiver of `T` on all rows of that prototype |
| Entity | `Scope.Entity(entityRef)` (implicit from `EntityRef`) | every receiver of `T` on that one entity |
| Component | `Scope.Component(entityRef, componentSlot)` | the receiver of `T` on one specific component of that entity |

Component scopes use a `ComponentSlot<T>` resolved from a [`ComponentKey<T>`](#spawning-and-destruction). Names
(`Enqueue`, `Scope`, `DeliveryPoint`) are provisional; convenience overloads may be added later, but they would only
be shorthand for an explicit destination.

- Within an entity, every interested component receives a copy, in dependency/tree order. Burning does not care who
  handles damage: Health may reduce hit points while an AI component reacts to the same message.
- Messages with no receiver on the target are dropped (warning in debug builds).
- Global and prototype scopes never materialize per-row envelopes, even in the naive implementation.
- The envelope carries only the target. If the receiver needs the sender, the message payload includes it.
- Unmanaged message types are the expected, fast path; managed payloads are allowed as an escape hatch.

### Handler registration and shapes

```csharp
b.On<Update>(x => x.Move);
b.On<Damage>(x => x.TakeDamage).When(EnabledMode.Always);
```

Because the sender picks the destination, a handler must accept any scope at any delivery point. Receivers cannot
restrict accepted scopes for now; this may be added later. The builder accepts a few handler shapes, and
the dispatcher adapts deliveries to whichever shape the receiver chose:

| Shape | Signature | Called |
|---|---|---|
| Run | `(in TickContext, in Slice rows, in T message)` | once per contiguous run of rows receiving the same payload |
| Run, payload ignored | `(in TickContext, in Slice rows)` | as above; convenience for payload-less messages such as `Update` |
| Batch | `(in TickContext, in Slice slice, in Messages<T> messages)` | once per slice with all its messages, as (row, value) pairs |

- A global or prototype broadcast gives a run handler one call per enabled run of each slice (dense), and a batch
  handler a uniform batch (`messages.IsUniform`).
- An entity- or component-scoped message gives a run handler one call with a single-row slice per message, and a
  batch handler the grouped messages for its slice.

Semantically, every delivery is "these rows received this payload"; the shapes are only ergonomics and batching.

```csharp
public class Burning(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceLink<IDamageable> target = default;
    [Configurable] public float DamagePerSecond { get; init; }

    private void Burn(in TickContext tick, in Slice slice)                   // b.On<Update>(x => x.Burn)
    {
        var targets = slice.Read(target);
        var dmg = new Damage(DamagePerSecond * tick.DeltaSeconds, DamageKind.Fire);
        for (var i = 0; i < targets.Length; i++)
            tick.Enqueue(dmg, to: targets[i], at: DeliveryPoint.EndOfTick);
    }
}

public class Health(IComponentContextInfo ctx) : Component(ctx), IDamageable
{
    private readonly InstanceState<float> hp = default;

    private void TakeDamage(in TickContext tick, in Slice slice, in Messages<Damage> messages)   // b.On<Damage>(...)
    {
        var values = slice.Write(hp);
        foreach (var m in messages)
            values[m.Row] -= m.Value.Amount;
    }
}
```

Messages preserve the component boundary (the receiver owns its invariants), batch naturally, and are parallel-safe.
Messages are internal to the simulation: players never send them. Players send
[requests](./Presentation.md#requests), which are validated at the presentation boundary; the work derived from an
accepted request (a [command](./Presentation.md#commands)) may then use messages like any other simulation code.

### Enabled modes

Each handler registration declares which rows it runs for, using effective enabled state:

```csharp
[Flags] public enum EnabledMode { Enabled = 1, Disabled = 2, Always = Enabled | Disabled }
```

- The default is `Enabled`.
- For broadcasts, the dispatcher computes runs from the mask, so run handlers still receive dense slices.
- Cleanup handlers (e.g. for `Destroying`) that must run regardless should declare `.When(EnabledMode.Always)`.

### Delivery points and timing

Delivery points are fixed positions in the tick. Every enqueued message names one:

- `Update` and `PostUpdate`: the engine enqueues global-scope `Update`/`PostUpdate` messages here every tick.
- `EndOfTick`: after `PostUpdate`; the usual choice for cross-entity interaction.
- Structural sync: the engine enqueues entity-scoped `Destroying` and `Spawned` lifecycle messages here.
- Custom delivery points (e.g. a reduced-rate `AIThink`), reduced-rate handlers (`.Every(n)`), and scheduled
  (future-tick) messages are possible later extensions.

[Presentation](./Presentation.md) adds two fixed points around these, which are not message delivery points: player
requests are handled at the start of the tick, before `Update`, and the presentation pass runs after structural sync.

A tick is therefore an ordered list of delivery points:

```
requests → Update → PostUpdate → end-of-tick messages → structural sync:
    resolve deletes (incl. cascades) → Destroying → remove → add spawns → Spawned
→ presentation
```

- A message enqueued for a delivery point that has already passed this tick, or that is currently being delivered,
  is delivered at that point's next occurrence (the next tick). Delivery therefore never loops, and each delivery
  point's queue is swapped before it is delivered.
- Spawns and deletes requested during `Update`, `PostUpdate`, and end-of-tick handlers apply at this tick's
  structural sync; those requested from lifecycle handlers apply at the next.
- At delivery, each entity- or component-scoped message follows a single rule based on its target: **live** →
  deliver; **dead** → drop; **pending spawn** → carry over to the same delivery point in the next tick. That is, a
  message is delivered at the first occurrence of its delivery point at which its target is live.

### Initial implementation

- A per-stage dynamic bus: per delivery point, a `Dictionary<Type, IMessageQueue>` of `MessageQueue<T>` (a `List` of
  envelopes, locked, or unlocked while the schedule is single-threaded). Global and prototype broadcasts are stored as
  single entries.
- Routes (per message type, per prototype: ordered receiver nodes, handlers, enabled modes) are computed lazily and
  cached.
- Delivery groups entity- and component-scoped envelopes by target prototype and invokes handlers, adapting to their
  shape.
- Precomputed routes, pooled arenas, segments, and parallel scatter (see [Deferred Internals](#deferred-internals))
  replace this later without changing the consumer surface.

## Spawning and Destruction

Spawning is by entity: the caller injects the blueprint catalog, spawns from an entity blueprint, and then
initializes the new instance through its components' APIs, reached by a typed component key:

```csharp
public class Trap(IComponentContextInfo ctx, IBlueprintCatalog<Entity> blueprints) : Component(ctx)
{
    private static readonly ComponentKey<Burning> BurningKey = new("burning");

    [Configurable] public Identifier Effect { get; init; } = "core:on_fire";   // which effect, per trap prototype

    private IBlueprint<Entity> effect = null!;
    private ComponentSlot<Burning> burning;

    protected override void Initialize()
    {
        effect = blueprints[Effect];
        burning = effect.Resolve(BurningKey);   // validated once: path exists, type assignable
    }

    private void Spring(in TickContext tick, EntityRef<IDamageable> victim)
    {
        var pending = tick.Spawn(effect);       // deferred; the reference is valid immediately (pending)
        pending.Component(burning).Ignite(pending, victim);
    }
}

// on Burning
public void Ignite(in PendingInstance pending, EntityRef<IDamageable> victim)
{
    pending.Set(target, victim);                // requires the private handle, so only Burning can do this
}
```

- `ComponentKey<T>` is a typed component path, analogous to `TypeId<T>` (which holds a single `Identifier`, whereas a
  component path is a sequence of node names). An empty path may mean "the only `T` in the tree", failing on
  ambiguity.
- Resolving a key against a blueprint produces a `ComponentSlot<T>` (a validated node index), so runtime resolution is
  an array index. The slot resolves to the component object of the current stage.
- `tick.Spawn` reserves a slot immediately; the reference can be stored and messaged in the same tick.
- Unset states receive the prototype's configured initial values.
- `tick.Destroy(ref)` is deferred to structural sync.

Example flow: a trap springs and spawns an "on fire" effect, with `Burning` initializing its link to the pawn → the
effect goes live at structural sync → next tick `Burning` sends `Damage` → end of tick, `Health` reduces HP to zero and
destroys its own instance → structural sync deletes the pawn, cascades to the effect, and delivers `Destroying` to
both.

## Identity and Structural Changes

- `InstanceId` should become a compact handle such as (entity prototype/table index, slot, generation), packed into
  64 bits, instead of `(Symbol Prototype, int Value)`. Generations detect stale references.
- A per-prototype slot → row indirection keeps handles stable across row compaction.
- Adds and deletes are deferred and applied at structural sync at the end of a tick (after end-of-tick messages),
  along with link cascades, required-link validation, lifecycle messages, effective-enabled mask recomputation, and
  (later) snapshot swaps.
- Messages addressed to dead instances are dropped at delivery (generation mismatch); messages to pending spawns carry
  over.

## Current Prototype Integration

The component model is migrated to the current prototyping API (see `Prototypes.md`) and is part of the build;
`SimLynx.Features.World` builds against it. Most behavior is still stubbed (`NotImplementedException`).

- `ComponentPrototype<TComponent>` specializes `Prototype<TComponent>` with the standard
  `(Identifier name, PrototypeConfigSlotCatalog catalog, IPrototypeConfig? parent = null)` constructor, and derives
  abstractness from both explicit prototype state and the abstractness of its component CLR type.
  `EntityPrototype<TEntity>` specializes it for entities.
- Child components are held by `ComponentsConfig<TSubject>` (slot `components`, registered for `Component` subjects by
  `ComponentPrototypingModule`), modeled on `ContextsPrototypeConfig`: an open-keyed map whose slots *are* nested
  `ComponentPrototype`s (a prototype is itself a slot), each with the components config as its parent.
  `Get<TComponent>(givenName)` (or `prototype.Component<TComponent>(givenName)`) gives typed access and attaches the
  child. `Apply` is intentionally a no-op: children are compiled structurally into the entity's `ComponentGraph` (see
  [Component Graphs](#component-graphs)).
- Child component slot names are `Identifier`s whose `Specifier` is the component type's canonical name (the same form
  used for context types) and whose `Qualifier` is the optional given name (`ComponentsConfig.GetComponentName` /
  `TryParseComponentName`). An empty given name is the same as none. Unlike contexts, qualified names are valid here.
- `ComponentAddress` was generalized into `GraphAddress` (`Core/NodeGraphs`), which `ComponentGraph` uses. The older
  `ComponentInfo`, `EntityInfo`, `EntitySystem`, `IEntitySystem`, and `IComponentSelector` shells, and the duplicate
  `Simulation.Systems.ISystem`, were removed in favor of the graph types.
- `InstanceState<T>` keys internally by `TypeId<T>` (its `Tag` is an `Identifier`) and is still a stub (no binding or
  storage). Its schema is `IComponentStateSchema` (state type, tag, declaring member); `InstanceStateInfo` was removed.
- `ComponentDep<T>` was renamed to `ComponentRef<T>`. Its `Component` accessor is bound when the entity's component tree is assembled.
- Schemas are implemented as described in [Component Schema Definitions](#component-schema-definitions): explicit
  declarations through `ComponentSchemaBuilder<TComponent>`, and both schema resolvers.
- `ComponentModelModule` (prototyping, schemas, and the `Entity` schema definition) is registered by `SimulationModule`.
  `Entity.Def` is registered but intentionally empty until the simulation itself is implemented.
- `SimLynx.Features.World`'s `Mover` and `Transform` should still be updated to private states and the access model
  above.

## Component Graphs

Compiling an entity prototype compiles its `ComponentGraph` and stores it in the compiled blueprint's context
(`blueprint.ComponentGraph`). It is assembled entirely through ordinary prototype configs and nested builds:

- **Build levels.** `PrototypeContext` describes one level of a blueprint build: its `Prototype`, its blueprint
  `Context`, its `Base`, and its `Owner` (the build it is nested within; `null` at the top), with
  `Root => Owner?.Root ?? this`. Every compilation begins a level (`PrototypeContext.Begin`); a nested compilation
  passes its owner through `BlueprintCompileRequest.Owner`. A nested build's context starts **fresh**, but can reach up
  to its owner's and root's contexts. This includes context values, whose builds no longer copy their parent's
  context: a value depending on another context reaches up through `Owner` (`PrototypeContext.BeginFrom` begins a
  level nested within a parent builder's).
- **Context drafts.** An `IBlueprintContextDraft` is a context entry that several configs contribute to while the
  blueprint is being built, and that is replaced by its final form when `Draft.Build()` runs (all drafts build first,
  then are replaced).
- **`ComponentGraphConfig<TEntity>`** (slot `component_graph`) is registered **eager**, so every top-level entity
  prototype has one (its predicate excludes nested, owned entities), with a priority between the base config and the
  components config. At the top level of an entity build it adds a `ComponentGraphDraft` to the context if none exists
  and contributes its prototype as a root layer. Because `BasePrototypeConfig` replays base configs first, every entity
  in the chain contributes, oldest first, and none of them compiles anything, so an abstract base whose own graph would
  be invalid does not break its derived entities.
- **`ComponentsConfig.Apply`** contributes its attached children to the node being built, finding the graph draft by
  reaching up through `PrototypeContext.Root` (the root node at the entity level; a registered child node in nested
  builds). Outside an entity build (e.g. a standalone component prototype) it does nothing.
- **Finalization.** Building the draft compiles the graph top-down: each child is compiled with the ordinary
  `IPrototype.Compile`, as a **nested build** (owner: its parent's level) of its most derived prototype, with the
  earlier layers attached for it as `BlueprintCompileRequest.BaseLayers`. Each layer applies its whole config, so a
  nested prototype's own bases are replayed, and its components configs contribute the next level of children: the
  draft identifies a nested build's node by its level's `Owner` and `Prototype`, registered before the child compiles. Every child
  node therefore has its own compiled `Blueprint` (for construction in Phase C). Then dependencies are resolved and
  ordered as below.

Prototyping API additions: `IBlueprint.Context`, `IBlueprintBuilder.Prototype`, `BlueprintCompileRequest.Owner`,
`BlueprintCompileRequest.BaseLayers` (prototypes applied before the compiled prototype's own config, like additional
bases chosen by the caller), `IBlueprintContextDraft`, and `PrototypeContext` became a class with `Prototype`, `Context`, `Owner`, and `Root`.

- `ComponentGraph : ITreeGraph<ComponentNode>, IBlueprintContext` is immutable. `Nodes` is in tree pre-order (parents
  before children), so it doubles as the construction order; `DependencyOrder` places each node after the nodes its
  dependencies resolved to (deterministic depth-first order). Graph selectors work directly on it.
- `ComponentNode` holds its address, slot name (`Identifier`; the prototype name for the root), `GivenName`,
  `ComponentType`, schema, parent/children, resolved `Dependencies` (`ComponentDependencyBinding`), a readable `Path`
  for diagnostics (`wolf/Mover/Transform:head`), its compiled `Blueprint` (`null` for the root, whose blueprint is the
  entity's), and its `Prototypes`, oldest first with the most derived as `Prototype`: the entity's inheritance chain
  for the root, or the prototypes attached for a child by each of its parent's layers (their own bases apply but are
  not listed).

Assembly rules:

- A child is **attached** once its config exists (`Get<T>()` or any configuration of it); merely looking up a slot
  does not attach it.
- Children are merged **by slot name** across the layers which contribute them (oldest first), including a nested
  prototype's own bases. A derived entity therefore inherits its base's children and can further configure them.
- `Reset()` on a layer's config discards the layers before it (as for contexts).
- Siblings are ordered by slot name (type, then given name), independent of the order slots were accessed.
- **Duplicates** cannot occur: a slot name is a (type, given name) pair, so two siblings of one type need distinct given
  names. This answers the former open question about identity of same-typed components.
- Abstract components cannot be attached (compile error).
- Not yet supported: **removing** an inherited child, and **replacing** one with a different type (e.g. `Mover` with
  `FastMover`), as these are different slot names.

Dependency resolution runs against the complete tree: each dependency's selectors are tried in order, and the first
selector with any matching candidates decides it (one match binds; several is an ambiguity error). Matching is by
assignability, or type equality under `Exact`; a component never matches itself. Unmatched `Required` dependencies are
errors; optional ones stay unbound. Cycles are errors reported with their path. All errors (including schema failures
and abstract components) are aggregated into one `ComponentGraphException` (a `PrototypeCompilationException`).

Not yet done: warnings for unordered components that both reference a third (see
[Conflict analysis](#conflict-analysis-falls-out-of-privacy)), just-in-time dependencies, and binding/construction
(Phase C).

## Component Member Declarations

State and dependency members are declared once, as fields on the component, and **explicitly declared** in the
component's schema definition. Nothing about a component's schema is discovered by reflection: reflection-based
discovery leaves too many edge cases open (auto-property backing fields, overridden and hidden members, private base
members, computed properties), so the schema contains exactly what definitions declare.

```csharp
public class Mover(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly ComponentRef<Transform> transform = default;
    private readonly InstanceState<Vector3> velocity = default;
    private readonly InstanceState<Vector3> acceleration = default;

    internal sealed class Def : ComponentSchemaDefinition<Mover>
    {
        public override void Configure(IComponentSchemaBuilder<Mover> b)
        {
            b.Dependency(x => x.transform).Required();
            b.State(x => x.velocity);
            b.State(x => x.acceleration).WithTag("accel");
        }
    }
}
```

- `b.State(x => x.field)` declares an `InstanceState<T>` field as an **unmanaged** state column (`where T : unmanaged`),
  the expected fast path. `b.ManagedState(x => x.field)` declares a **managed** one (any `T`), the escape hatch. The
  two are separate entry points because C# cannot overload on constraints alone; a field must keep one style across
  all definitions, and the schema records it (`IComponentStateSchema.IsUnmanaged`). Nothing behaves differently per
  style yet.
- Both return `IComponentStateBuilder<TValue, TStyle>`, where `TStyle` is the abstract marker `UnmanagedStateStyle` or
  `ManagedStateStyle` (both deriving from `StateStyle`). As with the registration style of Autofac's
  `IRegistrationBuilder<TLimit, TActivatorData, TRegistrationStyle>`, configuration for every style is declared on the
  interface or as extensions constrained `where TStyle : StateStyle`, and style-specific configuration as extensions
  constrained `where TStyle : UnmanagedStateStyle` (or `ManagedStateStyle`). The markers are abstract rather than
  sealed because sealed classes cannot be used as constraints.
- A state's tag defaults to the field name; `.WithTag(...)` assigns a stable external name (for saves and UGC) instead
  of an attribute. Tags must be unique among the states declared by one component type.
- `b.Dependency(x => x.field)` declares a `ComponentRef<T>` field as a dependency accepting components assignable to
  `T`. Dependencies also declare update ordering.
- `InstanceLink<T>` fields will be declared the same way (`b.Link(...)`).
- Message handlers (including updates) are registered explicitly through the component schema builder.
- Per-prototype constants are ordinary `[Configurable]` properties, handled by the prototype property config exactly as
  for any other prototype subject. They have no special meaning for, and are not part of, component schemas.
- Rich configuration belongs in component schema definitions or prototype configuration, not attributes.

Rules, as implemented:

- Handles must be **instance fields** declared by the component type or one of its base types, of exactly the declared
  handle type. Properties are rejected. Expression selectors must directly select a field of the lambda parameter.
- A nested `Def` can select the outer component's private fields. Each type's definition declares its own private
  fields, and a derived type's definition may further configure members it can access (e.g. `protected` ones) that a
  base definition declared: declaring the same field again configures the same entry.
- The schema lists declarations in order, with the oldest base type's definitions first. Member identity is the
  declaring type plus field, so same-named fields on a base and derived type are distinct declarations.
- Undeclared handle fields are not part of the schema. Selecting a private handle in a definition counts as a use, so
  a private handle that is never declared (nor otherwise read) produces an unused-field warning (CS0414).
- A nested `Def` in a derived component hides its base's nested `Def` (CS0108), so derived definitions use
  `internal new sealed class Def`.
- Invalid declarations fail schema compilation with a `ComponentSchemaException` naming the failing definition.

Schemas are compiled without constructing a component. A component constructor consumes ordinary DI services and
context information, but does not declare or alter its state layout or dependencies.

## Component Schema Definitions

A component CLR type's **schema** is compiled from **schema definitions**. Definitions configure information that must
be known during design, well before any component is instantiated, which is why they are separate classes rather than
implemented by the component itself. Any component with states, dependencies, or handlers needs a definition, since
those are only ever declared explicitly (see [Component Member Declarations](#component-member-declarations)).

```csharp
public class Mover(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly ComponentRef<Transform> transform = default;

    internal sealed class Def : ComponentSchemaDefinition<Mover>
    {
        public override void Configure(IComponentSchemaBuilder<Mover> b) => b.Dependency(x => x.transform);
    }
}

// registration: the container instantiates the definition (once per design), so it may have services injected
builder.RegisterComponent<Mover.Def>();
```

- `IComponentSchemaDefinition` is the non-generic form, exposing `ComponentType`.
  `IComponentSchemaDefinition<in TComponent>` adds `Configure(IComponentSchemaBuilder<TComponent>)`. It is
  **contravariant**, so a definition for `Mover` is also a definition for every type derived from `Mover`.
- Definitions extend the abstract `ComponentSchemaDefinition<TComponent>`, which implements `ComponentType`. Extending
  a generic class fixes the component type, so a definition is for exactly one component type.
- Definitions do **not** subclass one another: component inheritance is handled by applying the definitions of each
  base type (below). Subclassing would apply base configuration twice and, if the subclass also implemented the
  derived interface, make the component type ambiguous. Definitions should be `sealed`, stateless, and safe to replay.
- `RegisterComponent<TDefinition>()` registers the definition type with the container (which instantiates it, so
  definitions may have services injected) as the interfaces it implements: the `IComponentSchemaDefinition<TComponent>`
  of its *exact* component type, and the non-generic `IComponentSchemaDefinition`. The component type cannot be read
  from `ComponentType` at registration time, as no instance exists yet; the implemented interface carries the same
  information. This is sufficient for now; revisit it if relying on the implemented interface ever becomes a
  problem (e.g. a definition implementing it for more than one component type).

### Builders

`IComponentSchemaBuilder<out TComponent>` is **covariant**, so one builder object, created for a concrete component
type, can be passed to the definitions of that type and of each of its base types:

- The schema consumer, generic over the concrete type (e.g. `FastMover`), creates a single
  `ComponentSchemaBuilder<FastMover>` and passes it to every `IComponentSchemaDefinition<FastMover>`, which by
  contravariance includes `Mover`'s and `Component`'s definitions, in order from the oldest base type. Everything is
  statically typed; no casts or reflection are needed once the generic argument is known.
- Members on the builder interface must be variance-safe. Primitives take reflection data (e.g.
  `Dependency<TDependency>(MemberInfo)`); delegate parameters such as `On<TMessage>(Action<TComponent, TMessage>)` are
  also allowed. Strongly-typed conveniences that are not variance-safe, notably anything taking an
  `Expression<Func<TComponent, ...>>`, are extension methods over those primitives (`ComponentSchemaExtensions`).
- The non-generic `IComponentSchemaBuilder` exposes the concrete `ComponentType` being built, which may be derived from
  the type a given definition is for.
- Following Autofac's `IRegistrationBuilder<TLimit, TActivatorData, TRegistrationStyle>`, extra type parameters
  describing the *kind* of builder (with extension methods constrained on them) may be added if a second builder kind
  appears, e.g. to separate component-type defaults from per-prototype configuration. Not needed yet.

### Dependency configuration

- `b.Dependency(x => x.member)` returns a builder over one shared draft per member, so a derived type's definition
  builds on its base types' configuration: selectors append (searched in order), and modes are transformed in turn.
- With no `From*()` selector configured, a dependency searches its **siblings** (`SiblingSelector`).
- Modes: `Required` (a missing match is an error), `Exact` (the type must match exactly, not by assignability), and
  `Explicit` (never satisfied by a just-in-time component; see below).
- **Not yet implemented: just-in-time (implicit) dependencies.** A dependency that is not `Explicit` is intended to be
  satisfiable by synthesizing a component of the dependency type (if concrete) and attaching it where the selector's
  `IGraphJITSelector.SelectJITEdges` indicates (e.g. as a sibling for `SiblingSelector`, as a child for
  `ConnectedSelector`). The selectors provide the attachment points, but graph compilation does not synthesize nodes
  yet, so until it does, `Explicit` has no effect and unmatched dependencies behave as if explicit.

### Resolution

- `IComponentSchemaDefinitionResolver` collects definitions for a component type by walking its CLR hierarchy from
  `Component` to the type itself, resolving each level's *exact* registrations from the container. Autofac's
  contravariant registration source must not be used: it would return base definitions a second time, in no
  guaranteed order.
- `IComponentSchemaResolver` returns the single `IComponentSchema` of a component type (`GetSchema(Type)`).
  `IComponentSchemaResolver<TComponent>` returns the typed `IComponentSchema<TComponent>` (`GetSchema()`).
- The non-generic resolver is the single source: it compiles each schema once per design (cached), obtaining the
  generic argument for `ComponentSchemaBuilder<TComponent>` through a `MakeGenericMethod` call. The generic resolver is
  an open-generic registration which delegates to it. Both are hidden from consumers.

### Precedence

Component schemas are shared per component CLR type; prototype configuration is layered over the schema rather than
written into it. Component-type defaults must not be stored as ordinary own-prototype overrides, or a derived
prototype's replayed defaults could incorrectly override explicit configuration inherited from its base prototype.

The preferred precedence is:

1. builder defaults (e.g. field names as state tags, sibling search for dependencies);
2. schema definitions for component CLR base types, from the oldest base to the concrete type;
3. schema definitions for the component CLR concrete type;
4. effective prototype configuration, from the root prototype to the current prototype.

Schemas should be compiled during an explicit design-time step, not from a prototype constructor body, where
property-injected prototype state may not yet be available.

## Blueprint Compilation

Component blueprint construction should be separated from runtime component construction. Because dependencies may
target parents, children, or siblings, they cannot be resolved while compiling a child component in isolation.

The entity-root compilation pipeline should be:

1. Resolve the effective state and dependency declarations of each component CLR type (its schema).
2. Apply each component CLR type's schema (compiled from its schema definitions, base-to-derived).
3. Assemble the complete effective component prototype tree, including prototype inheritance.
4. Apply effective prototype-specific configuration (properties, injection parameters, state initial values).
5. Resolve dependency selectors against the complete tree.
6. Validate missing, ambiguous, duplicate, or incompatible bindings.
7. Build the dependency/ordering graph; reject cycles and report unordered conflicting writers.
8. Allocate and freeze column layouts and member-binding plans.
9. Produce an immutable component blueprint tree.

Dependency selectors should preferably be declarative data--contract type, name, search scope, cardinality, and matching
mode--rather than opaque callbacks. This keeps them statically resolvable during blueprint construction and makes the
same model accessible to data-driven UGC and tooling.

## Runtime Construction and Initialization

The runtime should populate the members that declared states and dependencies. Reflective assignment to non-public,
instance `readonly` fields is acceptable for the initial implementation because it happens once during graph assembly,
before the graph is published, and avoids declaring each member a second time. Generated binders can later replace
reflection for trimming, AOT, diagnostics, or startup performance without changing the authoring model.

The runtime lifecycle should be:

1. Allocate the component contexts/nodes for the complete blueprint tree, and the entity's column storage.
2. Construct component instances top-down using ordinary dependency injection. State and component handles remain
   unbound defaults during constructors and must not be accessed or published.
3. After every component object exists, assign all `InstanceState<T>` and `ComponentRef<T>` fields/properties from the
   compiled binding plans. Binding may walk bottom-up, but its order should not affect correctness.
4. Invoke component initialization, normally bottom-up so contained children initialize before their parent.
5. Publish the completed component graph for simulation use and register its passes with the stage's schedule.

All component references are guaranteed to be bound before initialization starts. Bottom-up tree order does not imply
that arbitrary sibling, parent, or cyclic dependencies have already initialized. If that guarantee becomes necessary,
add either a graph-wide ready phase after all initialization or explicit initialization-ordering dependency edges that
must be acyclic.

Any binding or initialization failure discards the incomplete graph. Once published, handles and layouts are immutable.

### As implemented

Creating an entity from its blueprint (e.g. `blueprint.CreateInstance(container)`) assembles its `ComponentTree`,
hooked into the entity blueprint's creation handlers by `ComponentGraphConfig` (`ComponentTreeAssembler`):

1. Before the entity is created, a `ComponentContext` (`IComponentContextInfo`: `Prototype`, `Name` (the slot
   `Identifier`), `Node`, `Tree`) is allocated for every node, and the root's is injected into the entity.
2. After the entity is created, every other component is constructed top-down (tree pre-order) from its node's
   compiled blueprint, with its context injected alongside ordinary DI services. Prototype configuration from every
   layer (properties, parameters, contexts) applies as for any blueprint.
3. Every resolved dependency's `ComponentRef<T>` field is bound reflectively from the schema's `FieldInfo` (no member
   discovery). Unsatisfied optional dependencies stay unbound (`IsBound`, `TryGet`; `Component` throws).
4. `Component.Initialize()` (protected, virtual) runs bottom-up (reverse pre-order).
5. The tree is published (`IsPublished`), reachable from `Entity.Components` and every component's `Context.Tree`.

Any failure throws a `ComponentAssemblyException` (failing node, stage: construction, binding, or initialization),
after disposing the `IDisposable` components constructed so far.

Spawning from a compiled registry catalog works the same as from a blueprint (tested by compiling the registry in a
nested scope, as the simulation's catalog is). The simulation phase itself cannot be entered yet: `SimulationPhase`
requires a `Metronome` which nothing registers. Note also that `IBlueprintCatalog<T>`'s own lookups (indexer,
`ContainsKey`, `TryGetValue`) are ambiguous, as it is a dictionary of both typed and untyped blueprints; consumers
currently need the typed `IReadOnlyDictionary` view.

Not yet done: binding `InstanceState<T>` handles (instance storage is out of scope), and per-stage component objects
(a tree is currently created per spawned entity, not per stage).

## Deferred Internals

These are potential paths to take and keep in mind. None should come first, and all must fit behind the consumer
surface above (handles, `Slice`, exposed accessors, messages) without changing consumer code.

### Column storage

- **Chunked columns:** fixed rows-per-chunk per entity prototype (likely derived from a byte budget at Design), SoA
  within a chunk. Avoids whole-column reallocation on growth; chunk boundaries become natural slice/work-item
  boundaries; enabled masks and dirty bits live per chunk (groundwork for save deltas and presentation change detection).
- **Layout-keyed tables:** prototypes with identical layouts could share storage, with one prototype per chunk so
  per-prototype constants still hold within a slice. Mitigates fragmentation from many small UGC prototypes.
- **Unmanaged vs. managed:** branch internally on `RuntimeHelpers.IsReferenceOrContainsReferences<T>()`, which the JIT
  folds per instantiation, so one generic API serves both paths.

### Column snapshots (stable reads of data being written)

Only needed when a column has a writer and an off-row reader that are unordered within the same pass. The scheduler can
determine this from access information; consumers should not need to annotate it (a `[Buffered]` hint/override at
most). Options, in order of preference:

- **Per-chunk copy-on-write:** a snapshot is an array of chunk pointers; the first write to a chunk in a pass copies it
  from a pool (checked once per `slice.Write`, not per element); swap and return copies to the pool at the barrier.
  Memory scales with chunks actually written, degrading to a double buffer for densely written columns.
- **Full double buffer:** simplest; appropriate when nearly every row changes every pass.
- **Delta log:** for rare writes to large columns; equivalent to messages to one's own prototype.

### Message buffers

- **Pool** of fixed-size typed blocks (`Envelope<T>[]`, e.g. 16 KB), reused across ticks for zero steady-state
  allocation.
- **Arena** per worker thread per message type: the current block plus a cursor; appends are a bounds check and a
  struct write; a full block is replaced from the pool with no copying.
- **Segment** per work item: the `(block, start, count)` ranges it wrote plus per-target-prototype counts. Segments are
  ordered by the compiled schedule, so concatenating them gives deterministic message order regardless of which thread
  ran which work item.
- **Flush:** prefix sum over counts, then one stable linear scatter into contiguous per-target inboxes (resolving
  `InstanceId` to row and dropping stale targets), deliver per target prototype in parallel, return blocks to the pool.
  Row-sorted inboxes (radix sort) are opt-in. Scatter can be parallelized per segment with a larger prefix sum.
- **Accumulator columns** for commutative writes, with per-thread partials merged at the barrier, avoid message
  buffering entirely.

### Scheduling

- Batch tiny slices from small prototypes into single work items.
- Finer-grained access declarations (per-column read/write) if the reference-graph conflict model proves too coarse.
- Mid-tick message delivery barriers as an opt-in, if one-tick delivery proves too slow for some interactions.

## Current Leaning

- Component fields/properties are the single declaration source for state, dependencies, and per-prototype constants.
- A column is whatever `T` the consumer declares; consumers choose grouping.
- States are private to their component; direct foreign access requires explicit exposure via accessors.
- Consumers access data only via `Slice` (a `ref struct`) and handle indexers; they never name storage.
- All simulation work is message handling: updates are engine-sent global messages at fixed delivery points, and the
  component schema builder is the source of truth for handlers (`b.On<T>(...)`).
- `ComponentRef` implies ordering at every delivery point; privacy plus the reference graph gives conflict analysis.
- Loop ownership is per-prototype component object.
- 0-or-1 behavior via enabled flags (handlers declare an enabled mode, default enabled-only); 0-to-n behavior via
  effect entities linked to their targets.
- Off-row writes are messages; cross-entity hierarchies use levelized propagation.
- Entity relationships are explicitly declared `InstanceLink<T>` members (weak by default, cascade opt-in), pointing
  from the many side to the one side.
- An entity-aware dispatcher routes messages: receivers declare handlers per message type; senders always declare a
  destination at enqueue (scope: global, prototype, entity, or component; plus delivery point), independent of the
  message type.
- Spawning is by entity blueprint (from the injected blueprint catalog); new instances are initialized through their
  components' APIs, reached via typed `ComponentKey<T>` paths.
- Start with one `T[]` per column; all high-performance internals are deferred behind the same surface.
- Declare members explicitly in schema definitions (no reflection-based discovery), and validate them during
  prototype blueprint construction, without constructing components.
- Compile DI-registered schema definitions into one schema per component CLR type (base-to-derived, one builder),
  and layer prototype configuration over the schema rather than into it.
- Compile and resolve components as a complete entity-root graph rather than independent child blueprints.
- Construct top-down, bind after the complete graph exists, initialize bottom-up, and publish only after success.
- Use reflective binding initially and retain source generation as an optional optimization/tooling path.

## Initial Implementation Steps

1. ~~Migrate the component model to the current prototyping API and bring it back into the build.~~ Done; see
   [Current Prototype Integration](#current-prototype-integration).
2. Complete component prototype config behavior:
    - ~~construct and expose nested component prototypes~~ (done: `ComponentsConfig<TSubject>`);
    - ~~compile attachments into an entity-root component graph~~ (done: `ComponentGraph`);
    - ~~define inheritance and duplicate-component rules~~ (done); removal and replacement are deferred;
    - ~~integrate component contexts and dependency binding~~ (done: `IComponentContextInfo`, `ComponentRef<T>`
      binding); instance state binding comes with instance storage (step 9).
3. ~~Declare `InstanceState<T>` and `ComponentRef<T>` members.~~ Done, explicitly through the schema builder rather
   than by reflection. Per-prototype constants stay ordinary `[Configurable]` prototype properties, outside the schema.
4. ~~Implement schema compilation: `ComponentSchemaBuilder<TComponent>` and the `IComponentSchemaResolver`
   implementations.~~ Done.
5. Define configuration-source precedence between builder defaults, schema definitions, and prototype configs, including
   state initial values. Partly done: builder defaults, then schema definitions from the oldest base type, form the
   schema; prototype configuration (properties, parameters, contexts, children) layers over it per node, across the
   inheritance chain and base layers. State initial values remain.
6. ~~Implement entity-root, multi-pass component blueprint compilation with aggregated validation diagnostics and the
   dependency/ordering graph.~~ Done; see [Component Graphs](#component-graphs).
7. ~~Define the immutable runtime component context tree and member-binding plans.~~ Done (`ComponentGraph`,
   `ComponentTree`, `IComponentContextInfo`); bindings come from the schema's fields rather than separate plans.
8. ~~Implement top-down construction, post-construction reflective binding, bottom-up initialization, and atomic graph
   publication/failure behavior.~~ Done; see [Runtime Construction and Initialization](#runtime-construction-and-initialization).
9. Implement simple column storage (one `T[]` per column, shared row indexing), `InstanceId` handles with generations,
   and deferred adds/deletes at structural sync.
10. Implement `Slice`, handle indexers, and `Expose.Read`/`Expose.Write` accessors.
11. Implement builder-based handler registration (`b.On<T>(...)`, handler shapes, enabled modes) and a naive
    dispatcher: global-scope `Update`/`PostUpdate` passes ordered by dependency edges, initially single-threaded.
12. Implement enabled flags and effective-enabled computation.
13. Update `SimLynx.Features.World` (`Transform`, `Mover`) to the new model as the first real consumer. Its schema
    definitions declare their states and dependencies, and `WorldModule` registers them, but nothing registers the
    module yet, and the components still use `protected` handles.
14. Implement `EntityRef`/`EntityRef<T>`, resolution, declared `InstanceLink<T>` members with weak/cascade behavior,
    `ComponentKey<T>`/`ComponentSlot<T>`, spawn/destroy from blueprints, and naive cascades.
15. Extend the dispatcher with explicit destinations at enqueue: prototype, entity, and component scopes; the
    `EndOfTick` delivery point; and `Spawned`/`Destroying` lifecycle messages.
16. Later: parallel scheduling, precomputed routes, reverse link index, levelized propagation.
17. Later: items under [Deferred Internals](#deferred-internals), generated binders, and compile-time diagnostics.

### Current slice: component graphs and schemas

Goal: entities and their component trees can be compiled and spawned (component objects constructed and bound), with
basic tests. No instances, storage, scheduling, or messaging.

- **Phase 0 (done):** `ComponentDep<T>` → `ComponentRef<T>`; `Entity.Def` emptied (TODO until the simulation); fixed
  `FromSiblings()` (used `ConnectedSelector`) and `SiblingSelector.SelectJITEdges` (now the origin's parent).
- **Phase A (done):** explicit state and dependency declarations (`b.State(...)` / `b.ManagedState(...)` with a
  style-typed state builder, `b.Dependency(...)`; fields only,
  no reflection-based discovery), the schema model (`IComponentStateSchema`, `IComponentDependency` with
  `DependencyType`), `ComponentSchemaBuilder<TComponent>` (sibling selector by default), both resolvers, and
  `ComponentSchemaException`.
- **Phase B (done): component graph, one per entity prototype.** See [Component Graphs](#component-graphs).
  `ComponentsConfig.Apply` is a no-op (children compile structurally, so nothing double-applies with
  `BasePrototypeConfig`'s replay); the old shells and duplicate `ISystem` were removed. `IComponentContextInfo.Name` is
  now the slot `Identifier` (Phase C). Just-in-time dependencies remain deferred.
- **Phase C (done): spawning component trees.** Creating an entity from its blueprint assembles its `ComponentTree`;
  see [Runtime Construction and Initialization](#runtime-construction-and-initialization).

## Open Questions

- Should `handle[instance]` random access work anywhere, or only within an update context where the engine can verify
  legality (friendlier vs. safer for threading and future access enforcement)?
- Exposure syntax: `Expose.Read(...)` properties vs. field attributes; exact names of `StateReader<T>` /
  `StateWriter<T>`.
- Is plain C# visibility sufficient for exposed accessors, or is finer control (e.g. same-tree only) needed?
- What is the string form of a `ComponentKey<T>` path for prototype configuration and UGC, and should it reuse
  `Identifier` per path segment? (Deferred: relates to another planned feature.)
- Later: should receivers be able to restrict which scopes they accept?
- Cross-entity writes remain partially open: are messages plus a possible declared escape hatch sufficient?
- Should the dependency config offer an `.Unordered()` opt-out from the start?
- Which dependency relationships, if any, impose initialization order beyond containment order?
- Later: **transient entities**, which are never saved (e.g. [clients](./Presentation.md#client-entities)). Most
  likely an `IsPersistent`-style property or schema declaration on entity prototypes. What happens to links from
  persistent entities to transient ones when saving?
- **Cross-stage references**: stages are otherwise independent, but [Presentation](./Presentation.md) needs entities
  in world stages to link to entities in the backstage (e.g. an owner faction, or a membership in a group), with
  memberships resolving across stages. When do such reads see the other stage's state (e.g. only changes committed at
  structural sync), so that stages keep running in parallel? Are references between any two stages allowed, or only
  into the backstage?
