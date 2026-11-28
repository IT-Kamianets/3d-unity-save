# Changelog

## Unreleased

Fixes from the November 2026 code review:

- `Load` never throws. A payload that does not fit the type, or a failing migration, is `PayloadMismatch` and the file stays in place.
- Saves are flushed to disk before they are swapped in, and the swap keeps the backup in the same step. Date-like strings in a payload stay strings.
- Edit-mode tests for writing, reading, damaged files and payload errors.

## 0.1.0

- `SaveStore`, `SaveResult<T>`, `SaveStatus`: versioned local JSON slots, safe write, corrupt saves set aside.

## 0.1.1

- Optional `keepBackup` and `LoadBackup<T>`: the previous good save of a slot is kept beside it. Default off, so existing games are unchanged.
