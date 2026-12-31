# Prototype Implementation Plan

Status: core architecture settled and working end to end; properties migrated; context prototypes implemented.

Last reviewed against `SimLynx/Design/Prototyping` after the context prototype work and refactor cleanup (on top of
`190dc02`). The whole solution builds, including the component model (migrated onto this API; see `ComponentModel.md`)
and `SimLynx.Features.World`, and `SimLynx.Tests` passes (30 tests).

## Intent

Prototypes provide runtime-defined "is a" relationships, a code-first configuration surface, and a place to move
reflection and configuration work out of the simulation hot path.

The implementation has an explicit phase split:

- Mutable prototypes and their configs live in the Design lifetime.
- Prototypes compile into immutable blueprints, collected into a read-only blueprint catalog for the Simulation
  lifetime.
- Blueprints construct subjects (via Autofac by default) and run compiled pre-create and post-create handlers.

## Architecture

The refactor replaced the previous "slot holds many named configs and configures a builder" design
(`PrototypeConfigSlot<TSubject, TConfig>`, `PropertyConfigSlot`, `PrototypeConfigSlotOptions`) with a uniform tree of
**configs**, **slots**, and **slot maps**.

### Configs

- `IPrototypeConfig` is the unit of configuration. Every config has a `Name`, the `Slot` that holds it, and supports
  `Clear()`, `Reset()`/`IsReset`, `Validate()`, `CopyTo(other)`, and `Apply(IBlueprintBuilder)`.
- `IPrototypeConfig<TSubject>` is a config for a specific subject type and applies to an `IBlueprintBuilder<TSubject>`.
  The untyped `Apply` forwards to the typed one when the builder's subject matches, and otherwise is a no-op.
- Untyped configs (such as `ParametersPrototypeConfig`) are allowed in any subject's slot map and apply through the
  untyped `Apply`.
- `Apply` returns whether anything was applied. It must only register snapshotted behavior on the builder (see
  [Compilation contract](#compilation-contract)).
- Base classes:
    - `PrototypeConfigBase` / `PrototypeConfigBase<TSubject>`: slot/name plumbing, reset semantics, typed `Apply`
      dispatch.
    - `ValuePrototypeConfigBase<TValue>` (`IValuePrototypeConfig<TValue>`): a config that produces a value. It holds an
      optional `ValueFactory` (setting one marks the config as reset), ordered `Configure`/`PostConfigure` delegates,
      and default-factory rules (value types and nullable types → `default`; concrete classes with a parameterless
      constructor → `new()`). The delegates compile into a single expression-tree configuration via
      `CombineConfigurations()`, and `TryCreateProvider()` combines factory + configurations.

### Slots

- `IPrototypeConfigSlot` is a lazy holder for one config: `Name`, `Parent` config, `Config` (created on first access),
  and `HasConfig`.
- `PrototypeConfigSlotBase<TConfig>` is the standard lazy implementation, with `FromFactory` (delegate) and
  `FromContainer` (Autofac resolve, passing the slot as a covariant typed parameter) variants.
- Because `HasConfig` is only true once a config is touched, untouched slots cost nothing and are skipped during
  compilation.

### Slot maps

- `IPrototypeConfigMap` is a config that is itself a map of named slots: an indexer (`this[Identifier]`), `Keys` (all
  names that *could* have a slot, or empty if open-ended), and `CurrentSlots` (slots created so far). The typed
  `IPrototypeConfigMap<TSlot>` is covariant in the slot type; it is intentionally not an `IReadOnlyDictionary` because
  of variance and interface unification issues.
- `PrototypeConfigSlotMapBase<TSlot>` is the standard implementation: it lazily creates slots per key through
  `TryCreateSlot`, caches negative lookups, and provides `ConfiguredSlots` and `ApplyAllConfigured(builder, filter)`.
  Slots apply in `OrderForApply` order, which defaults to creation order and is overridden where order matters.
- Maps nest: a map config sits in a slot of its parent map, so a prototype is a tree of configs.
- `map.GetConfig<TConfig>(name)` returns a slot's config if it is a `TConfig`. Slots are only covariant in their config
  type, so the check is on the config, not the slot.

### Prototypes

- `IPrototype` *is a slot*: `IPrototypeConfigSlot<IPrototypeConfigMap>`. The prototype's `Config` is its root config
  map. It also exposes `Base`, `IsAbstract`, `SubjectType`, and `Compile(BlueprintCompileRequest)`.
- `Prototype<TSubject>(name, catalog, parent = null)` extends
  `PrototypeConfigSlotBase<SubjectPrototypeConfig<TSubject>>`. Top-level prototypes have no parent; nested ones (such
  as context prototypes) have the config that holds them as parent.
- Its root config, `SubjectPrototypeConfig<TSubject>` (`ISubjectPrototypeConfig`), is a map populated from the
  `PrototypeConfigSlotCatalog`. It also has:
    - `ApplyLocal(builder)`: applies only the prototype's own configs, skipping the base prototype slot;
    - a value half (`ValueFactory`, `Configure`). Ordinary subject prototypes don't use it; context prototypes use it to
      create and transform their value.
- `Compile(request)` creates a `Blueprint<TSubject>.Draft` that resolves `TSubject` from the container, copies the
  request's initial context into it, applies the root config, and builds the blueprint.
  `prototype.Compile(container)` is shorthand for a request with no initial context.
- `Base` is stored in the `BasePrototypeConfig<TSubject>` config (slot name `prototype`), not on the prototype object
  itself. Assigning a base checks that the derived subject type is assignable to the base's subject type, and rejects
  a base that is, or extends, the owning prototype (a cycle). The base may be changed during the Design lifetime;
  `PrototypeRegistry` is stricter and does not allow a registered prototype's base to change.
- `Extends(...)` walks the `Base` chain. `config.Prototype` finds the prototype that owns any config in the tree.

### Config slot catalog

`PrototypeConfigSlotCatalog` is the DI-driven registry of which configs a subject prototype can have.

- A `Definition` names a slot and gives its config type, which is either closed or an open generic with exactly one
  type parameter (closed with the prototype's subject type). A definition can also set `Priority`, `Eager` (create the
  config as soon as the slot map exists), and a `Predicate` over the parent config.
- `builder.RegisterPrototypeConfigSlot(def)` registers a `PrototypeConfigModule`, which registers the definition and
  the config type, keyed by slot name (`RegisterGeneric` for open generics, `RegisterType` otherwise).
- The catalog stable-sorts definitions by descending priority, keeping registration order for equal priorities. Slot
  names must be unique.
- `Entry.TryCreateSlot<TSubject, TConfig>` closes the config type for the subject. It skips the entry if the generic
  constraints fail, the closed type is not a `TConfig`, the predicate rejects the parent, or the keyed service is not
  registered. Otherwise it returns a `Slot<TConfig>` that resolves the keyed config, passing the slot and parent as
  covariant typed parameters.
- `SlotMap<TSubject, TConfig>` is the catalog-backed slot map used by `SubjectPrototypeConfig<TSubject>`. Configured
  slots apply in catalog order, regardless of which slots were accessed first.

Built-in definitions (`PrototypingModule`):

| Slot         | Config                        | Priority           | Notes                                      |
|--------------|-------------------------------|--------------------|--------------------------------------------|
| `contexts`   | `ContextsPrototypeConfig`     | VeryHigh \| Higher | Context prototypes; must resolve first.    |
| `prototype`  | `BasePrototypeConfig<>`       | VeryHigh           | Inheritance.                               |
| `properties` | `PrototypePropertiesConfig<>` | High               | Eager.                                     |
| `parameters` | `ParametersPrototypeConfig`   | Low                | Autofac injection parameters (pre-create). |

### Inheritance

Inheritance works by *layering*, not by flattening configs. `BasePrototypeConfig<TSubject>.Apply` applies the base
prototype's root config to the **same** builder, which recursively applies its own base first. It then records the
base in `PrototypeContext`. Because the base slot has a higher priority than everything except `contexts`, the oldest
ancestor's behavior is registered first and each descendant's handlers run after it, so later (more derived)
configuration wins.

`CopyTo` still exists on configs and slots for any config that needs to *merge* base and derived state instead of
layering handlers. Nothing calls it today.

`IsReset` is meant to let a config act "as if first", discarding inherited configuration for that feature. Context
prototypes enforce it (see below). For other configs it is not enforced yet: under layering, a reset config cannot
remove handlers its base has already registered. See open questions.

### Blueprints

- `IBlueprintBuilder` / `IBlueprintBuilder<TSubject>` is the compile-time surface given to configs: a typed `Context`
  dictionary, the compilation's `Container`, `ConfigurePreCreate`, `ConfigurePostCreate` (untyped, or typed over the
  subject), and `Build()`. The container is valid only while configs apply and must not be captured by handlers,
  which should use the instance config's container instead.
- `Blueprint<TSubject>.Draft` (`IBlueprintDraft<TSubject>`) is the mutable builder: context, container, handler lists,
  and a `BlueprintSubjectFactory<TSubject>`. `Draft.FromContainer<T>` resolves the subject from Autofac using the
  collected injection parameters, reversed so that the last registered parameter wins.
- `Blueprint<TSubject>` is the compiled result. It snapshots the handlers, subject factory, and context on
  construction and does not keep the draft (or its container). Its compiled context is exposed as `Context`.
  `CreateInstance(options)`:
    1. creates an `InstanceConfig` (container + a fresh context);
    2. merges the compiled context, then the caller's context;
    3. adds the prototype as an `IPrototype` injection parameter;
    4. runs compiled pre-create handlers, then the caller's;
    5. fires `OnPrototypeInstanceCreating`;
    6. invokes the subject factory;
    7. runs compiled post-create handlers, then the caller's;
    8. fires `OnPrototypeInstanceCreated`.
- `BlueprintCompileRequest` carries a compilation's container and initial context. `BlueprintCreateRequest<TSubject>`
  carries per-instance options (container, extra context, extra handlers), and `blueprint.CreateInstance(container)`
  is the shorthand.
- `BlueprintCatalog<TBaseSubject>` is a read-only dictionary of blueprints keyed by prototype name.

### Blueprint context

The blueprint context is an `ITypedDictionary<IBlueprintContext>`, which holds **at most one value per CLR type**
(`TypeKey<T>` is a pure type key; names moved to `TypeId<T>`). Context flows: compile request → draft (compile time)
→ compiled blueprint → instance config (per `CreateInstance`) → handlers.

Context values provided by callers (in a compile request or create request) are **recommended to be immutable** (e.g.
records). Mutable values may be modified in place by prototypes or blueprints; callers who don't want that should pass
a clone.

Current context types:

- `InjectionConfig`: the Autofac `Parameter` list used by the subject factory. It is read and written with the
  `Parameters` / `AddParameters` extensions.
- `PrototypeContext`: `Base` and `Root` prototype, injected into the subject as a typed parameter.
- `AppliedContextPrototypes`: compile-time bookkeeping for context prototypes (see below).
- Any type configured by a context prototype.

### Registry and modules

- `PrototypeRegistry<TBaseSubject>` is the mutable Design-lifetime dictionary keyed by prototype `Symbol`.
  `Configure<TSubject>(id, isAbstract?, baseId?)` creates a prototype through `PrototypeResolver` (which injects `Base`
  and `IsAbstract` as properties). If the prototype already exists, it returns it after checking that the subject type
  is compatible and that neither abstractness nor base would change. Base IDs must already be registered.
  After a new prototype is stored, the `OnPrototypeAdded` event and the `OnPrototypeCreated` hook are raised.
- `Compile(request)` compiles every non-abstract prototype into a `BlueprintCatalog`.
- `PrototypeModule<TBaseSubject>` registers:
    - the prototype implementation (keyed, open generic, overridable via `PrototypeImpl`);
    - a registration source for concrete `TBaseSubject` types, so subjects need no explicit registration;
    - the registry (Design lifetime, resolvable as `IPrototypeRegistry<TBaseSubject>` and keyed by tag);
    - the catalog (Simulation lifetime), compiled from the registry using the resolving lifetime scope as the
      compilation container.
- `PrototypingModule` registers the slot catalog, built-in slot definitions, and hooks.

### Compilation contract

- A config's `Apply` must capture (snapshot) any mutable state it needs into the handlers and context it registers.
  Compiled handlers must not read mutable config objects, and must not capture the compilation container.
- `Blueprint<TSubject>` snapshots handlers, the subject factory, and the context at build time.
- Compilation is deterministic: configs apply in catalog priority order, regardless of which code-first accessors
  happened to run first.

## Specialized Configs

### Parameters

`ParametersPrototypeConfig` is an open-keyed map of `ParameterPrototypeConfig`s (`ValuePrototypeConfigBase<Parameter>`),
each adding one Autofac parameter to `InjectionConfig` in a **pre-create** handler, before the subject is resolved.

### Properties

`PrototypePropertiesConfig<TSubject>` is a map keyed by member name over `ConfigurableMembers`: public-settable
properties and fields, overridable with `[Configurable]` on the member or on an interface property it implements.
That is how `IPrototypeSubject.Prototype` stays excluded. Configured properties apply in ordinal member-name order,
independent of access order. `Clear`, `CopyTo`, and `Validate` recurse into property configs and their nested
`Properties`. Each `PrototypePropertySlot<TSubject>` creates its config
with `PrototypePropertyConfig.Create`, which closes `PrototypePropertyConfig<TSubject, TValue>` over the member's value
type. Code-first access: `prototype.Property(x => x.Member)` or `prototype.Properties.Property("Member")`.

Applying a property config (all in post-create handlers):

- A `ValueFactory` sets the member; without one, the current member value is used as the starting value.
- `Configure` delegates run in order, round-tripping through the member (so setter logic runs each time).
- Nested property configs (`config.Properties`) apply to the existing member value by running the nested configs'
  post-create handlers against it; no nested instance is created. The value is written back afterwards, but for value
  types, nested configs modify a boxed copy and their changes are lost; see open questions.
- Required members must have a `ValueFactory`; without one nothing is applied and `Validate` fails. For native
  `required` properties, a default `NamedPropertyParameter` is supplied so that Autofac can construct the subject
  before the post-create handler sets the real value.

### Context prototypes

A context prototype configures a value and places it in the blueprint context, so other configs and the subject can
use it. It is effectively "meta prototyping" of the environment the other configs run in.

#### Shape

- The `contexts` slot holds a `ContextsPrototypeConfig`: an open-keyed map of `IContextPrototype`s, one per context
  type. Code-first access: `prototype.Context<TContext>()` or `prototype.Contexts.Get<TContext>()`.
- Each entry is a `ContextPrototype<TContext>`: a full `Prototype<TContext>` nested under the contexts config. It has
  all the usual catalog configs (properties, parameters, even nested contexts) and may have a `Base` of its own, such
  as a shared, reusable "preset" `IPrototype` of the same or a base context type.
- Context types must be non-abstract classes implementing both `IBlueprintContext` and `IPrototypeSubject`. Record
  classes work; struct contexts (like `PrototypeContext`) remain code-managed.
- Keys: an entry's name is an `Identifier` built from `Symbol.For(type.ToString())`, cached per type
  (`ContextsPrototypeConfig.GetContextName`). Named symbols are interned and `Symbol.MAX_NAME_LENGTH` is not
  enforced, so long generic type names only cost one interning per type. Names resolve back to types through a cache,
  falling back to `TryFindType` (for loaders). Only the canonical name of a type creates a slot, so a type can't end up
  with two entries under different names.

#### When and how values are built

Context values are built at **compile time**, as part of the subject prototype's compilation, using the compilation's
container. Each value is stored in the compilation's context, so every config, at every layer of inheritance, can read
it while applying. The compiled blueprint carries it into every instance's context. It is therefore **shared by all
instances** of the blueprint and should be treated as read-only after compilation.

Each value is built in its own isolated blueprint build:

- The context prototype's draft starts with a copy of the parent compilation's context, so it can read contexts
  resolved earlier. It excludes entries that describe the parent's own subject (`InjectionConfig`, `PrototypeContext`,
  `AppliedContextPrototypes`).
- Nothing from the inner build leaks back: only the finished value is stored in the parent's context.
- The root config's value half receives the inner build's `IBlueprintInstanceConfig` as its `context` argument, so a
  `ValueFactory` or `Configure` delegate can read other contexts from it.

Values are **refined rather than replaced**. If a value already exists (from the compile request's caller, or from an
earlier prototype), a context prototype only applies its own configuration to it. If none exists, or the prototype is
**reset**, a new value is created from, in order of preference:

1. the root config's `ValueFactory` (setting one also marks the prototype as reset);
2. the container, if the context type is registered there (with the inner build's injection parameters);
3. a public parameterless constructor.

After the catalog configs, the root config's `Configure` delegates run and may return a different instance, which is
how immutable contexts are configured (`v => v with { … }`).

#### Order of application

For a prototype `P` with inheritance chain `R → … → B → P`:

1. The `contexts` slot has a higher priority than the base prototype slot, so `P`'s contexts config runs before any
   other config, including inheritance.
2. It walks `R → … → P`, collects every configured context prototype, and resolves **context types** in descending
   `[ContextPriority]` order. Ties keep the order in which types first appear (oldest prototype first).
3. Each context type is resolved fully before the next. Its context prototypes from `R`, …, `B`, `P` apply in that
   order, and each applies its own base chain (oldest first) before itself.
4. Every applied context prototype is recorded in `AppliedContextPrototypes`, and anything already applied is
   skipped, so each prototype applies at most once, at its first (oldest) position. This:
    - stops a shared preset base from re-applying and undoing an ancestor's override;
    - turns the base prototypes' own contexts configs into no-ops when their root configs are layered in later.
5. A reset anywhere in the pending sequence discards everything before it, including an existing or caller-provided
   value.

So the two kinds of "base" compose as follows. The **subject prototype's base** provides inheritance between layers
(derived refines inherited), while a **context prototype's own base** is an explicit "is a" link for the context value
itself (e.g. a preset), applied just before that context prototype.

#### Dependencies between contexts

A context whose prototype depends on another context's *final* value needs a lower `[ContextPriority]` than that
context. Because each type resolves fully across the chain first, the dependent sees the fully refined value.

Priority is attached to the context **type** (an attribute), not to the slot or the prototype, so it is consistent across
every prototype that configures it. Catalog slot priority doesn't help here, since all context prototypes live in the
single `contexts` slot. Priority is enough for simple chains, but it is manual. Declared or discovered dependencies
(e.g. an attribute listing required context types, with a topological sort) would remove the need to pick numbers.

#### Proposed: per-instance contexts

Not implemented. Both lifetimes are valid:

- **per compilation** (current): one shared value, visible to every config while it applies;
- **per instance**: a fresh value for each created subject, built from the instance's own context, so it can refine
  per-instance caller values.

Suggested shape: a lifetime on the context type, next to priority (e.g. `[ContextLifetime(Instance)]`, or one attribute
carrying both). The context prototypes would still be compiled, and the "already applied" chain resolved, at compile
time. The build would move into a pre-create handler registered by the contexts config, running the same ordering
rules against the instance config's context. Trade-off: configs can't read per-instance contexts while applying, only
handlers can. Keeping the lifetime on the type (rather than per prototype) avoids one layer compiling a value that
another layer expects per instance.

## Fixed During the Context Work

The review of `190dc02` found these problems; all are fixed and covered by tests where noted:

1. `SubjectPrototypeConfig<T>` didn't implement `IPrototypeConfig<T>`, so base prototypes never applied.
2. Catalog configs never resolved: the catalog looked up unkeyed services, the module registered keyed ones only, and
   closed config types were passed to `RegisterGeneric`.
3. Untyped configs (`parameters`) were excluded from subject slot maps.
4. Slot priority was ignored when applying (creation order was used).
5. Injection parameters were added after the subject was created.
6. The blueprint kept the draft, and with it the draft's mutable context.
7. `GetConfig` always returned `null` (slot variance), `config.Prototype` never found the owning prototype, and
   `CombineConfigurations` referenced variables outside their scope for property configs.
8. Prototype subjects weren't resolvable: the subject registration source was deleted without a replacement.
9. The registry couldn't be constructed (its `tag` parameter was never supplied), and `PrototypeResolver` stored a
   disposed resolve context.
10. `PrototypingModule` registered the `PrototypeContext` struct as a type, which Autofac rejects.
11. `PrototypeContext.ContextKey` was a static field of a generic struct over its containing struct, which fails to
    load on .NET 8.
12. Refactor leftovers:
    - property apply order followed access order;
    - `IPrototypeSubject.Prototype` was configurable on implementing types;
    - property configs' `Clear`/`CopyTo`/`Validate` didn't recurse;
    - base assignment had no cycle check;
    - `OnPrototypeCreated` was never raised;
    - unused `IPrototypeProperty` and `BlueprintSubjectTransformer` were removed.
13. Outside prototyping, but blocking: named symbols never had `IsNamed` set, so every name-based lookup failed.
    `Metadata` moved to a `MetadataStore` keyed by `TypeId<T>`, with one cached store per meta-type (previously a new
    dictionary on every access).

## Known Issues

1. **Graph validation is missing.** `PrototypeRegistry.Compile()` skips abstract prototypes but checks nothing else,
   and nothing calls `Validate()` during compilation. Base assignment rejects cycles, but some checks need the whole
   chain, e.g. that a required member is given a value by *some* prototype in the chain.
2. **Identifier types are mixed.** The registry keys by `Symbol`; prototype and blueprint names are `Identifier`s.
3. **`TypedDictionary.Merge` mutates.** If an existing value implements `IMergeable`, `Merge` merges into it in place.
   When a blueprint merges a caller's instance context over a shared compiled context value, that shared value could
   be modified. No current context type is `IMergeable`.
4. **Hooks fire for context builds.** `OnPrototypeInstanceCreating`/`Created` fire for each context prototype build,
   including when an existing value is only refined.

## Next Steps

1. Restore prototype-graph validation in the registry: cycles, subject-type compatibility across the chain, abstract
   compilation rules, and errors that name the prototype IDs and chain.
2. Decide the per-instance context design (above), and whether context dependencies should be declared rather than
   prioritized.
3. ~~Migrate the component model onto the new API.~~ Done (see `ComponentModel.md`).
4. More tests:
    - registry lifecycle: `OnPrototypeAdded`, Design → Simulation catalog creation, abstract and failure cases;
    - reset semantics for non-context configs, once decided.

## Open Questions

- How should `IsReset` work for non-context configs under layered inheritance? Options: a config's `Apply` checks for
  a reset descendant before registering; compile walks the chain and skips configs before the most-derived reset; or
  reset-capable configs merge via `CopyTo` instead of layering.
- Should configs with merge semantics (properties) use `CopyTo` flattening, leaving layering only for the base/root
  config?
- Nested property configs on value-type members: should they be supported (by configuring through a `ref`/write-back
  path), or rejected?
- Presentation-only configuration (e.g. which engine scene presents a prototype; see
  [Presentation content](./Presentation.md#presentation-content)): should it be separate prototypes that only some
  phases load, or ordinary properties that the simulation ignores (or both)? Either way, UGC must be able to ship it
  alongside the prototypes it describes.
