# story

`StoryRunner` (`unity/Packages/com.riley.gamekit/Runtime/Core/StoryRunner.cs`) plays a branching story
kept in one JSON file. A game subclasses it to add its own rules.

## Story file
- `nodes`: id → node. A node has `text` (paragraph list) and usually `choices`. Games add their own keys
  (Common Dream adds `check`, `voices`, `ending`, `scene`).
- `macros`: name → value or `{"expr": ...}`; call as `m('name', a, b)` from any expression.
- `effect_macros`: name → effect list; run with `["do", "name"]`.
- `tables`: name → {key: text}; read with `table('name', key)`.

## Paragraph items
A string (with `{{expression}}` slots), `{"if": expr, "t": item, "else": item}`, `{"expr": expr}`,
or `{"parts": [items], "prefix", "sep", "suffix", "if"?, "always"?}` which joins the parts that show.

## Choices
A list of `{"t", "fx"?, "next", "if"?}`, or `{"cases": [{"if"?, "choices": [...]}]}` (first matching case).
`{"foreach": expr, ...}` makes one choice per list item; `it` is the item inside its text and effects.

## Expressions
Parsed by `StoryExpression.cs`: arithmetic, comparisons, `and`/`or`/`not`, `in`, `x if cond else y` or
`cond ? x : y`, lists, dictionaries, indexing and calls. Bare names are the state keys the game lists in
`StateInputs`, plus `it`, `a`, `b`. Callable: `has('flag')`, `flag('k')`, `pick(c, a, b)`, `join(list, sep)`,
`without(list, x)`, `without_all`, `compact`, `concat`, `keys('dataKey')`, `m(...)`, `table(...)`,
plus whatever the game adds in `TryCallCustomMethod`.

## Effects
`["flag", k, v?]`, `["set", key, v]`, `["add", key, n]`, `["push", key, v]`, `["push_all", key, list]`,
`["floor", key, n]`, `["if", expr, then, else?]`, `["do", macro]`. Override `OnEffect(op, it)` for more.
`add` and `floor` keep decimals, and a whole result such as 2.0 is stored as 2.

## Check
`unity/run_core_tests.ps1` (or `dotnet run --project unity/Tests.DotNet`) plays `example_story.json` and
`tests/cast_scene.json` with no game loaded, and covers cast, saves and error reporting.

## Errors
Errors (a missing node, an out-of-range choice, `add`/`push` on a missing state key,
`push` onto something that is not a list, an unknown macro
or table) go to `Errors` with the node they happened at, and `Enter`/`Choose` return an empty view instead of
crashing. StoryWalk lists those runs as stuck, with their seed.

## Static check
`CheckRefs()` returns one line per problem found without playing: choices to missing nodes, unknown
effect macros, `m('…')`/`table('…')`/`keys('…')` names, unknown cast members or verbs, and expressions
that do not parse. Targets written as expressions are left to StoryWalk. Night Eleven v0.4: 0 problems, 3 ms.

## Cast (experimental)
For characters who know, feel, remember and owe things separately, and act without the player.
Per-character state lives in `State["cast"]` (make it with `NewCast()`), so it saves with the rest:
`{id: {knows: {fact: value}, feels: {other: int}, memory: [tag], owes: [task], state: {key: value}}}`.

The story file's `cast` section gives each character a `start` (any of those keys) and `on`:
event → rules `{"if"?, "fx"?, "say"?}`. One effect op does the rest:
`["cast", "learn", who, fact, value?]` (a later learn replaces the belief), `["cast", "forget", who, fact]`,
`["cast", "feel", who, other, delta]`, `["cast", "remember", who, tag]`, `["cast", "owe"|"settle", who, task]`,
`["cast", "set", who, key, value]`, and `["cast", "notice", event, who_list?]`, which runs, for each listed
character (default: whole cast, file order), the first rule whose `if` holds, with `it` = that character.
`"self"` as who means `it`. Read it in expressions with `knows(who, fact)`, `belief(who, fact)` (may be
wrong), `feels(who, other)`, `recalls(who, tag)`, `owes(who, task)`, `state_of(who, key)`.

Each `say` line, and each line of a choice's `reply`, goes to the transcript and to the next view's
`reactions`: a list of `{"who", "event", "line"}` in cause-then-effect order (a reply has an empty `who`
and the event `reply`). Show them before the view's `paras`. A view saved by an older version has no
`reactions` key.

Pattern: the player's request is an event (`notice asked_for_oil`), the character's rules decide and
`set` an answer, and the next node reads `state_of`. A time step (`notice dusk` in a node's `enter`)
lets everyone act on their own goals. Rules are authored and ordered, not scored: no trait numbers
decide behaviour. `tests/cast_scene.json` is the worked example (refusal, competing obligations, a wrong
belief, a remembered slight, one event read two ways, four endings).

## Saves
`ToSave(extra)` returns save text with the whole state (whole numbers stay whole) plus `extra`, such as
an RNG position (`rng.State`); `FromSave(text)` restores `State` and returns `extra`, or null for a
save from another story, a newer `SaveVersion`, or junk. Raise `SaveVersion` when the state shape changes
and override `Migrate(state, fromVersion)`. `SaveFile(path, extra)`/`LoadFile(path)` wrap them.
