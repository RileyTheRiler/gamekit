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
`tests/story_runner_test.gd` runs `example_story.json` with no game loaded.
