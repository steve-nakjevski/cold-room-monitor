# Cold Room Monitor

A sample app that watches the temperature in the cold rooms of a food warehouse.
When a room gets too warm, the staff see an alarm, act, and write down what they did.

All companies, people, rooms and readings are invented.

- [docs/PROJECT.md](docs/PROJECT.md) says what I am building, and in which phases.
- [docs/decisions/](docs/decisions/) holds the decisions I took on the way.

## Where it stands

Phase 1 of 5 is done: rooms, readings and the alarm rules, with unit tests.
There is no database, collector or web app yet.

The rules are in [src/ColdRoom.Domain](src/ColdRoom.Domain). The cases they are tested with
are in [tests/alarm-cases.json](tests/alarm-cases.json).

## Build and test

You need the .NET 11 SDK.

```
dotnet build
dotnet test
dotnet format --verify-no-changes
```
