# Changelog

All notable changes to this package are documented in this file. Since 0.2.0 the entries are written by
[Changesets](https://github.com/changesets/changesets) when the release pull request is merged; do not edit
the new sections by hand. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/) and
the package adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 0.2.0

Fixes from the November 2026 code review:

- `Load` never throws. A payload that does not fit the type, or a failing migration, is `PayloadMismatch` and the file stays in place.
- Saves are flushed to disk before they are swapped in, and the swap keeps the backup in the same step. Date-like strings in a payload stay strings.
- Edit-mode tests for writing, reading, damaged files and payload errors.
- Game ids follow 3d-save-schema (`^[a-z0-9][a-z0-9-]*$`) and slot names must be safe file names; anything else is `InvalidId`. A save of another game is `InvalidId` and left in place. `schemaVersion` is required and the payload must be an object.
- Engine dependencies are declared in `package.json`, so a registry resolves the whole tree.

## 0.1.1

- Optional `keepBackup` and `LoadBackup<T>`: the previous good save of a slot is kept beside it. Default off, so existing games are unchanged.

## 0.1.0

- `SaveStore`, `SaveResult<T>`, `SaveStatus`: versioned local JSON slots, safe write, corrupt saves set aside.
