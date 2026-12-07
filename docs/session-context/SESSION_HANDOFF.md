# Session handoff

_Overwrite at the end of every session._

## Do first (in order)

1. 

## Blockers

- 

## Traps found last session

- The dev admin password must not contain the user name (`admin`): the password policy refuses it and the seed is skipped.
- The template token `Skeleton` is replaced everywhere at `dotnet new`, including in third-party names: avoid identifiers like PrimeNG `SkeletonModule`.

## How to verify

`dotnet test backend/Skeleton.slnx` · `npx ng build` in `frontend/portal`.
