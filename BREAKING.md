# Breaking changes

What games must change when they move to a new version of this package. Newest first. While the package is
`0.x`, a breaking change is a `minor` bump; list it here in the same pull request.

## 0.3.0

Needs Unity 6000.7 or newer. Upgrade the project first, or stay on the previous tag. No API was removed.

## 0.2.0

Stricter ids. Game ids must match `^[a-z0-9][a-z0-9-]*$` and slot names must be safe file names, otherwise the
status is `InvalidId`. A save of another game in the folder is `InvalidId` and left in place. `schemaVersion` is
required and the payload must be an object. `Load` no longer throws: a payload that does not fit is
`PayloadMismatch`. Engine dependencies are now declared in `package.json`.

## 0.1.1

None. `keepBackup` and `LoadBackup` are optional and off by default.

## 0.1.0

First release; nothing to migrate.
