# Plan: fix the stale stock command and tool tests

Ten tests fail on `develop`: nine in `Fargo.Cli.Tests` and one in
`Fargo.Mcp.Tests`. They fail because of the tests, not the code.
Commit `f11bc2cf` ("refactor!: split stock events into their own table and
resource") renamed the stock commands and tools but did not update these
two test files, which still expect the old names.

## Cause

| Test expects (before `f11bc2cf`) | Code has now |
| --- | --- |
| CLI `fargo item event add/remove/move/lost/found/assemble/disassemble` | `fargo stock add/remove/move/lost/found/assemble/disassemble` (`Commands/Stock/StockCommand.cs`) |
| CLI `fargo item item-events --article --correlation` | `item-events` has `--item`, not `--article`. Stock events are listed with `fargo stock list --article --container --correlation` |
| MCP `fargo_item_events_add/remove/move/lost/found` | `fargo_stock_events_add/remove/move/lost/found/assemble/disassemble/list` (`Tools/StockEventsTools.cs`) |
| MCP `fargo_item_events_list` | Still exists, for item events only (`ItemTools.cs`) |

The failing tests:

- `StockEventCommandTests.TheEventGroup_HasOneCommandPerStockOperation`:
  there is no `event` subcommand under `item`.
- `StockEventCommandTests.AContainerOperation_ParsesWithArticleQuantityAndContainer`
  (6 cases) and `AMove_NeedsBothContainers`: they parse `item event <verb>`.
- `StockEventCommandTests.TheItemEventsList_FiltersByArticleAndCorrelation`:
  `item-events` has no `--article`.
- `ToolNameTests.TheStockTools_AreRegistered`: the old tool names.

## Steps

1. **CLI tests.** Rename `tests/Fargo.Cli.Tests/Commands/StockEventCommandTests.cs`
   to `StockCommandTests.cs`, and build the command under test with
   `new StockCommand(client)` instead of `ItemsCommand`.
   - `TheStockGroup_HasOneCommandPerStockOperation`: expect the
     subcommands `add, assemble, disassemble, found, list, lost, move,
     remove`, since `list` now belongs to the group.
   - `AContainerOperation_Parses...`: parse
     `[verb, "--article", g1, "--quantity", "5", "--container", g2]`.
     First check in each `*StockEventCommand.cs` that assemble and
     disassemble still take `--container`.
   - `AMove_NeedsBothContainers`: parse `["move", ...]`. With `--from` and
     `--to` it has no errors; without `--to` it has errors.
   - Replace the `item-events` test with two:
     - `TheStockList_FiltersByArticleContainerAndCorrelation` on
       `stock list`;
     - `TheItemEventsList_FiltersByItemAndCorrelation` on
       `item item-events --item --correlation`, so the item command keeps
       a test too.
2. **MCP test.** In `ToolNameTests.TheStockTools_AreRegistered`, expect
   `fargo_stock_events_add`, `_remove`, `_move`, `_lost`, `_found`,
   `_assemble`, `_disassemble` and `_list`. Keep `fargo_item_events_list`
   in the set, since it still exists for item events.
3. **Check that nothing else uses the old names.** Run
   `git grep -n "item event \|fargo_item_events_\(add\|remove\|move\|lost\|found\)"`
   over `src`, `docs` and `tests`.
   - Found: the help of `item move` and `item lost` still pointed to
     `'item event move'` and `'item event create'`. They now point to
     `stock move` and `stock lost`.
   - `docs/cli/reference/item.md` was regenerated with
     `scripts/generate-cli-docs.sh`.
   - The other hits are prose about "an item event", which is still
     correct.
4. **Run** `dotnet test tests/Fargo.Cli.Tests` and
   `dotnet test tests/Fargo.Mcp.Tests`. Both should pass with no failures.

## Follow-up to consider

These failures went unnoticed after a breaking refactor. Checked: neither
workflow in `.github/workflows` (`docs.yml`, `release.yml`) runs
`dotnet test`, so no test project runs in CI. Adding a test workflow
would catch the next rename like this one. That is a separate change.

## Scope

Test changes only. No behavior changes in the CLI or MCP. Commit as
`test(cli): follow the stock command split in the CLI and MCP tests`,
or as two commits with scopes `cli` and `mcp`.
