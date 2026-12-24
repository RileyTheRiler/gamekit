# gamekit

Version 0.3.0 (see `VERSION` and `CHANGELOG.md`). Unity 6 (`6000.7.0f1`, URP `17.7.0`) only.
Supported: everything below except the story cast, which is experimental and may change format.

The reusable layer under Common Dream: systems any of Riley's Unity games can start from.
Nothing in the kit names a Common Dream character, place or rule. Game content lives in the
game's own `Assets/` and uses the kit as the `com.riley.gamekit` package.

| Folder | What it holds |
| --- | --- |
| `unity/Packages/com.riley.gamekit/` | The package: engine-free C# core, Unity runtime, URP shaders, Editor builders, EditMode tests. See [unity](unity/README.md) |
| `unity/StarterProject/` | Playable starter project to copy for a new game |
| `unity/Tests.DotNet/` | Core tests that run without Unity (`unity/run_core_tests.ps1`, or `dotnet run --project unity/Tests.DotNet`) |
| `story/` | The [story file format](story/README.md) and `example_story.json`, which the core tests play |
| `pipeline/` | Turnaround sheet to rigged, painted, animated `.glb` with free local tools (Hunyuan3D-2mv, Blender). See [pipeline](pipeline/README.md) |
| `templates/` | Starter `AGENTS.md`, `NOW.md` and `CLIP_DECONSTRUCTION.md` for each new game to copy |
| `tests/` | `cast_scene.json` for the core tests, plus the zero-spend, templates and Unity-only checks |

To start a new game, follow `AGENTS.md`.

## Using the core

These classes are in `GameKit.Core` and have no `UnityEngine` references.

### Ambient activity

Use one `ActivityPicker` per simulation. Supply a seed for repeatable tests. Advance it with
elapsed seconds while active. Set `Facts` to a snapshot of game state and call
`NotifyEvent(key, lifetimeSeconds)` for transient stimuli. A successful selection consumes its
event. Independent channels track their own last choice and cooldowns.

```csharp
var picker = new ActivityPicker(42);
picker.Facts["open"] = true;
picker.Advance(0.5);
picker.NotifyEvent("arrival", 3.0);
var action = picker.Choose("host", new List<Dictionary<string, object>>
{
    new Dictionary<string, object>
    {
        { "id", "greet" }, { "event", "arrival" }, { "priority", 2L }, { "cooldown", 8.0 },
        { "when", new Dictionary<string, object> { { "open", true } } }
    },
    new Dictionary<string, object> { { "id", "tidy" }, { "weight", 2.0 } },
    new Dictionary<string, object> { { "id", "rest" } }
});
```

Each option needs a unique string id in its channel. Highest eligible priority wins,
then weighted random selection avoids an immediate repeat when possible. Pass only
currently feasible actions. The caller executes the returned dictionary, or waits
on an empty result. Extra fields can hold routes, animation names or lines. Include `Snapshot()`
in a save and call `Restore(data)` on load; set `Facts` again yourself.

### Social memory

Create one `SocialMemory` per campaign and call `Enter(placeId)` once per visit. Use stable IDs
for people and events. `Remember(person, event)` returns true once per visit. `Recall` gives the
latest place, visit and count, or an empty dictionary. `Earlier` checks whether the latest
occurrence predates this visit. `Adjust(a, b, delta)` changes how A feels about B from −3 to +3;
call it both ways for mutual changes, and read `Affinity(a, b)` when building activity options.
`TryCheckIn(a, b, topic)` runs one check-in per pair per visit and spreads topics. Include
`Snapshot()` in a save and call `Restore(data)` on load. A new instance starts empty.

### Durable story saves

Use one `new SaveSlot(pathPrefix)` per slot. Call `slot.SaveText(runner.ToSave(extra))` and check
the boolean result. Put RNG state, activity picker and social memory snapshots and any pending actions in `extra`. On
startup, `slot.LoadText()` returns the newest checksum-valid text or an empty string. Select the
matching story runner before calling `FromSave(text)`, and check for a null result. Two generations
rotate under the path prefix. `slot.Recovered` says a damaged generation was detected. Use a
separate prefix for automated tests. The parent directory must already exist.

### Journal

Create one `Journal` per campaign. Call `Put(section, stableKey, title, body)` for discovered
information. Updating the same entry keeps its annotation. Include `Snapshot()` in each save and
use `Restore(data)` on load. Games can rebuild derived sections from known story facts, keeping
only notes and discovery records in the save.

## Pause and manual saves

Add the `PauseMenu` component and set `CanPause` during gameplay. Esc opens it and sets
`Time.timeScale` to 0; closing restores the previous value. `SlotCount` is the number of manual
slots (default five); index zero is the autosave. `DescribeSlot` takes a slot index and returns a
short description, or an empty string for an empty slot. Handle `SaveRequested(index)` and
`LoadRequested(index)` in the host, with one `SaveSlot` prefix per index, then call
`Home(message)` after saving or `Close()` after loading. Set `JournalProvider` to show the Journal
button, and handle `JournalClosed` to save notes.
