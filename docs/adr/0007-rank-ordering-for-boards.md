# 7. Rank ordering for boards

## Context

Cards of a board column have an order that people change by dragging. With integer positions, a move renumbers the cards after it, which changes their versions and conflicts with edits by others. Concurrent moves must not lose or duplicate a card.

## Decision

Each todo has a rank, a string of hexadecimal digits that is compared ordinally. A card between two others gets a rank between theirs. The first eight digits leave gaps for appending, and further digits are added when a gap is used up, up to 40. Column and rank are unique together.

When no rank fits, all other cards of the column are spread out in one statement.

A move names the target column and the neighbors it was dropped between. If the previous card has left the column, the next one decides. If both have, the move is answered with 409.

Operations that choose a place lock the done column's row of the project for the rest of the transaction.

## Consequences

- A move normally updates one row.
- Placing cards is serialized per project, which is also what makes the work in progress limit exact.
- Spreading changes the versions of the cards in the column, so edits that are open at that time get a 412.
- The collation of the rank column has to stay binary.
- The order of columns uses plain positions, since a board has at most 20.
