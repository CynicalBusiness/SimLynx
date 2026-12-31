# Presentation Implementation Plan

Status: provisional. This captures design direction and open questions, not a finalized implementation contract. As
with the [Component Model](./ComponentModel.md), a small, stable consumer-facing surface comes first; transports,
serialization, change detection, membership, and relevance internals are expected to be overhauled behind it.

## Intent

SimLynx is engine-agnostic and must support singleplayer, listen servers, and headless dedicated servers.
**Presentation** is how anything outside the simulation (a Godot scene, a UI, a bot, a debug tool) sees and interacts
with it:

- The simulation is **server-authoritative**. Sessions never run or mirror the simulation; there is no lockstep.
- Simulation objects present **views** of their state. Which views exist, and who receives them, is decided by the
  object (its components), declared through the component schema like any other member.
- Players receive only the views they are allowed to see, and interact by sending **requests**, which the simulation
  may accept (carrying out the work as commands) or reject, optionally responding with an outcome.
- Sessions may be **optimistic**: predicting the results of their own requests and smoothing over latency.

The key architectural rule is that **presentation always goes through a session**, even in singleplayer, and even for
bots. Singleplayer is a simulation and a session in the same process, connected by an in-memory transport. There is
exactly one path from simulation to anything that presents it, so multiplayer is not a separate code path that breaks
independently, and bots play fair by construction.

## Terminology

- **Presentation**: the concept of presenting simulation data to players, and everything supporting it
  (`SimLynx.Presentation`). Also the session's phase, `PresentationPhase`.
- **View**: one typed piece of data an instance presents of its (private) state, declared by a component as an
  `InstanceView<T>` member; `T` is the **view type**. An entity may present several views, with different audiences.
- **View object**: the whole of what one entity instance presents: its views, together. The simulation-side unit that
  appears to, changes for, and disappears from players.
- **View presentation**: a session's presentation of one view object and the views it receives for it. It is the unit
  engine adapters map to engine objects (e.g. a Godot node).
- **View model**: the declared model of what is presented: view declarations, audiences, and the presentation pass
  that produces views (`SimLynx.Presentation.ViewModel`).
- **Host**: whatever starts and drives SimLynx: it runs Discovery and Design, and decides when to run Simulation,
  Presentation, or both (see [Hosts](#hosts)). Engine adapters such as `SimLynx.Godot` are hosts; so is a dedicated
  server application. Not a concept inside the simulation.
- **Session**: the consuming side's connection to a simulation. It holds view presentations and sends requests.
- **Client**: something connected to the simulation, acting as a player: ephemeral, existing only while connected.
  Represented in the simulation by a transient (never saved) client entity. Each client has one session on its
  consuming side.
- **Player**: something playing, or otherwise interacting with, the simulation: what views are filtered for, and what
  issues requests. Players are entities, so they carry real, potentially persistent data (saved with the simulation).
  Any number of clients may be connected to one player (e.g. two-seat co-op), including none.
- **Claim**: a typed payload a client sends when connecting, asserting something about itself that does not change
  while connected (e.g. its identity, or its display name). Untrusted. Applied to, validated by, and stored in a
  component of the client entity that declares it.
- **Pending**: the state of a connected client not yet connected to a player, while its claims and challenges are
  outstanding.
- **Challenge**: something the simulation asks a pending client to solve before connecting it to a player: e.g.
  verifying its identity, checking content compatibility, or creating a character. Declared by, and its result stored
  in, a component of the client entity.
- **Backstage**: the stage the engine always spawns; games are suggested to use it for what is not part of their
  physical world or purely technical. By default, clients and players live there.
- **Group**: any entity that has members. Teams, factions, and alliances are ordinary entities.
- **Membership**: an entity (e.g. a player) being a member of a group entity. Memberships are transitive.
- **Audience**: which clients (and so, through memberships, which players) may receive a view, or may send a request.
  Declared by the component.
- **Interest**: the viewer's side of presentation, as opposed to the object's (audiences). Made of two parts:
    - **Relevance**: which entities a player may know about at all (e.g. stages, fog of war), decided on the
      simulation side by the game. A security feature first, which can also serve as an optimization.
    - **Perception**: what a client is actually looking at, and in how much detail (e.g. camera bounds, level of
      detail), declared by the client. An optimization for the client's sake; it never grants anything.
- **View id**: an intentionally opaque, per-connection id for a view object. Sessions only ever see view ids, never
  `EntityRef`s.
- **Request**: something a player asks the simulation to do (e.g. "place a building here"). Untrusted, and part of
  Presentation, not the simulation.
- **Response**: the optional outcome of a request (e.g. "placed" or "can't place here because X and Y").
- **Acknowledgement**: notice that a request was accepted and its work is in progress, but not yet complete. Where the
  response is produced immediately, the response is the acknowledgement.
- **Command**: the trusted, validated work derived from an accepted request, which the simulation carries out. Unlike
  requests, commands are part of the simulation (see [Commands](#commands)).
- **Transport**: a client's implementation: how its session is connected to the simulation and how protocol data
  moves between them (network, loopback, in-process for bots, ...). Abstracted away from everything else.

Requests and commands are deliberately distinct from [messages](./ComponentModel.md#messages): messages are how the
simulation works internally; sessions never send them.

## Architecture

```
 Simulation side                                        Presenting side (may be the same process)
┌────────────────────────────────────────┐             ┌──────────────────────────────────────────┐
│ SimulationPhase                        │             │ PresentationPhase                        │
│  components ─ InstanceView<T> ─┐       │             │  Session                                 │
│                                ▼       │  transport  │   ├─ view presentations                  │
│  presentation pass → players/clients   ├────────────►│   ├─ responses, interpolation, prediction│
│  request intake → handlers → commands  │◄────────────┤   └─ Send(request)                       │
└────────────────────────────────────────┘             │  consumer: engine adapter, bot, tool     │
                                                       └──────────────────────────────────────────┘
                 └──────────────── both started and driven by a host ─────────────────┘
```

### Hosts

A host is the umbrella term for what starts SimLynx and decides what runs, the direction `SimLynxApp` is already
headed in. A host:

- starts the framework and runs Discovery and Design when it makes sense to (e.g. once at startup, again when content
  changes);
- decides, based on what the user does, whether to run Simulation, Presentation, or both, beneath the same Design
  phase (see [Phase branching](#phase-branching)): e.g. a main menu runs neither, "new game" runs both, "join game"
  runs only Presentation;
- stops and restarts them (e.g. loading another save of the same colony, or a different colony altogether).

Engine adapters are hosts for their engine; a dedicated server is a plain .NET host that only ever runs Simulation.
Locally, the host is the one thing that is "everything at once" from the user's point of view, as a facade: the
simulation and the session still live in separate phase scopes and communicate only through the loopback transport,
so the simulation never knows whether a session is local.

A host may also connect a client of its own (e.g. a server console, over a loopback transport, connected to whichever
player the game grants console privileges).

### Namespaces and packaging

Everything related lives under `SimLynx.Presentation` in the core assembly (provisional layout):

| Namespace | Contents |
|---|---|
| `SimLynx.Presentation` | `PresentationPhase`, relevance, perception |
| `SimLynx.Presentation.ViewModel` | `InstanceView<T>` and its declarations, view objects, the presentation pass |
| `SimLynx.Presentation.Audiences` | audiences, memberships |
| `SimLynx.Presentation.Players` | the `Player` entity type |
| `SimLynx.Presentation.Clients` | clients, the `Client` entity type, claims, challenges, connecting |
| `SimLynx.Presentation.Sessions` | sessions, view presentations, interpolation, predictors |
| `SimLynx.Presentation.Requests` | request types, request handlers, responses, rejections |
| `SimLynx.Presentation.Transports` | the transport abstraction, the loopback and in-process transports |
| `SimLynx.Presentation.Protocol` | protocol messages and encoding (internal) |

Because sessions run Discovery and Design (below), the session side depends on the core assembly regardless, so it
stays in core for now. Network transports are separate packages, so third-party networking dependencies stay optional.
Engine adapters (`SimLynx.Godot` first) are separate packages.

Consumers of sessions (engine adapters' presentation code, bots, tools) must only use the session-side surface
(`PresentationPhase`, sessions, view presentations, requests, design-time prototypes), never the `SimLynx.Simulation`
runtime. This keeps headless servers free of engine types and ensures consumers work identically against local and
remote simulations.

### Sessions run the Design phase

A session runs beneath **Discovery → Design**: `PresentationPhase` takes the place of (or runs beside)
`SimulationPhase`. Since design code is shared, the session knows every prototype it has content for, their hierarchy
("is this a building?"), and their static configuration (e.g. `Mover.MaxSpeed`, useful for prediction). The protocol
therefore carries only per-instance data plus prototype identifiers.

The session's prototype set may differ from the simulation's (e.g. a client-only UI mod, or server-only mods). This is
accepted. Games that need stricter compatibility check it with a [challenge](#connecting-clients-to-players) when the
client connects (possibly asking the client to install required content). Consequences:

- The simulation **introduces** each prototype to a session once, with its base chain (identifiers only), before the
  first view object that uses it. A session can then fall back to the nearest prototype it knows (e.g. a server-only
  `mod:fancy_barracks` is presented as `core:barracks`), and engine adapters can map prototypes to engine objects with
  fallback through the hierarchy.
- At connection, the session declares the view and request types it knows (by identifier, see
  [Protocol](#protocol)). The simulation never sends views the session cannot read.

### Phase branching

Running locally (singleplayer or a listen server) must not run Design twice: it is where startup should be fastest.
Phases therefore **branch**: a phase may start several child phases, each of which sees one linear ancestry and knows
nothing of its siblings.

```
Dedicated server:   Discovery → Design → Simulation
Remote session:     Discovery → Design → Presentation
Local:              Discovery → Design ┬→ Simulation
                                       └→ Presentation
```

```csharp
builder.Then<DiscoveryPhase>().Then<DesignPhase>().Branch(
    b => b.Then<SimulationPhase>(),
    b => b.Then<PresentationPhase>());
```

- Currently, `PhaseRunner` builds a phase, runs it, and then begins the rest of the plan in that phase's scope.
  With branching, once a phase has run, each branch begins in that same scope. Sibling phases are sibling lifetime
  scopes, so neither can resolve the other's services: the separation between simulation and presentation is enforced
  by the container, even locally.
- Branches may be declared in the plan, or begun later by the [host](#hosts) beneath a phase that has already run
  (e.g. a Design phase held open behind a main menu). The host may likewise stop a branch and begin another.
- **Startup order** is declaration order (or, for branches begun by the host, the order it begins them): each
  branch's first phase is built before the next branch begins; they then run concurrently. For local play, the
  simulation branch comes first, so its loopback listener exists before the presentation branch connects.
- **Failure**: for now, a failing branch fails its siblings (they are cancelled) and its parent. An error recovery
  policy (e.g. a session surviving a simulation crash to show an error) is deferred.
- A phase's scope lives until all of its branches have completed and the host no longer holds it open. Cancelling a
  phase cancels all of its branches.
- `InstancePerPhase` lifetimes keep working, as they match ancestors by phase type, and each branch has one linear
  ancestry.
- Restarting the simulation branch (e.g. loading a save) disconnects its sessions, which reconnect like remote ones
  would. Whether some restarts (e.g. another save of the same colony, as opposed to a different colony) should keep
  sessions and clients connected is an open question; a phase between Design and Simulation is one possible answer.
- `PhasePlan` becomes a tree: a sequence of entries, optionally ending in several branch plans. `Until<TPhase>()`
  keeps the path to the given phase and drops other branches.
- Siblings meet only through services in a shared ancestor. For local play, a loopback hub registered above the branch
  point accepts a listener from the simulation branch and connections from the presentation branch.

### Threading

The simulation ticks on the `Metronome` thread; consumers have their own (e.g. an engine's main thread). Transports
deliver into an inbox, and the consumer drains it from its own loop (e.g. `session.Poll()` from Godot's `_Process`).
Session events, including request outcomes, are raised only from `Poll`, on the caller's thread.

The loopback transport goes through the same queue (with copies of all data) rather than reading simulation state
directly, so local play exercises the same boundary as remote play. Debug builds may optionally serialize through
loopback to surface protocol bugs locally.

## View Model

### Declaring views

Views are declared as members, like `InstanceState<T>`, and configured through the component schema builder. The
view type is a small view of state, not raw state. Components decide what to present; their state stays private.

```csharp
public readonly record struct BuildingView(Vector3 Position);                        // everyone
public readonly record struct ProductionView(Identifier Producing, float Progress);  // the owner's members

public class Production(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceLink<Faction> owner = default;            // a game-defined group entity
    private readonly InstanceState<ProductionState> state = default;
    private readonly InstanceView<ProductionView> production = default;

    private void Present(in PresentContext present, in Slice slice)
    {
        var source = slice.Read(state);
        var views = slice.Write(production);
        for (var i = 0; i < views.Length; i++)
            views[i] = new(source[i].Producing, source[i].Progress);
    }

    internal sealed class Def : ComponentSchemaDefinition<Production>
    {
        public override void Configure(IComponentSchemaBuilder<Production> b)
        {
            b.View(x => x.production).To(Audience.MembersOf(x => x.owner));
            b.OnPresent(x => x.Present);
        }
    }
}
```

- As with states, a view's identity is (component node path, declaring type, member); a tag (defaulting to the field
  name) gives it a stable external name. Declarations follow the same rules as
  [component member declarations](./ComponentModel.md#component-member-declarations) (explicit, fields only).
- Because view declarations are schema members, prototypes and UGC can configure them like anything else in a schema
  (e.g. a prototype narrowing an audience), following the usual [precedence](./ComponentModel.md#precedence).
- Whether views are stored (a column per declaration, written during the presentation pass) or transient (written into
  a buffer the engine owns) is an internal detail. Storing them is the simplest start: change detection becomes a
  comparison with the previously presented value.
- **Unmanaged and managed views** are both valid, as for states. Unmanaged views are the expected, fast path. If a game
  keeps variable-length data (e.g. a production queue) in managed state, a managed view presents it. If the data is
  kept as separate entities instead (e.g. items linking to their container), the entities present themselves, and
  views refer to them through [view ids](#view-ids).

### View ids

Every view object is identified to a session by a **view id**: opaque, assigned per connection, and meaningless outside
it. `EntityRef`s never cross the protocol, as they could leak the existence or count of entities a player cannot see.

- `EntityRef` values inside views (and responses and presentation events) are mapped to view ids for each receiving
  client. A reference to an entity that is not [relevant](#relevance) to that client's player is sent as no
  reference, so nothing leaks. This lets sessions reassemble relationships kept as separate entities (e.g. "the
  items in this inventory", or "what this unit is attacking").
- View ids the session sends back (request targets, and view ids inside request payloads, e.g. an attack target) are
  mapped back to `EntityRef`s on intake. Unknown or stale view ids reject the request.
- Since serialization is type-driven anyway, mapping `EntityRef`s can be the serializer's job, so view and request
  types need no extra declarations.
- How exactly the mapping is stored, and for how long, is an [open question](#open-questions).

### View objects

An entity instance's view object is the set of views declared by all of its components. A view object exists for a
player while the entity is [relevant](#relevance) to the player and the player may see at least one of its views; this
is also what decides when the session's view presentation appears and disappears. Each view within it is then
filtered by its own [audience](#audiences).

### The presentation pass

Presentation runs after structural sync, when nothing is writing, so it reads stable data and is parallel-safe per
prototype. Presentation handlers receive slices like updates do and only write their own views.

- Handlers run for all presented rows regardless of players; they never know who a value is for.
- Presentation may run at a lower rate than the simulation (globally at first; per view later).
- Components with no views are never part of the presentation pass.

### Presentation events

Some presented data is not state: sounds, effects, "construction finished". These are **presentation events**:
one-shot, reliable, and ordered, sent with the same audience and relevance rules as views. Events are declared per type
by the component (`b.Event<T>().To(...)`, provisional) and raised from handlers during the tick, but are delivered
with that tick's presentation. Exact API is open.

## Players, Clients, and Memberships

### Players

Players are real, potentially persistent objects: **entities**, of a framework `Player` entity type that games extend
through prototypes like any other entity (e.g. with a name, resources, statistics, or memberships). They are saved with
the simulation, exist whether or not anything is connected to them, and are created, found, and destroyed by the game
like any other entity.

Views are filtered for players, and requests are issued by players. Everything a player may see or do follows from its
[memberships](#groups-and-memberships) and the [audiences](#audiences) of what it interacts with.

### Clients

Clients are ephemeral: a client exists while something is connected, acting as one player. How a client is connected
is its **transport**, its implementation, which nothing else sees:

- a network transport, for a remote session;
- a loopback transport, for a session in the same process (local play, a server console);
- an in-process transport for bots. Bots consume views and send requests through the same session surface a human's
  presentation uses, even if what they do with views is structured rather than visual, so they play fair by
  construction. A game that wants a bot to cheat does so deliberately, through memberships and audiences (e.g. a bot
  player in a group that can see everything), not through a separate interface.

Any number of clients may be connected to one player: two-seat co-op is two clients connected to the same player, and
every client connected to a player receives the same views. A player with no clients keeps existing; what that means
(e.g. an AI taking over, or the player simply idling) is up to the game.

### Client entities

Each client is represented in the simulation by a **client entity**, of a framework `Client` entity type. A base
client prototype is used for all clients; each transport derives a specialized prototype from it that works with the
transport (e.g. with connection statistics for network clients), and spawns client entities from that, since only the
transport knows how a client connects. Games configure the base client prototype (and so every transport's), or a
specific transport's prototype where needed.

Client entities are **transient**: created when the client connects (while still pending), destroyed when it
disconnects, never saved, and never surviving a simulation restart. Transient entities are a Component Model concept,
to be solved later (see its [open questions](./ComponentModel.md#open-questions)); most likely an `IsPersistent`-style
property or schema declaration.

Client entities let the rest of the design treat clients like anything else:

- **Presenting clients.** A client entity presents views like any entity, so other clients can know about it: e.g. a
  lobby showing "alice is connecting" for a pending client, a ping display, or which seats of a co-op player are
  filled. The game decides what to present (e.g. a display name taken from a claim) and to whom.
- **Connecting is a membership.** A connected client entity links to its player and is a
  [member](#groups-and-memberships) of it. Since memberships are transitive, a client sees whatever its player may
  see, and the player's groups apply to it unchanged. Multiple clients per player is simply several client entities
  linking to one player entity.
- **Per-client audiences come free.** Views with `Audience.MembersOf(Audience.This)` on a client entity (e.g. its own
  latency or connection diagnostics) reach only that client.
- **Pending clients receive nothing**, not even views presented to `Audience.Everyone`: they are not members of a
  player, and the framework sends them nothing besides challenges until they are connected.

Requests are still issued by players: a request's issuer is the player its client is connected to. The client entity is
also available to handlers (e.g. for diagnostics, or to tell co-op seats apart).

### Connecting clients to players

A client that has connected but is not yet connected to a player is **pending**. It stays pending until it is
connected to a player or refused, a challenge times out, or it disconnects. A pending client receives no views, but
its client entity exists, so other clients may be shown that it is connecting.

**Claims and challenges are components** on the client entity. The game declares every kind of claim and challenge it
expects by adding components to the base client prototype (see [Client entities](#client-entities)), declared
through the component schema like anything else:

```csharp
public readonly record struct DisplayName(string Name);               // a claim payload
public readonly record struct CreateCharacter(Identifier Ruleset);    // a challenge payload
public readonly record struct CharacterSheet(/* ... */);              // its answer

// on a DisplayNameClaim component, added to the client prototype
b.Claim<DisplayName>(x => x.Apply).Required();
b.View(x => x.name).To(Audience.Everyone);                            // e.g. shown in a lobby, even while pending

// on a CharacterCreation component, added to the client prototype
b.Challenge<CreateCharacter, CharacterSheet>(x => x.IsNeeded, x => x.Answer).Timeout(TimeSpan.FromMinutes(10));
```

```
client: Connect(claims) ──► spawn client entity (pending) ──► apply claims ──► send needed challenges
                                                                                     │
        connected ◄── game links client to a player ◄── all satisfied ◄── apply answers ◄┘
        (any claim, challenge, or the game may refuse instead ──► refused, disconnected)
```

1. A client connects with its claim data: typed payloads, identified by `Identifier` and registered like request
   types.
2. The client's transport spawns its client entity, pending, from the transport's client prototype.
3. Each claim payload is applied to the component declaring that claim type, which validates it and stores what it
   keeps in its own state (e.g. the display name, which it may also present). A failed validation, or a missing
   `Required` claim, refuses the client. Claims no component declares are ignored.
4. Each challenge component decides, from the applied claims and anything else it can read, whether its challenge is
   needed (e.g. character creation only when no player exists yet for the claimed identity). Needed challenges are
   sent; each answer is applied to its component, which validates it and stores the result (or refuses the client).
5. Once no claim or challenge is outstanding, the framework delivers a ready message (e.g. `ClientReady`, name
   provisional) to the client entity. The game's handler connects the client by linking it to a player, found (e.g.
   by claimed identity) or created (e.g. from the stored character sheet), or refuses it (e.g. the server is full).
   Setting that link is what ends pending.

Consequences:

- **Claims are what a client asserts about itself**, unchanging while it is connected: identity (e.g. a Steam ID with
  its ticket, from an integration package), display name. Choices made within the game, such as the team joined or
  the team color in a lobby, are not claims: they are game state, changed through requests while the client stays
  connected.
- Claims are untrusted assertions. Where trust matters, a challenge verifies them.
- Because claims and challenge results are component state on the client entity, the game reads, presents, and
  reacts to them like any other state, for as long as the client is connected (and may copy what should persist onto
  the player).
- UGC can add its own claims and challenges (e.g. a mod requiring its own check) by adding components to the client
  prototype.
- Connection handling (spawning client entities, applying claims and answers, the ready message) runs at the same
  point in the tick as requests, so games use ordinary simulation tools throughout.

**Challenges** are anything the simulation needs from a pending client, not only authentication:

- verifying an identity (e.g. validating a Steam authentication ticket);
- checking content compatibility, including asking the client to install required content before continuing;
- character creation: the client shows its character creation UI and answers once the person is done.

Details:

- The session side registers a **solver** per challenge type it supports. Solvers are asynchronous and may involve UI.
- A session with no solver for a challenge answers that it is unsupported; the challenge's component decides what
  that means (typically refusing the client).
- Challenges exist only while a client is pending; an answer is never requested again once the client is connected.
- Timeouts are per challenge, declared by its component (an authentication ticket might allow seconds, character
  creation much longer). A timed-out client is refused.
- Refusals carry an `Identifier` reason, like request rejections.

**Switching players.** Moving a connected client to another player (e.g. taking over another seat, or becoming a
spectator) is a **return to pending**, which behaves exactly like disconnecting and reconnecting with new claims: the
client's view presentations disappear, the connection flow runs again, and new ones appear. The transport stays
connected; emulating the reconnect is the transport's concern, and sessions see it as a reconnect.

- The client may return itself to pending, with new claims, since that is no different from reconnecting, which it
  could always do.
- The game may return a client to pending, e.g. in response to a game-specific "switch me to spectator" request.
- Not part of the initial implementation.

The framework provides only the flow (spawning client entities, applying claims, sending challenges and applying
answers, timeouts, the ready message, refusals, returns to pending), its transport, and the schema declarations.
Claims, challenges, solvers, and what connecting means are supplied by games or by integration packages (e.g. a Steam
identity claim with its challenge and solver).

**Deferred:** the framework should later include a basic content challenge: the simulation presents the content it
has (e.g. its content packages and versions), and the client accepts or declines (possibly after installing what it
lacks).

### Stages and the backstage

The engine always spawns one [stage](./ComponentModel.md#terminology), colloquially the **backstage**. It is not
special: it is a stage like any other, and games are suggested to use it for things that are not really part of their
physical world or are purely technical, and to create world stages as they need them for their world. By default,
client and player entities live in the backstage, unless a game indicates otherwise. Games may put other
world-independent entities there too (e.g. factions that span several world stages).

Consequences:

- **References across stages.** Entities in world stages must be able to link to entities in the backstage (e.g. a
  building's owner faction, or a membership from a world entity to a backstage group), and memberships and audience
  keys must resolve across stages. This is a requirement on the Component Model, where it is an
  [open question](./ComponentModel.md#open-questions) (including when such reads see the other stage's state, so
  stages can keep running in parallel).
- **Relevance.** By default, everything in the backstage and in the world stages the game has a player observe is
  relevant to it. Whether a backstage entity reaches a player is then usually decided by audiences alone (e.g. a
  lobby roster).
- **Requests** to backstage entities (e.g. "join team" sent to the player's own entity in a lobby) are handled in the
  backstage's tick, like requests in any other stage.

### Groups and memberships

Groups are ordinary entities: any entity can have members. There is no separate group or room concept, so groups get
lifetimes, links, saves, and presentation for free (e.g. an alliance presenting its roster to its own members, with
`Audience.MembersOf(Audience.This)`).

Memberships are declared on [entity links](./ComponentModel.md#entity-links), through the component schema:

```csharp
// single: "this instance is a member of whatever this link points to"
b.MemberOf(x => x.team);

// many-to-many: a relation entity (the same pattern as effect entities)
public class AllianceMembership(IComponentContextInfo ctx) : Component(ctx)
{
    private readonly InstanceLink<Entity> member = default;
    private readonly InstanceLink<Entity> alliance = default;

    internal sealed class Def : ComponentSchemaDefinition<AllianceMembership>
    {
        public override void Configure(IComponentSchemaBuilder<AllianceMembership> b)
        {
            b.Link(x => x.member).Required().OnTargetDeleted(LinkDeleteBehavior.Cascade);
            b.Link(x => x.alliance).Required().OnTargetDeleted(LinkDeleteBehavior.Cascade);
            b.Membership(member: x => x.member, group: x => x.alliance);
        }
    }
}
```

- **Memberships are transitive.** A player seated in a team that is a member of an alliance is a member of the
  alliance. Since only links explicitly declared as memberships take part, links where transitivity would be wrong are
  simply not declared as memberships; no opt-in or opt-out is needed. Cycles are harmless (membership is a set).
- **Changes are ordinary simulation changes.** Joining a team is setting a link; forming an alliance is spawning a
  relation entity, and breaking it is destroying that entity (e.g. as the command of an accepted "propose alliance"
  request). Destroyed groups drop their memberships through normal link behavior.
- The engine recomputes effective memberships at structural sync (in full initially, incrementally later), so the
  following presentation adds or removes views for every affected player.
- Because membership declarations are schema data, UGC can introduce new kinds of groups (e.g. an alliance mod) by
  adding components, without changes to the base game.
- Players take part like any other entity: seating a player in a faction is setting a membership link on the player
  (e.g. a game's `Seat` component with `b.MemberOf(x => x.faction)`). Spectators are players with no memberships.

## Audiences

An audience decides, per (instance, player), whether the player may receive a view or send a request. It is evaluated
constantly, must track changes (e.g. ownership changing hands), and must be data that prototypes and UGC can
configure, so it is built on memberships rather than arbitrary predicates.

Audiences are evaluated per client, through the client entity's memberships. Since a connected client is a member of
its player, this reads as "per player" everywhere, except that a client's own entity can also present to that client
alone.

A view is computed **once per instance**, then filtered per player. A presentation handler cannot vary its output per
player. Data meant for only some players is a separate view with a narrower audience (e.g. a building's production
queue is only ever sent to its owner's members). This keeps presentation cost independent of the number of players,
makes change detection possible, and keeps audiences declarative.

### Audience keys

An audience produces, per instance, a **key**: a group entity. A player is in the audience if it is a member
(transitively) of that entity. The framework provides only structural audiences; game concepts such as "owner",
"team", or "allies" are simply which links or keys a game uses:

| Audience | Meaning |
|---|---|
| `Audience.Everyone` | every player the entity is relevant to |
| `Audience.Nobody` | no player (e.g. a prototype disabling a view) |
| `Audience.MembersOf(x => x.link)` | members of the entity a link points to (e.g. a game's "owner" link) |
| `Audience.MembersOf(Audience.This)` | members of this instance itself (e.g. a faction presenting to its own players) |
| `Audience.MembersOf(x => x.column)` | members of an entity in a state the component maintains (keys needing logic) |
| `Audience.Any(a, b, ...)` | members of any of the given audiences |

- Keys are computed per instance alongside views, and players with identical effective memberships can be grouped, so
  filtering is a lookup per view rather than a check per (instance, player).
- A changed key or membership is exactly what makes a view appear or disappear for a session.
- Games can register **named audiences** by `Identifier` (e.g. `game:owner` as `MembersOf(owner)`), so prototypes and
  UGC can refer to them without knowing how they are built.
- A **custom audience** (`IAudience`, a predicate over instance and player, evaluated by the engine) covers rules keys
  cannot express (e.g. "players within 10 m"). It is the slow path, and opt-in.
- Basic post-filtering (e.g. redacting fields of a view for some audiences) may be added later as a declared filter on
  the declaration. It must remain a pure function of the view's value and the player.

## Interest

Audiences are the object's side of presentation; **interest** is the viewer's. It has two parts with different
purposes, sources, and trust:

| | **Relevance** | **Perception** |
|---|---|---|
| Question | May this player know about the entity at all? | What is this client looking at, in how much detail? |
| Examples | observed stages, fog of war, line of sight, stealth | camera bounds, level of detail |
| Decided by | the game, on the simulation side | the client, which declares it |
| Per | player (shared by its clients; through memberships, with others) | client (co-op seats look elsewhere) |
| Purpose | security first; also an optimization | optimization, for the client's sake |
| Effect | view presentations appear, disappear (or are remembered) | only detail and update rates; never existence |

Neither is known to core SimLynx in spatial terms: core has no concept of position (`Transform` lives in
`SimLynx.Features.World`), only of stages. Spatial relevance and perception policies belong to games or feature
packages, built on the pluggable policies below.

### Relevance

Relevance is computed on the simulation side by the game's **relevance policy**, so a client can never receive an
entity its player may not know about (e.g. a map hack has nothing to reveal).

- It reuses the audience machinery: the policy produces, per entity, the groups it is relevant to (or everyone), and a
  player receives the entity if it is a member of any of them. Shared vision (e.g. a team's) is just the team being
  one of those groups; a spectator group may be given everything.
- The default policy makes everything in the backstage and the observed world stages relevant to everyone.
- An entity becoming relevant makes its view presentation appear (with the full current view object). An entity
  ceasing to be relevant makes it either disappear, or, if the game's policy chooses, be **remembered**: the session
  keeps the last state it received, marked stale, with no further updates (e.g. a building last seen before it was
  covered by fog of war). How a game stores what a player has seen (e.g. across reconnects) is game-specific.
- Relevance changes should not flap at its edges (e.g. an entity moving along the border of vision); policies get
  hysteresis.
- As an optimization, a game may also throttle updates for entities no client is looking at, using the perception its
  clients report. Game-specific, and later.

### Perception

Perception is declared by the client, about itself: e.g. its camera bounds, or the level of detail it presents at.

- It never makes view presentations appear or disappear. Spawning and destroying presentations because they left the
  frame would be too much churn; existence is relevance's job.
- It is used by the session itself (e.g. throttling animations of distant presentations), and reported to the
  simulation, where the game's relevance policy may use it for optimizations (see above).
- Because it can only reduce detail or update rates for the client that declares it, a client misreporting its
  perception gains nothing.
- What perception consists of, and how it is used, is game-specific; the framework only carries it. Later.

## Requests

Players act on the simulation only through requests. A request is sent to a view presentation and handled by the
components of the corresponding instance that declare a handler for its type, so, as with views, each object decides
who may ask it to do what.

```csharp
public readonly record struct PlaceBuilding(Identifier Building, Vector3 Position) : IRequest<BuildingPlaced>;
public readonly record struct BuildingPlaced(EntityRef Building);
public readonly record struct QueueUnit(Identifier Unit) : IRequest;   // no response

// in the Def of a game's FactionBuilder component (on its faction entity)
b.OnRequest<PlaceBuilding>(x => x.Place).From(Audience.MembersOf(Audience.This));

// on FactionBuilder
private void Place(in RequestContext ctx, in Slice rows, in Requests<PlaceBuilding> requests)
{
    foreach (var r in requests)   // r.Row, r.Value, r.Issuer (the player's EntityRef)
    {
        if (!CanPlaceAt(r.Value.Position, out var reason))
        {
            r.Reject(reason);     // e.g. "core:blocked", with details
            continue;
        }

        var pending = ctx.Spawn(blueprints[r.Value.Building]);
        // ... initialize, then either respond now, or accept and let later work respond
        r.Respond(new BuildingPlaced(pending));
    }
}
```

### Lifecycle

```
session: Send ──► simulation: authorize ──► handler ─┬─ Reject(reason) ─────────► Rejected
                              │                      ├─ Respond(value) ─────────► Completed
                              └─ (engine) Rejected   └─ Accept() ─► Accepted (ack) ─► Completed / Rejected
```

- **Authorization** is done by the engine before any handler runs: the issuing player (stamped by the engine from the
  client, never taken from the session's data) must be in the handler's declared audience, and the target must be
  live and presented to that player. Otherwise the engine rejects the request itself (e.g.
  `presentation:unauthorized`, `presentation:target_gone`, `presentation:unknown_request`).
- **Handlers** validate the content and then:
    - `Reject(reason)`: the request is refused. Always reported to the session, even for requests without a response,
      so that predictions can be rolled back.
    - `Respond(value)`: the work is done (or was started and needs no follow-up); the response is the acknowledgement.
    - `Accept()`: the work will take longer. The session is acknowledged, and the handler obtains a **responder**, an
      unmanaged handle that later simulation work (e.g. a construction component, via messages) uses to complete or
      reject the request.
- Requests without a response (`IRequest`) are final once accepted; `Respond()` and `Accept()` are then equivalent.
- A **rejection** carries an `Identifier` reason and optional arguments rather than free text, so sessions can
  localize it and UGC can define its own reasons.
- Requests that act on the game rather than a specific object target a game-defined entity rather than introducing a
  second, untargeted request path: player-scoped ones (e.g. "place a building here") a group the player is a member
  of (e.g. its faction), and game-wide ones (e.g. "pause") the [game entity](#the-game-entity).
- Requests are handled at a fixed point at the start of the tick, before `Update` (see the Component Model's
  [delivery points](./ComponentModel.md#delivery-points-and-timing)). A request arriving mid-tick waits for the next.
- A response, rejection, or acknowledgement is delivered to the session together with the presentation of the tick it
  was produced in, so the session sees the outcome and the resulting state consistently.

### Commands

A command is the simulation side of an accepted request: the trusted work derived from it. Initially, a command is not
a new mechanism: the accepting handler carries it out with the ordinary simulation tools (its own component's API,
enqueued messages, spawns and destroys), passing the responder along where later work must complete the request.

Whether commands become a first-class, typed concept (e.g. a handler deriving a `Command<T>` that the simulation
delivers to its own handlers, carrying the issuer and responder) is an open question. The line to keep either way:
requests are untrusted and validated at the Presentation boundary; commands and messages are trusted simulation
concepts.

### The game entity

A game's general state (e.g. paused, time scale, in-game date) is best kept on a **game entity**: a game-defined entity
in the backstage representing the game as a whole. It accepts game-wide requests (e.g. pause, change speed), with
audiences deciding who may send them (e.g. only the host's player), and presents views of that state to everyone.

Sessions need not understand the game entity for smooth presentation: updates carry the simulated time of their tick
(see [Protocol](#protocol)), so interpolation and prediction follow pauses and fast-forwarding on their own.

### Session side

```csharp
var request = session.Send(faction, new PlaceBuilding("core:barracks", position));
request.Accepted += ...;                 // acknowledged, work in progress
request.Completed += (BuildingPlaced r) => ...;
request.Rejected += rejection => ...;    // rejection.Reason : Identifier
// or: var outcome = await request;      // completes from Poll, on the caller's thread
```

Each request carries a per-session sequence number, which the protocol uses to match acknowledgements and outcomes.
The issuer is always the player the session's client is connected to. Outcomes go to the session that sent the
request; the resulting state reaches every client of that player.

## Session Surface

The session is engine-agnostic; engine adapters and bots build on it.

```csharp
session.Presentations.Appeared += p => { /* p.Prototype, p.TryGet<BuildingView>(out var b) */ };
session.Presentations.Disappeared += p => { ... };
p.Changed<ProductionView>(v => { ... });
session.Send(p, new QueueUnit("core:soldier"));
session.Poll();   // drains the inbox and raises events, on the caller's thread
```

- A view presentation exposes its prototype (as known by the session, see
  [fallback](#sessions-run-the-design-phase)) and the views the session currently receives for it. Views can appear
  or disappear on a live view presentation (e.g. when ownership changes).
- A session connects either over a transport to a remote simulation, or, locally, through the loopback hub to a
  simulation in a sibling [branch](#phase-branching). Consumer code is identical in both cases.

### Godot adapter (first host)

```
SimLynxHost (Node)          runs Discovery/Design; starts Simulation, Presentation, or both on demand
 └─ SimLynxWorld (Node3D)   presents a session: prototype → PackedScene mapping, with fallback through the hierarchy
     └─ presentation scenes scripts implement e.g. IViewHandler<BuildingView>, receive appear/change/disappear
```

- The prototype → scene mapping comes from [presentation content](#presentation-content), so mods adding prototypes
  can add their scenes too.
- A dedicated server uses no engine adapter at all; it is a plain .NET host with a network transport.
- Verify early that the Godot version in use can consume the core assembly's target frameworks.

### Presentation content

Content that only matters to presentation (e.g. which Godot scene presents a prototype, icons, sounds) ships in content
packages like anything else, so UGC adding a building can also add how it looks. It is expressed as prototype
configuration that either only gets loaded where it is needed (e.g. special presentation prototypes, loaded by
presentation phases only), or that the simulation simply ignores (e.g. properties such as a scene path on an entity
prototype, read only by the engine adapter). Which of the two is an [open question](#open-questions).

## Optimism

Layered, from cheapest to most involved. Only the protocol groundwork is required from the start.

1. **Interpolation**: presentation updates are stamped with the simulation tick; the session buffers them and
   presents smoothly slightly behind the latest tick. Opt-in per view type, via an interpolator for `T`.
2. **Optimistic overlays**: when sending a request, an optional session-side predictor (`IPredictor<TRequest>`)
   applies a predicted change to the affected view presentations (or predicts new ones, e.g. a placeholder building).
   The overlay is removed when the request is **rejected** (rolled back immediately) or **completed** (the
   authoritative state arrives in the same batch as the response). Until then, it is re-applied over each new
   authoritative value. Consumers just see view presentations change.
3. **Running simulation code in the session** (e.g. predicting a player's own movement with the real `Mover`): not a
   goal. The target genres tolerate latency well, and 1 and 2 cover most of what players notice.

## Protocol

Internal and replaceable, but its shape matters from the start, including over loopback:

- **Handshake**: the session declares the view, event, request, claim, and challenge types it knows, and sends its
  claims; the simulation assigns the connection's compact ids for the types.
- **Connecting**: challenges and answers (reliable, ordered), then connected to a player or refused; and later, a
  return to pending when switching players (see [Connecting clients to players](#connecting-clients-to-players)).
- **Prototype introduction**: identifier and base chain, once per prototype per connection.
- **Appear / Update / Disappear** per view object, per client. Appear always carries the full current view object (all
  views the player may see), so late joins and reconnects are simply "everything appears".
- **State vs. events**: views are latest-value-wins (mergeable, droppable if superseded); presentation events and
  request outcomes are reliable and ordered.
- **Tick stamps** on every update, with the simulated time of the tick (so pauses and time scale need no special
  handling in sessions).
- **Requests** carry a sequence number (the issuer is implied by the connection); **acknowledgements**,
  **responses**, and **rejections** refer to it.
- **[View ids](#view-ids)**, assigned per connection, in place of every `EntityRef`, in both directions.
- **Perception** reports from sessions, when a game uses them.
- **Types are identified by `Identifier`**, resolved through a registry. The protocol never deserializes by CLR type
  name: sessions and simulations are mutually untrusted, and UGC types must resolve safely.

## Initial Implementation

Naive everything, behind the surface above:

- Phases: branching in `PhasePlan` and `PhaseRunner`; branches begin in declaration order and run concurrently in the
  parent phase's scope; any branch failing fails the rest. Host-driven branches (holding Design open) may follow
  shortly after.
- Players and clients: `Player` entities and transient `Client` entities, in the backstage.
- Interest: the default relevance policy (the backstage and the main stage); no remembering; no perception.
- View ids: a plain per-connection map in both directions.
- Connecting: claim and challenge declarations, the ready message, timeouts, and refusals, with a trivial name claim
  for tests and samples. No switching players.
- Stages: links from the main stage into the backstage, however the Component Model first supports them.
- Memberships: recomputed in full at structural sync.
- Audiences: `Everyone`, `Nobody`, `MembersOf` (link, `This`), `Any`.
- Presentation: every tick, after structural sync; single-threaded; views stored in plain columns.
- Change detection: per client, compare against the last value sent for each (view object, view).
- Requests: handled single-threaded at the start of the tick; responders are plain handles into a per-stage table.
- Transport: loopback only, copying values into an inbox; serialization deferred until the first network transport.
- Serialization (when needed): unmanaged view and request types can be copied as bytes initially; source-generated
  serializers later.

## Deferred Internals

- Dirty tracking from the column storage's per-chunk dirty bits (see the Component Model's
  [deferred internals](./ComponentModel.md#deferred-internals)) instead of per-client comparison.
- Incremental membership maintenance (e.g. alongside the reverse link index) instead of full recomputation.
- Grouping players with identical effective memberships and relevance, so filtering and encoding happen once per
  group.
- Per-view presentation rates and priorities; bandwidth budgets per client.
- Spatial indexing for spatial relevance policies.
- Remembered view presentations; relevance hysteresis; perception reports and throttling by relevance policies.
- Delta-compressed encoding of views.
- An error recovery policy for phase branches.
- A built-in content challenge (the simulation's content, accepted or declined by the client); see
  [Connecting clients to players](#connecting-clients-to-players).
- Returning clients to pending (switching players).

## Initial Implementation Steps

1. Phase branching (`PhasePlan` as a tree, ordered branch startup and concurrent running in `PhaseRunner`, failure
   propagation), `PresentationPhase`, and the loopback hub above the branch point. Then host-driven branches.
2. The session surface: sessions, view presentations, requests and outcomes, `Poll`, and the loopback transport.
3. The Godot host against a scripted fake simulation over loopback (view objects appearing, moving, and disappearing;
   requests answered by script), validating the session surface and the threading boundary before the simulation
   exists.
4. After the Component Model's storage, `Slice`, and dispatcher (its steps 9–11): `InstanceView<T>` declarations,
   view objects, the presentation pass, `Audience.Everyone`, and per-client change detection. Present `Transform` in
   `SimLynx.Features.World`, then replace the fake simulation with a real one.
5. After entity links and spawning (the Component Model's step 14), plus cross-stage links and transient entities: the
   `Player` and `Client` entity types, the connection flow (claim and challenge declarations, solvers, the ready
   message, timeouts, refusals), membership declarations and computation, `Audience.MembersOf`/`Any`, request
   handlers, authorization, responses, rejections, acknowledgements, and responders.
6. Bots: the in-process transport, with a sample bot driving a session.
7. Relevance policies (observed stages, remembering, a sample fog of war), then perception reports.
8. Presentation events.
9. A network transport, a sample headless dedicated server host, and interpolation.
10. Optimistic overlays, reconciled by request outcomes.

## Open Questions

- Should the session side become its own package, or remain in core?
- Names: `Audience`, `IViewHandler<T>`, `b.OnPresent(...)`, `b.View(...).To(...)`, `b.OnRequest<T>(...).From(...)`,
  `b.MemberOf(...)`, `b.Membership(...)`, `SimLynxHost`.
- How does a host hold a phase open and begin branches beneath it on demand, and how does that relate to
  `SimLynxApp` and `PhasePlan`?
- Should some simulation restarts (e.g. loading another save of the same colony, as opposed to a different colony)
  keep sessions and clients connected, and if so, is that a phase between Design and Simulation?
- Should presentation be a dedicated handler (`b.OnPresent`), or should components write views from any handler (e.g.
  `Update`) with the engine snapshotting after structural sync?
- Is a view object always one entity instance, or can sub-entities present separate view objects (e.g. a turret on a
  vehicle)?
- How are presentation events declared and raised, and which audiences may they use?
- Should commands be a first-class, typed simulation concept, or remain "whatever the accepting handler does"?
- Responders: what happens to a request whose responder is never completed (e.g. its work's instance is destroyed)?
  Timeouts, or engine-rejection when the holder dies?
- View ids: how is the mapping between `EntityRef`s and per-connection view ids stored, and for how long (e.g. for
  remembered view presentations)?
- Are requests to one view presentation enough, or do games need requests to a selection of view presentations as one
  intent?
- Is `Player` a framework entity base type that game player prototypes derive from, or can any entity be marked as
  connectable (e.g. with a framework component)? The same question applies to `Client`.
- Does a return to pending keep the client's entity (continuity, e.g. for other clients watching it), or destroy and
  recreate it, exactly like a reconnect?
- Deferred for later: how does a game indicate that its players (or clients) should live somewhere other than the
  backstage? (Likely never needed.)
- Should claims that no component declares be ignored (as above), or refuse the client?
- How are named audiences registered and referenced from prototype configuration?
- Is the game entity only a convention, or should the framework provide a base `Game` entity type (e.g. spawned in the
  backstage, like the backstage itself is spawned by the engine)?
- Presentation content: special prototypes loaded only where needed, or properties the simulation ignores (or both)?
