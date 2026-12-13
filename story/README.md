# story

`story_runner.gd` plays a branching story kept in one JSON file. A game extends it with its own rules.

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
Godot `Expression` syntax. Bare names are the state keys the game lists in `state_inputs`, plus `it`,
`a`, `b`. Every runner method is callable: `has('flag')`, `flag('k')`, `pick(c, a, b)`, `join(list, sep)`,
`without(list, x)`, `without_all`, `compact`, `concat`, `keys('dataKey')`, `m(...)`, `table(...)`,
plus whatever the game adds.

## Effects
`["flag", k, v?]`, `["set", key, v]`, `["add", key, n]`, `["push", key, v]`, `["push_all", key, list]`,
`["floor", key, n]`, `["if", expr, then, else?]`, `["do", macro]`. Override `_effect(op, it)` for more.

## Check
`tests/story_runner_test.gd` runs `example_story.json` with no game loaded; `tests/cast_test.gd` covers
cast, saves and error reporting. `sh tests/run_all.sh` runs them all.

## Errors
Errors (a missing node, an out-of-range choice, `add`/`push` on a missing state key, an unknown macro
or table) go to `errors` with the node they happened at, and `enter`/`choose` return `{}` instead of
crashing. StoryWalk lists those runs as stuck, with their seed.

## Static check
`check_refs()` returns one line per problem found without playing: choices to missing nodes, unknown
effect macros, `m('…')`/`table('…')`/`keys('…')` names, unknown cast members or verbs, and expressions
that do not parse. Targets written as expressions are left to StoryWalk. Night Eleven v0.4: 0 problems, 3 ms.

## Cast (experimental)
For characters who know, feel, remember and owe things separately, and act without the player.
Per-character state lives in `st.cast` (make it with `new_cast()`), so it saves with the rest:
`{id: {knows: {fact: value}, feels: {other: int}, memory: [tag], owes: [task], state: {key: value}}}`.

The story file's `cast` section gives each character a `start` (any of those keys) and `on`:
event → rules `{"if"?, "fx"?, "say"?}`. One effect op does the rest:
`["cast", "learn", who, fact, value?]` (a later learn replaces the belief), `["cast", "forget", who, fact]`,
`["cast", "feel", who, other, delta]`, `["cast", "remember", who, tag]`, `["cast", "owe"|"settle", who, task]`,
`["cast", "set", who, key, value]`, and `["cast", "notice", event, who_list?]`, which runs, for each listed
character (default: whole cast, file order), the first rule whose `if` holds, with `it` = that character.
`"self"` as who means `it`. Read it in expressions with `knows(who, fact)`, `belief(who, fact)` (may be
wrong), `feels(who, other)`, `recalls(who, tag)`, `owes(who, task)`, `state_of(who, key)`.

Pattern: the player's request is an event (`notice asked_for_oil`), the character's rules decide and
`set` an answer, and the next node reads `state_of`. A time step (`notice dusk` in a node's `enter`)
lets everyone act on their own goals. Rules are authored and ordered, not scored: no trait numbers
decide behaviour. `tests/cast_scene.json` is the worked example (refusal, competing obligations, a wrong
belief, a remembered slight, one event read two ways, four endings).

## Saves
`to_save(extra)` returns save text with the whole state (types kept, no objects) plus `extra`, such as
an RNG position (`{"rng": rng.a}`); `from_save(text)` restores `st` and returns `extra`, or null for a
save from another story, a newer `save_version`, or junk. Raise `save_version` when the state shape changes
and override `_migrate(state, from_version)`. `save_file(path, extra)`/`load_file(path)` wrap them.
